# AGENTS.md — Module: Dashboard

## 1. Module purpose

Read model of the application. It receives the integration events of the other modules and keeps them as projections ready to be charted. Today it projects **BodyMetrics** (weight, perimeters, skinfolds, body fat; charts in the "Evolución" tab of the BodyMetrics page), the **sex of the UserProfile** (for the fat percentage), **Training** (finished sessions with their sets; charts in the home and in the "Progreso" section) **Nutrition** (days of the diary) and **NEAT** (activities outside training). It also answers most of the tools of the MCP server (`App/LightWeight.Mcp`). It can rebuild the projections of a user by asking the source modules to publish their state again. See `Dashboard.md` for the functional description.

## 2. Shape of the module

**No Domain layer, on purpose.** There are no aggregates nor invariants: the dashboard only copies what happened in other modules. The layers are:

- **Application**: projections (plain classes), the store interface, the projectors (`IIntegrationEventHandler<T>`), the `RebuildProjections` command, the read queries and the calculations. It references `LightWeight.Shared` directly.
- **Infrastructure**: `DashboardDbContext`, the projection stores (BodyMetrics, Training, UserProfile, Nutrition, Neat), migrations.
- **Api**: `MapDashboardEndpoints`.

### Projections (`Application/Projections/BodyMetrics`)
- `WeightProjection`, `PerimetersProjection`, `SkinFoldsProjection`, `BodyFatProjection`: key `MeasurementId` (the id of the source measurement), plus `UserId` and `MeasuredAt`.
- `IBodyMetricsProjectionStore`: `Upsert…`/`Delete…` per kind and `ClearUserAsync`. **Each operation saves at once** (one event, one write). Reads: `Get{Weights,Perimeters,SkinFolds,BodyFat}Async(userId)`, the whole history from the oldest (`AsNoTracking`).

### Projectors (`Application/Projectors/BodyMetrics`)
- `WeightProjector`, `PerimetersProjector`, `SkinFoldsProjector`, `BodyFatProjector`: `…Recorded` → upsert, `…Deleted` → delete.

### Queries (`Application/Queries/BodyMetrics`)
- `GetWeightEvolution` → `{ Points[{MeasuredAt, Weight}], WeeklyAverages[{WeekStart, Average, Count}] }`.
- `GetPerimetersEvolution` / `GetSkinFoldsEvolution` → one point per measurement with every field (null if not measured; skinfolds include `Summatory` and `FatPercentage`).
- `GetBodyFatEvolution` → registered body fat with its `Source`, range, reliability and notes. The Yuhasz percentage is not here: it comes with the skinfolds. **Sources are never mixed in one series.**

### UserProfile (`Projections/UserProfile`, `Projectors/UserProfile`)
- `UserProfileProjection` (key `UserId`, `Sex`) and `IUserProfileProjectionStore` (`UpsertAsync`, `GetSexAsync`).
- `UserProfileProjector`: `userprofile.profile.recorded.v1` → upsert.
- `Calculations/BodyFat.EstimatePercentage(summatory, sex)`: Yuhasz, the same formula as `SkinFolds.CalculateEstimatedFatPercentage` in bodymetrics (`0.1051·Σ + 2.585` men, `0.1548·Σ + 3.580` women), rounded to 2 decimals; null without the six skinfolds or without the sex. **If the formula changes in bodymetrics, change it here too.** Calculated when reading with the current sex, so a change of sex recalculates the whole history.

### Training (`Projections/Training`, `Projectors/Training`, `Queries/Training`, `Calculations/Training`)
- `TrainingSessionProjection` (key `SessionId`, with the cycle ids, the wellbeing and the optional location) and `TrainingSetProjection` (key `SetId`, with what was performed and the facts of its planned set).
- `TrainingSessionProjector`: `training.session.finished.v1` → `ITrainingProjectionStore.UpsertSessionAsync(session, sets)`, which upserts the session and **replaces its sets in one save**.
- `TrainingLocationProjector`: `training.location.renamed.v1` → updates `LocationName` in the sessions of that location.
- Queries: `GetTrainingVolume`, `GetTrainingSessions` (load, RPE, wellbeing and nutrition), `GetTrainingLocations`, `GetExercisesProgress` (optional `ExercisesMacrocycleId` and `MarksMacrocycleId`, independent), `GetExerciseProgress` (optional `MacrocycleId`; null → 404, performed but not in the macrocycle → empty lists). The filter is `ExerciseHistory.InMacrocycle`, applied in memory after building the whole history. Both exercise queries also filter by location (`LocationId` / `UnassignedLocation`).
- Calculations: `OneRepMax`, `RepZones`, `ExerciseHistory` (an exercise in a session: its sets, zone and estimates; plus `Trend`), `SetFatigue`, `SessionLoad`, `WeeklyVolume`. Formulas and limits in `Dashboard.md` → Calculations.

### Nutrition (`Projections/Nutrition`, `Projectors/Nutrition`, `Queries/Nutrition`, `Calculations/Nutrition`)
- `NutritionDayProjection` (key `DiaryDayId`, `Date` as `DateOnly`) and `INutritionProjectionStore` (`UpsertDayAsync`, `DeleteDayAsync`, `ClearUserAsync`, `GetDaysAsync`).
- `NutritionDayProjector`: `nutrition.day.recorded.v1` → upsert, `nutrition.day.deleted.v1` → delete.
- `GetNutritionEvolution` (`GET /nutrition/weekly`) and the `Nutrition` field of `GetTrainingSessions`, both calculated when reading in `NutritionCalculations` (rules in `Dashboard.md` → Calculations). The session's day is its `StartedAt` in Europe/Madrid (`shared/Types/UserCalendar`): do not cut it in UTC like the weight weeks.

### Neat (`Projections/Neat`, `Projectors/Neat`, `Queries/Neat`, `Calculations/Neat`)
- `ActivityProjection` (key `ActivityLogId`) and `IActivityProjectionStore`; `ActivityProjector`: `neat.activity.recorded.v1` → upsert, `neat.activity.deleted.v1` → delete.
- `GetActivityEvolution` (`GET /activity/weekly`) and `ActivityWeeks` of `GetMcpNutritionHistory`, both from `ActivityCalculations.Weeks`. The kcal are approximate: never subtract them from the eaten ones, and a week without logs is left out (no data, not 0).

### MCP (`Queries/Mcp`)
- `GetMcp{Overview,BodyComposition,TrainingLoad,StrengthProgress,ExerciseDetail,NutritionHistory}`: bounded versions (weeks, limits) of the same data for the tools of `App/LightWeight.Mcp`. They reuse the stores and `Calculations/`: a rule must give the same number in the charts and in the MCP.
- **Read-only.** The tools live in the MCP project, not here, and take the user from the token. Their descriptions explain what each metric means and its limits, so keep them in step when a calculation changes.

### Calculations (`Application/Calculations`)
- `WeeklyAverages`: pure and static. Groups by ISO week (Monday 00:00 UTC to Sunday), average rounded to 2 decimals, weeks without values do not appear.
- Calculated **when reading**, not stored: a few hundred points per user, and nothing more to keep in sync or rebuild.
- It lives in Application and not in a Domain project because it protects no invariant (it only reads valid data). If calculations with rules of their own appear (fat %, energy balance), `Calculations/` can be moved to a `LightWeight.Dashboard.Domain` project as is.

## 3. Non-obvious rules

- **Projectors must be idempotent and must not throw for existing or missing data.** `…Recorded` arrives on register, on correct and during a rebuild: always upsert. Deleting a missing row does nothing. They run inside the request of the source module, after its commit: `EventPublisher` logs an exception here and continues, so it leaves the projection behind without any error for the user.
- **Upsert = find by id, then overwrite every value or add** (`CurrentValues.SetValues`). A correction can turn a value into null, so never merge field by field.
- **Deletes filter by `MeasurementId` and `UserId`**, so an event can never remove a row of another user.
- **The training sets are matched by `SetId` when a session is written again** (overwrite / add / remove the missing ones), never deleted and re-inserted: EF Core cannot track a deleted and a new entity with the same key in one save.
- **The analysis rules belong here, not in training.** Training publishes facts (performed set + its planned set); which muscles a set counts (planned ones, or the exercise's for an extra set), the zones (≤ 6 / 7–15 / ≥ 16), the 1RM limits (less precise over 15, none over 30) are constants of `Calculations/Training`. Changing them needs no change in training nor a new event version.
- **Mini-sets arrive as ordinary sets**: the event has no mark for them, so each one adds 1 to the weekly volume and to the total sets of the session. None gives a 1RM, because they carry a technique.
- **Effort zones are never mixed**: fatigue and trend only compare an exercise with itself **in the same zone**.
- **Rebuild order matters**: `ClearUserAsync` first, then publish `RebuildRequestedIntegrationEvent`. Emptying afterwards would delete what the sources just published. The tests check the order (`Received.InOrder`).
- **The dashboard does not know its sources.** The rebuild only publishes `dashboard.rebuild.requested.v1`; each source module subscribes and republishes its `…Recorded` events. Never query another module's tables or reference its assemblies.
- **Projections only store what the event carries.** Calculations that need other data wait until that data arrives through an event (the fat percentage waited for the sex of UserProfile).
- **The rebuild does not empty the profile projection**: a profile cannot be deleted, so nothing stale can stay. UserProfile answers the rebuild and the upsert overwrites it.
- **Dates are UTC** (`timestamp with time zone`). They come already normalized from the source events.
- **Time comes from `IClock`**, never `DateTime.UtcNow`.
- **The shared mediator does not validate queries**: the query handlers check the user themselves.
- **Weeks are cut in UTC.** Morning weigh-ins in Spain never change week; if that ever matters, pass the user's time zone to `WeeklyAverages`.

## 4. Database schema

- **Schema**: `dashboard` (PostgreSQL, created by FluentMigrator, mapped by EF Core)
- **Tables**:

| Table | Columns | Indexes |
|-------|---------|---------|
| `dashboard_BodyWeights` | `MeasurementId` (uuid PK), `UserId`, `MeasuredAt` timestamptz, `Weight` decimal(5,2) | `Ix_BodyWeights_UserId_MeasuredAt` |
| `dashboard_BodyPerimeters` | `MeasurementId` (PK), `UserId`, `MeasuredAt`, `Neck`, `RightArmRelaxed`, `RightArmTensioned`, `LeftArmRelaxed`, `LeftArmTensioned`, `Chest`, `Shoulder`, `Waist`, `Hip`, `Abs`, `RightThigh`, `LeftThigh`, `RightCalf`, `LeftCalf` (decimal(5,2) null) | `Ix_BodyPerimeters_UserId_MeasuredAt` |
| `dashboard_TrainingSessions` | `SessionId` (uuid PK), `UserId`, `MacrocycleId`, `MesocycleId`, `MicrocycleId`, `WeekNumber`, `Name`, `StartedAt`, `FinishedAt`, `Motivation`, `Sleep`, `Doms`, `LocationId?`, `LocationName?` (100) | `Ix_TrainingSessions_UserId_StartedAt`, `Ix_TrainingSessions_UserId_LocationId` |
| `dashboard_TrainingSets` | `SetId` (uuid PK), `SessionId`, `UserId`, `Order`, `ExerciseId`, `ExerciseName`, `Repetitions`, `Weight` decimal(8,2), `Rpe` decimal(3,1), `IsBodyWeight`, `Technique?`, `IsPlanned`, `ExerciseMuscleGroups` text[], `PlannedMuscleGroups` text[]?, `PlannedMinReps?`, `PlannedMaxReps?` | `Ix_TrainingSets_UserId_ExerciseId`, `Ix_TrainingSets_SessionId` |
| `dashboard_BodySkinFolds` | `MeasurementId` (PK), `UserId`, `MeasuredAt`, `Abdominal`, `Suprailiac`, `Tricipital`, `Subscapular`, `Thigh`, `Calf`, `Summatory` (decimal(5,2) null) | `Ix_BodySkinFolds_UserId_MeasuredAt` |
| `dashboard_BodyFat` | `MeasurementId` (PK), `UserId`, `MeasuredAt`, `Percentage`, `MinPercentage?`, `MaxPercentage?` decimal(5,2), `Source` varchar(32), `ReliabilityScore?`, `Notes?` (800) | (`UserId`, `MeasuredAt`) |
| `dashboard_UserProfiles` | `UserId` (uuid PK), `Sex` varchar(20) | — |
| `dashboard_NutritionDays` | `DiaryDayId` (uuid PK), `UserId`, `Date` date, `Calories` decimal(7,2), `Protein`/`Carbohydrate`/`Fat` decimal(6,2) | `Ix_NutritionDays_UserId_Date` |
| `dashboard_Activities` | `ActivityLogId` (uuid PK), `UserId`, `Date` date, `Name` (100), `Times`, `CaloriesPerTime`, `MinutesPerTime?` | `Ix_Activities_UserId_Date` |

- Unlike bodymetrics, the skinfold **summatory is stored**: it is what the charts show.
- **Migrations**: `Infrastructure/Migrations/2026101510xx_*` (bodymetrics), `2026102310xx_*` (training), `2026111011xx_*` (userprofile), `2026111911xx_*` (nutrition), `202612110930` (location), `202612231600` (body fat) and `202612241100` (neat). **Every module shares one FluentMigrator runner and the `VersionInfo` table**: a new version must not exist in any other module.

## 5. Folder structure

```
dashboard/
├── LightWeight.Dashboard.Application/
│   ├── Projections/{BodyMetrics,Training,UserProfile,Nutrition,Neat}/   # projections + stores
│   ├── Projectors/{BodyMetrics,Training,UserProfile,Nutrition,Neat}/    # integration event handlers
│   ├── Commands/RebuildProjections/
│   ├── Queries/BodyMetrics/       # Get{Weight,Perimeters,SkinFolds,BodyFat}Evolution
│   ├── Queries/Training/          # volume, sessions, locations, exercises progress
│   ├── Queries/Nutrition/         # weeks of the diary
│   ├── Queries/Neat/              # weeks of activity
│   ├── Queries/Mcp/               # bounded queries for the MCP server
│   ├── Calculations/              # WeeklyAverages; Training/: OneRepMax, RepZones, ExerciseHistory, SetFatigue, SessionLoad, WeeklyVolume; Nutrition/; Neat/; BodyFat
│   └── DependencyInjection.cs     # AddDashboardApplication
├── LightWeight.Dashboard.Infrastructure/
│   ├── Configurations/            # EF configurations of the projections
│   ├── Migrations/                # FluentMigrator
│   ├── Persistence/               # DashboardDbContext and the projection stores
│   └── DependencyInjection.cs     # AddDashboardInfrastructure, AddDashboardModule
├── LightWeight.Dashboard.Api/
│   └── DashboardModule.cs         # MapDashboardEndpoints (/api/dashboard): POST /rebuild, GET /bodymetrics/{weight,perimeters,skinfolds,body-fat}, GET /training/{volume,sessions,locations,exercises,exercises/{id}}, GET /nutrition/weekly, GET /activity/weekly
└── testing/LightWeight.Dashboard.UnitTests/   # Application/ + Fakes/ (in-memory stores, TrainingData builder)
```

Host: `App/LightWeight.App/Program.cs` calls `AddDashboardModule(configuration)` and `MapDashboardEndpoints()`. The `Dockerfile` copies the three `.csproj` (there is no Domain project).

Frontend: `frontend/LightWeight/src/app/Modules/Dashboard` — `data/dashboard-api.service.ts`, `state/body-metrics-charts.store.ts`, `UI/line-chart` (generic time chart over ng2-charts' `BaseChartDirective`, linear X axis with timestamps), `UI/body-metrics-charts` (the charts of the tab; "Recalcular" commented out) and `UI/chart-theme.ts` (colors). The charts are embedded in the "Evolución" tab of the BodyMetrics page; Chart.js is registered in the `providers` of `BodyMetricsCharts` so it only loads with that tab. Series colors: the first 4 slots of a categorical palette validated for color blindness on the card surface — never more than 4 series per chart, and a field keeps its color while selected (`UI/series-selection.ts`).

Training: `UI/training-overview` (home: load, RPE and recovery in `UI/session-load-chart`; weekly volume in `UI/stacked-bar-chart`), `Dashboard.Routes.ts` → `/progress` (`UI/progress-list`, `UI/exercise-progress`), stores `training-overview.store.ts` and `exercise-progress.store.ts`, Spanish labels in `UI/training-labels.ts`. Line and bar charts share `UI/time-chart-options.ts` (time axis, theme, tooltip with title/note/extra lines per point).

## 6. Dependencies

- **Depends on**: `LightWeight.Shared` (mediator, messaging, `IClock`, contracts, migrations).
- **Shared services**: `IMediator`, `IEventPublisher`, `IClock` and the validation pipeline are registered with `TryAdd`/existence checks, like in the other modules.
- **Integration events consumed**: `bodymetrics.{weight,perimeters,skinfolds,bodyfat}.{recorded,deleted}.v1`, `training.session.finished.v1`, `training.location.renamed.v1`, `userprofile.profile.recorded.v1`, `nutrition.day.{recorded,deleted}.v1`, `neat.activity.{recorded,deleted}.v1`.
- **Integration events published**: `dashboard.rebuild.requested.v1` (answered by BodyMetrics, Training, UserProfile, Nutrition and Neat).

## 7. Current state

**Done:** BodyMetrics, Training, UserProfile, Nutrition and Neat projections, rebuild (answered by every source), read queries and calculations (weekly averages; fat percentage; 1RM, zones, volume, fatigue, session load, trend), filters by location, body fat by source, queries for the MCP server, host registration, unit tests, frontend charts (Evolución tab with the fat percentage card, home, Progreso).

**Pending:**
- Progreso is filtered by the active macrocycle (done). Pending: a mesocycle filter (`MesocycleId` is already stored), cycle events from Training to choose any past cycle, and their date ranges for the body measurement charts.

## 8. Things NOT to do in this module

- Do NOT add a Domain layer or business rules: decisions belong to the source modules.
- Do NOT write projectors that throw for duplicated or missing data, nor that depend on the order of arrival beyond upsert/delete.
- Do NOT read other modules' tables or reference their projects: only integration events.
- Do NOT emit events other than the rebuild request.
- Do NOT reuse migration versions of other modules (shared `VersionInfo`).
- Do NOT introduce an outbox (or any async delivery) without revisiting the decision in `Dashboard.md` → Open Notes: rare inconsistencies are accepted and repaired with the rebuild.
