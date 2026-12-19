namespace Tellurian.Trains.Dispatch.Diagrams;

// Where the number of a train is written: the middle of its baseline, how it is turned, and the way the train goes.
internal readonly record struct TrainNumberPosition(Point At, double Angle, TrainDirection Direction);
