using System.Collections;
using System.Globalization;
using System.Resources;
using System.Security;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;

namespace RDCore.Forms.Tests.Model;

// Why a document cannot hold a text as a property's value.
[TestClass]
public sealed class PropertyRefusalTests
{
    private static readonly PropertyDefinition[] Definitions =
        [.. typeof(P).GetFields().Select(field => field.GetValue(null)).OfType<PropertyDefinition>()];

    // One class is enough for each definition: a document reads a property the same way on every class that has it.
    [TestMethod]
    public void ARefusal_IsGivenExactlyWhereTheReaderRefuses()
    {
        string[] texts =
        [
            "", " ", "x", "0", "1", "-1", "-2", "1.5", "1,5", "NaN", "Infinity", "17", "65536", "70000", "True", "Null", "#12345", "#123456",
            "^O", "ab",
        ];
        var properties = ComponentClasses.All.SelectMany(owner => owner.Properties.Select(property => (Owner: owner, Property: property)))
            // Which names a form's default and cancel buttons take depends on the buttons it has, not on the text alone.
            .Where(pair => !pair.Property.RunTimeOnly && pair.Property != P.DefaultButtonName && pair.Property != P.CancelButtonName)
            .DistinctBy(pair => pair.Property)
            .ToArray();
        var outcomes = new HashSet<bool>();

        foreach (var (owner, property) in properties)
        {
            foreach (var text in texts)
            {
                var document = DesignerFactsTests.Document(owner, property, SecurityElement.Escape(text));

                var refused = FormXaml.Read(document).Diagnostics.Any(d => d.Kind == FormXamlDiagnosticKind.InvalidValue);

                Assert.AreEqual(refused, property.RefusalOf(text) is not null, document);
                outcomes.Add(refused);
            }
        }

        Assert.HasCount(2, outcomes);
    }

    [TestMethod]
    [DataRow(nameof(P.Opacity), "2", "NumberBetween", "0|1")]
    [DataRow(nameof(P.ScaleWidth), "0", "NotZero", "")]
    [DataRow(nameof(P.ScaleHeight), "0", "NotZero", "")]
    [DataRow(nameof(P.Icon), "x", "IconOrCursor", "")]
    [DataRow(nameof(P.MouseIcon), "x", "IconOrCursor", "")]
    [DataRow(nameof(P.MaxLength), "-1", "WholeNumber", "0|65535")]
    [DataRow(nameof(P.PasswordChar), "ab", "OneCharacter", "")]
    [DataRow(nameof(P.DrawMode), "17", "WholeNumber", "1|16")]
    [DataRow(nameof(P.Delay), "-1", "WholeNumberAtLeast", "0")]
    [DataRow(nameof(P.TabFixedWidth), "-1", "NumberAtLeast", "0")]
    [DataRow(nameof(P.TabFixedHeight), "-1", "NumberAtLeast", "0")]
    [DataRow(nameof(P.ImageWidth), "-1", "WholeNumber", "0|32767")]
    [DataRow(nameof(P.ImageHeight), "-1", "WholeNumber", "0|32767")]
    [DataRow(nameof(P.SelectedIndex), "-2", "WholeNumberAtLeast", "-1")]
    [DataRow(nameof(P.SelStart), "70000", "WholeNumber", "0|65535")]
    [DataRow(nameof(P.SelLength), "70000", "WholeNumber", "0|65535")]
    [DataRow(nameof(P.ProgressBarValue), "x", "Number", "")]
    [DataRow(nameof(P.Left), "1,5", "Number", "")]
    [DataRow(nameof(P.TabIndex), "1.5", "WholeNumber", "-32768|32767")]
    [DataRow(nameof(P.HelpContextID), "x", "WholeNumber", "-2147483648|2147483647")]
    [DataRow(nameof(P.Enabled), "Yes", "Choice", "True, False")]
    [DataRow(nameof(P.BackColor), "red", "Color", "")]
    [DataRow(nameof(P.Picture), "!", "Picture", "16")]
    [DataRow(nameof(P.Shortcut), "Q+", "Shortcut", "")]
    [DataRow(nameof(P.Font), "Tahoma", "NotAsText", "")]
    [DataRow(nameof(P.Items), "a", "NotAsText", "")]
    public void ARefusal_IsTheMessageOfWhatThePropertyTakes(string field, string text, string key, string arguments)
    {
        var property = (PropertyDefinition)typeof(P).GetField(field)!.GetValue(null)!;
        var message = PropertyTexts.Refusals.GetString(key, CultureInfo.GetCultureInfo("en-US"))!;
        var expected = arguments.Length == 0 ? message : string.Format(CultureInfo.InvariantCulture, message, arguments.Split('|'));

        Assert.AreEqual(expected, In("en-US", () => property.RefusalOf(text)));
    }

    [TestMethod]
    public void TheBoundsInARefusal_AreTheRules()
    {
        var bounded = Definitions.Where(property => property.Takes is { Arguments.Length: > 0 }).ToArray();
        Assert.IsNotEmpty(bounded);

        foreach (var property in bounded)
        {
            var bounds = property.Takes!.Arguments.Select(bound => Convert.ToDecimal(bound, CultureInfo.InvariantCulture)).ToArray();
            string Text(decimal value) => value.ToString(CultureInfo.InvariantCulture);

            Assert.IsNull(property.RefusalOf(Text(bounds[0])), property.Name);
            Assert.IsNotNull(property.RefusalOf(Text(bounds[0] - 1)), property.Name);
            if (bounds.Length == 2)
            {
                Assert.IsNull(property.RefusalOf(Text(bounds[1])), property.Name);
                Assert.IsNotNull(property.RefusalOf(Text(bounds[1] + 1)), property.Name);
            }
        }
    }

    [TestMethod]
    public void ARefusal_IsInTheUiCulture()
    {
        var english = In("en-US", () => P.MaxLength.RefusalOf("-1"));
        var french = In("fr-CA", () => P.MaxLength.RefusalOf("-1"));
        var message = PropertyTexts.Refusals.GetString("WholeNumber", CultureInfo.GetCultureInfo("fr"))!;

        Assert.AreNotEqual(english, french);
        Assert.AreEqual(string.Format(CultureInfo.InvariantCulture, message, 0, 65535), french);
    }

    [TestMethod]
    public void EveryRefusal_HasAFrenchText()
    {
        var english = Keys(PropertyTexts.Refusals, CultureInfo.InvariantCulture);
        Assert.IsNotEmpty(english);

        CollectionAssert.AreEquivalent(english, Keys(PropertyTexts.Refusals, CultureInfo.GetCultureInfo("fr")));
    }

    // The keys a culture's own resources have, with none taken from another culture's.
    internal static string[] Keys(ResourceManager resources, CultureInfo culture) =>
        [.. resources.GetResourceSet(culture, createIfNotExists: true, tryParents: false)!.Cast<DictionaryEntry>().Select(entry => (string)entry.Key)];

    internal static T In<T>(string culture, Func<T> ask)
    {
        var was = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            return ask();
        }
        finally
        {
            CultureInfo.CurrentUICulture = was;
        }
    }
}
