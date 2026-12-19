# Tellurian.Trains.Dispatch.Diagrams

The EBICOS 900 style for the topology diagram of a model railway layout, as a style for
`Tellurian.Trains.Models.Diagrams`.

```csharp
var diagram = DispatchDiagramStyles.Ebicos900.Draw(timetable.ToLayoutTopology(), content);
```

```razor
<DiagramView Diagram="diagram" />
```

- A station is a box with a straight line for each of its tracks. Lines to its neighbours meet the frame of the box.
- A section is grey when it is free, green when it is cleared for a train, and red when a train is on it.
- A train number is written along the track of its train, with the minutes it is ahead of schedule (`+2`, red) or behind it (`−5`, yellow), or `±0` (green); from an hour, in hours and minutes (`−1:05`). It is above
  the track when the train runs the way the text is read, and below it otherwise; on double track it is outside the track used.
- An arrow beside the number shows the way the train goes: along the track, or up or down out of a station.
- Where a train ends, the arrow is at the side it came from and points at the number: `▶3304` came from the left.
- Places keep the order and the rows they have in the plan, but are moved apart where boxes and train numbers need room.
