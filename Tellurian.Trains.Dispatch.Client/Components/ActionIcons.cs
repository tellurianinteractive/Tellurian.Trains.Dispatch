namespace Tellurian.Trains.Dispatch.Client.Components;

// The Font Awesome 5 icon of each action in the API's action links (ActionData.Name); the action's text is its tooltip.
internal static class ActionIcons
{
    private const string Fallback = "fas fa-circle";

    private static readonly Dictionary<string, string> ByName = new(StringComparer.Ordinal)
    {
        [ActionNames.Request] = "fas fa-question-circle",
        [ActionNames.RequestOtherTrack] = "fas fa-random",
        [ActionNames.Propose] = "fas fa-handshake",
        [ActionNames.Accept] = "fas fa-check",
        [ActionNames.Reject] = "fas fa-times",
        [ActionNames.Revoke] = "fas fa-ban",
        [ActionNames.Depart] = "fas fa-sign-out-alt",
        [ActionNames.Pass] = "fas fa-traffic-light",
        [ActionNames.Arrive] = "fas fa-sign-in-alt",
        [ActionNames.Clear] = "fas fa-broom",
        [ActionNames.AssignDriver] = "fas fa-user",
        [ActionNames.Start] = "fas fa-play",
        [ActionNames.Cancel] = "fas fa-calendar-times",
        [ActionNames.Abort] = "fas fa-stop-circle",
        [ActionNames.Complete] = "fas fa-flag-checkered",
        [ActionNames.UndoTrainState] = "fas fa-undo",
    };

    public static string Of(string actionName) => ByName.GetValueOrDefault(actionName, Fallback);
}
