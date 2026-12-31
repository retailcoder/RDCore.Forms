using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Porting;
using RDCore.Forms.Tests.Controls;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The columns of an MSForms ListBox and ComboBox, as the code of a UserForm that is not ported reads and writes them on the form's window. The
// answers of Value are MS-VBA's.
[TestClass]
public sealed class MSFormsListColumnTests
{
    private const string ListBox = "ListBox";
    private const string ComboBox = "ComboBox";

    // A list on a shown form, used by MSForms' names.
    private sealed class Legacy
    {
        private readonly RDFormsFormWindow window;
        private readonly string type;

        public Legacy(string type, Action<ComponentInstance>? set = null)
        {
            this.type = type;
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 400d).Set(P.Height, 300d);
            List = new ComponentInstance(ComponentClasses.All.Single(c => c.ClassName == type), "List1")
                .Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 304d).Set(P.Height, type == ListBox ? 120d : 24d);
            set?.Invoke(List);
            List.SetContainer(root);
            window = new RDFormsFormWindow(new FormDefinition(root));
            RDFormsControl.SetEventSink(window, Sink);
            window.Show();
            Settle();
        }

        public ComponentInstance List { get; }

        public RecordingSink Sink { get; } = new();

        public RDFormsFormWindow Window => window;

        public static void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        private MethodDefinition Member(string name) =>
            FormsPortMap.MSForms.HostedMemberOf(type, name)
                ?? List.Class.Method(FormsPortMap.MSForms.MemberOf(type, name)?.RDFormsName ?? name)!;

        public FormValue Get(string name, params FormValue?[] arguments) => window.Invoke(List, Member(name), arguments);

        public void Let(string name, FormValue value, params FormValue?[] arguments) => window.Assign(List, Member(name), arguments, value);

        public int ErrorOfLet(string name, FormValue value, params FormValue?[] arguments) => ErrorOf(() => Let(name, value, arguments));

        // MS-VBA's rows: three rows of two columns, a/x, b/y and c/y.
        public Legacy WithRows(int bound)
        {
            Let("ColumnCount", L(2));
            Let("BoundColumn", L(bound));
            foreach (var (first, second) in new[] { ("a", "x"), ("b", "y"), ("c", "y") })
            {
                Get("AddItem", S(first));
                Let("List", S(second), L(Get("ListCount").AsLong() - 1), L(1));
            }

            return this;
        }

        // Value, ListIndex and Text, as the measurements write them.
        public string State()
        {
            var value = Get("Value");
            return $"{value.Kind} [{value.ClrValue}] {Get("ListIndex").AsLong()} [{Get("Text").AsString()}]";
        }
    }

    private static FormValue S(string text) => FormValue.FromString(text);

    private static FormValue L(int number) => FormValue.FromLong(number);

    private static int ErrorOf(Action call)
    {
        try
        {
            call();
            return 0;
        }
        catch (FormErrorException e)
        {
            return e.Error.Number;
        }
    }

    private static FormValue[,] Table() => new[,] { { L(12), S("Oak"), FormValue.FromDouble(4.5) }, { L(15), S("Pine"), FormValue.FromDouble(3) } };

    [TestMethod]
    [DataRow(ListBox, 0, "Null [] -1 []", "Long [1] 1 [b]", DisplayName = "ListBox, BoundColumn 0")]
    [DataRow(ListBox, 2, "Null [] -1 []", "String [y] 1 [b]", DisplayName = "ListBox, BoundColumn 2")]
    [DataRow(ListBox, 3, "Null [] -1 []", "Null [] 1 [b]", DisplayName = "ListBox, a column never given")]
    [DataRow(ComboBox, 0, "Null [] -1 []", "Long [1] 1 [b]", DisplayName = "ComboBox, BoundColumn 0")]
    [DataRow(ComboBox, 1, "String [] -1 []", "String [b] 1 [b]", DisplayName = "ComboBox, BoundColumn 1")]
    [DataRow(ComboBox, 2, "Null [] -1 []", "String [y] 1 [b]", DisplayName = "ComboBox, BoundColumn 2")]
    [DataRow(ComboBox, 3, "Null [] -1 []", "Null [] 1 [b]", DisplayName = "ComboBox, a column never given")]
    public void Value_IsTheBoundColumnOfTheSelectedRow(string type, int bound, string none, string second)
    {
        var (before, after) = UI.Run(() =>
        {
            var list = new Legacy(type).WithRows(bound);
            var before = list.State();
            list.Let("ListIndex", L(1));
            var after = list.State();
            list.Window.Close();
            return (before, after);
        });

        Assert.AreEqual(none, before);
        Assert.AreEqual(second, after);
    }

    // From the first row: what an assignment of Value leaves, and its error.
    [TestMethod]
    [DataRow(ListBox, 2, "y", 0, "String [y] 1 [b]")]
    [DataRow(ListBox, 2, "zz", 380, "String [x] 0 [a]")]
    [DataRow(ListBox, 2, null, 0, "Null [] -1 []")]
    [DataRow(ListBox, 0, "1", 0, "Long [1] 1 [b]")]
    [DataRow(ListBox, 0, "zz", 13, "Long [0] 0 [a]")]
    [DataRow(ComboBox, 1, "b", 0, "String [b] 1 [b]")]
    [DataRow(ComboBox, 1, "zz", 0, "String [zz] -1 [zz]")]
    [DataRow(ComboBox, 1, null, 0, "String [] -1 []")]
    [DataRow(ComboBox, 2, "b", 380, "String [x] 0 [a]")]
    [DataRow(ComboBox, 2, "y", 0, "String [y] 1 [b]")]
    [DataRow(ComboBox, 2, null, 0, "Null [] -1 []")]
    public void ValueSet_SelectsTheFirstRowThatHasIt(string type, int bound, string? value, int error, string after)
    {
        var (raised, state) = UI.Run(() =>
        {
            var list = new Legacy(type).WithRows(bound);
            list.Let("ListIndex", L(0));
            var raised = list.ErrorOfLet("Value", value is null ? FormValue.Null : S(value));
            var state = list.State();
            list.Window.Close();
            return (raised, state);
        });

        Assert.AreEqual(error, raised);
        Assert.AreEqual(after, state);
    }

    // After List = Array(5, 10) and ListIndex = 0, no number among the cells is found.
    [TestMethod]
    [DataRow(ListBox, "Integer [5] 0 [5]", 380, "Null [] -1 []")]
    [DataRow(ComboBox, "String [5] 0 [5]", 0, "String [5] -1 [5]")]
    public void AListOfNumbers_KeepsThem_AndValueFindsNone(string type, string first, int error, string after)
    {
        var (before, raised, state) = UI.Run(() =>
        {
            var list = new Legacy(type);
            list.Let("List", FormValue.FromArray(new FormArray(FormValueKind.Integer, 0, [FormValue.FromInteger(5), FormValue.FromInteger(10)])));
            list.Let("ListIndex", L(0));
            var before = list.State();
            var raised = list.ErrorOfLet("Value", S("5"));
            var state = list.State();
            list.Window.Close();
            return (before, raised, state);
        });

        Assert.AreEqual(first, before);
        Assert.AreEqual(error, raised);
        Assert.AreEqual(after, state);
    }

    [TestMethod]
    public void TheValueOfAMultiSelectListBox_IsNull_AndSettingItChangesNothing()
    {
        var states = UI.Run(() =>
        {
            var list = new Legacy(ListBox, c => c.Set(P.SelectionMode, RDCore.Forms.Model.SelectionMode.Multiple)).WithRows(2);
            list.Let("ListIndex", L(1));
            var before = list.Get("Value");
            list.Let("Value", S("x"));
            var after = list.Get("ListIndex");
            list.Window.Close();
            return (before, after);
        });

        Assert.AreEqual((FormValue.Null, L(1)), states);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ATableAssignedToList_IsReadByRowAndColumn_AsItsTypes(string type)
    {
        UI.Run(() =>
        {
            var list = new Legacy(type);
            list.Let("ColumnCount", L(3));
            list.Let("List", FormValue.FromObject(Table()));

            Assert.AreEqual(L(2), list.Get("ListCount"));
            Assert.AreEqual(S("Pine"), list.Get("List", L(1), L(1)));
            Assert.AreEqual(S("Pine"), list.Get("Column", L(1), L(1)));
            Assert.AreEqual(L(15), list.Get("List", L(1)));
            Assert.AreEqual(381, ErrorOf(() => list.Get("Column", L(1))), "no row is selected");
            list.Let("ListIndex", L(0));
            Assert.AreEqual(FormValue.FromDouble(4.5), list.Get("Column", L(2)));
            CollectionAssert.AreEqual(Table(), (FormValue[,])list.Get("List").ClrValue!);
            Assert.AreEqual(S("Pine"), ((FormValue[,])list.Get("Column").ClrValue!)[1, 1]);

            list.Let("Column", list.Get("Column"));
            CollectionAssert.AreEqual(Table(), (FormValue[,])list.Get("List").ClrValue!);
            Assert.AreEqual(L(-1), list.Get("ListIndex"));
            list.Window.Close();
            return 0;
        });
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ARowFilledCellByCell_KeepsItsCells_AsRowsGoAndCome(string type)
    {
        UI.Run(() =>
        {
            var list = new Legacy(type);
            list.Get("AddItem");
            list.Let("List", S("first"), L(0), L(0));
            list.Let("List", L(7), L(0), L(2));
            list.Get("AddItem", S("top"), L(0));

            Assert.AreEqual(S("first"), list.Get("List", L(1), L(0)));
            Assert.AreEqual(FormValue.Null, list.Get("List", L(1), L(1)), "never given");
            Assert.AreEqual(L(7), list.Get("List", L(1), L(2)));
            Assert.AreEqual(381, ErrorOf(() => list.Get("List", L(2), L(0))));
            Assert.AreEqual(381, list.ErrorOfLet("List", S("x"), L(0), L(10)));
            list.Get("RemoveItem", L(0));
            Assert.AreEqual(L(7), list.Get("List", L(0), L(2)));
            list.Get("Clear");
            Assert.AreEqual(FormValue.Null, list.Get("List"));
            list.Window.Close();
            return 0;
        });
    }

    // The usual list of names with a hidden number: the number is the value, and the name what shows.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AHiddenFirstColumn_IsTheValue_AndTheSecondTheText(string type)
    {
        UI.Run(() =>
        {
            var list = new Legacy(type);
            list.Let("ColumnWidths", S("0;90"));
            list.Let("ColumnCount", L(2));
            list.Get("AddItem", S("12"));
            list.Let("List", S("Oak"), L(0), L(1));
            list.Let("ListIndex", L(0));

            Assert.AreEqual("String [12] 0 [Oak]", list.State());
            Assert.AreEqual(S("0 pt;90 pt"), list.Get("ColumnWidths"));
            CollectionAssert.AreEqual(new[] { 0d, 120d }, list.List.Get(P.Columns).Select(column => column.Width).ToArray());
            list.Window.Close();
            return 0;
        });
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void ColumnsSetAfterTheRows_KeepTheSelectionAndTheCells(string type)
    {
        UI.Run(() =>
        {
            var list = new Legacy(type).WithRows(1);
            list.Let("ListIndex", L(1));
            list.Let("TextColumn", L(2));
            Assert.AreEqual("y", list.Get("Text").AsString());
            list.Let("TextColumn", L(-1));
            list.Let("ColumnCount", L(1));

            Assert.AreEqual("String [b] 1 [b]", list.State());
            Assert.AreEqual(S("y"), list.Get("List", L(1), L(1)));
            list.Window.Close();
            return 0;
        });
    }

    [TestMethod]
    [DataRow("ColumnCount", -2)]
    [DataRow("BoundColumn", -1)]
    [DataRow("TextColumn", -2)]
    public void AColumnNumberThatIsNotOne_Is380_AndChangesNothing(string member, int number)
    {
        var (error, same) = UI.Run(() =>
        {
            var list = new Legacy(ListBox);
            var before = list.Get(member);
            var error = list.ErrorOfLet(member, L(number));
            var same = before == list.Get(member);
            list.Window.Close();
            return (error, same);
        });

        Assert.AreEqual(380, error);
        Assert.IsTrue(same);
    }

    // Each cell where its column is, a hidden one not shown and not read out.
    [TestMethod]
    public void AListBoxDrawsItsCellsInTheirColumns()
    {
        var (shown, name) = UI.Run(() =>
        {
            var list = new Legacy(ListBox);
            list.Let("ColumnCount", L(3));
            list.Let("ColumnWidths", S("60;0;45"));
            list.Let("List", FormValue.FromObject(Table()));
            list.Let("List", S("Elm"), L(0), L(0));
            Legacy.Settle();
            var row = list.Window.GetVisualDescendants().OfType<ListBoxItem>().First();
            var cells = row.GetVisualDescendants().OfType<TextBlock>().ToArray();
            var start = cells[0].TranslatePoint(default, row)!.Value.X;
            var shown = cells.Where(cell => cell.Bounds.Width > 0)
                .Select(cell => (cell.Text, Math.Round(cell.TranslatePoint(default, row)!.Value.X - start))).ToArray();
            var name = AutomationProperties.GetName(row);
            list.Window.Close();
            return (shown, name);
        });

        var third = FormValue.FromDouble(4.5).ToText(System.Globalization.CultureInfo.CurrentCulture);
        CollectionAssert.AreEqual(new[] { ("Elm", 0d), (third, 80d) }, shown);
        Assert.AreEqual("Elm, " + third, name);
    }

    [TestMethod]
    public void AComboBoxsOpenList_IsAsWideAsItsColumns()
    {
        var (list, combo) = UI.Run(() =>
        {
            var legacy = new Legacy(ComboBox, c => c.Set(P.Width, 100d));
            legacy.Let("ColumnCount", L(2));
            legacy.Let("ColumnWidths", S("90;90"));
            legacy.Get("AddItem", S("a"));
            legacy.Window.Invoke(legacy.List, Methods.DropDown, []);
            Legacy.Settle();
            var control = legacy.Window.GetVisualDescendants().OfType<ComboBox>().First();
            var result = (control.ContainerFromIndex(0)!.Bounds.Width, control.Bounds.Width);
            legacy.Window.Close();
            return result;
        });

        Assert.AreEqual(100d, combo);
        Assert.IsGreaterThanOrEqualTo(240d, list);
    }

    // RDForms' own members, over the same rows.
    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AnItemsValue_IsItsValueMembersCell_ReadAndSet(string type)
    {
        UI.Run(() =>
        {
            var list = new Legacy(type, c => c
                .Set(P.Columns, [new Column { Name = "Id" }, new Column { Name = "Wood", Width = 90 }]).Set(P.ValueMember, "id"));
            list.Let("List", FormValue.FromObject(Table()));
            list.Window.Assign(list.List, Methods.SelectedValue, [], L(15));
            var items = ListItems.Of(list.List);

            Assert.AreEqual(1, list.Get("ListIndex").AsLong());
            Assert.AreEqual("Pine", items[1].Text);
            items.Replace(1, items[1] with { Value = L(16) });
            Assert.AreEqual(L(16), items[1].Cells[0]);
            Assert.AreEqual(L(16), list.Window.Invoke(list.List, Methods.SelectedValue, []));
            list.List.Set(P.DisplayMember, "ID");
            Assert.AreEqual("16", items[1].Text);
            list.Window.Close();
            return 0;
        });
    }
}
