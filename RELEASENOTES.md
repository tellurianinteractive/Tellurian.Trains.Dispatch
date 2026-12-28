# Release Notes

## Release 5.7.0
Released 2026-12-28

- **Stations with their actual tracks** in the train overview: when the plan is made from a layout drawing, a station is drawn with its
  points, crossings and slips as they are joined there, instead of as straight tracks. The way between the station track and the
  line is green for a train that is cleared over it. It takes a plan saved by Timetable Planner 1.15.0 or later, and that all scheduled
  tracks of the station are linked to the drawn ones in Module Draw; other stations have straight tracks as before.
- **A warning when a track doesn't lead to the line:** where the drawing shows that a train can't get between a station track and
  its line without turning back, the track is marked with ⚠ among the tracks to choose from, and the station's page tells when a train has such a track. It can
  be chosen all the same.
- The web service tells of such tracks (`isUnreachable` in the tracks a train can be given).

## Release 5.6.0
Released 2026-12-22

- **Departure without request:** two stations with double track between them can agree that trains depart without being requested
  and accepted. Either station proposes it on its page, and either can revoke it. One train at a time still has each track, and
  a train on the other track is still requested. It is off unless turned on with `Dispatching:AllowDepartureWithoutRequest` in `appsettings.json`.
- The web service has the agreements (`lineAgreements`) with their links, and tells of changes (`LineAgreementChanged`).

## Release 5.5.0
Released 2026-12-20

- **A client needs to know only the server's address:** the root of the web service, such as `http://localhost/`, gives the links to
  the rest. In a browser it is the dispatcher pages, as before.
- The guide for writing a client (`Clients`) is rewritten in plain English. It now also explains the concepts,
  and how to install and start the server.

## Release 5.4.0
Released 2026-12-19

- **One train at a time has each track of the line.** A train can no longer be requested for a track that another train is
  requested or accepted for, or is on, as far as to the first signal a dispatcher controls; the station's page tells which
  train has it. On double track, a train whose own track is taken can be requested on the other one (**Request left track**).
- A **Train overview** shows where every active train is: at a place, or on the line between two places where dispatchers
  mark it. A train is shown from when it is manned until 10 fast clock minutes after its final arrival
  (`TrainOverview:MinutesShownAfterArrival`).
- The overview is a diagram of the tracks in the style of EBICOS 900: stations are boxes with their scheduled tracks, track is green
  when it is cleared for a train and red where a train is, with the number of the train in the same colour, and each train has its number, an arrow the way it goes, and the minutes it is
  ahead of schedule (`+`, red) or behind it (`−`, yellow), or `±0` (green); from an hour, in hours and minutes (`−1:05`). The station pages and the train register use the
  same signs: until now, `+` was late there. One or several timetable stretches can be chosen to see only them and their trains. The
  whole diagram is seen in the window, and can be enlarged. Pointing at a train tells its operator, its whole identity and
  its destination.
- Beyond the last place a dispatcher marks, as on a branch to an industrial area, a train is shown running as scheduled, as
  late as it was last marked; likewise on its way to the first such place.
- **Night trains run in the right night.** In operation over midnight, the trains of day 2 before the start of day 1 (such as
  05:00) run in the night between day 1 and 2. Until now they came a day late, and a train on its way at 05:00 was split.
- **Change a train's track** on the station's page: the track is a choice among the station's tracks, until the train has arrived
  or departed. A changed arrival also changes the departure, unless that has been changed on its own, as after shunting. The
  changes are in the train register.
- **Write your own client:** the folder `Clients` has a guide, for programmers and AI assistants, the description of the web
  service (OpenAPI) and a working example. A running server gives its description at `/openapi/v1.json`.
- The web service links to each station's page (`display`) and to the tracks a train can be given, and tells of changed tracks
  (`TrackChanged`).
- The `displayName` of an action in the web service is in the language of the station whose dispatcher does it, worded as on the
  station's page; it was always in English. The `name` is the same in every language, as before.
- The language of the overview and the start page is chosen with flags, as in the Yard Controller, and kept for the browser.
- The style is a package of its own, **Tellurian.Trains.Dispatch.Diagrams**, for the diagrams of
  `Tellurian.Trains.Models.Diagrams`.
- The library tells which track each train uses (`broker.TrackUsesAt`), occupied or cleared for it.
- A **simulator** (`"Clock": { "Source": "Simulator" }`) dispatches by itself, to try out the station pages and the
  overview: the clock runs at `Simulator:Speed` times real time (10 by default), and a simulated dispatcher at each
  station mans, requests, accepts, departs, passes signals and marks arrivals as the timetable says, keeping trains apart
  on the line. Some trains are late at random (`Simulator:DelayChance`, `Simulator:MaxDelayMinutes`), and stations
  can be left to people (`Simulator:StationsLeftToPeople`). Passenger trains are never early; freight trains may start
  early (`Simulator:FreightEarlyChance`, `Simulator:FreightMaxEarlyMinutes`) and keep as early. A train takes at
  least two minutes at a station where it stops for passengers (`Simulator:MinimumMinutesForPassengers`), and otherwise
  one, also when it only passes (`Simulator:MinimumMinutesAtStation`).
- The simulated dispatchers request a train only when no other has the line track, and give it a free station track when its own
  is taken, or let it wait. Two trains share a station track only when it is long enough (`Simulator:MetresForTwoTrains`).
- A change of a train's track can be entered in the train register (`IBroker.ChangeTrackAsync`, `TrackChangedEntry`).
- After a restart, the manual and simulator clocks continue from the latest time in the train register, not from the
  start of the day, so trains are not shown where they were before what has been done.
- A train knows whether it is a freight train (`Train.IsFreight`), from its category in the timetable.

## Release 5.3.0
Released 2026-12-10

- Lines worked by a train controller, as set in the Timetable Planner (Zugleitbetrieb): between two locations the
  controller works, the driver phones, and the controller only gives the go (**May depart**) and marks the train as
  arrived. A train running straight through a location is reported in one call: the go onward also marks its arrival.
- At the junction where the controller's line begins, the station's dispatcher and the controller agree as two
  dispatchers.
- The controller marks a train as manned where its driver duty starts at one of the controller's locations.
- A train controller at a desk of its own has a page of its own among the dispatchers; one sitting at a manned
  station works from that station's page.

## Release 5.2.0
Released 2026-12-09

- Each station has a train register: what was done with its trains, and when by the clock, the latest first. It is
  linked from the station's page.
- A late train shows how many minutes late it is under its time: as it departed or arrived, or as expected now.
- The server keeps the dispatch state when it is restarted: the train register is recorded as dispatching goes on, each
  action before it is done, and replayed when the server starts again. Loading a new plan starts from scratch.
- Two dispatchers acting on the same train at the same moment can no longer both have their action done.

## Release 5.1.0
Released 2026-12-09

- Stations without a tablet can be dispatched by phone: tick **By phone** for the station on the start page, and the
  dispatchers at the other end of its lines do its part in the app after a call. Only one train at a time is let onto
  a line to such a station.
- The clock's time is given with a session, a weekday or no day; a weekday is turned into the session with the
  timetable's start day.
- The server app can be downloaded from the GitHub release, ready to run without installing .NET: for Windows 64-bit,
  Linux 64-bit, and Raspberry Pi with a 32-bit or 64-bit OS.
