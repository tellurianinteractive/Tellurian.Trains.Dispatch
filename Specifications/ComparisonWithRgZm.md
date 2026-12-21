# RgZm and Train Dispatch compared

December 2026. Train Dispatch 5.5.0 and [RgZm](RgZm.md) 4.3.0.

The facts about RgZm are from its public documents (see [Sources](#sources)); it has not been tested for this comparison. Some of the
documents are from 2012, so newer versions may do more. **Not documented** means that nothing was found about it, not that RgZm cannot do it.

## In short

Both replace the phone between dispatchers at meetings with a timetable and a fast clock. They differ most in where the knowledge is:

- **RgZm is one program per station.** Each knows its own tracks, its neighbours and its own timetable. Nothing in the middle is needed.
- **Train Dispatch is one server for the whole layout.** It knows every train and line, so it can apply the rules, show an overview
  and keep a register. But all stations depend on it.

| Choose | When |
|---|---|
| **RgZm** | Double track lines with dense traffic, where few clicks matter. The timetable is made in FBS, or as text files per station. You want no central server, or need freight planning or a graphic timetable in the same suite |
| **Train Dispatch** | Dispatchers use tablets. The timetable is made in the Timetable Planner or XPLN. There are stations without a computer, lines with a train controller, or several sessions. You want a register, or an overview of all trains |

## Features

### Dispatching

| | RgZm | Train Dispatch |
|---|---|---|
| Single track | The neighbour must accept each train | The same |
| Double track | No acceptance in the normal direction: the train is put on the line if it is free. If not, it is announced, and follows when the line is cleared | Every train is requested and accepted |
| Wrong-track running | On lines set up for it. The neighbour must accept | Offered when the train's own track is taken and the other is free. The neighbour must accept |
| Refuse a train | Not documented | Yes |
| Take back | An announcement, but not a train already on the line | A request, or an acceptance, until the train has departed |
| Block posts and junctions | Stations of their own, without tracks | Signals on the line, marked by the dispatcher who controls them. They divide the line into blocks |
| Station without a computer | Not documented | Dispatched by phone. The next station does its part |
| Train controller (Zugleitbetrieb) | Not documented | Yes, with a page of its own |
| Driver for the train | Not documented | Marked before the train can start, and follows the driver's duty |
| Cancel a train | Not documented | Yes, also its return train. Can be undone |
| Trains outside the timetable | Can be created with the remote control. Not documented for the user | No |
| Change track | Not documented | Yes, until the train has arrived or departed |

### Information

| | RgZm | Train Dispatch |
|---|---|---|
| Station's view | A track diagram with a button for each track, and the lines on each side | Lists of arrivals and departures, with buttons for what can be done now. Can be split by direction or neighbour |
| Delays | In minutes, with colours. Only more than 5 minutes counts | In minutes, late or early, with colours |
| All trains on the layout | Not documented | A track diagram with every train |
| Graphic timetable | Yes, a program in the suite | No |
| Register of what was done | Not documented | Yes, for each station |
| Connection to the neighbours | Shown for each neighbour, when they are found automatically | Not relevant: all use the server |
| Languages | Eight, by our notes in [RgZm.md](RgZm.md) | Danish, English, German, Norwegian and Swedish. Each station has its own |

### Around it

| | RgZm | Train Dispatch |
|---|---|---|
| Timetable | A text file (BFO) for each station. FBS exports it, or it is made in a spreadsheet | One plan for the layout, from the Timetable Planner or XPLN |
| Operation around the clock | Not documented. Times have no day, and nothing is said about midnight | Yes. Operation continues from day to day, with the night trains in the right night |
| Timetable per session | No field for day or session in the timetable. A session that differs needs its own files, one per station (our conclusion) | The plan says which sessions each train runs in. If they differ, the clock must give the session or weekday |
| Train state per session | Not documented. A train is known by its name only, so the same train in two sessions cannot be told apart in one timetable (our conclusion) | A train is a separate one in each session, with its own state and delay |
| Clock | Its own master clock, or MRclock and Rocrail through a bridge. The master clock also drives slave clocks | The Tellurian Fastclock |
| Trying it out | All stations can be opened on one computer, and worked by hand | A simulator dispatches by itself, with delays. People can take some of the stations |
| Freight planning | Yes, a freight matrix and station data sheets | No |

## Technology

| | RgZm | Train Dispatch |
|---|---|---|
| Architecture | One program per station. They talk directly to each other | One server, with a web app for the dispatchers |
| Built with | Java and Swing | .NET 11, ASP.NET Core and Blazor WebAssembly |
| A station needs | A computer with Windows or Linux, and Java 8 or later | Any device with a modern web browser, such as a tablet |
| The meeting needs | A network. No server | A network, and one computer with Windows or Linux, or a Raspberry Pi. .NET is included |
| Setup | One text file for the stations and lines, and a timetable file for each station. The programs find each other by broadcast, or by fixed addresses | One plan file. The dispatchers open the server's address and choose their station |
| Who applies the rules | Each program, for its own lines | The server, for the whole layout |
| If one computer fails | Only that station is affected | A tablet: only that station, and another can take over. The server: all stations, until it is started again |
| After a restart | Not documented for the trains | Continues where it stopped, from the saved register |
| Interface for other programs | A text protocol over TCP for each station. It must be polled | A web service (HTTP and JSON) for all stations, with events, an OpenAPI description and an example client |
| Sign-in | Not documented | None. Anyone on the network can act for any station |
| Use in other programs | Not documented | The rules are in NuGet packages |
| Licence | GPLv3 | GPLv3 |
| Development | Since 2007. Version 4.3.0 is from October 2021. The project page was last updated in November 2026 | Active |

## What each could learn

**Train Dispatch from RgZm:**
- **Fewer taps on double track.** A setting could let a train depart without a request when its own track is free. Now every train
  takes four taps: request, accept, departed and arrived.
- **Announcing the next train** while the line is taken, so that it can follow as soon as the line is clear. Now it cannot be requested until then.
- **Trains outside the timetable.** This is already among the ideas in [SPECIFICATION.md](SPECIFICATION.md).
- **A graphic timetable** with a line for the time now.

**RgZm from Train Dispatch:** the register, continuing after a restart, stations by phone, refusing a train, and events for other programs.

These are suggestions, and nothing is decided.

## Using both

The two can be used at the same meeting, but don't exchange anything today. What an integration could do, and what is missing for it, is in
[Integration with ZN and RgZm](IntegrationWithZnAndRgZm.md). Until then, a station with RgZm can be set to be dispatched by phone in Train Dispatch.

## Sources

RgZm:
- [Operation](https://cafebahn.sourceforge.io/userdocs/de/rgzm-bedienung/), [configuration](https://cafebahn.sourceforge.io/userdocs/de/rgzm-konfiguration/),
  [remote control](https://cafebahn.sourceforge.io/userdocs/de/rgzm-fernsteuerung/) and [installation](https://cafebahn.sourceforge.io/userdocs/de/installation/)
- [Timetable format](https://cafebahn.sourceforge.io/userdocs/de/bfo-daten-format/), [graphic timetable](https://cafebahn.sourceforge.io/userdocs/de/bildfahrplan/)
  and [testing an arrangement](https://cafebahn.sourceforge.io/userdocs/de/rgzm-arrangementtester/)
- [Master clock](https://cafebahn.sourceforge.io/userdocs/de/timekeeper-(mutteruhr)/), [time services bridge](https://cafebahn.sourceforge.io/userdocs/de/time-services-bridge/)
  and [freight matrix](https://cafebahn.sourceforge.io/userdocs/de/frachtmatrix/)
- [The FKTT's description](https://www.fktt-module.de/de/node/207), last changed in 2012
- [Project page](https://sourceforge.net/projects/cafebahn/), with the licence

Train Dispatch: its [README](../README.md) and the [server's README](../Tellurian.Trains.Dispatch.Server/README.md).
