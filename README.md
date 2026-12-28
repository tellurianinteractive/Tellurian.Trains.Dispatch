# Train Dispatch

Train Dispatch is an app for dispatching trains on a model railway, as on the real one. Each dispatcher has a tablet or computer
that shows the trains of their station, and the dispatchers request, accept and report trains to each other with a tap
instead of by phone. It is made for operating sessions with a timetable and a fast clock, such as at module meetings.
A line of unmanned places, such as a branch, can be worked by a **train controller**, who clears all its trains while the drivers phone in.

You run the server on one computer on the layout's network. The dispatchers need only a web browser.

> **In other languages:** [Dansk](README.da.md) | [Deutsch](README.de.md) | [Norsk](README.nb.md) | [Svenska](README.sv.md)

## Main Features

- **A page for each station**, with its arriving and departing trains and buttons for only what the dispatcher can do now.
  It updates by itself when another dispatcher acts, and marks delayed trains.
- **Safe working of the line:** one train at a time on each track, on single and double track, with signals and junctions on the way.
- **A train overview** that shows where every train is, on a track diagram in the style of a real control centre.
- **Your timetable**, loaded from a plan file saved by the Timetable Planner.
- **Your clock:** it follows the Tellurian Fastclock, so each station sees what is late and what comes next.
- **Train controller:** one person works a whole line of unmanned places, giving the go to the drivers when they phone. [More](#lines-worked-by-a-train-controller)
- **Stations without a tablet** are dispatched by phone, together with those that have one.
- **A train register** of everything done. After a restart, the server continues where it stopped.
- **A simulator** that dispatches the stations by itself, for trying out the app alone.
- **Five languages:** Danish, English, German, Norwegian and Swedish. Each station's page is in the station's own language.
- **Open to other clients:** a web service for panels, apps and other systems of your own.

## Getting Started

1. Download the server for your computer from the [releases](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases).
   There are downloads for Windows, Linux and Raspberry Pi. You don't need to install .NET.
2. Unzip it to a folder of its own, and start `Tellurian.Trains.Dispatch.Server` from a terminal **in that folder**.
3. Open `http://localhost` in a browser. The first time, the page asks for the plan file, and the address and name of the clock.
4. On each dispatcher's tablet, open `http://<the server computer's address>` and choose the station.

The server uses port 80. If that port is taken, or needs a special right as on Linux, see
[Running the server](Tellurian.Trains.Dispatch.Server/README.md#running-the-server).

**To try it out without a layout or a clock,** start it with the [simulator](#simulator).
The [client guide](Clients/README.md#install-and-start-the-server) shows how, step by step, with a test plan to download.

## More Documentation

| Document | For |
|---|---|
| [The server](Tellurian.Trains.Dispatch.Server/README.md) | All settings, clocks, timetable sources, the station pages in detail, and the web service |
| [Clients](Clients/README.md) | Writing a client of your own: a guide, the OpenAPI description and a working example |
| [Release notes](RELEASENOTES.md) | What is new in each version |
| [The library](#the-library) | Using the dispatching rules in a .NET program of your own |

## How a Train Is Dispatched

Two dispatchers work together to run a train from station A to station B:

| Step | Who | Button | Meaning |
|---|---|---|---|
| 1 | A | **Request** | May I send the train? |
| 2 | B | **Accept** or **Reject** | Yes, or not now |
| 3 | A | **Departed** | The train has left |
| 4 | B | **Arrived** | The train is here |

- At the train's first station, its dispatcher first marks it as **Manned**, when it has its driver.
- Until the train has departed, an accepted request can be taken back with **Revoke**.
- Where there is a signal on the way, the dispatcher who controls it marks when the train has **Passed** it.
- The next section of the train's run can be dispatched when the train has departed in the one before.
- The track a train uses at a station can be changed on the station's page until it has arrived or departed.

### Manning and canceling trains

- A train that starts at a place without a dispatcher, after an earlier train of the same driver duty that day, is regarded as
  manned once the duty is. At a station with a dispatcher the manning is checked again, in case the driver has not turned the page of the duty.
- A train can be canceled at its first station before it runs. When it runs, the dispatcher it departs from can cancel it from there.
- Canceling a train to a place without a dispatcher also cancels the return train of its duty from there, for that session only.
- The latest manning or canceling can be undone. Undoing a cancel also brings back the return train, which can be brought back by itself too.

## Who Has the Line

One train at a time has each track of the line, from when it is requested until it has left it. Meanwhile no other train can
be requested for that track: the station's page tells which train has it. On double track, trains in each direction have
their own track. When a train's own track is taken and the other is free, it can be requested on the other one ("Request left
track"), and the neighbour sees which track it is about when accepting.

Where a dispatcher controls a signal on the way, the rule is for the line as far as to the signal: there a train can wait,
behind another or at a junction.

## Departure Without Request

On a line with double track all the way, the dispatchers at both ends can agree that trains depart without being requested and accepted.
It is off unless the meeting turns it on, in the server's `appsettings.json`:

```json
"Dispatching": { "AllowDepartureWithoutRequest": true }
```

- **Either station proposes it** on its page, and the other accepts or rejects. It is for trains in both directions.
- **When agreed,** the dispatcher marks a train as **Departed** directly, when it is at the station and its track is free, and the other
  marks it as **Arrived**. One train at a time still has each track.
- **On the other track,** a train is still requested and accepted. So is a train that starts at a place along the line.
- **Either station can revoke it** at any time, for example when its tracks are full. Trains on the line arrive as usual, and the next ones are requested.

The agreement is in the train register, and is kept on a restart. It ends when one of the stations is set to be dispatched by phone.

## Stations Dispatched by Phone

A station whose dispatcher has no tablet or computer is set to be **dispatched by phone** on the start page,
with the checkbox **By phone**. The choice is kept on a restart. The dispatcher at the other end of each line to it does its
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
When the plan is made from a layout drawing with all scheduled tracks of a station linked, the station is drawn with its actual tracks and points,
and the way to the line is green too for a train that is cleared. A track that doesn't lead to a train's line is then marked with ⚠ where its track is changed.
The flags choose the language of the overview and the start page; otherwise it is the browser's.

One or several of the timetable stretches can be chosen, and then only they and the trains on them are shown; the choice is in
the page address.

## The Train Register

Everything the dispatchers do is entered in the train register, with the fast clock time it was done at. Each station's page links
to its register, with the latest entry first. The register also tells how late each train is, shown under its time on the station's page.

The register is saved before anything is shown, so after a restart or crash the server continues where it stopped.
It is a CSV file, `train-register.csv`, in the `State` folder of the setup folder, or in `DispatchState:Folder`.
It belongs to its timetable: with another timetable, the register starts from scratch.

## Simulator

With `"Clock": { "Source": "Simulator" }` in `appsettings.json`, the server dispatches by itself, to try out the station pages and the train
overview without people at every station. The clock runs at `Simulator:Speed` times real time, 10 by default (one minute is then 6 seconds),
and Space in the server's console pauses and resumes it. At each station a simulated dispatcher does
what is due by the timetable: mans trains, requests, accepts, departs, passes signals and marks arrivals, all entered in
the train register. It accepts when a person proposes [departure without request](#departure-without-request). It never rejects, revokes, cancels or aborts, and never sends a train against another on a single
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

## The Library

The dispatching rules are in .NET libraries of their own, which the server is built on. You can use them in a program with your own
user interface, data and clock. To only make another user interface for the server, write a [client](Clients/README.md) instead.

| NuGet package | Content |
|---|---|
| [Tellurian.Trains.Dispatch](https://www.nuget.org/packages/Tellurian.Trains.Dispatch) | The dispatching rules and the state of every train |
| [Tellurian.Trains.Dispatch.Data](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Data) | Timetables from the Timetable Planner and XPLN, and the train register in a file. [More](Tellurian.Trains.Dispatch.Data/README.md) |
| [Tellurian.Trains.Dispatch.Diagrams](https://www.nuget.org/packages/Tellurian.Trains.Dispatch.Diagrams) | The EBICOS 900 style of the track diagram. [More](Tellurian.Trains.Dispatch.Diagrams/README.md) |

They require .NET 11.0 or later.

### Using the broker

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

`broker.TrainPositionsAt` tells where every active train is, and `broker.TrackUsesAt` which track each train uses.

### Integration

Implement these interfaces to integrate the library:

#### IBrokerDataProvider
Supplies initial data in a specific order:
1. OperationPlaces (stations, signals, halts)
2. TrackStretches (physical infrastructure)
3. DispatchStretches (logical routes)
4. Trains
5. TrainStationCalls (the timetable)

#### ITrainRegisterProvider
Keeps [the train register](#the-train-register): every action done, every changed track, and every station set to be dispatched by
phone (`IBroker.SetDispatchedByPhoneAsync`). Each entry is recorded before the broker acts on it, and the broker replays them in order when it starts
again. `CsvTrainRegisterProvider` keeps it in a CSV file.

`ICompositeStateProvider`, which records the state itself rather than the actions, can be given to the broker instead.

#### ITime
The time as input, independent of any particular clock: a clock reports each new fast time as a `ClockTime`, the time of day and its day: a session number, a weekday, or none when the clock does not use days. `DispatchTime` keeps the latest (`IClock.Reading`), and `broker.OperatingTimeFrom(clock.Reading.Time)` decides which trains are delayed and which are ahead; a weekday counts as the session from the timetable's start day.

### The model

#### Physical Infrastructure

**OperationPlace** is the base for all locations where trains operate:
- **Station** – Manned locations where trains stop for passengers or freight
- **SignalControlledPlace** – Block signals, passing loops, or junctions controlled by a dispatcher
- **OtherPlace** – Simple halts or unsignalled junctions

Each operation place has **StationTrack** entries representing available tracks/platforms, with properties for display order and platform length (indicating passenger interchange capability).

**TrackStretch** represents the physical track between two adjacent places, with one or more tracks (single-track, double-track, etc.). Optional properties include length (for graphical display and running time calculations) and CSS class (for UI styling).

#### Logical Dispatch Routes

**DispatchStretch** defines the logical route between two stations. It may span multiple TrackStretches and include intermediate SignalControlledPlaces. Each DispatchStretch supports bidirectional operation through **DispatchStretchDirection**. An optional CSS class property allows UI styling differentiation between routes.

#### Trains

- **Train** – Identified by operating company and train number (e.g., "SJ IC 123")
- **TrainStationCall** – A scheduled arrival or departure at a specific location and track
- **TrainSection** – A train's movement across a DispatchStretch, from departure call to arrival call

### States

#### Train States
```
Planned → Manned → Running → Completed
   ↓         ↓         ↓
Canceled  Canceled  Aborted
```

A train progresses from scheduled (Planned) through crew assignment (Manned) to active operation (Running). It is Running
from its first departure: there is no explicit action for that. The rules are described in
[Manning and canceling trains](#manning-and-canceling-trains).

##### Undo Train State

Dispatchers can undo certain train state changes to correct mistakes. The undo reverts to whatever state the train was in before the change:

| Current State | Previous State | Undo Reverts To | Display Name |
|---------------|----------------|-----------------|--------------|
| Manned | Planned | Planned | "Undo Manned" |
| Canceled | Planned | Planned | "Undo Canceled" |
| Canceled | Manned | Manned | "Undo Canceled" |
| Aborted | Running | Running | "Undo Aborted" |

The undo action is only available immediately after the state change (one level of undo). Once undone, the train returns to its previous state and undo is no longer available until another state change occurs.

#### Dispatch States
```
None → Requested → Accepted → Departed → Arrived
                        ↓
                   Rejected/Revoked
```

Each TrainSection tracks its dispatch progress independently, from initial request through departure and arrival.

#### TrainSection Sequencing

A train's journey consists of multiple TrainSections linked via the `Previous` property:

- **First section** has no previous section: This is where train state actions (Manned, Canceled) are available. A train must be Manned before its first departure can be Requested.
- **Subsequent sections**: Dispatch actions are only available after the Previous section has departed. Only the Aborted action is available for train state changes.

This ensures trains move through their journey in sequence - you cannot request departure from station B before the train has left station A.

### Actions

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

### Capacity

The library enforces capacity constraints at the TrackStretch level:

- **Track availability** – Each physical track can be occupied by only one train at a time
- **Direction conflicts** – On single track, opposing movements are blocked
- **Block sections** – SignalControlledPlaces divide stretches into blocks, allowing multiple trains with safe spacing

When a train departs, it occupies the first track section. As it passes each control point, it advances to the next section, freeing the previous one for following trains.

## License

GPL-3.0
