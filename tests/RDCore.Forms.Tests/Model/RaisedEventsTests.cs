using System.Reflection;
using System.Reflection.Metadata;
using RDCore.Forms.Avalonia.Controls;
using RDCore.Forms.Model;
using EventDefinition = RDCore.Forms.Model.EventDefinition;

namespace RDCore.Forms.Tests.Model;

// The mark of an event that is not raised (EventDefinition.IsRaised) agrees with the controls. An assembly's metadata lists each field of
// another assembly that its code uses, and the controls name an event's field to raise it. It answers for each definition, not for each
// class that declares it.
[TestClass]
public sealed class RaisedEventsTests
{
    // Raised by the program that runs the form, not by the controls.
    private static readonly string[] ByTheProgram = [nameof(Events.Initialize), nameof(Events.Load), nameof(Events.Terminate)];

    [TestMethod]
    public void AnEvent_IsMarkedNotRaised_WhereTheControlsDoNotRaiseIt()
    {
        var named = EventsTheControlsName();
        var wrong = typeof(Events).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(field => (field.Name, Definition: (EventDefinition)field.GetValue(null)!))
            .Where(each => each.Definition.IsRaised != (named.Contains(each.Name) || ByTheProgram.Contains(each.Name)))
            .Select(each => each.Name);

        Assert.AreEqual(string.Empty, string.Join(", ", wrong));
    }

    // The fields of Events that RDCore.Forms.Avalonia's code uses.
    private static unsafe HashSet<string> EventsTheControlsName()
    {
        Assert.IsTrue(typeof(RDFormsControl).Assembly.TryGetRawMetadata(out var blob, out var length));
        var reader = new MetadataReader(blob, length);
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var handle in reader.MemberReferences)
        {
            var member = reader.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference)
                continue;
            var type = reader.GetTypeReference((TypeReferenceHandle)member.Parent);
            if (reader.StringComparer.Equals(type.Namespace, typeof(Events).Namespace!) && reader.StringComparer.Equals(type.Name, nameof(Events)))
                named.Add(reader.GetString(member.Name));
        }
        return named;
    }
}
