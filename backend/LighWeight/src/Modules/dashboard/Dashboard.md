# Module: Dashboard

## Responsibility

The aggregation and visualization module. It consumes the integration events published by the other modules and keeps them as **projections**: read models in its own schema, shaped for charts (evolution of body weight, perimeters, skinfolds and, in the future, training volume, calories, NEAT...). It is the only module that **only receives events**: its output is for the user (views and charts), not for other modules.

It does not decide anything: it records what already happened elsewhere. That is why it has **no Domain layer** (no aggregates, no invariants) — only Application, Infrastructure and Api. Its tables can be emptied and rebuilt at any time from the source modules.

## Projections

### BodyMetrics (implemented)

| Projection | Table | Fed by | Content |
|---|---|---|---|
| `WeightProjection` | `dashboard_BodyWeights` | `bodymetrics.weight.{recorded,deleted}.v1` | `MeasuredAt`, `Weight` (kg) |
| `PerimetersProjection` | `dashboard_BodyPerimeters` | `bodymetrics.perimeters.{recorded,deleted}.v1` | `MeasuredAt`, the 14 perimeters (cm, null if not measured) |
| `SkinFoldsProjection` | `dashboard_BodySkinFolds` | `bodymetrics.skinfolds.{recorded,deleted}.v1` | `MeasuredAt`, the 6 skinfolds (mm) and `Summatory` (null without the six) |
| `BodyFatProjection` | `dashboard_BodyFat` | `bodymetrics.bodyfat.{recorded,deleted}.v1` | `MeasuredAt`, `Percentage`, `Source` (PhotoAi, Bioimpedance, Dexa, Manual), optional range, reliability and notes |

All of them are keyed by the `MeasurementId` of bodymetrics and indexed by `(UserId, MeasuredAt)`, which is how the charts read them.

### Training (implemented)

| Projection | Table | Fed by | Content |
|---|---|---|---|
| `TrainingSessionProjection` | `dashboard_TrainingSessions` | `training.session.finished.v1`, `training.location.renamed.v1` | Cycle ids (`MacrocycleId`, `MesocycleId`, `MicrocycleId`), `WeekNumber`, `Name`, `StartedAt`, `FinishedAt`, optional `LocationId`/`LocationName`, and the wellbeing it started with (`Motivation`, `Sleep`, `Doms`, 1-10) |
| `TrainingSetProjection` | `dashboard_TrainingSets` | `training.session.finished.v1` | Each set: `Order`, exercise, `Repetitions`, `Weight`, `Rpe`, `IsBodyWeight`, `Technique`, `IsPlanned`, `ExerciseMuscleGroups` (text[]) and, from its planned set, `PlannedMuscleGroups` (text[]) and `PlannedMinReps`/`PlannedMaxReps` (null for an extra set) |

Keyed by the ids of training; sessions indexed by `(UserId, StartedAt)`, sets by `(UserId, ExerciseId)` and `SessionId`. Storing the cycle ids makes the future macrocycle/mesocycle filter a plain `WHERE`.

### Nutrition (implemented 2026-11-19)

| Projection | Table | Fed by | Content |
|---|---|---|---|
| `NutritionDayProjection` | `dashboard_NutritionDays` | `nutrition.day.{recorded,deleted}.v1` | `Date` (calendar day, Europe/Madrid), `Calories` (kcal), `Protein`, `Carbohydrate`, `Fat` (g) |

Keyed by the `DiaryDayId` of nutrition, indexed by `(UserId, Date)`. The data comes from the user's FatSecret diary (DeviceIntegration → Nutrition → here), up to the previous night.

### NEAT (implemented 2026-12-24)

| Projection | Table | Fed by | Content |
|---|---|---|---|
| `ActivityProjection` | `dashboard_Activities` | `neat.activity.{recorded,deleted}.v1` | `Date` (calendar day, Europe/Madrid), `Name`, `Times`, `CaloriesPerTime` (approximate kcal), `MinutesPerTime` |

Keyed by the `ActivityLogId` of neat, indexed by `(UserId, Date)`.

## Calculations

| Calculation | Where | Rule |
|---|---|---|
| Weekly average of the weight | `Application/Calculations/WeeklyAverages.cs` | ISO weeks (Monday 00:00 to Sunday, UTC); average of the weigh-ins of the week rounded to 2 decimals; weeks without weigh-ins do not appear |
| Estimated 1RM | `Calculations/Training/OneRepMax.cs` | Epley counting the repetitions in reserve (RIR = 10 − RPE): `weight × (1 + (reps + RIR) / 30)`. E.g. 100 kg × 10 @ RPE 8 → 140 kg. Not estimated for body weight sets, sets with a technique (drop set, cluster, myo-rep, rest-pause, and their mini-sets), without load, or with reps + RIR over **30**; flagged **less precise** over **15** |
| Repetition zone | `Calculations/Training/RepZones.cs` | Of an exercise in a session, from the **planned range of its first set** (its middle: 8–10 → 9); an extra set uses the repetitions performed. **Strength ≤ 6, hypertrophy 7–15, endurance ≥ 16** |
| Weekly volume | `Calculations/Training/WeeklyVolume.cs` | Per training week (microcycle, drawn at its first session). Each set adds 1 to every muscle group of its **planned set**; an extra set, to the ones of the **exercise**. Each mini-set counts as one more set |
| Fatigue between sets | `Calculations/Training/SetFatigue.cs` | Per exercise and session, with the sets that can be estimated in their order: `(1RM₁ − 1RMₙ) / 1RM₁ × 100` from the first to the second and to the last set (negative if it improved). Needs two sets; labelled with its zone so efforts are never mixed |
| Session load | `Calculations/Training/SessionLoad.cs` | Per session, ordered from the oldest: `TotalSets` (every set performed: planned, extra, body weight and techniques) and `AverageRpe` (average RPE of sets with `Rpe > 0`, rounded to 1 decimal, null when none has RPE). Independent of 1RM estimations so every session has data |
| Trend of an exercise | `ExerciseHistory.Trend` | Best estimated 1RM of the last session against the previous session in the same zone, in % |
| Nutrition around a session | `Calculations/Nutrition/NutritionCalculations.AroundSession` | The day of the session is its `StartedAt` in **Europe/Madrid** (`shared/Types/UserCalendar`), like the diary days. **Previous day**: kcal and carbohydrate in g/kg; **same day**: kcal; **protein of the 7 days before** in g/kg, only with **4 or more** days of diary. Null when there is nothing around it |
| Body weight for the g/kg | `NutritionCalculations.BodyWeightAt` | The weekly average of the week of the day, or the closest earlier one; before the first weigh-in, the first. No weigh-ins → the g/kg are null, the kcal are kept |
| Weeks of the diary | `NutritionCalculations.Weeks` | Monday to Sunday (calendar days); average kcal of the days **with diary**, the number of those days (1-7) and protein per kg. The reference of the chart is the average kcal of **every** day with diary; "last 4 weeks" is the average of the last 28 days |
| Weeks of activity | `Calculations/Neat/ActivityCalculations.Weeks` | Monday to Sunday (calendar days); **total** approximate kcal, times and days with some activity. Weeks without any do not appear: they are "no data", not 0 kcal. Never subtracted from the eaten kcal |

The training calculations run **when reading** from the projections (pure functions with unit tests): changing a rule is a code change, no "Rebuild" needed.

Calculations are done **when reading**, not stored as projections: the volumes are small and there is nothing more to keep in sync. They are pure functions in Application instead of a Domain layer, because they protect no invariant; they will move to a Domain project if calculations with rules of their own appear (fat percentage, energy balance).

## Events Subscribed To

| Integration event | Origin | Action |
|---|---|---|
| `bodymetrics.weight.recorded.v1` | BodyMetrics | Upsert the weight by `MeasurementId` |
| `bodymetrics.weight.deleted.v1` | BodyMetrics | Delete the weight (nothing if it does not exist) |
| `bodymetrics.perimeters.recorded.v1` | BodyMetrics | Upsert the perimeters |
| `bodymetrics.perimeters.deleted.v1` | BodyMetrics | Delete the perimeters |
| `bodymetrics.skinfolds.recorded.v1` | BodyMetrics | Upsert the skinfolds and their summatory |
| `bodymetrics.skinfolds.deleted.v1` | BodyMetrics | Delete the skinfolds |
| `bodymetrics.bodyfat.recorded.v1` | BodyMetrics | Upsert the body fat percentage |
| `bodymetrics.bodyfat.deleted.v1` | BodyMetrics | Delete the body fat percentage |
| `training.session.finished.v1` | Training | Upsert the session and replace its sets (no duplicates if it arrives twice) |
| `training.location.renamed.v1` | Training | Update `LocationName` on every session of that user at that location |
| `nutrition.day.recorded.v1` | Nutrition | Upsert the day by `DiaryDayId` |
| `nutrition.day.deleted.v1` | Nutrition | Delete the day (nothing if it does not exist) |
| `neat.activity.recorded.v1` | NEAT | Upsert the activity by `ActivityLogId` |
| `neat.activity.deleted.v1` | NEAT | Delete the activity (nothing if it does not exist) |

`…recorded` arrives when a measurement is registered, when it is corrected and when it is published again during a rebuild, so the projectors always **upsert**. Applying the same event twice leaves the same result.

## Events Emitted

| Integration event | Name | Payload | Raised when |
|---|---|---|---|
| `RebuildRequestedIntegrationEvent` | `dashboard.rebuild.requested.v1` | `UserId`, `OccurredAtUtc` | The user asks to rebuild their projections |

It is not a notification of something that happened in the dashboard, but a request to the source modules. Contract: `shared/Contracts/Dashboard/DashboardIntegrationEvents.cs`.

## Rebuild

Events live in memory during the request that raises them: they are **not stored anywhere** (by design there is no outbox nor event store, see Open Notes), so they cannot be replayed. To rebuild, the sources regenerate them from their current state:

1. `POST /api/dashboard/rebuild` → `RebuildProjectionsCommand(UserId)`.
2. The dashboard **empties every projection of the user** (this also removes the measurements whose `…deleted` event it missed).
3. It publishes `dashboard.rebuild.requested.v1`.
4. Each subscribed source module (BodyMetrics, Training, UserProfile, Nutrition, NEAT) publishes a `…recorded` event for every row of that user.
5. The same projectors fill the tables again.

The dashboard does not know which modules answer: a new source only has to subscribe to the event. Rebuilding twice gives the same result, and other users are never touched.

## API

All endpoints require authentication and work on the projections of the authenticated user (`/api/dashboard`).

| Method | Route | Body | Response |
|--------|-------|------|----------|
| `POST` | `/rebuild` | — | 204 — projections of the user rebuilt from the sources |
| `GET` | `/bodymetrics/weight` | — | `{ points: [{ measuredAt, weight }], weeklyAverages: [{ weekStart, average, count }] }` — whole history, from the oldest |
| `GET` | `/bodymetrics/perimeters` | — | `[{ measuredAt, neck, …, leftCalf }]` — whole history, null if not measured |
| `GET` | `/bodymetrics/skinfolds` | — | `[{ measuredAt, abdominal, …, calf, summatory, fatPercentage }]` — whole history, summatory only with the six; fatPercentage also needs the sex of the user |
| `GET` | `/bodymetrics/body-fat` | — | `[{ measuredAt, percentage, source, minPercentage, maxPercentage, reliabilityScore, notes }]` — whole history, from the oldest |
| `GET` | `/training/volume` | — | `[{ microcycleId, weekNumber, startedAt, setsByMuscle: { "Chest": 12, … } }]` |
| `GET` | `/training/sessions` | `?macrocycleId=` (optional) | `[{ sessionId, name, weekNumber, startedAt, totalSets, averageRpe, motivation, sleep, doms, nutrition, locationId, locationName }]`; `nutrition` = `{ previousDayCalories, previousDayCarbohydratePerKg, sameDayCalories, proteinPerKgLast7Days }` (each null without diary or weight) or null |
| `GET` | `/training/locations` | `?macrocycleId=` (optional) | `{ locations: [{ id, name }], hasUnassigned }` — distinct locations present in finished sessions (including soft deleted ones) |
| `GET` | `/nutrition/weekly` | — | `{ averageCalories, recentCalories, weeks: [{ weekStart, calories, daysLogged, proteinPerKg }] }` — whole history of the diary, from the oldest |
| `GET` | `/activity/weekly` | — | `[{ weekStart, calories, times, activeDays }]` — only the weeks with activity, from the oldest |
| `GET` | `/training/exercises` | `?exercisesMacrocycleId=` (only the exercises performed in it), `?marksMacrocycleId=` (sessions, 1RM and trend with its sessions only; 0 / null when it has none), `?locationId=` / `?unassignedLocation=true` (marks of that location only). Independent, all optional | `[{ exerciseId, name, lastPerformedAt, sessions, lastEstimatedOneRepMax, trend, lastLocationId, lastLocationName }]`, from the most recently trained (`lastPerformedAt` always from the whole history) |
| `GET` | `/training/exercises/{exerciseId}` | `?macrocycleId=`, `?locationId=` / `?unassignedLocation=true` (only matching sessions; empty lists when there are none) | `{ name, progression[…], fatigue[{ performedAt, zone, firstToSecond, firstToLast }], recentSessions[…], locations, hasUnassignedLocation }`; **404** if the user never performed it (same answer for an id that does not exist, so other users' data cannot be probed) |

The MCP server (`App/LightWeight.Mcp`) does not use these endpoints: it sends the bounded queries of `Application/Queries/Mcp` through the mediator.

## Frontend

The charts are grouped by area: body measurements (and, in the future, nutrition) on one side, training on another. The body measurement charts are the **"Evolución" tab of `/bodymetrics`**, built with Chart.js through ng2-charts:

* **Peso**: the weekly average as the main line, with a gradient area and its last value written at the end (drawn in the middle of its week); each weigh-in as a faint dot behind it. With FatSecret diary it becomes **Peso y calorías** (the "hybrid" chosen on 2026-11-19 in https://claude.ai/artifact/8TDpDhJw6Pun4BxBQG6jtA): two tiles (kcal/day of the last 4 weeks, kg/week of the weight over the last 3+ weeks), the weight chart, and under it the **kcal of each week as bars above or below the user's average** (`UI/deviation-bar-chart`), lighter the fewer days with diary (7 / 6 / 5 / ≤4), on the same dates. One axis per chart on purpose: a double axis makes the relation depend on the chosen scales.
* **Proteína** (only with diary and weigh-ins): weekly g/kg with the orientative band 1,6–2,2 (`referenceBand` plugin).
* **Actividad** (only with activities logged): approximate kcal of each week as bars, with the times and the days in the tooltip.
* **Perímetros**: the perimeters chosen with a selector (waist by default, up to 4 at once). Below, "Cambio desde la primera medida": horizontal bars with the cm gained or lost by each selected perimeter (only with two or more measurements), in the color of its line.
* **Sumatorio de pliegues**: only the measurements with the six skinfolds.
* **Pliegues**: the skinfolds chosen with a selector (up to 4). Separate from the summatory because their scales are very different (one axis per chart).
* **% graso**: one series per source (skinfolds with Yuhasz, AI, DEXA, bioimpedance, manual), never joined, because their precision is different.
* **Recalcular**: commented out in the template. `POST /rebuild` stays available as a repair tool.

Common to every time chart (`time-chart-options.ts`, `chart-plugins.ts`): a dashed vertical line at the hovered date, the current value written at the end of the main lines (`endLabel`), axis numbers in Barlow Condensed and a compact tooltip with no arrow. The bars over time take their width from the median gap between their dates (`bar-width.ts`), not the smallest one as Chart.js does, so two sessions on one day or two weeks started together do not turn every bar into a line. Chosen on 2026-11-18 from a mock with options per chart (https://claude.ai/artifact/MSC4MQKBh8RU834buLQeiU).

Training charts:

* **Home** (below the current week):
  * **Carga, esfuerzo y recuperación** (1RM lives exclusively in `/progress`): period selector **`Últimas 12` (default) · `Últimas 24` · `Macrociclo actual`** (no location filter, since fatigue and wellbeing belong to the user, not the gym), 4 KPI summary tiles (sessions/total sets, average RPE, average sleep, average DOMS), a categorical SVG chart (`UI/session-load-chart`) combining **total sets bars** with the **average RPE line**, and below it an aligned **wellbeing heatmap** (sleep, DOMS, motivation). When some session has FatSecret diary around it, a **Bienestar | Nutrición** tab switcher offers previous-day kcal, carbs (g/kg) and (only when present) 7-day protein (g/kg), showing `—` for days without diary. Clicking any bar or cell updates the structured **selected-session detail card** at the bottom.
  * **Weekly volume** per muscle group (chips, up to 4) as stacked bars: the height is the total of the selected groups, shown in the tooltip.
  * **Recalcular**: commented out in the template. Sessions finished before the event existed need one call to `POST /rebuild` to reach the charts.
* **Progreso** (`/progress`, in the Entrenamiento menu):
  * **Estado de tu fuerza** card above the list (reacting to the exercises, marks and location filters): segmented summary bar (`↑ Suben` ≥ +2 %, `= Estables` ±2 %, `↓ A vigilar` ≤ −2 %) plus two clickable columns (*Mayores subidas* and *A vigilar*) linking straight to `/progress/:exerciseId`; collapses to a compact hint with a shortcut to historical marks when no exercise has a comparison yet in the active macrocycle.
  * Quick trend filter chips (`Todos`, `↑ Suben`, `↓ A vigilar`, `Sin comparación`) combinable with the search bar.
  * The list of exercises: search, last session, current estimated 1RM, trend with arrow and number.
  * Two independent filters, "Macrociclo actual / Histórico" (both on the macrocycle by default, kept while the app is open): **Ejercicios** (which ones are listed) and **Marcas** (sessions, 1RM, trend and the detail). So the exercises of the current macrocycle can be seen with their historical marks. The active macrocycle comes from `GET /api/training/microcycle/current`; without one, both show the history.
  * **`/progress/:exerciseId`**: estimated 1RM (with area) and best weight, points only on hover except the hollow ones (less precise; the tooltip shows the wellbeing of the session), performance lost between sets by zone (1ª→2ª / 1ª→última), and the last 10 sessions as a table.

## Open Notes

* **Projections can get out of sync, and that is accepted by design.** The projectors run synchronously inside the request of the source module, after its commit. If a projector fails, the measurement is saved but the projection misses it; the failure is logged. In a modular monolith everything runs in the same process, so such a failure means a bug or an unhandled edge case: it is diagnosed with logs and repaired with "Rebuild". An outbox was evaluated and **discarded** (2026-10-16); do not add one without revisiting this decision.
* **A failing subscriber does not fail the request.** `EventPublisher` logs the event, the handler and the exception, and continues with the next subscriber, because the data of the user is already saved. The projection stays behind until a call to `POST /rebuild`, and a rebuild with a partial failure answers 204 with the error in the log only.
* **The rebuild is not atomic.** Emptying and refilling are separate writes; if it fails halfway, running it again leaves everything right.
* **Range:** Progreso filters by macrocycle (see Endpoints); with the marks filtered, the trend only compares inside the macrocycle (the first session of the macrocycle has no comparison). The other charts show the whole history. A mesocycle filter would be the same `WHERE` on `MesocycleId`. Choosing any past cycle (not only the active one) needs its list: Training would publish its cycle start/finish events for the selector and for the body measurement charts, where a cycle translates to its date range.
* **Fat percentage:** done. The dashboard keeps the sex from `userprofile.profile.recorded.v1` and calculates it when reading the skinfolds (`FatPercentage` in `GET /bodymetrics/skinfolds`), with the Yuhasz formula duplicated from bodymetrics.
* **Adding a source:** it publishes its integration events and subscribes to `dashboard.rebuild.requested.v1` (the last one was NEAT).
