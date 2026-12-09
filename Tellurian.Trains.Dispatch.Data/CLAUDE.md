# About this project

This project contains data providers implementing interfaces for Tellurian Trains Dispatch.

## Data Providers

### IBrokerDataProvider
Provides initial layout and train configuration to the Broker.

**Implementation:**
- **TimetableBrokerDataProvider** - Converts a plan of `Tellurian.Trains.Models.Timetables` to Dispatch domain types.
  - Plan rules are the model's and only consumed here (see root CLAUDE.md): `HasDispatcher`, `plan.SessionNumbersOf(train)`, `train.DispatchLegs`, `EffectiveCompany`, `SessionStart`. Never re-implement them here; add missing ones to the model as extension blocks.
  - A track stretch's exit side at each end is the model's `StartSide`/`EndSide` (Tellurian.Trains.Models 1.1.5 or later).
  - A station's language is its country's first language (`Layout.CountryById(location.CountryId).PrimaryLanguage`),
    else the plan's `DefaultLanguage`; the model's report-culture rule is not used, as it follows a report setting.
  - Dispatch-only additions: one `Train` per session it runs (times offset by whole days), and merging a one-dispatcher leg at a junction worked from afar with the leg beyond it.
- **ScheduleDatabase** (`Database/`) - Holds one complete `Plan` in any EF Core database via `Tellurian.Trains.Models.Timetables.Database` (`PlanDbContext`).
  - `ImportPlanFileAsync` imports a Timetable Planner plan file (JSON); `CreateBrokerDataProvider` runs the broker from the database.
  - Test data: `Tellurian.Trains.Dispatch.Data.Tests/TestData/Varnamo-Moduldagar.json` is a real Planner plan file (schema 5).

### ITrainRegisterProvider
Keeps the train register, the record the broker replays on a restart (see root CLAUDE.md).

**Implementations:**
- **CsvTrainRegisterProvider** - `train-register.csv`, each entry written through to disk before it is acted on
- **InMemoryTrainRegisterProvider** - In-memory register for testing

### ICompositeStateProvider / IStateProvider
Not used by the server since the train register; kept for brokers made with it.
Persists and restores dispatch and train state changes.

**Implementations:**
- **InMemoryCompositeStateProvider** - In-memory state for testing (no persistence)
- **CsvCompositeStateProvider** - Event-sourced persistence using CSV files
  - `CsvTrainStateProvider` - Records train state changes
  - `CsvDispatchStateProvider` - Records dispatch state changes and signal passages

### Clock
None here: Train Dispatch does not fetch the time. A source of time in the server pushes it to the injected `ITime`
service, as a `TimeSpan` whose `Days` is the operating day (session).
