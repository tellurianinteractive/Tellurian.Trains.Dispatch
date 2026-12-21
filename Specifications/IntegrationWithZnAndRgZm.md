# Integration with ZN and RgZm

**Status:** proposed, December 2026. Nothing is built.

How Train Dispatch can work together with stations that use [ZN800](ZN800.md) or [RgZm](RgZm.md).

## Purpose

At a meeting, some stations may use ZN800 or RgZm while others use Train Dispatch. Today a station without a tablet is
*dispatched by phone*: the dispatcher at the next station does its part, after a call. An integration does as much of that
part as the other system can tell or be told.

Decided:
- An integration is for **neighbour stations** that use another system.
- Integrations are **built into the server**, and switched on by a setting.
- **ZN800 comes first.**

## What the systems offer

This is what their public documents say (see [Sources](#sources)). Nothing has been tested against running software.

| | ZN800 | RgZm 4.3.0 |
|---|---|---|
| Connection | A TCP server. Every message goes to all clients except the sender | A TCP server in each RgZm, one per station, when `<station>.rcport` is set |
| Format | `identifier:data` and CR LF. `ZLV` is a train number, `UHR` the time, `ID` a client's sign-on | Text. A request starts with a version handshake, and gets one answer |
| It can tell | A train number at a track of a numbered understation (*Unterstation*, US) | Only when asked: the trains on a line and on the station's tracks |
| It can be told | The same | To offer, accept, pass through, occupy, clear the block, and create a train on a track |
| Not found | Offer and accept | Refusal, departure from a station track, arrival at one. No events: it must be polled |

### Still unknown

ZN800:
- the TCP port, how the server is found by UDP, and the format of `ID`;
- what the telegram number means, and whether it tells that a number is set, moved on or deleted;
- why the understation number is in the telegram twice, and whether it is the sender or the receiver.

RgZm:
- the character set, the line endings, and whether the connection closes after an answer;
- which command makes which change in the state of a line;
- how RgZm stations talk to each other. The source that could be browsed is from 2010, and no remote control was found in it.

### The ZN telegram

`ZLV:04023_471104_201`, where `_` is a space:

| Part | Length | Content |
|---|---|---|
| `04` | 2 | Understation number |
| `02` | 2 | Telegram number |
| `3_4711` | 6 | Train number: the guide digit 3, and train 4711 |
| `04` | 2 | Understation number again |
| `_201` | 4 | Track, right-aligned |

The table in [ZN800.md](ZN800.md) gives the telegram number one digit. That is wrong: its own example has two.

### RgZm's remote control

| Request | Meaning |
|---|---|
| `occupation of:<neighbour>` | The trains on the line to a neighbour, and their states, such as `OFFERED_IN`, `ACCEPTED_IN` and `AWAY_IN` |
| `assignment of station` | The trains on the station's tracks |
| `offering! of:<train> from:<neighbour> to:<neighbour>;` | Announce a train to the next station |
| `accepting! from:<neighbour>;` | Accept the train that waits |
| `accepting in oposite track! from:<neighbour>;` | The same, on the opposite track (spelled so in the documents) |
| `crossing! of:<train> from:<neighbour> to:<neighbour>;` | A train passes through. Double track only |
| `occupy! of:<train> from:<neighbour> to:<neighbour>;` | Send an arriving train on to the next line, with both lines still occupied. Double track only |
| `blocking back! of:<train> from:<neighbour> to:<neighbour>;` | Clear the line the train came from. Double track only |
| `create train <train> in track <track>;` | Put a train on a station track |

### Conclusions

- **ZN800 fits as a better phone.** The rules for stations dispatched by phone stay as they are. The train number is sent
  and received by the integration. Accepting a train *to* the ZN station is still agreed by phone.
- **RgZm can only be a partial neighbour** with the documented commands. It can offer and accept, but trains that start or
  end at a station need more than they give.

## Design

No new dispatching rules are needed. There are two kinds of stations with another system:

| Kind | In Train Dispatch | Example |
|---|---|---|
| Only informs | Dispatched by phone. The integration does the actions that a message proves | ZN800 |
| Has a dialogue | An ordinary station. The integration acts as its dispatcher, as the simulator does | RgZm, later |

All types and projects below are new, unless said otherwise.

### The contract: `Tellurian.Trains.Dispatch.Integrations`

A project that refers only to the library. It is not published as a package until someone needs it.

- `IDispatchIntegration` is an integration. It has a `Name` and `RunAsync(IDispatchGateway, CancellationToken)`.
- `IDispatchGateway` is all an integration may use:

| Member | Use |
|---|---|
| `ReadAsync<T>(Func<IBroker, T>)` | Read the state of trains, under the broker's lock |
| `ExecuteAsync(sectionId, action, dispatcherId, passedPlaceId?)` | Do an action, only if the broker offers it now |
| `ActionsDone()` | Follow all actions done, as immutable `ActionDone` records. They tell who did it, so an integration can ignore its own |
| `ReportStatus(...)` | Tell whether a station is connected |

### In the server

- **`DispatchActions`** finds the action, does it and publishes it, under the existing `BrokerLock`. This code is now written
  twice in `TrainSectionEndpoints`, and moves from there. Changing tracks is not included.
- **`DispatchGateway`** implements the contract. Its stream of actions has an unbounded channel of its own, because
  the existing `DispatchEventService` drops the oldest events when it is full.
- **`IntegrationService`** runs each integration that is switched on, while a plan is loaded. It starts again when another plan is
  loaded (`PlanSetupService.PlanLoaded`), and connects again after a failure, with longer and longer waits. A failure is logged,
  and never stops the server.
- **`AddIntegrations(configuration)`** registers them, in the same way as the existing `AddClock`.

### The ZN800 integration: `Tellurian.Trains.Dispatch.Integrations.Zn800`

- `ZlvTelegram` reads and writes telegrams.
- `ZnClient` has the connection.
- `Zn800Integration` turns telegrams into actions, and actions into telegrams.

Proposed settings:

```json
"Integrations": {
  "Zn800": {
    "Enabled": false,
    "Server": "",
    "Port": 0,
    "Stations": {
      "Rse": { "Understation": "04", "Tracks": { "1": "201" } }
    }
  }
}
```

| What happens | What the integration does |
|---|---|
| A train departs to the ZN station | Sends the train's number, with the station's understation number and track |
| ZN tells that a train is sent to us | Does `Accept` for the next station's dispatcher. From a phone station that is the go, so the train is on its way |
| ZN tells that our train has arrived there | Does `Arrive`, if a telegram turns out to prove it. Otherwise the dispatcher marks it, as today |
| No train has the number, or more than one | Does nothing. It is logged, and shown to the dispatcher |
| The connection is lost | The neighbours are told to use the phone. All buttons still work |

Rules:
- It acts only for stations that are in the settings **and** set to be dispatched by phone on the start page. Clearing that
  checkbox switches it off for the station.
- A train is found by its number (`Identity.Number`), the two stations and the operating day.
- After a restart or a lost connection, it reads the state of the trains from the broker. It does not send old departures again.

## Steps

1. **Settle the ZN protocol.** Read Bodo Mertins' server source for the port, the UDP discovery and `ID`. Take only facts from it: its
   licence is not known. The server only passes telegrams on, so their meaning may have to be asked for in the FREMO forum
   (category Signal), or recorded at a ZN station. Correct `ZN800.md`.
   **If a telegram cannot tell that a train is sent to us, stop here and decide again.**
2. **Move the code to `DispatchActions`**, with no change in what it does.
3. **Build the contract and the service**, tested with a made-up integration of each kind. The one with a dialogue shows that RgZm can fit.
4. **Build the ZN800 integration**, tested against a made-up ZN server.
5. **Show the dispatchers** the lost connection and unknown trains, in the page's existing `Notice`, in all five languages.
6. **Update the documents:** the server's README, `CLAUDE.md` and the release notes.

Not included: RgZm, plugins loaded from files, ZN's `UHR` as a source of time, and ZN over LocoNet.

## RgZm later

- Test the remote control with a running RgZm 4.3.0: the format, and what each command does to the state of a line.
- Ask the Cafebahn team for commands for departure and arrival.
- RgZm has the GPLv3 licence. Talk to it over TCP, and copy no code.

## How to verify

- Telegrams are read and written correctly, also with spaces in the track. Short and malformed ones are refused.
- A departure sends exactly one telegram.
- A telegram about a train sent to us sets it on its way, and is entered in the train register.
- A number that is unknown, or that more than one train has, changes nothing. An action that is not offered is not done.
- A lost connection is shown. When it is back, nothing is done or sent twice.
- With the integration switched off, nothing connects.
- All existing tests pass, `ClientGuideTests` included.
- Last, a test by hand with the real ZN server.

## Sources

ZN800:
- [Overview, FREMO-STW](https://fremo-stw.sourceforge.net/ZNF800/index.en.html)
- [ZLV over TCP](https://fremo-stw.sourceforge.net/ZNF800/ZlvOverTcp.html), the format of the messages
- [Understation numbers](https://fremo-stw.sourceforge.net/ZNF800/zn800/usnr.de.html)
- [Bodo Mertins' ZN server](https://www.bmertins.de/FREMO/ZN/index.html), with its [source](https://www.bmertins.de/FREMO/ZN/Quellen_ZNServerBM.zip) (not read yet)

RgZm:
- [Remote control](https://cafebahn.sourceforge.io/userdocs/de/rgzm-fernsteuerung/), only in German
- [Configuration](https://cafebahn.sourceforge.io/userdocs/de/rgzm-konfiguration/)
- [Operation](https://cafebahn.sourceforge.io/userdocs/de/rgzm-bedienung/)
- [Project page](https://sourceforge.net/projects/cafebahn/)
