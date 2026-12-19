namespace Tellurian.Trains.Dispatch.Diagrams;

// Where the number of a train is written: the middle of its baseline, how it is turned, the way the train goes, and whether
// this is where it ends.
internal readonly record struct TrainNumberPosition(Point At, double Angle, TrainDirection Direction, bool IsArriving = false);
