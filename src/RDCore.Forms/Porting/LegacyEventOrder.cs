namespace RDCore.Forms.Porting;

// The order the legacy libraries raise the events that can land on one RDForms event (EventPort.LegacyOrder): BeforeUpdate, Change, Click,
// AfterUpdate, then Exit. Excel measures it for MSForms; VB6 raises Change then Click.
internal static class LegacyEventOrder
{
    public static int Of(string legacyName) => legacyName switch
    {
        "BeforeUpdate" => 1,
        "Change" => 2,
        "Click" => 3,
        "AfterUpdate" => 4,
        "Exit" => 5,
        _ => 0,
    };
}
