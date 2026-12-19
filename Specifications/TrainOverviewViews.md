# Topology diagram and train overview — specification

Status: approved by the owner 2026-12-19. Steps 1, 2, 5 and 6 of section 5 are built. Owner decisions are from 2026-12-17, with two additions (18 and 19) from 2026-12-19.

Repositories: **D** = Tellurian.Trains.Dispatch, **M** = Tellurian.Trains.Models, **P** = Tellurian.Trains.Planning (Timetable Planner), **MD** = Tellurian.Trains.Drawing (Module Draw), **Y** = Tellurian.Trains.YardController.App.

## Goal

The Timetable Planner and Train Dispatch share one topology diagram. It has two levels:

- **Level 1** comes from the plan alone (entered in the Planner, or imported from XPLN).
- **Level 2** comes from a Module Draw layout drawing.

Trains are shown on the track they occupy, at stations too, with their delay. The screen view in Dispatch is drawn in the EBICOS 900 style. Printing stays simplified, on white, as today.

---

## 1. Where things stand

| Area | Today |
|---|---|
| **Location view (D)** | It shows operation locations and the lines between them. The layout comes from M's `TopologyDiagram` (`Timetables/Layouts`), through `IBrokerDataProvider.GetLayoutMapAsync` → `LayoutMap`. Trains are at a place (`TrainAtPlace`) or between two places a dispatcher marks (`TrainBetweenPlaces`). Places with block signals are `SignalControlledPlace`s, so "between marked places" already means "in a block". The server lays out every coordinate (`TrainMapLayout`) and the client only draws SVG (`TrainMapView.razor`). Double lines are drawn as two parallel lines, but a train is not placed on either. Light theme, system font. Timetable stretch chips select what is shown, in their colours. A list of trains is shown below the map. |
| **Planner diagram (P)** | `TopologyDiagramView.razor` draws `TopologyDiagram.Build`. Station positions can be moved and are stored as `TopologyPosition`s. It prints on white. |
| **Station track in Dispatch (D)** | `TrainStationCall.Track` is `NewTrack ?? PlannedTrack`, and `ChangeTrack` exists in the library. But no action, GUI or register entry changes it; only the old state providers set it. A call has **one** track, not separate arrival and departure tracks. |
| **Delay in Dispatch (D)** | A station's list shows "+N min" only for a late train (`WholeMinutesLate`, `TrainSectionData.DelayMinutes`), never early. |
| **Station tracks in the plan (M)** | `StationTrack` has `DisplayOrder`, `IsMain`, `IsScheduled`, `IsStub` and `SourceId`, the drawing's track id. |
| **Drawing → plan (M, P)** | `LayoutDrawingFile.ReadLayout` → `ToLayout()` gives the locations, their tracks and the track stretches (sides, track count, measured distance and speed). **All track geometry is dropped.** Re-reading exists: `plan.UpdateFromSource(layout)` (`PlanExtensionsForLayoutUpdate.cs`) applies distance and time changes automatically, leaves other changes for the planner to confirm (`PreviewChange`/`ApplyChange`), and only reports changes that break the order of the locations. |
| **Drawing model (M.Drawings)** | Track elements are geometry in mm. Connections are derived by `TrackNetwork`, which also joins a track branching off another between its ends (spec MD-6). `ModuleDrawing.CrossingSlips` classifies crossings: none = flat crossing, `IsDouble` false/true = single/double slip. A whole-layout `TrackGraph` exists (`internal`), with a route search that never turns back. There are no signals, no point numbers and no schematic step. |
| **Traffic side (M)** | Designed, not built: `M/Documentation/LayoutsLayerSurvey.md` §3.7, decided 2026-11-23. It has a layout default, a side per country, locations as transition points, and the side worked out per stretch. A wrong-track train is a planning warning. |
| **EBICOS look (Y)** | Inline SVG in `YardView.razor`/`SignalView.razor`, bound to control services, so it cannot be reused as is. Palette (`EbicosColours.cs`): grey `#969696` free, green `#008000` train route, red `#FF0000` occupied, background `#1A1A1A`. Train numbers are 11 px bold monospace (`ui-monospace, 'Cascadia Mono', Consolas, 'DejaVu Sans Mono', 'Liberation Mono', monospace`, `TrainNumberDisplay.cs`); other text is bold sans-serif. No font file. The rules come from `Y/Specifications/EBICOS Reference/EBICOS Swedish Specification.pdf` §6. |

### 1.1 The Grimslöv example

`Grimslöv H0.layoutdrawing.json` has 92 modules and 21 operation locations.

- **Track elements:** 306 flex tracks, 87 buffer stops, 1 turntable, and no turnout elements. The stations are drawn as flex tracks branching off one another.
- **Slips:** Devsjö has 4 double slips.
- **Station track mapping:** the locations have station tracks, but **only 8 track elements are mapped to one**. This is the refinement to be done in Module Draw and then re-read.
- **Missing drawings:** Jästbolaget and Kungsfors have no track drawing.

---

## 2. Decisions (owner, 2026-12-17)

1. **One topology model, two levels.**
   - **Level 1** is a simpler instance of the same model as level 2. It is made from the timetable stretches, their track stretches (the number of parallel tracks only) and the locations' station tracks.
   - **Level 2** is made from a Module Draw layout: all track segments and how they connect, so it is known which paths trains can and cannot run. It has no module outlines.
2. **Level 1 drawing.** A station is a box with one straight horizontal line per station track, every track a full line (stub tracks too). Lines in and out attach to the box frame. There are no points, crossings or stub ends.
3. **Level 2 drawing.** It shows the actual tracks. Initial placement follows the actual position in the hall.
4. **Placement is edited in the Planner** for both levels, and Dispatch uses that diagram.
5. **Style.**
   - Both levels can be drawn in the EBICOS 900 style.
   - The diagram must still be simplified and print as today: tracks on white, with the timetable stretches' colours.
   - Dispatch keeps the coloured timetable stretch selectors.
6. **Train numbers.**
   - A train number sits above or below the track, depending on the direction and, on double track, the traffic side.
   - Its text follows the direction of the track, and is vertical on a vertical track.
   - The delay follows the number, as + or − minutes.
7. **Reading layout drawings.**
   - The Planner reads a layout drawing so that Dispatch is served too.
   - It can be **re-read** when errors are corrected or data is supplemented.
   - Replacing line modules only changes lengths.
   - Mapping track segments to station tracks is a data refinement, not a structural change.
8. **Track mapping is not guessed.** It is made in Module Draw, which is the main reason for re-reading. Dispatch may only *show* a train whose track has no segments on a free track, and that must be a through track for a through train.
9. **Changing tracks.**
   - In both levels, dispatchers can change a train's arrival and departure tracks.
   - For a through train, changing the arrival track also changes the departure track. The departure track can then be changed on its own, for instance after shunting.
   - At level 2, a track without a possible path gives a **warning** and does not stop the change.
10. **Traffic side.**
    - The side comes from the **country default**.
    - In Module Draw, a station can be marked as a **transition station**, and a module's country can be **overridden**.
    - There is no per-stretch or "rest of the line" override.
    - For plans without a drawing, the same settings can be edited in the Planner.
11. **Sections.**
    - A section is (a) a **block** of the line between stations, which is the whole line when there are no block signals, or (b) a **station track**.
    - On double track the section is the line track used, according to the traffic side.
12. **EBICOS states.**
    - **Green:** when B accepts a train from A, the line A–B turns green, together with the station tracks planned (or changed). On double track, only the line track used turns green.
    - **Departed:** when A reports the train departed, A's station track is released. The block the train is in is red. What is beyond it, with B's arrival track, stays green until the train is there (changed 2026-12-19, as in EBICOS). Each block is released when the train has passed into the next one.
    - **Arrived:** when B reports the train arrived, only that station track stays red.
    - **Releasing B's track:** the track stays red until the train departs B. At the end of its run, it stays red for `MinutesShownAfterArrival` (the time a train is still shown after arriving).
    - **First station:** a train standing at its first station is red from when it is manned.
    - **Other section kinds:** the same events apply to sections cleared by one dispatcher or a train controller, and to phone stations.
    - **Canceled, rejected, revoked:** the green or red is removed. An aborted train stays red where it is until it is cleared.
13. **No point numbers.** They belong to the station's own yard controller.
14. **Font** as in the Yard Controller.
15. **The train overview has no list.** It is the diagram only. The delay is shown after the train number (decision 6) and in the station dispatch list.
16. **The Dispatch overview is a live view.** It is not printed, so it needs no print style. Printing is the Planner's.
17. **Styles** come from shared packages with a plugin model:
    - the interface, and the **print style** (white, the timetable stretches' colours, as today), are in **`Tellurian.Trains.Models.Diagrams`**;
    - the EBICOS 900 style is in **`Tellurian.Trains.Dispatch.Diagrams`**;
    - both are published on nuget.org. Other styles can be added later.
18. **Line track before the traffic side is built.** Until step 8, the line track a train uses on double track follows from the default side of the country. Across a border between sides, trains keep the side of the other country until they reach the layout's default country: at Värnamo right-hand from Skovborg to Lekby, left-hand from Lekby to Nättelund.
19. **Places no dispatcher marks** (e.g. Tjärby between Gårdsjö and Rotebro). The tracks a train runs through there follow the block they are in: green when the block is, red when it is occupied, and released with it.
20. **Scheduled tracks only.** The Dispatch overview shows only the station tracks trains are planned to use (`IsScheduled`).
21. **The overview fits the window.** The whole diagram is seen without scrolling, and can be enlarged with zoom buttons.
22. **Direction arrow.** A train number has an arrow the way the train goes, at stations and between them. It is beside the number, before the delay. Where a train ends, the arrow is at the side it came from and points at the number (`▶3304` from the left, `3305◀` from the right).
23. **More about a train.** Pointing at a train shows its operator, its whole identity (prefix, number, suffix) and its destination.
24. **Train numbers as far as cleared.** As in EBICOS, the number of a train is shown on every section it is cleared for, in green, and in red with its delay where it is. Where another train is, only that train is shown. A train that is to leave is shown instead of one that has ended its run on the same track.
25. **Language.** The overview and the start page have the language selection of the Yard Controller.
26. **One train at a time has each line track** (2026-12-19), from request until it has left it, as far as to the first signal a dispatcher controls. On double track, a train whose own track is taken can be requested on the other; the overview shows it there.
27. **Signs and colours of punctuality** (2026-12-19, replaces `+` late and `−` early above). `+` is ahead of schedule (red), `−` is behind (yellow) and `±0` is on time (green), everywhere. Only the sign and the minutes have the colour; the train number keeps that of its section. Up to 59 it is minutes; from an hour, hours and minutes: `1:00`.

---

## 3. Design

### 3.1 One topology model (M)

The model lives in `M/Timetables/Layouts`, next to `TopologyDiagram` and eventually replacing it. Level 1 and level 2 differ only in how much is filled in.

| Element | Level 1 | Level 2 |
|---|---|---|
| **Place** (operation location), with position and box | ✓, from the plan | ✓, position from the hall, then edited |
| **Station track section** (one per `StationTrack`) | ✓, a full straight line, in `DisplayOrder` | ✓, its track segments (from the mapping) |
| **Line block sections** (between two places, split at block signals, per parallel track) | ✓, track count from the track stretch | ✓, with the segments along it and which track is which |
| Track segments, with connections | – | ✓, without module outlines |
| Points | – | ✓: where a track diverges, unless it is a crossing |
| Crossings, single and double slips | – | ✓, from `CrossingSlips` |
| Buffer stops and stub ends | – | ✓ |
| Possible paths (route search, never turning back) | – (any track to any line) | ✓ |
| Traffic side per line section | ✓ | ✓ |

- **Sections are the common unit.** Occupancy and colouring (3.5) work on sections only, so Dispatch does not depend on the level.
- **Placement:**
  - **Level 1:** placed by `TopologyDiagram` as today, then edited (`TopologyPosition`).
  - **Level 2:** starts from the positions in the hall, then is edited the same way.
- **Simplification for drawing.** Level 2 is still drawn simplified: lines on a grid at 0° and 45°, station tracks in rows. That is a drawing step on top of the model, not stored geometry. Only the edited place positions are stored.
- **Storage.** The level 2 topology is kept in the plan. Dispatch reads only the plan, never the drawing file.
- **Which line track is which.**
  - **Level 1:** track 1 is on the left, looking from the stretch's Start to its End.
  - **Level 2:** worked out from the end profile offsets at the exits.

### 3.2 Reading and re-reading a layout drawing (M, P)

**Reading.** `ToLayout()` is extended, or joined by a new step, to also bring the level 2 topology into the plan:
- segments, connections, points, crossings and slips;
- the segment → `StationTrack` mapping (from `StationTrackId`);
- line track identity;
- the traffic side settings (3.3).

**Re-reading** extends `UpdateFromSource`, keeping today's three classes of change:

| Change | Examples | Handling |
|---|---|---|
| Applied automatically | Lengths and distances (replaced line modules); segment ↔ station track mapping; transition stations and country overrides; track geometry within a station | Applied |
| Confirmed by the planner | New or removed station tracks; a changed track count of a stretch | Confirmed |
| Only reported | A changed order of locations; new or removed locations; changed connections between stretches | Reported |

- **No guessing.** A station track without segments, or a segment in a station without a station track, is a data issue. The Planner reports it, to be fixed in Module Draw and re-read.
- **Places without a drawing** (Jästbolaget, Kungsfors) are drawn as at level 1 within a level 2 diagram.

### 3.3 Traffic side (MD, M, P)

This replaces the per-stretch and "rest of the line" overrides of the earlier draft, and keeps the 2026-11-23 design.

| Setting | Where it is set | Notes |
|---|---|---|
| Country's side | M (`Country`) | Left-hand: SE, GB, FR, CH, IT, BE. Right-hand: all others (DK, NO …), as in §3.7 of the 2026-11-23 design |
| Layout default | Layout | Fallback for locations without a country |
| Module's country override | **MD**, per module in the layout | For a module used where another country's rules apply. A location's country is its module's country, or the override |
| Transition station | **MD**, per operation location | Where one side meets the other (Lekby at Värnamo) |
| Same settings for plans without a drawing | **P** | Country per location and the transition station mark |

- **Effective side.** An extension in M works out each line section's side from the locations at its ends and the transition stations, by the rules of the 2026-11-23 design. That includes its warning for neighbouring stations with different sides and no transition station between them.
- **The side decides:**
  - which line track a train uses in each direction;
  - the side the train number is shown on (3.6);
  - the planning warning for a train on the wrong track.

### 3.4 Changing tracks (D)

- **Model.** `TrainStationCall` gets separate arrival and departure tracks, each of them planned or changed.
- **Rules.**
  - Changing the arrival track of a train that both arrives and departs also changes the departure track, unless the departure track was already changed on its own.
  - Changing the departure track changes only that track.
- **Like every action**, a change is an `ActionContext`/register entry (`TrainRegisterEntry`), so it is replayed on a restart. It needs a GUI on the station page and texts in all languages. It is done by the station's dispatcher, or by the one who works the place from afar.
- **Check against the topology.**
  - **Level 1:** any track.
  - **Level 2:** a path must exist from the line the train arrives by, and to the line it departs by. A through train needs a through track. A missing path gives a **warning**; the change is still made.
- **Positions** use the current arrival and departure tracks.
- **Display fallback (decision 8).** When the call's track has no segments, the train is shown on a free track (a through track for a through train) and marked as unmapped. This is never stored.

### 3.5 Section states in the overview (D)

States are derived from dispatch states and never recorded, like the positions today. Priority is red over green over grey. On double track, only the line track used is coloured. The planned or changed track is used throughout.

| Event | Line A–B (its blocks) | A's departure track | B's arrival track |
|---|---|---|---|
| Manned at the first station | – | Red | – |
| B accepts | Green | Green, unless red (train standing) | Green |
| A reports departed | First block red, the rest green | Released | Green |
| Passes a block signal | Block behind released, block entered red | – | Green |
| B reports arrived | Released | – | Red |
| Departs B onward | – | (B is now "A") Released | – |
| Final arrival | – | – | Red for `MinutesShownAfterArrival`, then released |
| Canceled, rejected, revoked | Removed | Removed (unless standing) | Removed |
| Aborted | Red where it is, until cleared | – | – |

- **Other section kinds.** OneDispatcher, TrainController and phone-station sections use the same events: the go counts as accepted and departed together.

### 3.6 Train numbers

- **Placement.** A window on the section the train occupies, above or below the track.
- **Side.**
  - **Single track:** chosen by the direction of travel.
  - **Double track:** on the outside of the line track used, away from the other track, which follows from the traffic side.
  - **Station track:** chosen by the direction the train departs.
- **Text.** It follows the track's direction, including 45°, and is vertical on a vertical track. It is never upside down, as in Y. The font is Y's monospace stack, bold.
- **Delay.** Shown after the number as `+N` (late) or `−N` (early) whole minutes, as worked out today (`DepartureDelayAt`, `ArrivalDelayAt`). Nothing is shown when the train is on time.
- **Station dispatch list.** The same `+N`/`−N`. Today only lateness is shown, so early trains are new there.

### 3.7 Styles: packages and plugin model

A **style** (`IDiagramStyle`) draws the whole diagram: it is given the topology (`LayoutTopology`) and what is on it now (`DiagramContent`: the state of each section, and the trains with their delay), and gives the shapes to show (`Diagram`: lines, circles, rectangles and texts). It decides everything seen:
- section lines, by their state;
- places: station boxes with their size, or circles in the print style, and where lines meet them;
- points, crossings and buffer stops;
- place names;
- train number windows, with the delay.

`DiagramView` shows the shapes as SVG, in the Planner and in Dispatch. Dispatch's server renders it and sends the SVG, so that its client needs neither the model nor the styles. Something on top, such as what is dragged in the Planner, is its content.

| Package (nuget.org) | Contents | Used by |
|---|---|---|
| `Tellurian.Trains.Models.Diagrams` | The style interface, the shapes and `DiagramView`. Built on the topology model (3.1). Also the **print style**, the default: white, the timetable stretches' colours, simplified as today | P (screen and print), D (the interface), later Y |
| `Tellurian.Trains.Dispatch.Diagrams` | The EBICOS 900 style: dark background, EBICOS palette and rules, Y's fonts | D, later Y |

- **AOT.** Styles are implementations registered at compile time and chosen by name. Dispatch's client is trimmed and AOT-compiled, so nothing is loaded by reflection or dynamically.
- **Dispatch** keeps the timetable stretch selector chips, in their colours. Its overview page has the diagram only (decision 15).

---

## 4. Open questions

None at present.

---

## 5. Order of work

| # | Step | Repo | Depends on |
|---|---|---|---|
| 1 | Topology model, with level 1 built from the plan; `TopologyDiagram` placement kept; the default side of a country; tests | M | – |
| 2 | `Tellurian.Trains.Models.Diagrams`: the style interface, and the print style | M | 1 |
| 3 | The Planner draws and prints level 1 through the package; positions edited as today | P | 2 |
| 4 | Separate arrival and departure tracks; the track change action, register entry and GUI; `+N`/`−N` delay in the station list | D | – |
| 5 | `Tellurian.Trains.Dispatch.Diagrams`: the EBICOS 900 style | D | 2 |
| 6 | Section states and positions on sections; the Dispatch overview at level 1 in EBICOS, with the delay after the number; list removed. Can be made before step 4, with the planned tracks | D | 1, 5 |
| 7 | Transition stations and module country overrides in Module Draw and its file; the same in the Planner for plans without a drawing | MD, M, P | – |
| 8 | Effective traffic side extension; line track choice; train number side | M, D | 7 |
| 9 | Level 2: layout drawing → topology (segments, points, crossings, slips, mapping, line tracks, possible paths) | M | 1 |
| 10 | Planner: reading and re-reading level 2 (`UpdateFromSource` extended), reporting unmapped tracks, hall placement as the start | P | 9 |
| 11 | Dispatch: level 2 from the plan through the data provider; trains on their actual tracks; the free-track display fallback | D | 6, 8, 10 |
| 12 | Optional: Y moves onto the style packages | Y | 5 |
