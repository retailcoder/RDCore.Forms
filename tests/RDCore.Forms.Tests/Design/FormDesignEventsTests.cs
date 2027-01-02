using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

[TestClass]
public sealed class FormDesignEventsTests
{
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private const string Document = $"""
        <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="Form1">
          <OptionButton Name="Option1" Index="2" />
          <MultiPage Name="Pages1" />
          <Shape Name="Shape1" />
          <Menu Name="mnuFile" />
        </Form>
        """;

    private static IReadOnlyList<DesignEvent> Of(string control, int? index = null) => FormDesign.EventsOf(Document, new(control, index), English)!;

    private static string Signature(DesignEvent each) =>
        string.Join(", ", each.Parameters.Select(p => $"{(p.IsByVal ? "ByVal " : "")}{p.Name} As {p.Type}"));

    [TestMethod]
    public void AnEvent_HasTheParametersAHandlerDeclares()
    {
        Assert.AreEqual("KeyCode As Integer, Shift As Integer", Signature(Of("option1", 2).Single(e => e.Name == "KeyDown")));
        Assert.AreEqual("Index As Long, Button As Integer, Shift As Integer, X As Single, Y As Single", Signature(Of("Pages1").Single(e => e.Name == "MouseDown")));
        Assert.AreEqual("", Signature(Of("mnuFile").Single()));
    }

    [TestMethod]
    public void TheDefaultEvent_IsMarked_TheFormsToo()
    {
        Assert.AreEqual("Changed", Of("Option1", 2).Single(e => e.IsDefault).Name);
        Assert.AreEqual("Load", FormDesign.EventsOf(Document, null, English)!.Single(e => e.IsDefault).Name);
    }

    [TestMethod]
    public void EveryClass_HasTheEventsItRaises_ByName()
    {
        foreach (var componentClass in ComponentClasses.All)
        {
            var isRoot = componentClass.Kind == ComponentKind.Root;
            var text = isRoot
                ? $"<{componentClass.ClassName} xmlns='{FormXaml.Namespace}' FormatVersion='2' Name='F' />"
                : $"<Form xmlns='{FormXaml.Namespace}' FormatVersion='2' Name='F'><MultiPage Name='M'><Page Name='P'><{componentClass.ClassName} Name='C' /></Page></MultiPage></Form>";
            if (componentClass == ComponentClasses.Page)
                text = text.Replace("<Page Name='C' />", "").Replace("'P'", "'C'");
            if (ComponentClasses.IsPanel(componentClass))
                text = text.Replace($"'{FormXaml.Namespace}' FormatVersion='2'", $"'{FormXaml.Namespace2026_1}'");

            var events = FormDesign.EventsOf(text, isRoot ? null : componentClass == ComponentClasses.Page ? DesignControl.OfPage(new("M", null), 0) : new("C", null), English)!;

            CollectionAssert.AreEqual(
                componentClass.Events.Where(e => e.IsRaised).OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).Select(e => e.Name).ToArray(),
                events.Select(e => e.Name).ToArray(), componentClass.ClassName);
            Assert.AreEqual(componentClass.DefaultEvent?.Name, events.SingleOrDefault(e => e.IsDefault)?.Name, componentClass.ClassName);
        }
    }

    [TestMethod]
    public void AnEventsDescription_IsTheLibrarys_AndNoneInFrench()
    {
        Assert.IsFalse(string.IsNullOrEmpty(Of("Option1", 2).Single(e => e.Name == "KeyDown").Description));
        Assert.IsTrue(FormDesign.EventsOf(Document, new("Option1", 2), CultureInfo.GetCultureInfo("fr-CA"))!.All(e => e.Description is null));
    }

    [TestMethod]
    public void AControlWithNoEvents_HasNone_AndOneTheFormLacksHasNoAnswer()
    {
        Assert.IsEmpty(Of("Shape1"));
        Assert.IsNull(FormDesign.EventsOf(Document, new("Option1", null), English));
        Assert.IsNull(FormDesign.EventsOf("<Form", null, English));
    }
}
