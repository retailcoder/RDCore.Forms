using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A DataGrid's ItemsSource, SelectedIndex and ItemCount, as a program's code reaches them on the form's window.
[TestClass]
public sealed class DataGridMemberTests
{
    private static readonly string[,] Wood = { { "Oak", "12.5" }, { "Pine", "7" } };

    private static T With<T>(Func<Func<MethodDefinition, FormValue>, Func<MethodDefinition, FormValue, int>, T> test) => UI.Run(() =>
    {
        var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
        var grid = new ComponentInstance(ComponentClasses.DataGrid, "Grid1").Set(P.Width, 200d).Set(P.Height, 120d);
        grid.SetContainer(root);
        var window = new RDFormsFormWindow(new FormDefinition(root), TestLetCoercion.Instance);
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var result = test(member => window.Invoke(grid, member, []), (member, value) =>
        {
            try
            {
                window.Assign(grid, member, [], value);
                return 0;
            }
            catch (FormErrorException e)
            {
                return e.Error.Number;
            }
        });
        window.Close();
        return result;
    });

    [TestMethod]
    public void SelectedIndex_TakesNoRowToTheLast_AndIs380Outside()
    {
        var results = With((get, let) =>
        {
            let(M.ItemsSource, FormValue.FromObject(Wood));
            return new[] { -2, -1, 1, 2 }.Select(index => $"{index}: {let(M.SelectedIndex, FormValue.FromLong(index))}, {get(M.SelectedIndex).AsLong()}").ToArray();
        });

        Assert.AreEqual("-2: 380, -1; -1: 0, -1; 1: 0, 1; 2: 380, 1", string.Join("; ", results));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void ItemsSource_TakesRowsOfAnyBounds_AndGivesThemBack(int lowerBound)
    {
        var (rows, before, error, after, count) = With((get, let) =>
        {
            var rows = (string[,])Array.CreateInstance(typeof(string), [3, 2], [lowerBound, lowerBound]);
            var before = get(M.ItemsSource);
            return (rows, before, let(M.ItemsSource, FormValue.FromObject(rows)), get(M.ItemsSource), get(M.ItemCount));
        });

        Assert.AreEqual(FormValue.Empty, before);
        Assert.AreEqual(0, error);
        Assert.AreSame(rows, after.AsObject());
        Assert.AreEqual(FormValue.FromLong(3), count);
    }

    [TestMethod]
    public void AnythingButRows_Is380_AndTheOldRowsAndSelectionStay()
    {
        FormValue[] refused = [FormValue.FromObject(new[] { "one" }), FormValue.FromString("one"), FormValue.FromObject(new object()), FormValue.Null];

        var results = With((get, let) =>
        {
            let(M.ItemsSource, FormValue.FromObject(Wood));
            let(M.SelectedIndex, FormValue.FromLong(1));
            return refused.Select(value => (let(M.ItemsSource, value), ReferenceEquals(Wood, get(M.ItemsSource).AsObject()), get(M.SelectedIndex).AsLong())).ToArray();
        });

        foreach (var result in results)
            Assert.AreEqual((380, true, 1), result);
    }

    [TestMethod]
    public void EmptyAndNothing_ClearTheRows()
    {
        var results = With((get, let) => new[] { FormValue.Empty, FormValue.Nothing }.Select(none =>
        {
            let(M.ItemsSource, FormValue.FromObject(Wood));
            return (let(M.ItemsSource, none), get(M.ItemCount).AsLong(), get(M.ItemsSource));
        }).ToArray());

        foreach (var result in results)
            Assert.AreEqual((0, 0, FormValue.Empty), result);
    }

    [TestMethod]
    public void ItemCountAssigned_Is383_AndAValueThatIsNotANumber13()
    {
        var results = With((_, let) => (let(M.ItemCount, FormValue.FromLong(1)), let(M.ItemCount, FormValue.FromString("x"))));

        Assert.AreEqual((383, 13), results);
    }
}
