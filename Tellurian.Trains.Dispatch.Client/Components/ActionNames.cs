namespace Tellurian.Trains.Dispatch.Client.Components;

// The names of actions in the API's action links (ActionData.Name).
internal static class ActionNames
{
    public const string Abort = "abort";
    public const string Accept = "accept";
    public const string Arrive = "arrive";
    public const string Depart = "depart";
    public const string Request = "request";
    public const string RequestOtherTrack = "requestothertrack";
    public const string AssignDriver = "assigndriver";
    public const string Cancel = "cancel";
    public const string Clear = "clear";
    public const string Complete = "complete";
    public const string Pass = "pass";
    public const string Propose = "propose";
    public const string Reject = "reject";
    public const string Revoke = "revoke";
    public const string Start = "start";
    public const string UndoTrainState = "undotrainstate";
}
