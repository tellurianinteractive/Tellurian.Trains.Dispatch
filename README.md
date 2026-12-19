# Tellurian.Trains.Dispatch

A modern .NET library for dispatching trains between stations on a model railway.

> **Translations:** [Dansk](README.da.md) | [Deutsch](README.de.md) | [Norsk](README.nb.md) | [Svenska](README.sv.md)
>
> **For detailed technical information**, see the [Specification](Specifications/SPECIFICATION.md).
>
> **Writing a client of your own?** Everything you need is in the folder [Clients](Clients): a guide, the description of the web service (OpenAPI) and a working example.

## Why This Library?

Running a realistic train operations session on a model railway requires coordination between multiple dispatchers. This library provides:

- **Realistic dispatch workflow** modeled after prototype railway operations
- **Capacity management** for single and double track sections
- **Intermediate control points** for block signals, passing loops, and junctions
- **State machine-driven actions** ensuring only valid operations are available
- **Flexible integration** with your choice of UI, persistence, and time management

The library handles the complex logic of train dispatching, letting you focus on the user experience.

## Core Architecture

### Physical Infrastructure

**OperationPlace** is the base for all locations where trains operate:
- **Station** – Manned locations where trains stop for passengers or freight
- **SignalControlledPlace** – Block signals, passing loops, or junctions controlled by a dispatcher
- **OtherPlace** – Simple halts or unsignalled junctions

Each operation place has **StationTrack** entries representing available tracks/platforms, with properties for display order and platform length (indicating passenger interchange capability).

**TrackStretch** represents the physical track between two adjacent places, with one or more tracks (single-track, double-track, etc.). Optional properties include length (for graphical display and running time calculations) and CSS class (for UI styling).

### Logical Dispatch Routes

**DispatchStretch** defines the logical route between two stations. It may span multiple TrackStretches and include intermediate SignalControlledPlaces. Each DispatchStretch supports bidirectional operation through **DispatchStretchDirection**. An optional CSS class property allows UI styling differentiation between routes.

### Trains

- **Train** – Identified by operating company and train number (e.g., "SJ IC 123")
- **TrainStationCall** – A scheduled arrival or departure at a specific location and track
- **TrainSection** – A train's movement across a DispatchStretch, from departure call to arrival call

## State Machines

### Train States
```
Planned → Manned → Running → Completed
   ↓         ↓         ↓
Canceled  Canceled  Aborted
```

A train progresses from scheduled (Planned) through crew assignment (Manned) to active operation (Running), then either completes normally or is aborted. A train can be canceled before it starts running (from Planned or Manned state).

**Note:**
- The Manned and Canceled actions are only available on the first TrainSection of a train's journey
- A train starting at a place without a dispatcher, after an earlier train of its driver duty that day, is not manned by itself but regarded as Manned once the duty is; at a station with a dispatcher the manning is checked again, in case the driver has not turned the page of the duty
- Canceling a train to a place without a dispatcher also cancels the return train of its duty from there, for that session only; undoing the cancel brings it back, and the return train can also be brought back by itself
- On subsequent sections, only the Aborted action is available (when Running), to the dispatcher the train departs from in the section ("cancel the train from here"), so never at its final station
- **Running state is set implicitly** when a train departs - there is no explicit "Running" action

#### Undo Train State

Dispatchers can undo certain train state changes to correct mistakes. The undo reverts to whatever state the train was in before the change:

| Current State | Previous State | Undo Reverts To | Display Name |
|---------------|----------------|-----------------|--------------|
| Manned | Planned | Planned | "Undo Manned" |
| Canceled | Planned | Planned | "Undo Canceled" |
| Canceled | Manned | Manned | "Undo Canceled" |
| Aborted | Running | Running | "Undo Aborted" |

The undo action is only available immediately after the state change (one level of undo). Once undone, the train returns to its previous state and undo is no longer available until another state change occurs.

### Dispatch States
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Each TrainSection tracks its dispatch progress independently, from initial request through departure and arrival.

### TrainSection Sequencing

A train's journey consists of multiple TrainSections linked via the `Previous` property:

- **First section** has no previous section: This is where train state actions (Manned, Canceled) are available. A train must be Manned before its first departure can be Requested.
- **Subsequent sections**: Dispatch actions are only available after the Previous section has departed. Only the Aborted action is available for train state changes.

This ensures trains move through their journey in sequence - you cannot request departure from station B before the train has left station A.

## Action-Based Dispatch

Dispatchers interact through explicit actions. The **ActionStateMachine** determines which actions are valid based on current state and the dispatcher's role:

| Action | Performed By | Description |
|--------|--------------|-------------|
| Request | Departure dispatcher | Request permission to let a train depart |
| Accept/Reject | Arrival dispatcher | Respond to dispatch request |
| Revoke | Either dispatcher | Cancel an accepted request (before departure) |
| Depart | Departure dispatcher | Train leaves the station |
| Pass | Control point dispatcher | Confirm train passed a signal |
| Arrive | Arrival dispatcher | Train reached next station |

Each dispatcher sees only the actions they are authorized to perform.

## Who Has the Line

One train at a time has each track of the line, from when it is requested until it has left it. Meanwhile no other train can
be requested for that track: the station's page tells which train has it. On double track, trains in each direction have
their own track. When a train's own track is taken and the other is free, it can be requested on the other one ("Request left
track"), and the neighbour sees which track it is about when accepting.

Where a dispatcher controls a signal on the way, the rule is for the line as far as to the signal: there a train can wait,
behind another or at a junction.

## Stations Dispatched by Phone

A station whose dispatcher has no tablet or computer is set to be **dispatched by phone** (on the start page, or
`IBroker.SetDispatchedByPhoneAsync`; kept on a restart). The dispatcher at the other end of each line to it does its
part in the app, after a phone call:

- **Sending a train to it:** a train starting here must still be manned. Nothing is requested: after the call, the
  dispatcher accepts the train on the phone station's behalf, marks it as departed, and marks it as arrived when the
  phone station confirms the arrival.
- **Receiving a train from it:** the phone station calls, and accepting the train is the go: it is on its way, as there
  is no departure from the phone station. The dispatcher marks it as arrived, and confirms that by phone.
- **One train at a time:** on a line to a phone station, no train can be accepted while another is accepted or on its
  way between the two stations (on a double track, one in each direction), until it is marked as arrived.
- A train starting at a phone station is regarded as manned; the other end can cancel it.
- Several phone stations may be in a row, or on both sides of a station: no one marks the trains between two phone
  stations, and the train's next section does not wait for them.

## Lines Worked by a Train Controller

In the Timetable Planner, a line of unmanned locations, typically a branch, can be worked by a **train controller**
(Zugleitbetrieb): the loco driver phones the controller at every location the controller works.

- **Between two of the controller's locations** the controller only gives the go (**May depart**, after the driver
  asks) and marks the train as **arrived** when the driver reports it. A train running straight through a location is
  reported in one call: the go onward also marks its arrival there.
- **At the junction**, between the station where the line begins and the controller's first location, the station's
  dispatcher and the controller agree as any two dispatchers: one requests, the other accepts.
- **Manning:** where a driver duty starts at one of the controller's locations, the controller marks the train as
  manned; later trains of the same duty are regarded as manned with it.
- A train controller **at a desk of its own** has a page of its own among the dispatchers; one sitting at a manned
  station works from that station's page.

## Train Overview

The **Train overview** shows where every active train is, on a diagram of the tracks in the style of EBICOS 900. A train is active from when
it is manned until some fast clock minutes after it has arrived at its final destination (`TrainOverview:MinutesShownAfterArrival`,
10 by default). It is either at a place, or on the line between two places where dispatchers mark it: a train from Gårdsjö
to Rotebro is first between Gårdsjö and Tjärby, and when it has passed the junction Tjärby, between Tjärby and Rotebro.

A station is a box with its scheduled tracks, placed as in the Timetable Planner but with room for train numbers. Track is green when it
is cleared for a train, red where a train is, and grey when it is free. The number of a train is shown in green on every
track and line it is cleared for, and in red where it is. Beside its track, a train has its number, an arrow the way it goes, and how many minutes it is
ahead of schedule (`+2`, red), behind it (`−5`, yellow), or on time (`±0`, green). From an hour, it is in hours and minutes (`−1:05`). The diagram is as large
as the window allows, and can be enlarged with the zoom buttons.
Point at a train, or tap it, to see its operator, its whole identity and its destination.
The flags choose the language of the overview and the start page; otherwise it is the browser's.

One or several of the timetable stretches can be chosen, and then only they and the trains on them are shown; the choice is in
the page address. In the library, `broker.TrainPositionsAt` gives the positions and `broker.TrackUsesAt` the track used.

## Simulator

With `"Clock": { "Source": "Simulator" }` the server dispatches by itself, to try out the station pages and the train
overview without people at every station. The clock runs at `Simulator:Speed` times real time, 10 by default (one minute is then 6 seconds),
and Space in the server's console pauses and resumes it. At each station a simulated dispatcher does
what is due by the timetable: mans trains, requests, accepts, departs, passes signals and marks arrivals, all entered in
the train register. It never rejects, revokes, cancels or aborts, and never sends a train against another on a single
track or into a block a train ahead has not left.

| Setting | Default | |
|---|---|---|
| `Simulator:Speed` | 10 | How many times faster than real time the clock runs. |
| `Simulator:StationsLeftToPeople` | none | Stations, by signature or name, that people dispatch; the simulator waits for them. |
| `Simulator:DelayChance` | 0.2 | The chance that a train starts late; half of it that it loses time on a section of the line. |
| `Simulator:MaxDelayMinutes` | 10 | The most a train starts late; on the line, half of it. |
| `Simulator:FreightEarlyChance` | 0.3 | The chance that a freight train starts early; passenger trains are never early. |
| `Simulator:FreightMaxEarlyMinutes` | 10 | The most a freight train starts early; it keeps as early, standing its scheduled time at the stations. |
| `Simulator:Seed` | none | The same seed gives the same delays. |
| `Simulator:MinutesManningBeforeDeparture` | 15 | When a train is manned before it departs. |
| `Simulator:MinutesRequestingBeforeDeparture` | 5 | When a train is requested before it is ready to depart. |
| `Simulator:MinimumMinutesAtStation` | 1 | The least a train takes at a station, also when it only passes. |
| `Simulator:MinimumMinutesForPassengers` | 2 | The same for a passenger train that stops for passengers. |
| `Simulator:MetresForTwoTrains` | 5 | How long a station track must be for two trains; otherwise the second changes to a free track or waits. |

## Capacity Management

The library enforces capacity constraints at the TrackStretch level:

- **Track availability** – Each physical track can be occupied by only one train at a time
- **Direction conflicts** – On single track, opposing movements are blocked
- **Block sections** – SignalControlledPlaces divide stretches into blocks, allowing multiple trains with safe spacing

When a train departs, it occupies the first track section. As it passes each control point, it advances to the next section, freeing the previous one for following trains.

## Integration

Implement these interfaces to integrate the library:

### IBrokerDataProvider
Supplies initial data in a specific order:
1. OperationPlaces (stations, signals, halts)
2. TrackStretches (physical infrastructure)
3. DispatchStretches (logical routes)
4. Trains
5. TrainStationCalls (the timetable)

### ITrainRegisterProvider
Keeps the train register: every action done, and every station set to be dispatched by phone, with the fast clock time
it was done at. Each entry is recorded before the broker acts on it, and replaying the register in order when the server
starts again brings back the state of every train and section, so a restart or crash continues where it stopped. The
server keeps it in a CSV file (`CsvTrainRegisterProvider`, `train-register.csv` in the `State` folder of the setup
folder, or `DispatchState:Folder`). Each station's page links to its register, the latest entry first. A register
recorded for another timetable is not replayed; loading a new plan starts from scratch. The times of departures and
arrivals in it also tell how many minutes late each train is, shown under its time on the station's page.

`ICompositeStateProvider`, which records the state itself rather than the actions, can still be given to the broker
instead.

### ITime
The time as input, independent of any particular clock: a clock reports each new fast time as a `ClockTime`, the time of day and its day: a session number, a weekday, or none when the clock does not use days. `DispatchTime` keeps the latest (`IClock.Reading`), and `broker.OperatingTimeFrom(clock.Reading.Time)` decides which trains are delayed and which are ahead; a weekday counts as the session from the timetable's start day.

## Getting Started

```csharp
// Create the broker with your implementations
var broker = new Broker(dataProvider, registerProvider, logger);
await broker.InitAsync();

// Get a station dispatcher
var dispatcher = broker.GetDispatchers()
    .First(d => d.Station.Name == "Stockholm");

// Query available actions
var departureActions = dispatcher.DepartureActions;
var arrivalActions = dispatcher.ArrivalActions;
```

The Broker is the central coordinator. Each StationDispatcher presents the arrivals and departures relevant to that station, with actions filtered to what the dispatcher can perform.

`dispatcher.GetArrivals()` and `GetDepartures()` give the train sections themselves, in time order, also those the dispatcher has no action for yet. `StationDirections` groups a station's trains by direction: the line out of the station, so that trains to different dispatchers over a shared stretch run in the same direction. `section.NeighbourOf(station)` gives the other end.

## Requirements

- .NET 11.0 or later
- Microsoft.Extensions.DependencyInjection (optional, for DI integration)

## License

GPL-3.0
