using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Display;

// What an action is called, the same on the pages as in the data.
internal static class TranslationsExtensionsForActions
{
    private const string LeftTrack = "Left";
    private const string TrainController = "TrainController";

    extension(Translations texts)
    {
        public string NameOf(string action, string? target, TrainSectionData section) => action switch
        {
            ActionNames.Pass => texts.Format("Action_pass", target),
            ActionNames.AssignDriver when section.DriverDuty is { } duty => texts.Format("MannedByDuty", duty),
            // A train controller lets the train go by phone: accepting is the go between two locations
            // they work, and so is marking the train as departed from one of them.
            ActionNames.Accept when section.Kind == TrainController => texts["Action_go"],
            ActionNames.Depart when section.IsGoByPhone => texts["Action_go"],
            ActionNames.RequestOtherTrack => texts[section.OtherTrack == LeftTrack ? "Action_requestlefttrack" : "Action_requestrighttrack"],
            _ => texts[$"Action_{action}"],
        };
    }
}
