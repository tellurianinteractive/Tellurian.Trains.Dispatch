# Tellurian.Trains.Dispatch.Server

A .NET 11 Minimal API for train dispatching on model railways. Provides REST endpoints for dispatcher operations and Server-Sent Events (SSE) for real-time updates,
and serves the dispatcher GUI.

## Dispatcher GUI

The server serves the dispatcher GUI (`Tellurian.Trains.Dispatch.Client`, Blazor WebAssembly) at its root, by default on port 80:
open `http://<the server's address>/` in a browser on any tablet or computer on the layout's network.

- The start page lists the stations that have a dispatcher. Select the station you work. A station without a tablet
  is ticked **By phone**: the dispatchers at the other end of its lines then do its part, after a call (see
  [Stations dispatched by phone](../README.md#stations-dispatched-by-phone)), and its trains say "by phone" under where they come from or run to.
- When there is no timetable, the start page asks for it instead: upload the plan file saved by the Timetable Planner,
  and give the clock's server address and name. The plan is converted to a database and loaded at once, without a
  restart, and the page then lists the stations (see [Setup](#setup)). There is no timetable when no data source is
  configured, or when the configured database is missing or cannot be read.
- The pages are in the station's language, or in the browser's default language when the station has none (and on
  pages without a station); English otherwise. The server words every page and sends the texts in that language only.
- The station page shows the station's arrivals (↓) and departures (↑) with the actions the dispatcher can take, in one of three views:
  - **Combined list**: the arrivals and departures shown, together in one list.
  - **By direction**: one list per line out of the station. Trains to different dispatchers over a shared stretch, such as from A to B and to C
    through a junction, are in the same direction; the heading names the place next to the station and the stations the line leads to.
  - **By neighbouring station**: one list per dispatcher at the other end (or the place itself, where that end has no dispatcher, such as a branch).
- The clock shows the day (session) and time: on a green background while it runs, on a red background when it does not.
- Each list (pane) shows the delayed trains, marked, and the trains ahead, as the API decides from the clock's day and
  time: 10 by default, or 20, 30 or all, chosen in **Trains ahead** on the station page (kept in the address,
  `?trains=20`). Arrivals and departures are counted together, in each pane: Combined list shows 10 ahead in total,
  By direction 10 in each direction, By neighbouring station 10 for each neighbour.
- The panes per direction or neighbour are laid out as the layout is seen, from the sides of the station the lines
  leave from (the track stretches' exit sides in the plan): left lines first, then up and down, then right lines; on
  a side the nearest neighbour is next to the station. A drop-down flips the order for a dispatcher who sees the
  layout from the other side, e.g. "Nättelund – Sura by/Rise" or "Rise/Sura by – Nättelund" (kept in the address,
  `?order=flipped`). Where the plan has no sides, the panes are ordered by name.
  When the clock has no weekday but trains run on different days, the page shows that as an error instead of trains.
- The page updates by itself when any dispatcher acts: the GUI is a client of this API and its events, like any external system.
- Each station is shown in its own language: the first language of the country the station lies in, as the plan
  states it (for Värnamo: Danish, Swedish and Norwegian stations), or the plan's default language. The supported
  languages are en, de, nb, sv and da; the start page uses the browser's.
- A departure shows the train's final destination, an arrival where the train started, with the station it runs to
  or comes from next in small text under it ("till Nättelund, via Rotebro"; "från Göransberg, via Gårdsjö"). Where it
  is cleared with a dispatcher other than the next station, that is shown too ("till Tremetsrud, klareras med
  Spiten"), and a train that does not come to or leave the station itself shows where it ends or starts there
  ("från Rise, till Tremetsrud"). A train the station's dispatcher clears alone at both ends, such as Fullerup to
  Industri syd, is shown as cleared internally ("klareras internt").
- The action buttons are icons (Font Awesome Free 5, copied from the Module Registry), with the action's text as
  tooltip and for screen readers. The button for manning a train also shows the train's driver duty, the duty to call
  when the driver is missing ("Bemannat: förartjänst 48").
- The GUI is made for tablets and laptops in landscape. Up to three lists fit side by side down to an iPad mini
  (1133 px); a narrow list shows each train in three short lines, with the buttons at the right. The state and the
  buttons have fixed widths, so that the buttons stay in place when a train changes state.

The GUI follows the API's hrefs and uses no reflection: it is trimmed and AOT-compiled when published (Release),
which requires the `wasm-tools` workload (`dotnet workload install wasm-tools`).

> **Writing a client?** Start with the folder [Clients](../Clients): the guide, the exact description of every address and field
> (`openapi.json`, also given by the server at `/openapi/v1.json`), and a working example.

## Design Philosophy

### HATEOAS (Hypermedia as the Engine of Application State)

This API follows HATEOAS principles. Clients discover available actions through hyperlinks in responses rather than constructing URLs themselves. Each response contains `href` links that clients follow to perform actions.

Benefits:
- **Decoupled clients** - URL structure can change without breaking clients
- **Self-documenting** - Responses tell clients what they can do next
- **Reduced client logic** - No URL templating or construction needed

Example response:
```json
{
  "id": 1,
  "train": "SJ IC 456",
  "actions": [
    { "name": "request", "displayName": "Request", "href": "/api/v1/train-sections/1/actions/request" },
    { "name": "depart", "displayName": "Departed", "href": "/api/v1/train-sections/1/actions/depart" }
  ]
}
```

### Server-Sent Events (SSE)

Real-time updates are delivered via SSE rather than WebSockets or polling. SSE provides:
- **Simplicity** - Standard HTTP, works through proxies and firewalls
- **Automatic reconnection** - Built into the browser EventSource API
- **Efficient** - Server pushes only when state changes occur
- **Filtering** - Subscribe to events for a specific dispatcher

## Endpoints

### Start
```
GET /
```

Returns the links a client starts from (`stations`, `trainOverview`, `events`, `texts`, `setup`, `description`), so it needs to know
only the server's address. A request that accepts `text/html`, as a browser's does, gets the dispatcher GUI instead.

### Dispatchers

#### List the stations that have a dispatcher
```
GET /api/v1/dispatchers
```

Returns the stations that have a dispatcher, by name, with links to their detailed views.

**Response:** `200 OK`
```json
[
  {
    "id": 1,
    "signature": "A",
    "stationName": "Ankeborg",
    "href": "/api/v1/dispatchers/1",
    "isDispatchedByPhone": false,
    "byPhone": "/api/v1/dispatchers/1/by-phone"
  }
]
```

#### Set a station to be dispatched by phone
```
POST /api/v1/dispatchers/{id}/by-phone
DELETE /api/v1/dispatchers/{id}/by-phone
```
`POST` sets the station to be dispatched by phone, having no tablet; `DELETE` sets it back to its tablet. Follow the
`byPhone` link of the station. It is kept on a restart, and a `DispatcherChanged` event tells every client.

**Response:** `200 OK` with the station as listed; `404 Not Found` if the dispatcher does not exist.

#### Agree on departure without request
```
POST /api/v1/dispatchers/{id}/lines/{neighbourId}/without-request/{action}
```
`propose`, `accept`, `reject` or `revoke` that trains depart without a request on the double track line to a neighbour (see
[Departure without request](../README.md#departure-without-request)). Follow the links in `lineAgreements` of the dispatcher or its page, which
has what can be done now. It is empty unless `Dispatching:AllowDepartureWithoutRequest` is true.

#### Get dispatcher details
```
GET /api/v1/dispatchers/{id}
GET /api/v1/dispatchers/{id}?max={count|all}&per={station|direction|neighbour}
```

Returns a dispatcher with its arrivals and departures at the current moment of operation, in time order, and the
actions the dispatcher can take on each train section. The moment is the clock's operating day (session) and time:
- each list has **every delayed train** (scheduled before now and still to be dispatched, whatever its day) and the
  **trains ahead**: `max` of them, a number (1 or more) or `all`, by default 10, in each pane, arrivals and departures
  counted together in the order of their time at the station. `per` says what a pane is: the whole `station`
  (default), each `direction`, or each `neighbour`, as the lists of the GUI's views (`400 Bad Request` for other values).
  The trains ahead continue into the next operating day, so
  operation can go on around the clock;
- the clock's day changes at midnight, and operation goes on around the clock from the schedule's start time on day 1: at
  02:00 on the clock's day 2, the trains of day 2 scheduled then run, after the last ones of day 1. A clock's weekday is the session counted from the
  timetable's start day: with Monday as the start day, Tuesday is operating day 2;
- `sides` (with `per` direction or neighbour) gives the panes laid out from left to right by the side of the station
  their lines leave from (`Left`, `Up`, `Down`, `Right`, last `Unknown`), each side's panes nearest to the station
  first on the right and last on the left;
- `clock` gives the clock the lists are for: its `operatingDay` (the clock's session, 0 when it gives weekdays or no
  days), `weekday` (Monday to Sunday, null when it counts sessions or has no days), `time` (HH:mm, null when
  not known), `state` (NotStarted, Running, Stopped, Paused, Break or Completed) and `isRunning`;
- `problem` is set when the lists could not be decided from the clock:
  - `OperatingDayUnknown` - the clock has no weekday (days are not used), but not all trains run every session or
    day. The lists are empty; set the clock's start weekday. When every train runs every session, no day is needed.
  - `ClockTimeUnknown` - the clock's time is not known. The lists hold the first trains (`max` in each pane) and none is delayed.

A train section is listed also when the dispatcher has no action for it yet.

A running train that has not yet departed in a section has `departedFrom`, the place it last departed from; the GUI
shows it instead of the train state ("Afgået fra Skovborg").

In a dispatcher's lists, each train section also has, seen from the dispatcher's station:
- `neighbour` - the station of the dispatcher at the other end, who the train is cleared with, or the place the train runs
  to or comes from where that end has no dispatcher. A train from Rise to Tremetsrud, along the line to Spiten, has
  `toPlace` Tremetsrud and `neighbour` Spiten;
- `direction` - the place next to the station on the line out of it; trains to different dispatchers over a shared stretch have the same direction;
- `isDelayed` - true when the train is delayed;
- `sequence` - the order among all the dispatcher's arrivals and departures, by scheduled time at the station.

A pass action also has a `target`: the name of the signal-controlled place the train passes.

**Response:** `200 OK`
```json
{
  "id": 1,
  "signature": "A",
  "stationName": "Ankeborg",
  "preferredLanguage": "sv",
  "self": "/api/v1/dispatchers/1",
  "events": "/api/v1/events?dispatcherId=1",
  "clock": { "operatingDay": 2, "weekday": null, "time": "07:43", "state": "Running", "isRunning": true },
  "arrivals": [...],
  "departures": [
    {
      "id": 42,
      "train": "SJ IC 456",
      "operatingDay": 1,
      "kind": "Normal",
      "trainState": "Running",
      "state": "Accepted",
      "from": "A",
      "to": "B",
      "driverDuty": "21",
      "trainOrigin": { "signature": "A", "name": "Ahlby", "hasDispatcher": true },
      "trainDestination": { "signature": "C", "name": "Cedertorp", "hasDispatcher": true },
      "fromPlace": { "signature": "A", "name": "Ahlby", "hasDispatcher": true },
      "toPlace": { "signature": "B", "name": "Bergby", "hasDispatcher": true },
      "departureTrack": "2",
      "arrivalTrack": "1",
      "scheduledDeparture": "08:15",
      "scheduledArrival": "08:32",
      "currentTrackStretch": 0,
      "totalTrackStretches": 3,
      "neighbour": { "signature": "B", "name": "Bergby", "hasDispatcher": true },
      "direction": { "signature": "J", "name": "Junction J", "hasDispatcher": false },
      "sequence": 3,
      "actions": [
        { "name": "depart", "displayName": "Avgått", "href": "/api/v1/train-sections/42/actions/depart" }
      ]
    }
  ]
}
```

**Response:** `404 Not Found` if dispatcher does not exist.

#### Get a station's page
```
GET /api/v1/dispatchers/{id}/display?view=neighbour&max=10&order=flipped
```
The station's page as the dispatcher GUI shows it (`StationDisplayData`), laid out and worded by the server in the
station's language, or the browser's (`Accept-Language`) when the station has none: the lists of the view (`all`,
`direction` or `neighbour`) with their headings, and for each train its time, train, where it comes from or runs to
with the small texts under it ("via Rise", "klareras med Spiten", "klareras internt"), track, state in words ("Ej
bemannad", "Afgået fra Skovborg") and buttons with their texts and the action to take. Each row also carries whether it
is an arrival or departure, whether it is delayed and the raw states, for the GUI's own styling; icons and styling are
the GUI's. `order=flipped` lays the lists out from the other side; `paneOrders` gives the choices.

**Response:** `400 Bad Request` for an unknown view or max; `404 Not Found` if the dispatcher does not exist.

### Texts
```
GET /api/v1/texts
GET /api/v1/dispatchers/{id}/texts
```
The GUI's texts by their keys (`TextsData`), in one language: the browser's (`Accept-Language`), or for a station its
language, and the browser's when it has none. British English when none of them has texts.

### Train Section Actions

#### Execute action
```
POST /api/v1/train-sections/{id}/actions/{action}
```

Executes a dispatch or train action. Available actions depend on current state.

**Actions:**
| Action | Description |
|--------|-------------|
| `request` | Request permission to depart |
| `requestothertrack` | Request the other track of double track, when the ordinary one is taken |
| `accept` | Accept departure request |
| `reject` | Reject departure request |
| `revoke` | Revoke accepted permission |
| `depart` | Mark train as departed |
| `arrive` | Mark train as arrived |
| `assigndriver` | Assign driver/crew to train |
| `start` | Start train journey |
| `cancel` | Cancel train before running |
| `abort` | Cancel the train from here, while it runs |
| `complete` | Complete train journey |
| `clear` | Clear a canceled train from the line |
| `undotrainstate` | Undo manning or canceling the train |

**Response:** `200 OK`
```json
{
  "success": true,
  "trainSection": { ... }
}
```

**Response:** `400 Bad Request` if action is not available.
**Response:** `404 Not Found` if train section does not exist.

#### Execute pass action
```
POST /api/v1/train-sections/{id}/actions/pass/{controlPointIndex}
```

Marks a train as having passed a signal-controlled place (block signal) along the route.

**Response:** `200 OK`
```json
{
  "success": true,
  "trainSection": { ... }
}
```

#### Change a train's track
```
POST /api/v1/train-sections/{id}/tracks/arrival/{track}
POST /api/v1/train-sections/{id}/tracks/departure/{track}
```

Gives a train another track at the station, until it has arrived or departed there. The tracks to choose, each with its link, are
in a dispatcher's lists (`arrivalTracks`, `departureTracks`) and on the station's page (`tracks`). A changed arrival also changes
the departure, unless that has been changed on its own. The responses are as for an action.

### Setup

#### Get the setup
```
GET /api/v1/setup
```

```json
{ "isPlanLoaded": false, "canLoadPlan": true, "planName": null, "clockServerUrl": null, "clockName": null }
```

`canLoadPlan` is true only when there is no timetable: no data source is configured, or the configured database
(Database or Json source) is missing, without a plan file to import, or cannot be read.

#### Load a plan file
```
POST /api/v1/setup
Content-Type: multipart/form-data
```

| Form field | Description |
|------------|-------------|
| `planFile` | A plan file saved by the Timetable Planner. |
| `clockServerUrl` | The web address of the clock's server, e.g. `https://fastclock.azurewebsites.net`. |
| `clockName` | The name of the clock on its server. |

The plan is imported into a SQLite database and dispatched from at once: the configured database (the Database
source's `FilePath`, or the Json source's database; without a source, `DataProvider:Database:FilePath` when it is set),
or else one named after the plan in the setup folder. The next start loads it from there. A database that could not be read is kept under
another name (`<database>.unreadable-<time>`), not overwritten. The clock (and, without a data source, the plan) is
kept in `setup.json` in the setup folder, so the next start uses it.

**Response:** `200 OK` with `{ "success": true, "setup": {...} }`; `400 Bad Request` with the reason in `error` when
the file is not a plan file or a field is missing or wrong; `409 Conflict` when a timetable is already loaded.

### Events (SSE)

#### Subscribe to events
```
GET /api/v1/events
GET /api/v1/events?dispatcherId={id}
```

Opens a Server-Sent Events stream. Optionally filter events by dispatcher ID.

**Content-Type:** `text/event-stream`

**Usage with JavaScript:**
```javascript
const events = new EventSource('/api/v1/events?dispatcherId=1');

events.onmessage = (e) => {
  const event = JSON.parse(e.data);
  console.log(event.eventType, event.train);
};
```

## SSE Event Types

### ClockChanged
Sent to every dispatcher when the clock's time or state changes, since which trains are delayed and ahead follows the time.

```json
{
  "eventType": "ClockChanged",
  "clock": { "operatingDay": 2, "weekday": null, "time": "07:43", "state": "Running", "isRunning": true },
  "affectedDispatcherIds": []
}
```

An event with no affected dispatchers is for all of them.

### DispatcherChanged
Sent to every dispatcher when a station is set to be dispatched by phone, or with its tablet again, since who does
what on the lines to it follows.

```json
{
  "eventType": "DispatcherChanged",
  "dispatcherId": 3,
  "isDispatchedByPhone": true,
  "affectedDispatcherIds": []
}
```

### LineAgreementChanged
Sent to the dispatchers at both ends of a double track line when one of them proposes, accepts, rejects or revokes that trains
depart without a request.

```json
{
  "eventType": "LineAgreementChanged",
  "action": "Accept",
  "dispatcherId": 3,
  "neighbourId": 1,
  "isAgreed": true,
  "affectedDispatcherIds": [3, 1]
}
```

### connected
Sent as soon as a client subscribes, with no data, so that the client knows the stream is open:
the response is not sent before the first event. A browser's `EventSource` does not raise `onmessage` for it.

### DispatchStateChanged
Fired when dispatch state changes (request, accept, depart, arrive, etc.).

```json
{
  "eventType": "DispatchStateChanged",
  "timestamp": "2024-01-15T10:30:00Z",
  "trainSectionId": 42,
  "train": "SJ IC 456",
  "action": "Depart",
  "affectedDispatcherIds": [1, 2],
  "previousState": "Unknown",
  "newState": "Departed"
}
```

`previousState` is not known for these, and always `Unknown`.

### TrainStateChanged
Fired when train operational state changes (manned, running, canceled, etc.).

```json
{
  "eventType": "TrainStateChanged",
  "timestamp": "2024-01-15T10:25:00Z",
  "trainSectionId": 42,
  "train": "SJ IC 456",
  "action": "AssignDriver",
  "affectedDispatcherIds": [1, 2],
  "previousState": "Planned",
  "newState": "Manned"
}
```

### TrackChanged
Fired when a train is given another track at a station.

```json
{
  "eventType": "TrackChanged",
  "timestamp": "2024-01-15T10:20:00Z",
  "trainSectionId": 42,
  "train": "SJ IC 456",
  "action": "ChangeTrack",
  "affectedDispatcherIds": [1, 2],
  "isDeparture": false,
  "track": "3"
}
```

### ControlPointPassed
Fired when a train passes a signal-controlled place (block signal).

```json
{
  "eventType": "ControlPointPassed",
  "timestamp": "2024-01-15T10:35:00Z",
  "trainSectionId": 42,
  "train": "SJ IC 456",
  "action": "Pass",
  "affectedDispatcherIds": [1, 2, 3],
  "controlPointName": "Signal 42A",
  "newTrackStretchIndex": 2
}
```

## Configuration

Configure the API in `appsettings.json`:

```json
{
  "DataProvider": {
    "Source": "Xpln",
    "Xpln": {
      "FilePath": "Data/schedule.ods"
    },
    "Json": {
      "FilePath": "C:/Schedules/Värnamo Moduldagar.json"
    },
    "Database": {
      "ConnectionString": "Data Source=schedule.db",
      "ScheduleName": "MySchedule"
    }
  }
}
```

### Dispatching

| Setting | Default | |
|---|---|---|
| `Dispatching:AllowDepartureWithoutRequest` | `false` | Whether stations with double track between them may agree that trains depart without a request, see [Departure without request](../README.md#departure-without-request) |

It is read when the server starts. When it is turned off, agreements no longer apply after the restart, and trains that have departed are
still on the line; when it is turned on again, agreements that were not revoked apply again.

### Clock

Train Dispatch does not fetch the time, and has no HTTP endpoint for it: the time is pushed in the server to the
injected `ITime` service, which `IClock` reads. Any source of time can push to it: the Tellurian Fastclock, the
manual clock, or a test driving dispatching. `Clock:Source` chooses the source; without one, time comes only from
what is pushed to `ITime`. Each new time or state is published to the dispatchers as a `ClockChanged` event, so their
lists follow the time. Until a time is pushed, the time is not known.

#### Tellurian Fastclock

```json
"Clock": { "Source": "Fastclock", "ServerUrl": "https://fastclock.azurewebsites.net", "Name": "Demo" }
```

The server follows the clock's event stream (`GET /api/clocks/{name}/events`) with `ClockEventsFollower` from the
`Tellurian.Trains.MeetingApp.Contracts` package, and pushes its game time and state. A game time has the clock's
session number or its weekday, or neither when the clock uses no days, and is pushed as it is. Only game (fast) time
is pushed: real time, which a realtime clock or a paused clock shows, never is.
`ServerUrl` and `Name` are optional: without them, the clock given on the start page (kept in `setup.json`) is
followed, and a plan loaded there switches to its clock. When the clock cannot be reached, or misses its heartbeats,
the time becomes unknown and the follower connects again, waiting longer after each failure (5 seconds up to 2 minutes). `Fastclock` is the source in
`appsettings.json`.

#### Manual clock

For trying out the GUI without a real clock, a clock stepped by hand is turned on with:

```json
"Clock": { "Source": "Manual" }
```

It is on in `appsettings.Development.json`, so `dotnet run` uses it. It starts, stopped, at the plan's first session
and start time (again after a plan is uploaded), and is stepped with keys in the console the server runs in:

| Key | Step |
|-----|------|
| → / ← (or + / −) | One minute forward / back |
| ↑ / ↓ | Ten minutes forward / back |
| PageUp / PageDown | One hour forward / back |
| N | The start of the next session |
| Space | Start / stop (green / red clock in the GUI) |
| R | Back to the start of the first session |
| H | Show the keys |

Each step is logged in the console (`Manual clock: day 1 05:10 Running`) and shown in the GUI at once. Like a real
clock, its session changes at midnight.

### Data Provider

**Supported sources:**
- `Xpln` - Load from XPLN spreadsheet files (.ods)
- `Json` - A plan file saved by the Timetable Planner, imported into a SQLite database the server runs from
- `Database` - Run from a SQLite database holding a complete schedule imported from the Timetable Planner

All data providers use the `Tellurian.Trains.Models` packages.

#### XPLN Provider
```json
"DataProvider": {
  "Source": "Xpln",
  "Xpln": { "FilePath": "Data/schedule.ods" }
}
```

XPLN files have no operating companies, so trains imported from them have none and are shown with `??` as company signature.

#### JSON Provider
```json
"DataProvider": {
  "Source": "Json",
  "Json": {
    "FilePath": "C:/Schedules/Värnamo Moduldagar.json",
    "DatabaseFilePath": ""
  }
}
```

| Setting | Description |
|---------|-------------|
| `FilePath` | A plan file saved by the Timetable Planner. |
| `DatabaseFilePath` | Optional. The SQLite database the plan file is imported into and the server runs from; defaults to `Data/<plan file name>.db`. |

At startup the plan file is imported into the database when the database does not exist or the plan file is newer,
replacing the plan in the database; otherwise the server runs from the database as it is. Relative paths are
relative to the content root.

#### Database Provider
```json
"DataProvider": {
  "Source": "Database",
  "Database": {
    "FilePath": "Data/schedule.db",
    "PlanName": "",
    "ImportFilePath": "C:/Schedules/Värnamo Moduldagar.json"
  }
}
```

| Setting | Description |
|---------|-------------|
| `FilePath` | The SQLite database file. Relative paths are relative to the content root. |
| `PlanName` | Optional. The plan to use; empty to use the only plan in the database. |
| `ImportFilePath` | Optional. A plan file saved by the Timetable Planner. It is imported at startup when the database does not exist or the plan file is newer than the database, replacing the plan in the database. |

A plan file can also be imported from the command line, without starting the server:

```bash
dotnet run --project Tellurian.Trains.Dispatch.Server -- import "Värnamo Moduldagar.json" [Data/schedule.db]
```

The database file defaults to `DataProvider:Database:FilePath`.

If no `Source` is configured, the timetable is loaded on the start page (see [Setup](#setup)). It is kept in the
database `DataProvider:Database:FilePath` when that is set, otherwise in one named after the plan in the setup folder,
`Setup:Folder` (default `Data`, relative to the content root), where `setup.json` is kept too.

## Running the Server

### Downloads
Each release on GitHub (Releases, `v<version>`) has the server, with the dispatcher GUI, ready to run without
installing .NET:

| Download | For |
|---|---|
| `TrainDispatch-<version>-win-x64.zip` | Windows 64-bit |
| `TrainDispatch-<version>-linux-x64.zip` | Linux 64-bit PCs |
| `TrainDispatch-<version>-linux-arm.zip` | Raspberry Pi with a 32-bit OS (Pi 2 and later) |
| `TrainDispatch-<version>-linux-arm64.zip` | Raspberry Pi with a 64-bit OS (Pi 3 and later) |

Unzip it to a folder of its own and start `Tellurian.Trains.Dispatch.Server` (`.exe` on Windows) **from that folder**:
the server finds the GUI (`wwwroot`), `appsettings.json` and its `Data` folder in the folder it is started from. On
Linux, a port below 1024 such as 80 needs the right to bind it, for example
`sudo setcap cap_net_bind_service=+ep Tellurian.Trains.Dispatch.Server`, or another port (see below). Then open
`http://<the computer's address>/` and load the plan file on the start page.

The release workflow (`.github/workflows/release.yml`) makes them when `<Version>` in `Directory.Build.props` is not
released yet, with the version's section of `RELEASENOTES.md` as the release notes.

### From the source

```bash
dotnet run --project Tellurian.Trains.Dispatch.Server
```

The server listens on port 80 on all network interfaces, set in `appsettings.json`:

```json
"Kestrel": {
  "Endpoints": {
    "Http": { "Url": "http://0.0.0.0:80" }
  }
}
```

Port 80 must be free: on Windows, IIS (the World Wide Web Publishing Service) or another HTTP.sys user may hold it.
To use another port, change the setting or override it, e.g. `Kestrel__Endpoints__Http__Url=http://0.0.0.0:5080`.

To publish the server with the AOT-compiled GUI:

```bash
dotnet publish Tellurian.Trains.Dispatch.Server -c Release -o publish
```

### Health Check
```
GET /health
```

Returns `{ "status": "healthy" }` when the API is running.
