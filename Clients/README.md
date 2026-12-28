# Write your own client

A client shows a station's trains to its dispatcher, and lets the dispatcher act on them.
It can be a web page, an app, or a panel with real buttons.

1. [Overview](#overview)
2. [Concepts](#concepts)
3. [Install and start the server](#install-and-start-the-server)
4. [Try the example](#try-the-example)
5. [Build a client](#build-a-client)
6. [Reference](#reference)

## Overview

The client talks to the Train Dispatch server over HTTP, with JSON. There is no sign-in.

```
Client                                  Server
  | -- GET the server's address --------> |   links to start from
  | -- GET the stations ----------------> |
  | -- GET one station's page ----------> |   trains, texts and buttons
  | -- listen for events ---------------> |
  | <----------- "something changed" ---- |
  | -- GET the page again --------------> |
  | -- POST a button's action ----------> |
```

The server knows the dispatching rules and the state of every train. The client has three rules:

- **Follow the links.** You only need to know the server's address. All other addresses are in the answers.
- **Show only the buttons you get.** An action that is not in the answer is not allowed now.
- **Reload after every change.** Don't update the trains yourself.

This folder has:

| File | Content |
|---|---|
| `README.md` | This guide |
| [`example.html`](example.html) | A working client in one file |
| [`openapi.json`](openapi.json) | All addresses and fields (OpenAPI 3.1). A running server has it at `/openapi/v1.json` |

If you use an AI assistant, give it all three files.

## Concepts

| Word | Meaning |
|---|---|
| **Plan** | The timetable and the track layout, made in the Timetable Planner and saved as a file. The server loads it |
| **Station** | A place with a dispatcher. Each station has its own page |
| **Dispatcher** | The person who lets trains in and out of a station. This is the user of your client |
| **Train** | A train in the timetable, such as *SJ RE530*. It needs a driver before it can run |
| **Train section** | One train's run from one place to the next. A train that passes several stations has several sections, one after the other |
| **Action** | Something a dispatcher does with a train section, such as *accept* or *depart* |
| **Track** | The track a train uses at a station |
| **Signal** | Some lines have signals between the stations. A dispatcher marks when a train has passed one |
| **Clock** | The model railway's own time. It runs faster than real time, and can be stopped |
| **Session** | One operating day in the timetable |

### How a train is dispatched

Two dispatchers work together to run a train from station A to station B:

| Step | Who | Action | State of the train section |
|---|---|---|---|
| 1 | A | `request`: may I send the train? | `Requested` |
| 2 | B | `accept`: yes | `Accepted` |
| 3 | A | `depart`: the train has left | `Departed` |
| 4 | B | `arrive`: the train is here | `Arrived` |

At the train's first station, the dispatcher first marks that the train has its driver (`assigndriver`).

### Special cases

The server handles these. Your client shows the buttons it gets, as for any other train.

- **By phone:** a station without a screen is dispatched by phone. The dispatcher at the next station does its actions too.
  [More about this](../README.md#stations-dispatched-by-phone)
- **Without a request:** if the meeting allows it, two stations with double track between them can agree to skip steps 1 and 2.
  The dispatcher at A then gets `depart` directly, when the track is free.
  [More about this](../README.md#departure-without-request)
- **Train controller:** one person who directs all trains on a line of places without dispatchers. The drivers phone them.
  [More about this](../README.md#lines-worked-by-a-train-controller)

## Install and start the server

The server is a command line program. It has no window of its own: you start it in a terminal, and use it from a web browser.
You don't need to install .NET or anything else.

1. Download the file for your computer from the [releases](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases):

   | Computer | File |
   |---|---|
   | Windows | `TrainDispatch-<version>-win-x64.zip` |
   | Linux | `TrainDispatch-<version>-linux-x64.zip` |
   | Raspberry Pi, 64-bit | `TrainDispatch-<version>-linux-arm64.zip` |
   | Raspberry Pi, 32-bit | `TrainDispatch-<version>-linux-arm.zip` |

2. Unzip it to a new folder.
3. Open a terminal **in that folder**, and start the server with the simulator. The simulator runs the clock and
   all stations except yours, so you can test alone.

   Windows (PowerShell):
   ```powershell
   .\Tellurian.Trains.Dispatch.Server.exe --Clock:Source=Simulator --Simulator:StationsLeftToPeople:0=Gårdsjö
   ```
   Linux:
   ```bash
   ./Tellurian.Trains.Dispatch.Server --Clock:Source=Simulator --Simulator:StationsLeftToPeople:0=Gårdsjö
   ```
4. Wait for the line `Now listening on: http://0.0.0.0:80`. The server is now running on port 80.
5. Open `http://localhost` in a browser. The first time, the page asks for a plan:
   - **Plan file:** use your own, or download this
     [test plan](../Tellurian.Trains.Dispatch.Data.Tests/TestData/Varnamo-Moduldagar.json), which has the station Gårdsjö.
   - **Clock server address** and **Clock name:** must be filled in, but the simulator does not use them.
     Write `https://fastclock.azurewebsites.net` and `Demo`.
6. The page now shows the stations. Keep the terminal open while you use the server. Press Ctrl+C in it to stop the server.

From another computer or tablet on the same network, use the server computer's address instead of `localhost`.

**If port 80 is taken or not allowed,** add `--Kestrel:Endpoints:Http:Url=http://0.0.0.0:5080` to the command, and use
`http://localhost:5080`. On Linux, port 80 needs a special right.

More: [all settings](../Tellurian.Trains.Dispatch.Server/README.md#configuration),
[the simulator](../README.md#simulator), and [running the server](../Tellurian.Trains.Dispatch.Server/README.md#running-the-server).

## Try the example

1. Download [`example.html`](example.html), and open it in a browser.
2. Enter the server's address, such as `http://localhost`, and press **Connect**.
3. Choose your station, such as Gårdsjö. You see its trains, with buttons for what you can do.

## Build a client

### 1. Get the stations

`GET` the server's address, such as `http://localhost/`. The answer has the links to start from:

```json
{ "stations": "/api/v1/dispatchers", "trainOverview": "/api/v1/trains/overview", "events": "/api/v1/events",
  "texts": "/api/v1/texts", "setup": "/api/v1/setup", "description": "/openapi/v1.json" }
```

A browser that opens the same address gets the server's own pages, because it asks for `text/html`. Your client must not ask for that.

Then `GET` the address in `stations`, and let the user choose a station:

```json
[{ "id": 5, "signature": "Gdö", "stationName": "Gårdsjö",
   "href": "/api/v1/dispatchers/5", "display": "/api/v1/dispatchers/5/display",
   "isDispatchedByPhone": false, "byPhone": "/api/v1/dispatchers/5/by-phone" }]
```

### 2. Show the station's page

`GET` the station's `display`. The answer has `lists`, and each list has `rows`: one row for each arrival or departure.
All texts are ready to show, in the station's language. This is part of a row:

```json
{ "time": "12:40", "train": "SJ IC 123", "otherEnd": "Rise", "state": "Godkänd", "track": "2",
  "buttons": [{ "text": "Avgått", "label": null,
                "action": { "name": "depart", "displayName": "Avgått",
                            "href": "/api/v1/train-sections/42/actions/depart", "target": null } }],
  "tracks": [{ "track": "1", "href": "/api/v1/train-sections/42/tracks/departure/1", "isSelected": false },
             { "track": "2", "href": "/api/v1/train-sections/42/tracks/departure/2", "isSelected": true }] }
```

- `buttons` has what the dispatcher can do now.
- `tracks` has the tracks the dispatcher can choose for the train. It is empty when the track cannot be changed.
  `isUnreachable` is true for a track that does not lead to the train's line, as the tracks are drawn. Warn the dispatcher, but let
  them choose it.
- `problem` and `notice`, on the page, are messages to show above the lists.
- `lineAgreements`, on the page, has the neighbours that trains can depart to without a request, if both stations agree. Each has a
  `text` and `buttons`, like a row. Make it stand out when `isWaitingForAnswer` is true. It is empty if the meeting does not allow it.

If you want to make the lists and texts yourself, use the [station data](#station-data) instead of the page.

### 3. Send what the dispatcher does

When a button is pressed or a track is chosen, `POST` to its `href`, without a body. Then reload the page.

| Answer | Meaning | What to do |
|---|---|---|
| `200` | Done | Reload |
| `400` | Not possible now, often because another dispatcher was first | Show `error` (in English), and reload |
| `404` | The train is not found, often because another plan was loaded | Start again from step 1 |

Ask the user to confirm `reject`, `cancel` and `abort`.

### 4. Listen for changes

Open the page's `events` address. It sends [server-sent events](https://developer.mozilla.org/docs/Web/API/Server-sent_events).
In a browser, use `EventSource`.

- Reload the page at every event. You don't need to read what is in it.
- If an event arrives while the page is loading, reload once more when it is done.
- If the connection is lost, tell the user, connect again, and reload. `EventSource` connects again by itself.

The client is now complete. `example.html` does all four steps.

## Reference

### Page options

Add these to the `display` address, for example `?view=direction&max=20`.

| Option | Values |
|---|---|
| `max` | How many coming trains to show in each list: a number, or `all`. The default is 10. Delayed trains are always shown |
| `view` | `all`: one list (default). `direction`: one for each line from the station. `neighbour`: one for each neighbouring station |
| `order` | `flipped`: the lists from right to left, as seen from the other side of the station |

### Actions

Use `name` to choose an icon or a lamp. It is the same in all languages.

| `name` | Meaning |
|---|---|
| `assigndriver` | The train has its driver |
| `request` | Ask the next dispatcher to accept the train |
| `requestothertrack` | The same, but on the other track of a double track line |
| `accept` | Accept the train. If the driver asked by phone, the train may also depart |
| `reject` | Refuse the train |
| `revoke` | Take back a request or an acceptance |
| `depart` | The train has departed |
| `pass` | The train has passed the signal named in `target` |
| `arrive` | The train has arrived |
| `cancel` | Cancel the train before it runs |
| `abort` | Cancel the rest of the train's run |
| `clear` | Remove a canceled train from the line |
| `undotrainstate` | Undo `assigndriver`, `cancel` or `abort` |
| `start`, `complete` | Not used |

For the buttons in `lineAgreements`, the names are `propose`, `accept`, `reject` and `revoke`. They are about all trains on the line,
not about one train. Both stations can propose, and both can revoke.

Later versions may have more actions. Show an unknown action as a button with its text.

### Events

The first event is named `connected` and has no data. All others have no name, and JSON in `data`, with an `eventType`:

| `eventType` | What happened |
|---|---|
| `DispatchStateChanged` | A train was requested, accepted, departed, arrived and so on |
| `TrainStateChanged` | A train got its driver, was canceled, or this was undone |
| `ControlPointPassed` | A train passed a signal |
| `TrackChanged` | A train got another track |
| `ClockChanged` | The clock has a new time, or has started or stopped |
| `DispatcherChanged` | A station was set to be dispatched by phone, or no longer is |
| `LineAgreementChanged` | Two stations agreed that trains depart without a request, or one of them proposed, rejected or revoked it |

### Station data

`GET` the station's `href` to get codes instead of texts, for example for a panel with lamps.
Steps 3 and 4 are the same as for the page.

The answer has `arrivals` and `departures`. Each item is a [train section](#concepts).
It has the `actions` the dispatcher can do now, and the tracks to choose from in `arrivalTracks` and `departureTracks`.

| Field | Codes |
|---|---|
| `state` | `None`, `Requested`, `Accepted`, `Rejected`, `Revoked`, `Departed`, `Arrived`, `Canceled` |
| `trainState` | `Planned`, `Manned`, `Running`, `Canceled`, `Aborted`, `Completed` |
| `kind` | Who clears the train, see below |
| `lineAgreements.state` | `None`, `Proposed`, `ProposedByNeighbour`, `Agreed` |
| `clock.state` | `NotStarted`, `Running`, `Stopped`, `Paused`, `Break`, `Completed` |

| `kind` | Meaning |
|---|---|
| `Normal` | Two dispatchers, one at each end |
| `Leaving`, `Entering` | Two dispatchers, but the train ends or starts at a place between them |
| `OneDispatcherOutbound`, `OneDispatcherInbound` | One dispatcher alone, to or from a place without a dispatcher |
| `TrainController` | A train controller alone |

- `isWithoutRequest` is true when the train is still to depart, and needs no request.
- `sequence` is the order of the trains at the station, arrivals and departures together.
- Times are the model railway's clock, not real time.
- `delayMinutes` is positive when the train is late. The texts on the page have the opposite sign: `+` is early.
- A train that runs on several days is a separate train each day, with its own `operatingDay`.

The option `max` is the same as for the page. With `per`, it is counted for each `station` (default), `direction` or `neighbour`.

### Languages

The server has texts in English, Swedish, Danish, Norwegian and German (`en`, `sv`, `da`, `nb`, `de`).
A station's page is in the station's language. If the station has none, it is in the language chosen with `/api/v1/texts/language/{language}`, or else the browser's (`Accept-Language`).

For your own headings and buttons, you can use the texts of the server's own pages. Get them at `/api/v1/dispatchers/{id}/texts`.

### All addresses

This is an overview. In a client, follow the links instead.

| Address | Use |
|---|---|
| `/` | `GET` the links to start from |
| `/api/v1/dispatchers` | `GET` the stations |
| `/api/v1/dispatchers/{id}` | `GET` a station's data |
| `/api/v1/dispatchers/{id}/display` | `GET` a station's page |
| `/api/v1/dispatchers/{id}/register` | `GET` what has been done at a station, and when |
| `/api/v1/dispatchers/{id}/texts` | `GET` texts in the station's language |
| `/api/v1/dispatchers/{id}/by-phone` | `POST` when the station has no screen, and its neighbours act for it by phone. `DELETE` when it has one again |
| `/api/v1/dispatchers/{id}/lines/{neighbourId}/without-request/{action}` | `POST` to propose, accept, reject or revoke that trains depart without a request on the line to a neighbour |
| `/api/v1/train-sections/{id}/actions/{action}` | `POST` an action |
| `/api/v1/train-sections/{id}/actions/pass/{controlPointIndex}` | `POST` that a train has passed a signal |
| `/api/v1/train-sections/{id}/tracks/arrival/{track}` | `POST` another arrival track |
| `/api/v1/train-sections/{id}/tracks/departure/{track}` | `POST` another departure track |
| `/api/v1/trains/overview` | `GET` where all trains are, with a track diagram (SVG) |
| `/api/v1/events` | `GET` the events of all stations |
| `/api/v1/texts` | `GET` texts in the browser's language |
| `/api/v1/texts/language/{language}` | `POST` to choose the browser's language. It is kept in a cookie |
| `/api/v1/setup` | `GET` whether a plan is loaded. `POST` a plan file to load it |
| `/health` | `GET` whether the server is running |
