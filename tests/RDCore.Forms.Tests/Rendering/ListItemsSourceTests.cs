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
        public RecordingSink Sink => sink;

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
    public void NothingAndEmpty_LeaveNoItems_AndAListWithNone_ReadsEmpty(string type) => On(type, shown =>
    {
        foreach (var none in new[] { FormValue.Nothing, FormValue.Empty })
        {
            shown.Add("Oak");
            shown.Source = none;

            Assert.AreEqual("", shown.Texts);
            Assert.AreEqual(FormValue.Empty, shown.Source);
        }
    });

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AValueThatIsNoRows_IsRefused_AndChangesNothing(string type) => On(type, shown =>
    {
        shown.Add("Elm");

        var notRows = Assert.ThrowsExactly<FormErrorException>(() => shown.Source = Oak);
        var notACell = Assert.ThrowsExactly<FormErrorException>(() => shown.Rows = new[,] { { Oak }, { FormValue.Nothing } });

        Assert.AreEqual(FormError.InvalidPropertyValue, notRows.Error);
        Assert.AreEqual(FormError.TypeMismatch, notACell.Error);
        Assert.AreEqual("Elm", shown.Texts);
    });

    // The same rows again are other rows: they select nothing either.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void TheSelection_GoesWithTheItemsThatHadIt(string type) => On(type, shown =>
    {
        shown.Rows = new[,] { { Oak }, { Pine } };
        shown.SelectedIndex = 1;
        shown.Sink.Raised.Clear();

        shown.Rows = new[,] { { Oak }, { Pine } };

        Assert.AreEqual(-1, shown.SelectedIndex);
        Assert.AreEqual(1, shown.Sink.Raised.Count(raised => raised == "List1.SelectionChanged"));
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
