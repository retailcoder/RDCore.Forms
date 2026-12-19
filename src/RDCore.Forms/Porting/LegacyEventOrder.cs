namespace RDCore.Forms.Porting;

// The order Excel raises the events that can land on one RDForms event (EventPort.LegacyOrder): Change, Click, BeforeUpdate, AfterUpdate, then
// Exit (rows C1, C4, C5 and C6 of the order probe: a CheckBox's Change, Click, BeforeUpdate, AfterUpdate, then its Exit). VB6 raises Change, then Click.
// Any other event is 0.
internal static class LegacyEventOrder
{
    public static int Of(string legacyName) => legacyName switch
    {
        "Change" => 1,
        "Click" => 2,
        "BeforeUpdate" => 3,
        "AfterUpdate" => 4,
        "Exit" => 5,
        _ => 0,
    };
}
