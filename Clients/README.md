# Write your own client

Train Dispatch has a web service that everything goes through, also its own pages. With it you can write a client of your own:
a page for another kind of screen, a panel with real buttons, a display on the wall, or a program in between.

This guide is for programmers and for AI assistants. Everything needed is in this folder:

| File | What it is |
|---|---|
| `README.md` | This guide: how to use the service. |
| [`openapi.json`](openapi.json) | The exact description (OpenAPI 3.1): every address, every field, and what may be null. Tools can make code from it. |
| [`example.html`](example.html) | A small, complete client in one file, with no libraries. Open it in a browser. |

A running server gives its own description at `/openapi/v1.json`. The files here are for the version of the repository you look
at: choose the tag of the version you run, such as `v5.4.0`.

**Using an AI assistant?** Give it the three files and say what you want, for example: *"Write a client for a 7 inch touch
screen that shows only the departures of one station, following these files."*

## Try it

1. Download the program for your computer from the [releases](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/releases).
2. Load a plan from the Timetable Planner on its start page, or use one that is loaded.
3. Start it with the setting `Clock:Source` set to `Simulator`: the clock then runs by itself and simulated dispatchers work the
   stations. Leave your station to yourself with `Simulator:StationsLeftToPeople`.
   See the [settings](../README.md#simulator).
4. Open `example.html` and give the server's address, such as `http://localhost`.

The server is on the meeting's own network. There is no sign-in, and a page from anywhere may call it.

## The rules

1. **Follow the links.** Start at `/api/v1/dispatchers`. Every other address you need to dispatch is in the answers: `href`,
   `display`, `events`, `register`, `self`, `byPhone`. They are addresses on the server. Only add the options described below.
2. **Show only the actions you are given.** The server knows the rules. What can be done now is in the list of actions, and
   what is not there cannot be done. Never work out from the states what should be possible.
3. **Reload, don't calculate.** When an event arrives, get the page again. Don't change your own copy from what the event says.
4. **The server decides.** Two dispatchers may act at the same moment. If the answer is `400`, somebody was first: tell the user,
   and reload.
5. **Take what you don't know lightly.** New fields, actions and states may come in later versions. Ignore fields you don't
   know, and show an unknown action with its `displayName`.

## Two ways to get a station

| | The page: `display` | The data: `href` |
|---|---|---|
| Address | `/api/v1/dispatchers/{id}/display` | `/api/v1/dispatchers/{id}` |
| For | Showing to a dispatcher | Other uses: panels, programs, a layout of your own |
| Texts | All, in the station's language | Names of actions only (`displayName`); the rest is codes |
| Layout | Lists, headings and order are done | You do it |

**Choose the page when you can.** You then have no texts to translate and no rules to follow.

## Step by step

1. **Get the stations:** `GET` `/api/v1/dispatchers`. Let the user choose one.
   ```json
   [{ "id": 5, "signature": "Gdö", "stationName": "Gårdsjö", "href": "/api/v1/dispatchers/5",
      "display": "/api/v1/dispatchers/5/display", "isDispatchedByPhone": false, "byPhone": "/api/v1/dispatchers/5/by-phone" }]
   ```
2. **Get its page** from `display`, and show the `lists` with their `rows`. Each row has its texts and its `buttons`:
   ```json
   { "text": "Avgått", "label": null,
     "action": { "name": "depart", "displayName": "Avgått", "href": "/api/v1/train-sections/42/actions/depart", "target": null } }
   ```
3. **Listen for changes** at the page's `events` (see below).
   When the train can be given another track, `tracks` has them, each with a link; the one it has now is `isSelected`:
   ```json
   "track": "2", "tracks": [{ "track": "1", "href": "/api/v1/train-sections/42/tracks/arrival/1", "isSelected": false },
                            { "track": "2", "href": "/api/v1/train-sections/42/tracks/arrival/2", "isSelected": true }]
   ```
4. **When a button is pressed, or a track is chosen,** `POST` to its `href`, with no body. Then reload.
5. **When an event arrives,** reload the page. If one arrives while you are loading, load once more afterwards; not once for each.

### Options

| Address | Option | Values |
|---|---|---|
| the page and the data | `max` | Trains ahead in each list, besides every delayed one: a number, or `all`. 10 when left out. |
| the page | `view` | `all`, `direction` or `neighbour` |
| the page | `order` | `flipped`: the lists from the other side. The page's `paneOrders` has the choices. |
| the data | `per` | `station`, `direction` or `neighbour`: what `max` is counted for |

## Events

The events are [server-sent events](https://developer.mozilla.org/docs/Web/API/Server-sent_events): a response that stays
open. Browsers have `EventSource` for it, and most languages have a library.

- The first event is named `connected` and has no data. It tells that the stream is open.
- All others are ordinary messages (no name), with JSON in `data`. Its `eventType` tells which it is:

| `eventType` | When |
|---|---|
| `DispatchStateChanged` | A train was requested, accepted, departed, arrived and so on |
| `TrainStateChanged` | A train was manned, canceled, or that was undone |
| `ControlPointPassed` | A train passed a signal |
| `TrackChanged` | A train was given another track at a station |
| `ClockChanged` | The clock has a new time or state. At each new minute, so trains become delayed |
| `DispatcherChanged` | A station was set to be dispatched by phone, or with its own screen again |

- **Reload for every one of them.** Don't use `previousState`: it may be `Unknown`.
- **When the connection is lost,** connect again, and reload when you have: events may have been missed. `EventSource`
  connects again by itself. Show the user that the page is not live meanwhile.
- A station's `events` has only what concerns that station. `/api/v1/events` without `dispatcherId` has everything.

## Actions

Use the `name` to choose an icon or a lamp, and `displayName` as the text: it is in the language of the station whose
dispatcher does the action. The names are the same in every language.

| `name` | What the dispatcher does |
|---|---|
| `assigndriver` | Marks that the train has its driver |
| `request` | Asks the next dispatcher to accept the train |
| `requestothertrack` | The same, for the other track of a double track line, when the ordinary one is taken |
| `accept` | Accepts the train. Where the driver asks by phone, this lets the train go |
| `reject` | Says no to the train |
| `revoke` | Takes back a request or an acceptance, before the train has departed |
| `depart` | Marks that the train has departed |
| `pass` | Marks that the train has passed a signal; `target` is the name of the place |
| `arrive` | Marks that the train has arrived |
| `cancel` | Cancels the train before it runs |
| `abort` | Cancels the rest of the run, from this station |
| `clear` | Clears a canceled train from the line |
| `undotrainstate` | Undoes manning or canceling |
| `start`, `complete` | Not offered today |

`cancel`, `abort` and `reject` are worth a question before they are sent.

The answer is the result, with the train's section as it is now:

```json
{ "success": true, "error": null, "trainSection": { "id": 42, "state": "Departed", "actions": [] } }
```

| Answer | Meaning |
|---|---|
| `200` | Done |
| `400` | Not possible now: `error` tells why, in English. Reload |
| `404` | There is no such train section, for example since another plan was loaded. Start again from the stations |

## Changing tracks

The dispatcher of a station can change the track a train arrives at until it has arrived, and the track it departs from until
it has departed. Any track of the station can be chosen: the server does not check whether it is free.

- A train that goes on departs from the track it arrives at, so a changed arrival changes the departure too.
- When the departure has been changed on its own, as after shunting, it stays.
- In the data, the choices are in `arrivalTracks` and `departureTracks`. An empty list means that the track cannot be changed.

The answer is the same as for an action.

## If you use the data

A station has `arrivals` and `departures`: *sections*, each a train's run from one dispatcher to the next. Order them by
`sequence`. The same section is in the departures of one station and the arrivals of the next. The fields are described in
`openapi.json`; these are the codes in them.

| Field | Codes |
|---|---|
| `state` | `None`, `Requested`, `Accepted`, `Rejected`, `Revoked`, `Departed`, `Arrived`, `Canceled` |
| `trainState` | `Planned`, `Manned`, `Running`, `Canceled`, `Aborted`, `Completed` |
| `kind` | `Normal`: between two dispatchers. `Leaving`, `Entering`: the train ends or starts at a place along the line. `OneDispatcherOutbound`, `OneDispatcherInbound`: to or from a place one dispatcher clears alone. `TrainController`: between two places a train controller clears |
| `clock.state` | `NotStarted`, `Running`, `Stopped`, `Paused`, `Break`, `Completed` |

A train normally goes `None` → `Requested` → `Accepted` → `Departed` → `Arrived`, but use the actions, not the order.

- **Places** have a `signature`, a `name`, and `hasDispatcher`. `fromPlace` and `toPlace` are the ends of the section, `trainOrigin`
  and `trainDestination` those of the whole run. `neighbour` is the station at the other end, and `direction` the place next to
  yours on the line the train takes. `departedFrom` is where a running train last left, while it is on its way to you.
- **Times** are the clock's fast time, `HH:mm`, never real time. `delayMinutes` is positive when the train is late.
  On the pages, `+` is ahead of schedule and `−` behind it, and from an hour the time is written as `1:05`.
- **Days:** a train that runs on several days is a train of its own each day (`operatingDay`). After midnight comes the next
  day, without a break.
- **`problem`** tells why the lists cannot be decided: `ClockTimeUnknown` or `OperatingDayUnknown`.
- **Ids** are the same as long as the same plan is loaded. Don't keep them between meetings.

## Languages

The languages are English, Swedish, Danish, Norwegian and German (`en`, `sv`, `da`, `nb`, `de`).

- A **station's** page, register, texts and names of actions are in the station's language.
- What has no station, such as the overview, is in the language chosen with `/api/v1/texts/language/{language}` (kept in a
  cookie), or else the one asked for with `Accept-Language`.
- When there are no texts in the language, they are in British English.
- For words of your own client, such as headings, there are the texts of the program's own pages, by key: `/api/v1/dispatchers/{id}/texts` for a station, or `/api/v1/texts`.

## All addresses

| Address | What it does |
|---|---|
| `/api/v1/dispatchers` | `GET`: the stations |
| `/api/v1/dispatchers/{id}` | `GET`: a station's data |
| `/api/v1/dispatchers/{id}/display` | `GET`: a station's page |
| `/api/v1/dispatchers/{id}/register` | `GET`: a station's train register, worded: what was done, and when |
| `/api/v1/dispatchers/{id}/texts` | `GET`: the texts in the station's language |
| `/api/v1/dispatchers/{id}/by-phone` | `POST`: the station is dispatched by phone, having no screen; its neighbours do its part. `DELETE`: it has one again |
| `/api/v1/train-sections/{id}/actions/{action}` | `POST`: do an action. Follow the action's `href` |
| `/api/v1/train-sections/{id}/actions/pass/{controlPointIndex}` | `POST`: the train has passed a signal. Follow the action's `href` |
| `/api/v1/train-sections/{id}/tracks/arrival/{track}` | `POST`: arrive at this track. Follow the track's `href` |
| `/api/v1/train-sections/{id}/tracks/departure/{track}` | `POST`: depart from this track. Follow the track's `href` |
| `/api/v1/trains/overview` | `GET`: where every train is, with a drawing of the tracks (SVG) |
| `/api/v1/events` | `GET`: the events |
| `/api/v1/texts` | `GET`: the texts in the browser's language |
| `/api/v1/texts/language/{language}` | `POST`: choose the language for this browser |
| `/api/v1/setup` | `GET`: whether a plan is loaded. `POST`: load one |
| `/health` | `GET`: the server is running |

## Questions

Ask, or tell what is missing, in the [issues](https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/issues).
