using System.Xml.Linq;

namespace RDCore.Forms.Xaml;

// A TabStrip that an older version wrote, and the MultiPage it is read as: its element, the property element its tabs were in, which is out of the
// document, and its pages. The pages of one that wrote no tabs are in no text.
internal sealed record FormerTabStrip(XElement Element, XElement? Tabs, IReadOnlyList<XElement> Pages);

// Reads each TabStrip of a document as a MultiPage whose pages hold nothing: a page for each tab, with the tab's attributes.
internal static class FormerTabStrips
{
    public const string ClassName = "TabStrip";
    public const string TabName = "Tab";

    private const string Tabs = ClassName + ".Tabs";

    // Changes the elements where they are, each with the line and column it was read at, and gives those it changed.
    public static IReadOnlyList<FormerTabStrip> ToMultiPages(XElement root)
    {
        var ns = root.Name.Namespace;
        List<FormerTabStrip>? strips = null;
        foreach (var strip in root.Descendants(ns + ClassName).ToList())
        {
            strip.Name = ns + "MultiPage";
            XElement? tabs = null;
            var pages = new List<XElement>();
            foreach (var property in strip.Elements().Where(e => e.Name.Namespace == ns && e.Name.LocalName.StartsWith(ClassName + ".", StringComparison.Ordinal)).ToList())
            {
                if (property.Name.LocalName != Tabs || tabs is not null)
                {
                    property.Name = ns + ("MultiPage" + property.Name.LocalName[ClassName.Length..]);
                    continue;
                }

                tabs = property;
                foreach (var tab in tabs.Elements(ns + TabName))
                {
                    tab.Name = ns + "Page";
                    pages.Add(tab);
                }

                // Out of their parent first: an element that has one is copied, without its line.
                var held = tabs.Nodes().ToList();
                tabs.RemoveNodes();
                tabs.ReplaceWith(held);
            }

            if (tabs is null)
            {
                // The tabs a TabStrip had by default.
                foreach (var name in new[] { "Tab1", "Tab2" })
                    pages.Add(new XElement(ns + "Page", new XAttribute("Name", name), new XAttribute("Caption", name)));
                strip.Add(pages);
            }

            (strips ??= []).Add(new FormerTabStrip(strip, tabs, pages));
        }

        return strips ?? (IReadOnlyList<FormerTabStrip>)[];
    }
}
