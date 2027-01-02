using Avalonia.Threading;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Tests.Controls;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A ListBox's and a ComboBox's ItemsSource: every row at once, as MSForms' List = Array(...) gives them.
[TestClass]
public sealed class ListItemsSourceTests
{
    private const string ListBox = "RDForms.ListBox";
    private const string ComboBox = "RDForms.ComboBox";

    private static readonly FormValue Oak = FormValue.FromString("Oak");
    private static readonly FormValue Pine = FormValue.FromString("Pine");

    private sealed class Shown(RDFormsFormWindow window, ComponentInstance list, RecordingSink sink)
    {
        public FormValue Source
        {
            get => window.Invoke(list, M.ItemsSource, [], CodeUnit.VB6);
            set => window.Assign(list, M.ItemsSource, [], value);
        }

        public FormValue[,] Rows
        {
            get => (FormValue[,])Source.AsObject()!;
            set => Source = FormValue.FromObject(value);
        }

        public int SelectedIndex
        {
            get => window.Invoke(list, M.SelectedIndex, [], CodeUnit.VB6).AsLong();
            set => window.Assign(list, M.SelectedIndex, [], FormValue.FromLong(value));
        }

        public string Value
        {
            get => window.Invoke(list, M.ListValue, [], CodeUnit.VB6).AsString();
            set => window.Assign(list, M.ListValue, [], FormValue.FromString(value));
        }

        // The changes the list raised since they were last read.
        public string Changes
        {
            get
            {
                var changes = string.Join(" ", sink.Raised.Where(raised => raised is "List1.Changed" or "List1.SelectionChanged"));
                sink.Raised.Clear();
                return changes;
            }
        }

        public void Select(int index) => window.Assign(list, M.Selected, [FormValue.FromLong(index)], FormValue.FromBoolean(true));

        public bool IsSelected(int index) => window.Invoke(list, M.Selected, [FormValue.FromLong(index)], CodeUnit.VB6).AsBoolean();

        // What the control itself shows, which is not the component's items.
        public string Texts => string.Join(" ", ((global::Avalonia.Controls.ItemsControl)window.View.ControlOf(list)!).Items.Cast<string>());

        public void Add(string text) => window.Invoke(list, M.AddItem, [FormValue.FromString(text)], CodeUnit.VB6);
    }

    private static void On(string type, Action<Shown> test, Action<ComponentInstance>? set = null) => UI.Run(() =>
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        var list = new ComponentInstance(ComponentClasses.ByTypeName(type)!, "List1").Set(P.Width, 120d).Set(P.Height, 90d);
        set?.Invoke(list);
        list.SetContainer(root);
        var sink = new RecordingSink();
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        RDFormsControl.SetEventSink(window, sink);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        test(new Shown(window, list, sink));
        window.Close();
        return true;
    });

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void TheRows_ReplaceTheItems_AndReadBackWithTheirTypes(string type) => On(type, shown =>
    {
        shown.Add("Elm");
        var rows = new[,] { { Oak, FormValue.FromDouble(4.5) }, { Pine, FormValue.FromLong(7) } };

        shown.Rows = rows;

        Assert.AreEqual("Oak Pine", shown.Texts);
        CollectionAssert.AreEqual(rows, shown.Rows);
    });

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ItemsAddedOneByOne_ReadAsOneColumn_AndANullStandsForACellNeverGiven(string type)
    {
        On(type, shown =>
        {
            shown.Add("Oak");
            shown.Add("Pine");
            CollectionAssert.AreEqual(new[,] { { Oak }, { Pine } }, shown.Rows);
        });
        On(type, shown =>
        {
            shown.Add("Oak");
            CollectionAssert.AreEqual(new[,] { { Oak, FormValue.Null } }, shown.Rows);
        }, list => list.Set(P.Columns, [new Column { Name = "Wood", Width = 60 }, new Column { Name = "Price" }]));
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void Nothing_LeavesNoItems_AndAListWithNone_ReadsNull(string type) => On(type, shown =>
    {
        shown.Add("Oak");

        shown.Source = FormValue.Nothing;

        Assert.AreEqual("", shown.Texts);
        Assert.AreEqual(FormValue.Null, shown.Source);
    });

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AValueThatIsNoRows_IsRefused_AndChangesNothing(string type) => On(type, shown =>
    {
        shown.Add("Elm");

        int Refused(FormValue value) => Assert.ThrowsExactly<FormErrorException>(() => shown.Source = value).Error.Number;

        // MS-VBA's List: 381 for a value that is not an array, 380 for an array of a shape it does not take.
        Assert.AreEqual(381, Refused(FormValue.Empty));
        Assert.AreEqual(381, Refused(FormValue.Null));
        Assert.AreEqual(381, Refused(Oak));
        Assert.AreEqual(380, Refused(FormValue.FromArray(new FormArray(FormValueKind.Empty, 0, [Oak]))));
        Assert.AreEqual(380, Refused(FormValue.FromObject(new[] { "Oak" })));
        var notACell = Assert.ThrowsExactly<FormErrorException>(() => shown.Rows = new[,] { { Oak }, { FormValue.Nothing } });

        Assert.AreEqual(FormError.TypeMismatch, notACell.Error);
        Assert.AreEqual("Elm", shown.Texts);
    });

    // MS-VBA, List = the same array with row 1 selected: ListIndex stays 1, a ListBox raises Change and Click, and a ComboBox nothing.
    [TestMethod]
    [DataRow(ListBox, "List1.Changed List1.SelectionChanged")]
    [DataRow(ComboBox, "")]
    public void TheSameRowsAgain_KeepTheSelectedRow(string type, string changes) => On(type, shown =>
    {
        shown.Rows = new[,] { { Oak }, { Pine } };
        shown.SelectedIndex = 1;
        _ = shown.Changes;

        shown.Rows = new[,] { { Oak }, { Pine } };

        Assert.AreEqual((1, "Pine", changes), (shown.SelectedIndex, shown.Value, shown.Changes));
    });

    // More rows, fewer, then too few for the selected one.
    [TestMethod]
    [DataRow(ListBox, "List1.Changed List1.SelectionChanged")]
    [DataRow(ComboBox, "List1.Changed")]
    public void OtherRows_KeepTheSelectedRowByItsIndex_WhileTheyHaveIt(string type, string changes) => On(type, shown =>
    {
        shown.Rows = new[,] { { Oak }, { Pine } };
        shown.SelectedIndex = 1;
        _ = shown.Changes;

        shown.Rows = new[,] { { Pine }, { Oak }, { Pine } };
        Assert.AreEqual((1, "Oak", "Pine Oak Pine", changes), (shown.SelectedIndex, shown.Value, shown.Texts, shown.Changes));

        shown.Rows = new[,] { { Oak }, { Pine } };
        Assert.AreEqual((1, "Pine", "Oak Pine", changes), (shown.SelectedIndex, shown.Value, shown.Texts, shown.Changes));

        shown.Rows = new[,] { { Oak } };
        Assert.AreEqual((-1, "", "Oak", "List1.Changed List1.SelectionChanged"), (shown.SelectedIndex, shown.Value, shown.Texts, shown.Changes));
    });

    [TestMethod]
    public void AMultiSelectList_KeepsEachSelectedRowByItsIndex() => On(ListBox, shown =>
    {
        shown.Rows = new[,] { { Oak }, { Pine }, { Oak } };
        shown.Select(0);
        shown.Select(2);
        _ = shown.Changes;

        shown.Rows = new[,] { { Pine }, { Oak } };

        // The focus was on the row that went.
        Assert.AreEqual((1, "List1.Changed List1.SelectionChanged"), (shown.SelectedIndex, shown.Changes));
        Assert.IsTrue(shown.IsSelected(0));
        Assert.IsFalse(shown.IsSelected(1));
    }, list => list.Set(P.SelectionMode, SelectionMode.Multiple));

    [TestMethod]
    public void ATextTypedInACombo_StaysWithNewRows() => On(ComboBox, shown =>
    {
        shown.Rows = new[,] { { Oak } };
        shown.Value = "Elm";
        _ = shown.Changes;

        shown.Rows = new[,] { { Pine }, { Oak } };

        Assert.AreEqual((-1, "Elm", ""), (shown.SelectedIndex, shown.Value, shown.Changes));
    });

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ASortedList_PutsTheRowsInOrder(string type) => On(type, shown =>
    {
        shown.Rows = new[,] { { Pine, FormValue.FromLong(1) }, { Oak, FormValue.FromLong(2) } };

        Assert.AreEqual("Oak Pine", shown.Texts);
        CollectionAssert.AreEqual(new[,] { { Oak, FormValue.FromLong(2) }, { Pine, FormValue.FromLong(1) } }, shown.Rows);
    }, list => list.Set(P.Sorted, true));
}
