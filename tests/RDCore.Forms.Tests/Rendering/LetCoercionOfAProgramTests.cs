using System.Globalization;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using M = RDCore.Forms.Model.Methods;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A form converts nothing by itself: the program it runs for does, here one that writes 1,5 for 1.5, on a machine that writes 1.5.
[TestClass]
public sealed class LetCoercionOfAProgramTests
{
    private static readonly TestLetCoercion DecimalComma = new(new CultureInfo("en-US") { NumberFormat = { NumberDecimalSeparator = ",", NumberGroupSeparator = " " } });

    private static T OnAForm<T>(ComponentInstance control, Func<RDFormsFormWindow, T> use) => UI.Run(() =>
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var root = new ComponentInstance(ComponentClasses.Form, "Form1").Set(P.Width, 320d).Set(P.Height, 240d);
            control.SetContainer(root);
            var window = new RDFormsFormWindow(new FormDefinition(root), DecimalComma);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var result = use(window);
            window.Close();
            return result;
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    });

    [TestMethod]
    public void AMethodsArgument_IsTheNumberTheProgramReads()
    {
        var text = new ComponentInstance(ComponentClasses.TextBox, "Text1");

        Assert.AreEqual(1.5, OnAForm(text, window =>
        {
            window.Invoke(text, M.Move, [FormValue.FromString("1,5")]);
            return text.Get(P.Left);
        }));
    }

    [TestMethod]
    public void AListsCell_IsShownAndFound_ByTheTextTheProgramGivesIt()
    {
        var list = new ComponentInstance(ComponentClasses.ListBox, "List1").Set(P.Width, 120d).Set(P.Height, 90d)
            .Set(P.Columns, [new Column { Name = "Size", Width = 60 }]).Set(P.ValueMember, "Size");

        var (shown, selected) = OnAForm(list, window =>
        {
            window.Invoke(list, M.AddItem, [FormValue.FromString("Oak")]);
            window.Invoke(list, M.AddItem, [FormValue.FromString("Pine")]);
            ItemClass.Of(list.Get(P.Items)[1]).Member("Value")!.Assign(list, list.Get(P.Items)[1], FormValue.FromDouble(1.5));
            window.Assign(list, M.SelectedValue, [], FormValue.FromString("1,5"));
            return (list.Get(P.Items)[1].Text, window.Invoke(list, M.SelectedIndex, []).AsLong());
        });

        Assert.AreEqual("1,5", shown);
        Assert.AreEqual(1, selected);
    }

    // a program can hold an item of a control it has removed.
    [TestMethod]
    public void AControlTakenOutOfItsForm_StillConvertsAsItsProgramDoes()
    {
        var bar = new ComponentInstance(ComponentClasses.StatusBar, "Status1");

        Assert.AreEqual(1.5, OnAForm(bar, _ =>
        {
            var item = StatusBarItems.Of(bar).Add();
            bar.SetContainer(null);
            return ((StatusBarItem)ItemClass.Of(item).Member("Width")!.Assign(bar, item, FormValue.FromString("1,5"))).Width;
        }));
    }
}
