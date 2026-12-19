using Tellurian.Trains.Dispatch.Diagrams;
using Tellurian.Trains.Dispatch.Shared;
using Tellurian.Trains.Dispatch.Texts;
using Tellurian.Trains.Dispatch.Trains;
using Tellurian.Trains.Models.Diagrams;

namespace Tellurian.Trains.Dispatch.Server.Display;

// A drawn diagram with where the trains are in it. MinutesLate: by the train's id, negative when it is early.
internal sealed record TrainDiagram(Diagram Diagram, IReadOnlyList<TrainArea> Areas, IReadOnlyDictionary<DiagramTrain, Train> Trains, IReadOnlyDictionary<int, int> MinutesLate)
{
    private const double Percent = 100;
    private const double Margin = 3; // Around the number, for it to be easier to point at.

    public TrainDiagramData ToData(string svg, Translations texts) => new()
    {
        Svg = svg,
        Width = Diagram.Frame.Width,
        Height = Diagram.Frame.Height,
        Trains = [.. Areas.Select(area => SpotOf(area, texts))],
    };

    private TrainSpotData SpotOf(TrainArea spot, Translations texts)
    {
        var frame = Diagram.Frame;
        var area = spot.Area.Expanded(Margin, Margin);
        var trains = spot.Trains.Select(train => Trains[train]).ToList();
        return new(
            $"{spot.Trains[0].Section}/{string.Join('-', trains.Select(train => train.Id))}",
            (area.X - frame.X) / frame.Width * Percent,
            (area.Y - frame.Y) / frame.Height * Percent,
            area.Width / frame.Width * Percent,
            area.Height / frame.Height * Percent,
            [.. trains.Select(train => InfoOf(train, texts))]);
    }

    private TrainInfoData InfoOf(Train train, Translations texts) => new(
        train.Company.Name,
        train.Identity.FullText,
        train.Destination is { } destination ? texts.Format("ToPlace", destination.Name) : string.Empty,
        texts.PunctualityInWords(MinutesLate.GetValueOrDefault(train.Id)));
}
