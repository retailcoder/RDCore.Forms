using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// The columns of a ListBox and a ComboBox on a form's window.
[TestClass]
public sealed class ListColumnTests
{
    private const string ListBox = "ListBox";
    private const string ComboBox = "ComboBox";

    // A list on a shown form.
    private static T Shown<T>(string type, Action<ComponentInstance> set, Func<RDFormsFormWindow, ComponentInstance, T> act) => UI.Run(() =>
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 400d).Set(P.Height, 300d);
        var list = new ComponentInstance(ComponentClasses.All.Single(c => c.ClassName == type), "List1")
            .Set(P.Left, 8d).Set(P.Top, 8d).Set(P.Width, 100d).Set(P.Height, type == ListBox ? 120d : 24d);
        set(list);
        list.SetContainer(root);
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        window.Show();
        Settle();
        var result = act(window, list);
        window.Close();
        return result;
    });

    private static void Settle()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    private static ListItem Row(params string[] cells) => new(cells[0]) { Cells = [.. cells.Select(FormValue.FromString)] };

    // Each cell where its column is, a hidden one not shown and not read out.
    [TestMethod]
    public void AListBoxDrawsItsCellsInTheirColumns()
    {
        var (shown, name) = Shown(ListBox,
            list => list.Set(P.Width, 304d).Set(P.Columns, [new() { Width = 80 }, new() { Width = 0 }, new() { Width = 60 }])
                .Set(P.Items, [Row("Elm", "Oak", "4"), Row("Ash", "Pine", "3")]),
            (window, _) =>
            {
                var row = window.GetVisualDescendants().OfType<ListBoxItem>().First();
                var cells = row.GetVisualDescendants().OfType<TextBlock>().ToArray();
                var start = cells[0].TranslatePoint(default, row)!.Value.X;
                var drawn = cells.Where(cell => cell.Bounds.Width > 0)
                    .Select(cell => (cell.Text, Math.Round(cell.TranslatePoint(default, row)!.Value.X - start))).ToArray();
                return (drawn, AutomationProperties.GetName(row));
            });

        CollectionAssert.AreEqual(new[] { ("Elm", 0d), ("4", 80d) }, shown);
        Assert.AreEqual("Elm, 4", name);
    }

    [TestMethod]
    public void AComboBoxsOpenList_IsAsWideAsItsColumns()
    {
        var (list, combo) = Shown(ComboBox,
            box => box.Set(P.Columns, [new() { Width = 120 }, new() { Width = 120 }]).Set(P.Items, [Row("a", "b")]),
            (window, box) =>
            {
                window.Invoke(box, Methods.DropDown, []);
                Settle();
                var control = window.GetVisualDescendants().OfType<ComboBox>().First();
                return (control.ContainerFromIndex(0)!.Bounds.Width, control.Bounds.Width);
            });

        Assert.AreEqual(100d, combo);
        Assert.IsGreaterThanOrEqualTo(240d, list);
    }

    [TestMethod]
    [DataRow(ListBox)]
    [DataRow(ComboBox)]
    public void AnItemsValue_IsItsValueMembersCell_ReadAndSet(string type)
    {
        Shown(type,
            list => list.Set(P.Columns, [new Column { Name = "Id" }, new Column { Name = "Wood", Width = 90 }]).Set(P.ValueMember, "id")
                .Set(P.Items, [Row("12", "Oak"), Row("15", "Pine")]),
            (window, list) =>
            {
                window.Assign(list, Methods.SelectedValue, [], FormValue.FromString("15"));
                var items = ListItems.Of(list);

                Assert.AreEqual(1L, window.Invoke(list, Methods.SelectedIndex, []).AsLong());
                Assert.AreEqual("Pine", items[1].Text);
                items.Replace(1, items[1] with { Value = FormValue.FromLong(16) });
                Assert.AreEqual(FormValue.FromLong(16), items[1].Cells[0]);
                Assert.AreEqual(FormValue.FromLong(16), window.Invoke(list, Methods.SelectedValue, []));
                list.Set(P.DisplayMember, "ID");
                Assert.AreEqual("16", items[1].Text);
                return 0;
            });
    }
}
