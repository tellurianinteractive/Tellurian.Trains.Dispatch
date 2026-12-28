# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

This is a .NET library for dispatching trains between stations on a model railway.
- The **Broker** is the central singleton component holding state of each train's calls at specific stations.
- A **Dispatcher** presents state of arriving and departing trains. The **StationDispatcher** presents state for a named station.

## Domain Model Concepts

### Core Entities
- **Train** - Identified by Company and Identity (e.g., "SJ IC 123"). Has a collection of TrainSection sections.
- **Station** - A named location with a signature. Can be manned or unmanned.
- **StationTrack** - A specific track/platform at a station.
- **DispatchStretch** - The track section between two adjacent stations. Has capacity (single/double track) and optional block signals.
- **TrainSection** - A train's scheduled movement over a DispatchStretch, with departure and arrival calls.
- **TrainStationCall** - A scheduled stop: train, station, track, and call times.
- **BlockSignal** - Intermediate signal point on a DispatchStretch, enabling finer capacity control.

### State Machines
- **TrainState**: Planned → Manned → Running → [Completed | Canceled | Aborted]
  A train starting at a place without a dispatcher, after an earlier train of its driver duty that day, is never manned
  by itself: it is regarded as manned once the duty is (`Train.EarlierInDuty`, `EffectiveState`); at a station with a dispatcher the manning is checked again, in case
  the driver has not turned the pages of the duty. Canceling a train to a place without a dispatcher also cancels the
  duty's return trains from there (`Train.ReturnTrain`), for that session only; undoing the cancel brings them back.
- **DispatchState**: None → Requested → [Accepted | Rejected] → Departed → [PassBlockSignal*] → Arrived (or Accepted → Revoked)
- **BlockPassageState**: Expected → Passed (or Canceled)

### Who has the line
One train at a time has each track of the line (`LineClaimExtensions`, `TrainSection.LineTakenBy`): from when it is requested
until it has left it, no other train may be requested for it, or let out on it, as far as to the first signal a dispatcher
controls, where it can wait behind the other or at a junction. On double track each direction has the track on its traffic
side (`TrackStretch.IsLeftHandTraffic`, from the model); when that is taken, `DispatchAction.RequestOtherTrack` requests the other
(`TrainSection.IsOnOtherTrack`). The state machine offers only what the rule allows, for people and the simulator alike.

### Departure without request
Where the meeting allows it (`Dispatching:AllowDepartureWithoutRequest`, off by default; `Broker.AllowsDepartureWithoutRequest`), the
dispatchers at both ends of a line with double track all the way can agree that trains depart without a request, both ways
(`LineAgreement`, `IBroker.GetLineAgreementsFor`, `ExecuteAsync(LineAgreementAction, ...)`, a `LineAgreementEntry` in the register). Either proposes,
the other accepts or rejects, and either revokes, with effect at once on trains not yet departed. The state machine then offers `Depart`
instead of `Request` (`IBroker.DepartsWithoutRequest`), when the line track is free and the train has *arrived* from its section before, since no one
else checks it. Still requested: a train on the other track, and one that starts along the line (`Entering`; `TrainSection.CanBeWithoutRequest`).
Setting a station by phone ends its agreements. The setting only decides whether agreements apply: the register is replayed the same either way.
Simulated dispatchers accept what a person proposes, and never propose or revoke.

### Block Signal Handling
A DispatchStretch can be divided into blocks by intermediate block signals:
- **N block signals** create **N+1 blocks** (segments)
- Each block can hold only **one train** at a time
- Trains must pass block signals **in sequence**
- A train's current block index = count of passed BlockSignalPassages
- Arrival is only allowed after **all block signals have been passed**

Block occupancy determines capacity:
- When a train departs, it occupies Block 0 (station to first signal)
- When a dispatcher marks the train as passed a signal, it moves to the next block
- The previous block is then free for the next train

The dispatcher who controls a block signal (`BlockSignal.ControlledBy`) is presented with the action to mark the passage.

### Rules come from the timetable model
Plan rules belong in the `Tellurian.Trains.Models` packages (Timetables / Layouts, in the `Tellurian.Trains.Schedules` repository), as extension blocks on the existing types,
and are only *consumed* here. Dispatch adds only rules that are solely about dispatching. Rules taken from the model:
- who has a dispatcher (`HasDispatcher`), who works a place from afar (`Dispatcher`, `IsDispatchEndpoint`);
- which sessions/days a train runs on, including the first session's start (`plan.SessionNumbersOf(train)`):
  with `RunsOverMidnight`, session 1 excludes trains of driver duties starting before `FirstSessionStartTime`;
- who clears each part of a train's run (`train.DispatchLegs`: BetweenDispatchers, OneDispatcher, DriverCalls,
  TrainController), including the locations train controllers work (`timetable.TrainControllerOf`, `IsDispatchEndpoint`);
- the train's company (`EffectiveCompany`) and the session start (`SessionStart`).

### Operating Day
`IBrokerDataProvider.GetScheduleStartTimeAsync` gives the fast clock time the operating day starts at (default 00:00).
Dispatchers' arrivals and departures are ordered by scheduled time within that day (`InOperatingDayStartingAt`):
times before the start count as after midnight, so with a 05:00 start, 00:30 sorts after 23:30.
Operation is continuous from day 1 at that time: a day follows the clock's day, so the trains of day 2 before 05:00 run in
the night between day 1 and 2 (the owner's decision), and day 1 has none before its start.
A train running on several sessions/days is one `Train` per session (`Train.OperatingDay`), each with its own
train and dispatch state; scheduled times are within the whole period, so day 2 at 05:20 is `1.05:20`.
Times are compared in the whole period (`InPeriod`, `ScheduledDepartureInPeriod`), where a time of a
later day is as given: day 2 at 00:30 is `1.00:30`, and a train of day 1 at 00:30 after midnight is too.

Time is input, independent of any particular clock, and **pushed** to Train Dispatch, never fetched, and not through
HTTP: a source of time in the server pushes to the injected `ITime` service each new **fast** time, never real time: a
`ClockTime`, the time of day and a `ClockDay` that is a session number, a weekday, or none when the clock does not use
days (`ClockDayKind`), and the clock's state (`ClockState`, the Fastclock's names). `IClock` reads the latest (`ClockReading`); `DispatchTime` is both, registered as one singleton. Tests drive
dispatching by pushing time to it (`Tellurian.Trains.Dispatch.Server.Tests`). `Clock:Source` chooses the source: `Fastclock`
follows the Tellurian Fastclock's SSE events (`FastclockSource`, with the `Tellurian.Trains.MeetingApp.Contracts`
`ClockEventsFollower`, which reconnects; `FastclockEventPusher` maps game time with its session or weekday, and state), the clock from `Clock:ServerUrl`/
`Clock:Name` or else the one set on the start page. `ManualClock` is a source stepped by hand, from keys in the server's console when
`"Clock": { "Source": "Manual" }` (on in Development), for trying out the GUI. It starts at the plan's start, or after a
restart at the latest time in the train register, so it is never before what has been done.
`"Clock": { "Source": "Simulator" }` has a clock of its own, separate from the manual one (`SimulatorClock`, run by
`SimulatorService`): it runs by itself at `Simulator:Speed` (10 by default) and can only be paused, with simulated
dispatchers (`Server/Simulation`, `DispatchSimulator`, `SimulatorSettings`) at every station not in
`Simulator:StationsLeftToPeople`: each fast minute they do what is due by the timetable (man, request, accept, depart,
pass, arrive, through `IBroker.ExecuteAsync`, so in the register), never what a person must decide, with random delays.
Passenger trains are never early; freight trains (`Train.IsFreight`, from the model's `IsCargo && !IsPassenger`) may
start early and keep as early, standing their scheduled time at stations; a late train shortens its stand, to no less than
`Simulator:MinimumMinutesForPassengers` (2) where a passenger train stops for passengers (`TrainStationCall.IsPassengerStop`)
and `Simulator:MinimumMinutesAtStation` (1) otherwise, also when it only passes, since that takes time too.
The model does not stop a departure onto an occupied line, so the simulator keeps trains apart itself: a train is requested
only when no other has the line track (the library's rule), and is accepted on a station track with room (`TrackFor`), changed to
a free one when its own is taken (`IBroker.ChangeTrackAsync`, a `TrackChangedEntry` in the register), or waits; no train against
another on a single track, none into a block a train ahead has not left. A train has ended when all its sections are
arrived: nothing sets `TrainState.Completed`.
Which trains a dispatcher is shown is decided from the **clock's operating day and time** (`OperatingTime`,
`IBroker.OperatingTimeFrom`): every delayed train (scheduled before now and still to be dispatched, any day) and the
trains ahead (`max`: 10 by default, or 20, 30 or all as chosen on the station page) in each pane, arrivals and
departures counted together (`IBroker.GetCurrentTrainsFor`; panes per station, direction or neighbour), continuing into the next day for 24-hour operation. A clock's session is the operating day; a clock's weekday is
turned into it with the timetable's start day (`IBroker.FirstSessionWeekday`, `IBrokerDataProvider.GetFirstSessionWeekdayAsync`,
the model's `StartDay`): the first session is on that weekday, within one week. The GUI shows "Dag 2: 12:40" or "Må: 12:40".
The clock's day changes at midnight; `OperatingTime` counts the night until the schedule's start with the day before, for the
same moment in the period. A clock without days has no day: that is an error (`OperatingDayUnknown`) when not all trains run every
day (`IBroker.DependsOnOperatingDay`); otherwise the clock time decides alone.

### Train Section Kinds
A data provider may give the broker `TrainSectionDefinition`s (`GetTrainSectionsAsync`); otherwise the broker creates
Normal sections between consecutive calls at the stations of a `DispatchStretch`. A section's `TrainSectionKind` and its
`FromStation`/`ToStation` decide the roles (`RequestingDispatcher`, `AcceptingDispatcher`, `DepartingDispatcher`,
`ArrivingDispatcher`, and which lists it is in):
- **Normal** - between two dispatchers at the places the train departs from and arrives at.
- **Leaving / Entering** - the train ends/starts or leaves/joins the line at a place along it without a dispatcher;
  still cleared between the dispatchers at both ends: the train's dispatcher requests, departs and marks the
  arrival; the other end accepts/rejects.
- **OneDispatcherOutbound / OneDispatcherInbound** - cleared by one dispatcher (a branch, an end where the driver works
  the points, a place the dispatcher works alone). Outbound: done when departed. Inbound: the driver phones;
  accepting is the go (state Departed), then arrive.
- **TrainController** - between two places one train controller clears (Zugleitbetrieb, a branch of unmanned
  locations): the driver phones; accepting is the go ("May depart"), then arrive. The section is both among the
  controller's departures and arrivals; the departure row has the go, the arrival row the arrival. A go given while the
  train is still marked on its way to that location also marks its arrival there (`ActionContext.ArrivesAlso`: running
  through is one call). At the junction, the station and the controller agree as in a Normal section.

### Train controllers
A train controller at a desk of its own is a dispatcher of its own: a `Station` with `IsTrainController`, no tracks, an
id after the layout's location ids and the initials of its name as signature. One sitting at a manned station works from
that station's dispatcher. Places a controller works are `OperationPlace.IsWorkedByTrainController`; the controller marks
the manning of a train whose duty starts there, and later trains of the duty are manned with it.

### Stations dispatched by phone
A station whose dispatcher has no tablet is set to be dispatched by phone at run time (`Station.IsDispatchedByPhone`,
`IBroker.SetDispatchedByPhoneAsync`, the start page's checkbox; entered in the train register and kept on a
restart). It is meeting equipment, not a plan rule, so it is Dispatch's own. The dispatcher at the other end of each
line (`TrainSection.TabletDispatcher`) takes the phone station's part (`PhoneStation`, `IsByPhone`): nothing is
requested; accepting is on the phone station's behalf; when the phone station sends the train, accepting is the go
(`IsAcceptTheGo`, as for OneDispatcherInbound) and there is no departure; the tablet dispatcher marks the arrival, aborts,
and passes the phone station's signals. One train at a time on such a line, one per direction on a double track
(`HasRoomAmong`). A train starting at a phone station is regarded as manned (`Train.StartsByPhone`). A section between two
phone stations (`IsOnlyByPhone`) is marked by no one: the next section does not wait for it, and it is never awaiting dispatch.

Only signals a dispatcher controls divide a section into blocks; places without (industrial areas, unmanned stations,
driver-worked signals) are passed automatically. The data provider presents a leg a dispatcher clears alone up to a
junction they work from afar together with the leg beyond it (e.g. Gårdsjö → Tjärby → Rotebro is one Normal section).

### The train register, and a restart
Every action and every station set by phone is entered in the train register (`IBroker.Register`, `TrainRegisterEntry`:
a `closed` record, `TrainActionEntry` or `DispatchedByPhoneEntry`) with the operating time it was done at, through
`IBroker.ExecuteAsync(action, at)` and `SetDispatchedByPhoneAsync(..., at)`. The register is the record of dispatching:
the server keeps it (`ITrainRegisterProvider`, `CsvTrainRegisterProvider`: `train-register.csv` in the setup folder's
`State`, or `DispatchState:Folder`), each entry written through to disk **before** it is done, so nothing is shown that
a restart cannot replay; if it cannot be written, the action fails and nothing changes. On a start the broker replays
the entries in order with the same code (`ActionContext.Execute`), which brings back every state, the train's earlier
state for undo included; an entry that cannot be done is left out (`PlanSetupService.StartAsync`, `InitAsync(isRestart: true)`).
The entries refer to sections, dispatchers and places by the ids they get when the timetable is loaded, which are the
same only for the same timetable in a new process: a fingerprint of them (`timetable.sha256`) is kept with the register,
and a register recorded for another timetable is cleared, as it is when a plan is loaded on the start page.
`ICompositeStateProvider` (recording states rather than actions) stays in the library for a broker made with it, but
the server does not use it.
A departure and an arrival get the time they were marked (`TrainStationCall.DepartedAt`/`ArrivedAt`, in the period),
which tells how late a train is (`DepartureDelayAt`, `ArrivalDelayAt`: as marked, or as expected from now and from the
section before, less the time to stand); a station's page shows it in whole minutes (`TrainSectionData.DelayMinutes`,
late is positive in the data). Shown, `+` is ahead of schedule, `−` behind it and `±0` on time, with the same signs everywhere, in red,
yellow and green (`TranslationsExtensionsForPunctuality`, the owner's decision); in minutes up to 59, and from an hour as `1:00` (`DelayExtensions`).
Each station's page links to its register (`/api/v1/dispatchers/{id}/register`, `TrainRegisterDisplayData`).
The broker is not thread-safe: every request that changes it or reads it for a page, and loading a plan, holds the
server's `BrokerLock`, so actions are done one at a time.

### The train overview
Where every active train is (`Positions/`, `broker.TrainPositionsAt(now, activeAfterArrival)`), derived from the states
and never recorded: `TrainAtPlace` (with its `Track` and the place it goes to `Next`) or `TrainBetweenPlaces`, the latter between places a dispatcher marks (where the train
departed or last passed a controlled signal, and the next), with the unmarked places in its `Route`. Active is from manned
until some fast minutes after the final arrival (`TrainOverview:MinutesShownAfterArrival`). A train manned by its duty is
active when the duty's train before it has ended; one starting at a phone station when it leaves; one canceled on the line
until it is cleared. Where no one marks the arrival (OneDispatcherOutbound) it is taken to arrive as late as it departed, and beyond the places it
is dispatched at (`Train.RunAfterDispatch`, `RunBeforeDispatch`: `UndispatchedStretch`es, such as Triangeln → Kjøllstad) to run as
scheduled, as late as last marked. A train no dispatcher clears anywhere (Kjøllstad → Tveiten) is not in Dispatch at all.
`broker.TrackUsesAt` gives the track each train uses (`TrackUse`: `StationTrackUse`, `LineTrackUse`), occupied or cleared: cleared
when a departure is accepted (the line and the tracks at both ends); on departure the block the train is in is occupied, and what is beyond it, with the arrival track, is still cleared; tracks at places no dispatcher marks (`TrainSection.PassedTracks`) follow the line through them.
The server puts both on the sections of the model's `LayoutTopology` (`LayoutTopologyExtensionsForTrains`), given by
`ILayoutMapProvider` in Dispatch.Data as a `LayoutMap`, for the chosen timetable stretches (`ShownStretches`), draws it in the
EBICOS 900 style and sends it as SVG (`DiagramRenderer`) with where each train is in it (`TrainDiagram`, for what the page tells when one is pointed at), at `/api/v1/trains/overview?stretches=1,5`: the client has nothing of the
plan model or the styles. There is no list of trains beside the diagram (the owner's decision).

## Architecture Patterns

- **Extension Methods** - Behavior is organized into extension method classes for separation of concerns.
- **Option<T>** - Generic error handling for operations that can fail with messages.
- **Dependency Injection Ready** - Core interfaces (IBrokerDataProvider, ICompositeStateProvider, ITime) allow flexible integration.
- **Thread-Safe ID Generation** - Auto-incrementing IDs use Interlocked for safety.

## Component Relationships

Broker (singleton) manages:
- Collection of DispatchStretch (track sections)
- Collection of StationDispatcher (one per station)
- TrainSection instances representing active dispatching

StationDispatcher exposes arrivals and departures for its station by querying the Broker.

### Dispatcher GUI
`Tellurian.Trains.Dispatch.Client` (Blazor WebAssembly) is served by the Server at its root (port 80). It is a client of the
HATEOAS API and SSE events like any external system, and reloads a station when an event arrives.
**All display logic is on the server**: a station's page comes laid out and worded from
`/api/v1/dispatchers/{id}/display` (`StationDisplayData`, made in `Server/Display` from `DispatcherData`); the client
shows the texts as given and decides nothing from the state of trains. Icons and styling are the client's own
(`ActionIcons`, `ActionStyles`, CSS from the raw states the rows carry).
All texts are on the server too, in `Tellurian.Trains.Dispatch.Texts` (GuiTexts.<language>.resx, `Translations`), in one
language per page: the station's, or the browser's when the station has none (the one chosen with the flags, `LanguageSelector`, kept in a cookie, or else Accept-Language); British English
otherwise (`GuiLanguages`). The client gets its fixed texts from `/api/v1/dispatchers/{id}/texts` or `/api/v1/texts`.
The client is trimmed and AOT-compiled when published, so nothing in it or Shared may depend on reflection:
JSON goes through the source-generated `DispatchJsonContext`, and the trim and AOT analyzers make any reflection a build error.
Without a timetable (no data source configured, or its database missing or unreadable), the start page loads it: the
plan file is uploaded with the clock's server address and name (`/api/v1/setup`), imported into SQLite (the configured
database, also `DataProvider:Database:FilePath` without a source; otherwise one named after the plan in the setup folder), dispatched from at once without a restart (`SwitchableDataProvider`,
`PlanSetupService.StartAsync`), and kept for the next start.
Panes per direction or neighbour are laid out left to right from the track stretches' exit sides (`TrackStretch.StartSide`
/`EndSide`, from the plan; `StationDirections.SidesOf`), nearest neighbour next to the station; the GUI can flip them.
A station's views group its trains by `StationDirections` (the line out of the station) and `TrainSection.NeighbourOf`.

### For those who write clients
A client starts at the server's root (`StartEndpoints`, `StartData`), which gives it the links; a request accepting `text/html` gets the GUI there.
The folder `Clients` has all a developer of another client needs, without a running server: the guide (`README.md`, in plain
English, also for AI assistants), `openapi.json` and `example.html`. The server gives the same description at `/openapi/v1.json`
(`ApiDescriptionExtensions`), made from the endpoints and the `///` comments on the types in Shared, so those are read by others.
`ClientGuideTests` fails when the API has changed: run it with `UPDATE_API_DESCRIPTION=1` to update `openapi.json`, and tell of
new addresses, actions, states and events in the guide.

### Changing tracks
A train's arrival track (`TrainStationCall.Track`) can be changed until it has arrived, and its departure track (`DepartureTrack`,
the arrival track unless changed on its own) until it has departed, by the dispatcher of the place or who works it from afar
(`TrainSection.ArrivalTrackDispatcher`, `DepartureTrackDispatcher`): `IBroker.ChangeTrackAsync`, a `TrackChangedEntry` in the
register. Any of the place's tracks can be chosen; whether it is free is not checked.

### The EBICOS 900 style (`Tellurian.Trains.Dispatch.Diagrams`)
A package of its own, with a style (`DispatchDiagramStyles.Ebicos900`) for the diagrams of `Tellurian.Trains.Models.Diagrams`
(`IDiagramStyle`, `DiagramView`), which draws the model's `LayoutTopology` with the state of each section and the trains.
`EbicosLayout` places everything (places keep their order and rows from the plan, moved apart to give room for boxes and train
numbers), `EbicosStyle` draws it. A place whose drawing is known (`TopologyPlace.TrackPlan`, from the layout drawing by way of the plan) and
has all its scheduled tracks linked is drawn with its tracks as they are joined (`EbicosTrackPlan`); others have straight tracks. Track that only leads to
station tracks is a `TrackLeadSection`, reserved with the station track and line of the train cleared over it. It knows nothing of dispatching: which sections are green or red is decided by who gives it
its `DiagramContent`.

## .NET Version
This project targets .NET 11.0 and the .NET 11 SDK. This is only defined globally in Directory.Build.props.
Test projects should use MSTest.Sdk, the Microsoft Testing Platform and NOT VS Test.

## Documentation
There is a README in the project, outlining the details and intended use.

## Code Review

Reviews and the definition of done follow the user-level `tellurian-review` skill, the strict baseline common to all Tellurian.Trains repos. Rules in this file add to it; where they contradict it, raise the conflict.
