namespace Tellurian.Trains.Dispatch.Client.Components;

// The style of each action's button (ActionData.Name): warning for actions that stop or undo something, secondary for
// those about the train, primary for dispatching.
internal static class ActionStyles
{
    public static string Of(string actionName) => actionName switch
    {
        ActionNames.Reject or ActionNames.Revoke or ActionNames.Cancel or ActionNames.Abort => "warning",
        ActionNames.AssignDriver or ActionNames.Start or ActionNames.Complete or ActionNames.Clear or ActionNames.UndoTrainState => "secondary",
        _ => "primary",
    };
}
