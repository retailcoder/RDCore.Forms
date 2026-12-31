using System.Globalization;
using RDCore.Forms.Design;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;

namespace RDCore.Forms.Tests.Design;

// The items of a list as a table, and the edit that writes the table back. A row of a test says the table by its rows, with a | between them:
// "0" is the document's first item, "0 Text=x;Tag=~" the same with a text and no tag, and "+ Text=x" a new one.
[TestClass]
public sealed class FormDesignItemsTests
{
    private const string Icon = "R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==";

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly DesignControl L = new("L", null);

    private static string Former(string list) => $"<Form xmlns=\"{FormXaml.Namespace}\" FormatVersion=\"2\" Name=\"F\">\n  {list}\n  <!-- after -->\n</Form>";

    private static string Latest(string list) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\">\n  {list}\n  <!-- after -->\n</Form>";

    private static DesignProperty ItemsOf(string document, CultureInfo culture, params DesignControl[] controls) =>
        FormDesign.PropertiesOf(document, controls, culture)!.Single(p => p.Name == "Items");

    private static DesignItem[] Table(string rows) => rows.Length == 0 ? [] :
        [.. rows.Split('|').Select(row =>
        {
            var parts = row.Split(' ', 2);
            return new DesignItem(parts[0] == "+" ? null : int.Parse(parts[0], CultureInfo.InvariantCulture), parts.Length == 1
                ? new Dictionary<string, string?>()
                : parts[1].Split(';').Select(value => value.Split('=', 2)).ToDictionary(value => value[0], value => value[1] == "~" ? null : value[1]));
        })];

    private static string Shown(IEnumerable<DesignItem> rows) => string.Join("\n", rows.Select(row => string.Join(";",
        new[] { "Text", "Value", "Name", "Tag" }.Select(column => row.Values.GetValueOrDefault(column) ?? (column == "Text" ? "" : "~")))));

    // The table that an edit of `was` is to leave: what a row does not say is as it was.
    private static string Meant(IReadOnlyList<DesignItem> was, DesignItem[] rows) => Shown(rows.Select(row => row with
    {
        Values = new[] { "Text", "Value", "Name", "Tag" }.ToDictionary(column => column,
            column => row.Values.TryGetValue(column, out var value) ? value : row.From is { } from ? was[from].Values[column] : null),
    }));

    private static string Applied(string text, DesignEdit edit)
    {
        Assert.IsNull(edit.Problem);
        var last = text.Length;
        foreach (var part in edit.Edits.Reverse())
        {
            Assert.IsLessThanOrEqualTo(last, part.Offset + part.Length, "two replacements overlap");
            text = text.Remove(part.Offset, part.Length).Insert(part.Offset, part.Text);
            last = part.Offset;
        }

        return text;
    }

    // An edit changes one part of the document, and the new document has the items asked for: with each line end, in each class.
    private static void Expect(string source, string rows, string expected)
    {
        foreach (var newLine in new[] { "\n", "\r\n" })
        foreach (var className in new[] { "ListBox", "ComboBox" })
        {
            string In(string text) => text.ReplaceLineEndings(newLine).Replace("ListBox", className);
            var before = In(source);
            var was = ItemsOf(before, English, L).Items!.Rows;

            var after = Applied(before, FormDesign.SetItems(before, [L], "items", Table(rows), English));

            Assert.AreEqual(In(expected), after, $"{className}: {rows}");
            Assert.AreEqual(Meant(was, Table(rows)), Shown(ItemsOf(after, English, L).Items!.Rows), after);
        }
    }

    private static readonly Dictionary<char, string> Lines = new()
    {
        ['A'] = $"      <ListItem Text=\"a\" Icon=\"{Icon}\" />",
        ['#'] = "      <!-- of b -->",
        ['B'] = "      <ListItem Text='b' Name='two' Value='2' Extra='x' /> <!-- beside -->",
        ['?'] = "      <Other />",
        ['C'] = "      <ListItem",
        ['c'] = "          Text=\"c\" Tag=\"t\" />",
        ['N'] = "      <ListItem Text=\"n\" />",
    };

    private static string OnLines(string lines) =>
        Former($"<ListBox Name=\"L\">\n    <ListBox.Items>\n{string.Concat(lines.Select(line => Lines[line] + "\n"))}    </ListBox.Items>\n  </ListBox>");

    // The lines of a document whose items are each on their own, before and after.
    [TestMethod]
    [DataRow("0|1|2", "A#B?Cc", null, null, DisplayName = "nothing")]
    [DataRow("0 Text=a;Tag=~|1 Value=2|2", "A#B?Cc", null, null, DisplayName = "the values it has")]
    [DataRow("0|1 Text=B|2", "A#B?Cc", "Text='b'", "Text='B'", DisplayName = "a text")]
    [DataRow("0|1 Name=~|2", "A#B?Cc", " Name='two'", "", DisplayName = "a name cleared")]
    [DataRow("0|1|2 Name=n;Value=3", "A#B?Cc", "Tag=\"t\"", "Tag=\"t\" Value=\"3\" Name=\"n\"", DisplayName = "values it had not")]
    [DataRow("+ Text=n|0|1|2", "NA#B?Cc", null, null, DisplayName = "a new one first")]
    [DataRow("0|+ Text=n|1|2", "AN#B?Cc", null, null, DisplayName = "a new one before a comment")]
    [DataRow("0|1|+ Text=n|2", "A#BN?Cc", null, null, DisplayName = "a new one before another element")]
    [DataRow("0|1|2|+ Text=n|+ Text=n", "A#B?CcNN", null, null, DisplayName = "new ones last")]
    [DataRow("0|2", "A#?Cc", null, null, DisplayName = "one removed: the comment above stays")]
    [DataRow("1|2", "#B?Cc", null, null, DisplayName = "the first removed")]
    [DataRow("1|0|2", "#BA?Cc", null, null, DisplayName = "one moved up with its comments")]
    [DataRow("2|0|1", "CcA#B?", null, null, DisplayName = "the last moved first")]
    [DataRow("1|2|0", "#B?CcA", null, null, DisplayName = "the first moved last")]
    [DataRow("2|1|0", "Cc#BA?", null, null, DisplayName = "turned around")]
    [DataRow("1 Text=B|0|2", "#BA?Cc", "Text='b'", "Text='B'", DisplayName = "moved and changed")]
    [DataRow("2|+ Text=n|0", "CcNA#?", null, null, DisplayName = "moved, added and removed")]
    [DataRow("+ Text=n", "N#?", null, null, DisplayName = "all replaced")]
    [DataRow("", "#?", null, null, DisplayName = "all removed: what is no item stays")]
    public void AnItem_IsALineOfTheDocument(string rows, string lines, string? before, string? after)
    {
        var expected = OnLines(lines);

        Expect(OnLines("A#B?Cc"), rows, before is null ? expected : expected.Replace(before, after));
    }

    private const string Pair = "<ListBox Name='L'><ListBox.Items><ListItem Text='a'/><ListItem Text='b'/></ListBox.Items></ListBox>";
    private const string Beside = "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"a\" /> <ListItem Text=\"b\" />\n      <ListItem Text=\"c\" />\n    </ListBox.Items>\n  </ListBox>";

    // The list's element before, the table, and the element after.
    [TestMethod]
    [DataRow("<ListBox Name=\"L\" />", "+ Text=n;Value=1", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"n\" Value=\"1\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "a control of one tag")]
    [DataRow("<ListBox Name=\"L\">\n    <ListBox.Font><Font Name=\"Arial\" Size=\"9\" /></ListBox.Font>\n  </ListBox>", "+ Text=n",
        "<ListBox Name=\"L\">\n    <ListBox.Font><Font Name=\"Arial\" Size=\"9\" /></ListBox.Font>\n    <ListBox.Items>\n      <ListItem Text=\"n\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "after the font")]
    [DataRow("<ListBox Name=\"L\">\n    <ListBox.Items />\n  </ListBox>", "+ Text=n", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"n\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "an element of one tag")]
    [DataRow("<ListBox Name='L'><ListBox.Items/></ListBox>", "+ Text=n|+ Text=m", "<ListBox Name='L'><ListBox.Items><ListItem Text='n' /><ListItem Text='m' /></ListBox.Items></ListBox>", DisplayName = "an element of one tag, in one line")]
    [DataRow("<ListBox Name=\"L\">\n    <ListBox.Items>\n      <!-- none -->\n    </ListBox.Items>\n  </ListBox>", "+ Text=n", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"n\" />\n      <!-- none -->\n    </ListBox.Items>\n  </ListBox>", DisplayName = "a comment alone")]
    [DataRow(Pair, "0|+ Text=n|1", "<ListBox Name='L'><ListBox.Items><ListItem Text='a'/><ListItem Text='n' /><ListItem Text='b'/></ListBox.Items></ListBox>", DisplayName = "in one line: a new one")]
    [DataRow(Pair, "1|0", "<ListBox Name='L'><ListBox.Items><ListItem Text='b'/><ListItem Text='a'/></ListBox.Items></ListBox>", DisplayName = "in one line: moved")]
    [DataRow(Pair, "1 Tag=t", "<ListBox Name='L'><ListBox.Items><ListItem Text='b' Tag='t'/></ListBox.Items></ListBox>", DisplayName = "in one line: one removed")]
    [DataRow(Pair, "", "<ListBox Name='L'></ListBox>", DisplayName = "in one line: all removed")]
    [DataRow(Beside, "0|1|+ Text=n|2", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"a\" /> <ListItem Text=\"b\" /> <ListItem Text=\"n\" />\n      <ListItem Text=\"c\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "two on a line: a new one after them")]
    [DataRow(Beside, "1|2", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"b\" />\n      <ListItem Text=\"c\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "two on a line: the first removed")]
    [DataRow(Beside, "0|2|1", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"a\" /> <ListItem Text=\"c\" /> <ListItem Text=\"b\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "a line moved between two on a line")]
    [DataRow(Beside, "1|2|0", "<ListBox Name=\"L\">\n    <ListBox.Items>\n      <ListItem Text=\"b\" />\n      <ListItem Text=\"c\" />\n      <ListItem Text=\"a\" />\n    </ListBox.Items>\n  </ListBox>", DisplayName = "one of two on a line moved to a line of its own")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem /></ListBox.Items></ListBox>", "0 Text=x;Name=n", "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"x\" Name=\"n\" /></ListBox.Items></ListBox>", DisplayName = "an item that says nothing")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem Tag=\"t\" /></ListBox.Items></ListBox>", "0 Text=~;Tag=~;Name=n", "<ListBox Name=\"L\"><ListBox.Items><ListItem Name=\"n\" /></ListBox.Items></ListBox>", DisplayName = "no text, cleared")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" Value=\"\" /></ListBox.Items></ListBox>", "0 Value=;Tag=t", "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" Value=\"\" Tag=\"t\" /></ListBox.Items></ListBox>", DisplayName = "an empty value stays one")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" Value=\"\" /></ListBox.Items></ListBox>", "0 Value=~;Text=~", "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"\" /></ListBox.Items></ListBox>", DisplayName = "an empty value cleared, and a text")]
    [DataRow("<ListBox Name='L'><ListBox.Items><ListItem Text='a' /></ListBox.Items></ListBox>", "0 Text=<é> & 'x' \"y\"\n;Value=012", "<ListBox Name='L'><ListBox.Items><ListItem Text='&lt;é> &amp; &apos;x&apos; \"y\"&#xA;' Value='012' /></ListBox.Items></ListBox>", DisplayName = "quotes, an entity and a line break")]
    public void TheItemsOfAList_AreWrittenAsTheDocumentWritesThem(string before, string rows, string after)
    {
        Expect(Former(before), rows, Former(after));
        Expect(Latest(before), rows, Latest(after));

        static string Prefixed(string document) => document.Replace("<!--", "\u0001").Replace("</", "\u0002").Replace("<", "<r:").Replace("\u0002", "</r:")
            .Replace("\u0001", "<!--").Replace("xmlns=", "xmlns:r=");
        Expect(Prefixed(Former(before)), rows, Prefixed(Former(after)));
    }

    // The latest format keeps a brace for itself, and a former document does not.
    [TestMethod]
    [DataRow("{x}")]
    [DataRow("{}x")]
    public void ABrace_IsWrittenAsTheFormatWritesIt(string text)
    {
        const string list = "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" /></ListBox.Items></ListBox>";
        var after = list.Replace("\"a\" />", $"\"{text}\" Tag=\"{text}\" />");

        Expect(Former(list), $"0 Text={text};Tag={text}", Former(after));
        Expect(Latest(list), $"0 Text={text};Tag={text}", Latest(after.Replace($"\"{text}\"", $"\"{{}}{text}\"")));
        Expect(Latest(after.Replace($"\"{text}\"", $"\"{{}}{text}\"")), $"0 Text={text}|+ Text={text}",
            Latest(after.Replace($"\"{text}\"", $"\"{{}}{text}\"").Replace("</ListBox.Items>", $"<ListItem Text=\"{{}}{text}\" /></ListBox.Items>")));
    }

    private const string Listed = $"<ListBox Name=\"L\"><ListBox.List><Item Text=\"a\" ItemData=\"5\" ItemIcon=\"{Icon}\" /><Item Text=\"b\"></Item><Item Text=\"c\" ItemData=\"7\" /></ListBox.List></ListBox>";

    // An ItemData of one item says 0 of those that have none, so a first change writes all of them as today's.
    [TestMethod]
    [DataRow(Listed, "0|1|2", Listed, DisplayName = "a List, nothing changed")]
    [DataRow(Listed, "0|1 Text=B|2 Value=8", $"<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" Value=\"5\" Icon=\"{Icon}\" /><ListItem Text=\"B\" Value=\"0\"></ListItem><ListItem Text=\"c\" Value=\"8\" /></ListBox.Items></ListBox>", DisplayName = "a List")]
    [DataRow(Listed, "2|0 Value=~", $"<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"c\" Value=\"7\" /><ListItem Text=\"a\" Icon=\"{Icon}\" /></ListBox.Items></ListBox>", DisplayName = "a List, moved, removed and cleared")]
    [DataRow(Listed, "", "<ListBox Name=\"L\"></ListBox>", DisplayName = "a List, all removed")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" ItemData=\"5\" /><ListItem Text=\"b\" /></ListBox.Items></ListBox>", "0 Value=~|1", "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" /><ListItem Text=\"b\" Value=\"0\" /></ListBox.Items></ListBox>", DisplayName = "an ItemData removed")]
    [DataRow("<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" Value=\"x\" ItemData=\"5\" /><ListItem Text=\"b\" ItemData=\"0\" /></ListBox.Items></ListBox>", "0|1 Text=B", "<ListBox Name=\"L\"><ListBox.Items><ListItem Text=\"a\" Value=\"x\" /><ListItem Text=\"B\" Value=\"0\" /></ListBox.Items></ListBox>", DisplayName = "a Value and an ItemData")]
    [DataRow("<ListBox Name=\"L\"><ListBox.List><Item Text=\"old\" /></ListBox.List><ListBox.Items><ListItem Text=\"a\" /></ListBox.Items></ListBox>", "0 Text=b", "<ListBox Name=\"L\"><ListBox.List><Item Text=\"old\" /></ListBox.List><ListBox.Items><ListItem Text=\"b\" /></ListBox.Items></ListBox>", DisplayName = "both elements")]
    [DataRow("<ListBox Name=\"L\"><ListBox.List><Item Text=\"old\" /></ListBox.List><ListBox.Items><ListItem Text=\"a\" /></ListBox.Items></ListBox>", "", "<ListBox Name=\"L\"></ListBox>", DisplayName = "both elements, all removed")]
    public void AListOfAnOlderVersion_GetsTodaysNames_WithItsFirstChange(string before, string rows, string after) => Expect(Former(before), rows, Former(after));

    [TestMethod]
    public void OneChangeOf500Items_IsOneReplacement()
    {
        var source = Former($"<ListBox Name=\"L\">\n    <ListBox.Items>\n{string.Concat(Enumerable.Range(0, 500).Select(i => $"      <ListItem Text=\"item {i}\" />\n"))}    </ListBox.Items>\n  </ListBox>");
        DesignItem[] rows = [.. ItemsOf(source, English, L).Items!.Rows];
        rows[250] = rows[250] with { Values = new Dictionary<string, string?>(rows[250].Values) { ["Text"] = "x" } };

        var edit = FormDesign.SetItems(source, [L], "Items", rows, English).Edits.Single();

        Assert.AreEqual(new DesignTextEdit(source.IndexOf("item 250", StringComparison.Ordinal), "item 250".Length, "x"), edit);
    }

    private const string Several = $"""
        <Form xmlns="{FormXaml.Namespace}" FormatVersion="2" Name="F">
          <ListBox Name="L" Sorted="True"><ListBox.Items><ListItem Text="a" Icon="{Icon}" /><ListItem Text="b" Name="two" /></ListBox.Items></ListBox>
          <ComboBox Name="Same"><ComboBox.Items><ListItem Text='a' /><!-- c --><ListItem Name='two' Text='b' /></ComboBox.Items></ComboBox>
          <ListBox Name="Other"><ListBox.Items><ListItem Text="z" /></ListBox.Items></ListBox>
          <ListBox Name="None" />
          <TreeView Name="Tree" />
          <Label Name="Label1" />
        </Form>
        """;

    private static readonly DesignControl Same = new("Same", null), Other = new("Other", null), None = new("None", null);

    [TestMethod]
    public void SeveralLists_WithTheSameItems_AreEachEditedWhereTheyAre()
    {
        var text = Applied(Several, FormDesign.SetItems(Several, [L, Same], "Items", Table("1 Text=B|0"), English));

        Assert.AreEqual(Several
            .Replace($"<ListItem Text=\"a\" Icon=\"{Icon}\" /><ListItem Text=\"b\" Name=\"two\" />", $"<ListItem Text=\"B\" Name=\"two\" /><ListItem Text=\"a\" Icon=\"{Icon}\" />")
            .Replace("<ListItem Text='a' /><!-- c --><ListItem Name='two' Text='b' />", "<ListItem Name='two' Text='B' /><ListItem Text='a' /><!-- c -->"), text);
    }

    [TestMethod]
    public void SeveralLists_WithOtherItems_CanOnlyBeReset()
    {
        var items = ItemsOf(Several, English, L, Other);
        Assert.AreEqual((null, null, null, true, DesignEditor.Items), (items.Value, items.Display, items.Items, items.IsReadOnly, items.Editor));

        var reset = Applied(Several, FormDesign.Set(Several, [L, Other], "Items", null, English));

        Assert.IsTrue(ItemsOf(reset, English, L, Other).IsDefault);
        Assert.AreEqual(ItemsOf(Several, English, Same).Display, ItemsOf(reset, English, Same).Display);
    }

    [TestMethod]
    [DataRow("en-CA", "L", "2 items", true)]
    [DataRow("fr-CA", "L", "2 éléments", true)]
    [DataRow("en-CA", "Other", "1 item", false)]
    [DataRow("fr-CA", "None", "Aucun élément", false)]
    public void TheItems_AreCounted_AndASortedListSaysThatItIs(string culture, string name, string display, bool hasNote)
    {
        var items = ItemsOf(Several, CultureInfo.GetCultureInfo(culture), new DesignControl(name, null));

        Assert.AreEqual((display, "", name == "None", false), (items.Display, items.Value, items.IsDefault, items.IsReadOnly));
        Assert.AreEqual(hasNote, items.Items!.Note is not null);
        CollectionAssert.AreEqual(new[] { "Text", "Value", "Name", "Tag" }, items.Items.Columns.Select(column => column.Name).ToArray());
        foreach (var column in items.Items.Columns)
            Assert.AreEqual((DesignEditor.Text, false, column.Name == "Text" ? "" : null), (column.Editor, column.IsReadOnly, column.Value));
    }

    // What an item is given and what is empty are two things.
    [TestMethod]
    public void ARow_HasWhatTheItemIsGiven()
    {
        var rows = ItemsOf(Former("<ListBox Name=\"L\"><ListBox.Items><ListItem Name=\"n\" /><ListItem Text=\"b\" Value=\"\" Tag=\"\" /><ListItem Text=\"c\" Value=\"12\" /></ListBox.Items></ListBox>"),
            English, L).Items!.Rows;

        Assert.AreEqual(";~;n;~\nb;;~;\nc;12;~;~", Shown(rows));
        CollectionAssert.AreEqual(new int?[] { 0, 1, 2 }, rows.Select(row => row.From).ToArray());
    }

    [TestMethod]
    [DataRow("L", "Items", "0|1|+ Name=TWO", "2", "3", "TWO", DisplayName = "a name twice")]
    [DataRow("L", "Items", "0|1|1", "2", DisplayName = "an item twice")]
    [DataRow("L", "Items", "0|2", "3", DisplayName = "an item the list has not")]
    [DataRow("L", "Items", "-1", "0", DisplayName = "an item before the first")]
    [DataRow("L", "Items", "0 Icon=x", "Icon", DisplayName = "a column that there is not")]
    [DataRow("L", "Items", "0|1 Tag=\u0001", "Tag", "2", DisplayName = "a control character")]
    [DataRow("L", "Items", "+ Text=(half)", "Text", "1", DisplayName = "half a character")]
    [DataRow("L", "Caption", "", "Caption", DisplayName = "a property it has not")]
    [DataRow("L", "Left", "", "L", DisplayName = "a property that is no list")]
    [DataRow("Tree", "Items", "", "Tree", DisplayName = "a tree")]
    [DataRow("Label1", "Items", "", "Label1", DisplayName = "a control with no items")]
    [DataRow("Nope", "Items", "", "Nope", DisplayName = "no control")]
    [DataRow("L,Other", "Items", "0", DisplayName = "lists with other items")]
    public void AnEditOfItems_IsRefusedWithASentence(string controls, string property, string rows, params string[] says)
    {
        // An attribute cannot hold half of a pair.
        rows = rows.Replace("(half)", "\uD83D");
        foreach (var culture in new[] { "en-CA", "fr-CA" })
        {
            var edit = FormDesign.SetItems(Several, [.. controls.Split(',').Select(name => new DesignControl(name, null))], property, Table(rows), CultureInfo.GetCultureInfo(culture));

            Assert.IsEmpty(edit.Edits);
            StringAssert.EndsWith(edit.Problem, ".");
            foreach (var part in says)
                StringAssert.Contains(edit.Problem, part);
        }
    }

    // A character of two code units is one that XML has.
    [TestMethod]
    public void AnEmoji_IsAText() => StringAssert.Contains(Applied(Several, FormDesign.SetItems(Several, [None], "Items", Table("+ Text=\U0001F986"), English)), "Text=\"\U0001F986\"");
}
