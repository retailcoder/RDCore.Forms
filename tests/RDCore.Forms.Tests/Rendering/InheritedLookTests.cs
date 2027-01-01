using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using RDCore.Forms.Avalonia.Design;
using RDCore.Forms.Avalonia.Rendering;
using RDCore.Forms.Model;
using RDCore.Forms.Xaml;
using P = RDCore.Forms.Model.Properties;
using UI = RDCore.Forms.Tests.Headless.Headless;

namespace RDCore.Forms.Tests.Rendering;

// A control on the screen follows what it has from its container: it looks as it does where the program sets the same value on the control itself.
[TestClass]
public sealed class InheritedLookTests
{
    private const string Held = "Name=\"x\" Left=\"8\" Top=\"8\" Width=\"200\" Height=\"100\"";

    private static FormDefinition Form(string body) =>
        FormXaml.Read($"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"320\" Height=\"240\">{body}</Form>").Form!;

    private static byte[] PictureOf(RDFormsFormWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        using var frame = window.CaptureRenderedFrame()!;
        using var buffer = frame.Lock();
        var pixels = new byte[buffer.RowBytes * buffer.Size.Height];
        Marshal.Copy(buffer.Address, pixels, 0, pixels.Length);
        return pixels;
    }

    // The button has the focus, so no caret blinks.
    private static string BodyOf(string className) => $"<Frame Name=\"G\" Width=\"300\" Height=\"180\"><{className} {Held}>"
        + (className == "MultiPage" ? "<Page Name=\"p\" Caption=\"One\"><Label Name=\"in\" Caption=\"In\" /></Page>"
            : className == "TabStrip" ? "<TabStrip.Tabs><Tab Name=\"t\" Caption=\"One\" /></TabStrip.Tabs>"
            : className == "StatusBar" ? "<StatusBar.Items><StatusBarItem Caption=\"One\" /></StatusBar.Items>"
            : className is "ListBox" or "ComboBox" ? $"<{className}.Items><ListItem Text=\"One\" /></{className}.Items>"
            : className == "TreeView" ? "<TreeView.Items><TreeItem Text=\"One\" /></TreeView.Items>"
            : className == "DataGrid" ? "<DataGrid.Columns><Column Name=\"c\" Caption=\"One\" Width=\"60\" /></DataGrid.Columns>" : "")
        + $"</{className}></Frame><CommandButton Name=\"first\" TabIndex=\"0\" Left=\"8\" Top=\"200\" />";

    [TestMethod]
    [DataRow("Font", "CheckBox ComboBox CommandButton Data DataGrid Frame Label ListBox MultiPage OptionButton StatusBar TabStrip TextBox ToggleButton TreeView")]
    [DataRow("BackColor", "CheckBox Frame Label MultiPage OptionButton PictureBox TabStrip")]
    [DataRow("ForeColor", "CheckBox Frame Label MultiPage OptionButton TabStrip")]
    public void AChangeOfTheFormsOwn_IsDrawnByWhatItsFrameHolds(string name, string classes)
    {
        var wrong = UI.Run(() =>
        {
            var wrong = new List<string>();
            foreach (var className in classes.Split(' '))
            {
                byte[] Look(Action<FormDefinition, PropertyDefinition, object>? change)
                {
                    var form = Form(BodyOf(className));
                    var control = form.Find("x")!;
                    foreach (var (caption, text) in new (PropertyDefinition, object)[] { (P.Caption, "One"), (P.TextValue, "One"), (P.BackStyle, BackStyle.Opaque) })
                        control.TrySet(caption, text);
                    var window = new RDFormsFormWindow(form);
                    window.Show();
                    PictureOf(window);
                    var property = form.Root.Class.Property(name)!;
                    change?.Invoke(form, property, property == P.Font ? new FormFont("Arial", 18, 700) : FormColor.FromRgb(255, 0, 0));
                    var picture = PictureOf(window);
                    window.Close();
                    return picture;
                }

                var inherited = Look((form, property, value) => form.Root.TrySet(property, value));
                var own = Look((form, property, value) =>
                {
                    foreach (var component in form.Root.Descendants().Prepend(form.Root).Where(c => c.Class.Kind == ComponentKind.Root || InheritedProperties.IsInherited(c.Class, property)))
                        component.TrySet(property, value);
                });
                var alone = Look((form, property, value) =>
                {
                    foreach (var component in form.Root.Descendants().Prepend(form.Root).Where(c => c.Name != "x" && (c.Class.Kind == ComponentKind.Root || InheritedProperties.IsInherited(c.Class, property))))
                        component.TrySet(property, value);
                    form.Find("x")!.TrySet(property, property.BoxedDefault);
                });
                if (!inherited.AsSpan().SequenceEqual(own))
                    wrong.Add($"{className} does not follow");
                if (own.AsSpan().SequenceEqual(alone))
                    wrong.Add($"{className} shows nothing of it");
            }
            return wrong;
        });

        Assert.AreEqual("", string.Join(", ", wrong));
    }

    [TestMethod]
    public void AControlPlacedInAnotherContainer_IsDrawnInItsColours()
    {
        var (moved, there) = UI.Run(() =>
        {
            const string label = "<Label Name=\"x\" Left=\"10\" Top=\"20\" Caption=\"One\" BackStyle=\"Opaque\" Width=\"60\" Height=\"40\"";
            const string colours = "BackColor=\"#FF0000\" ForeColor=\"#FFFFFF\"";
            const string frame = $"Name=\"G\" Left=\"100\" Width=\"150\" Height=\"100\" {colours}";
            var form = Form($"<Frame {frame} />{label} />");
            var window = new RDFormsFormWindow(form);
            window.Show();
            PictureOf(window);
            form.SetContainer(form.Find("x")!, form.Find("G"));
            var moved = PictureOf(window);
            window.Close();
            window = new RDFormsFormWindow(Form($"<Frame {frame}>{label} {colours} /></Frame>"));
            window.Show();
            var there = PictureOf(window);
            window.Close();
            return (moved, there);
        });

        Assert.IsTrue(moved.AsSpan().SequenceEqual(there));
    }

    // The pointer is the container's on the screen only: code that saves it, shows an hourglass and puts it back leaves Default.
    // A bar whose document writes no size turns with its Orientation, on the screen as in what code reads, and stays held to the right.
    [TestMethod]
    [DataRow("ScrollBar", ControlOrientation.Horizontal, "303 85x17", "235 85x17")]
    [DataRow("SpinButton", ControlOrientation.Horizontal, "303 34x17", "286 34x17")]
    [DataRow("ProgressBar", ControlOrientation.Vertical, "160 24x160", "296 24x160")]
    public void ABarWithNoSizeOfItsOwn_TurnsWithItsOrientation(string className, ControlOrientation orientation, string expected, string held)
    {
        var (shown, read, isWritten, shownHeld) = UI.Run(() =>
        {
            var form = Form($"<{className} Name=\"x\" Left=\"{expected.Split(' ')[0]}\" Top=\"0\" /><{className} Name=\"held\" Anchor=\"Right\" />");
            var window = new RDFormsFormWindow(form);
            window.Show();
            string Turn(string name)
            {
                form.Find(name)!.Set(P.Orientation, orientation);
                Dispatcher.UIThread.RunJobs();
                var control = window.View.ControlOf(form.Find(name)!)!;
                return FormattableString.Invariant($"{Canvas.GetLeft(control)} {control.Bounds.Width}x{control.Bounds.Height}");
            }
            var bar = form.Find("x")!;
            var result = (Turn("x"), FormattableString.Invariant($"{bar.Get(P.Left)} {bar.Get(P.Width)}x{bar.Get(P.Height)}"), bar.IsSet(P.Width) || bar.IsSet(P.Height),
                Turn("held"));
            window.Close();
            return result;
        });

        Assert.AreEqual((expected, expected, false, held), (shown, read, isWritten, shownHeld));
    }

    [TestMethod]
    public void AnInheritedPointer_IsShown_AndCodeReadsDefault()
    {
        var (shown, expected, read) = UI.Run(() =>
        {
            var form = Form("<Label Name=\"x\" Width=\"60\" Height=\"40\" />");
            form.Root.Set(P.MousePointer, MousePointer.Hourglass);
            var window = new RDFormsFormWindow(form);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var shown = window.View.ControlOf(form.Find("x")!)!.Cursor?.ToString();
            var read = form.Find("x")!.Get(P.MousePointer);
            window.Close();
            return (shown, new Cursor(StandardCursorType.Wait).ToString(), read);
        });

        Assert.AreEqual(expected, shown);
        Assert.AreEqual(MousePointer.Default, read);
    }

    // The design form follows its text: a font or a colour of the form's reaches the controls, at the size a new form gives them.
    [TestMethod]
    [DataRow("BackColor=\"#FF0000\" ForeColor=\"#FFFFFF\"", "")]
    [DataRow("", "<Form.Font><Font Name=\"Arial\" Size=\"18\" /></Form.Font>")]
    public void TheDesignForm_ShowsWhatANewOneShows_AsTheFormsOwnChanges(string attributes, string font)
    {
        const string body = "<Label Name=\"a\" Caption=\"One\" BackStyle=\"Opaque\" AutoSize=\"True\" Left=\"8\" Top=\"8\" Width=\"20\" Height=\"20\" />"
            + "<ComboBox Name=\"b\" Left=\"8\" Top=\"50\" /><Frame Name=\"G\" Caption=\"Two\" Left=\"8\" Top=\"90\" Height=\"80\" />";
        static string Text(string attributes, string font) => $"<Form xmlns=\"{FormXaml.Namespace2026_1}\" Name=\"F\" Width=\"320\" Height=\"240\" {attributes}>{font}{body}</Form>";
        UI.Run(() =>
        {
            using var live = new DesignForm();
            live.Read(Text("", ""));
            var before = live.Draw()!;
            live.Read(Text(attributes, font));
            using var fresh = new DesignForm();
            fresh.Read(Text(attributes, font));
            var (followed, made) = (live.Draw()!, fresh.Draw()!);

            Assert.IsTrue(made.Pixels.AsSpan().SequenceEqual(followed.Pixels));
            Assert.IsFalse(before.Pixels.AsSpan().SequenceEqual(followed.Pixels));
            CollectionAssert.AreEqual(fresh.Places.Select(p => (p.Name, p.Bounds)).ToArray(), live.Places.Select(p => (p.Name, p.Bounds)).ToArray());
        });
    }
}
