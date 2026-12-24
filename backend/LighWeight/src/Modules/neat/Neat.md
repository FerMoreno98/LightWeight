# Module: NEAT

## Responsibility

Keeps the physical activity the user does **outside their training** (Training module): football now and then, a walk, a short exercise protocol while teleworking... The idea is not having to write anything down each time: the user creates the activity once, with its approximate kcal, and logs it with one tap (**+1**). The date sets itself.

What it does **not** do (on purpose, 2026-12-24):
- No MET calculation: the kcal are typed by the user. A formula would need the body weight of another module to give a number that is still approximate.
- No time of each repetition: only the total of the day.
- No step counter: steps are one more activity ("10.000 pasos, ~350 kcal") until a watch is integrated.
- It adds no sets to the volume of Training, and its kcal are never subtracted from the eaten ones.

## Aggregates

### `ActivityTemplate`

An activity of the user.

| Property | Type | Notes |
|---|---|---|
| `Name` | string (100) | Unique among the active ones of the user (case-insensitive) |
| `CaloriesPerTime` | int | Approximate kcal of doing it **once**, 1–5000 |
| `MinutesPerTime` | int? | Optional, 1–1440 |
| `Description` | string? (300) | Optional, e.g. "20 flexiones, 20 sentadillas, 20 zancadas" |

`Create`, `Update`, `Delete` (soft, like the Training locations). It raises no events: the other modules only need what was done.

### `ActivityLog`

What was done of an activity in a day: **one per template and day**.

| Property | Type | Notes |
|---|---|---|
| `TemplateId` | Guid | |
| `Date` | DateOnly | Calendar day of the user in **Europe/Madrid** |
| `Times` | int | 1–100 |
| `Name`, `CaloriesPerTime`, `MinutesPerTime` | | **Copy** of the template when the day was started |
| `TotalCalories` | int | `Times × CaloriesPerTime`, not stored |

- `Start(template, today)`: the first time of the day.
- `AddOne()` / `RemoveOne()`: +1 / −1. Taking back the last one deletes the log.
- `Correct(date, times, caloriesPerTime, today)`: from the history; the date cannot be in the future.

## Endpoints (`/api/neat`, authenticated)

| Method | Route | Body | Response |
|---|---|---|---|
| `GET` | `/templates` | — | `{ caloriesToday, templates: [{ id, name, caloriesPerTime, minutesPerTime, description, timesToday, caloriesToday }] }`, by name. The outer `caloriesToday` is the total of the day, also with the activities deleted afterwards |
| `POST` | `/templates` | `{ name, caloriesPerTime, minutesPerTime?, description? }` | `{ id }`; 409 if the name is repeated |
| `PUT` | `/templates/{id}` | same | 204; the days already logged do not change |
| `DELETE` | `/templates/{id}` | — | 204; the history is kept |
| `POST` | `/templates/{id}/log` | — | `{ timesToday }`: **+1** today |
| `DELETE` | `/templates/{id}/log` | — | `{ timesToday }`: **−1** today; 404 if there is none |
| `GET` | `/activities` | — | The latest 30 logs, from the most recent day |
| `PUT` | `/activities/{id}` | `{ date, times, caloriesPerTime }` | 204; 409 if that activity is already logged on the new day |
| `DELETE` | `/activities/{id}` | — | 204 |

## Events Emitted

| Integration event | Payload | When |
|---|---|---|
| `neat.activity.recorded.v1` | `ActivityLogId`, `UserId`, `Date`, `Name`, `Times`, `CaloriesPerTime`, `MinutesPerTime` | Logged, its times change, corrected, and for every log during a rebuild |
| `neat.activity.deleted.v1` | `ActivityLogId`, `UserId`, `Date` | The log is deleted |

Consumers upsert by `ActivityLogId`. Contracts: `shared/Contracts/Neat/NeatIntegrationEvents.cs`.

## Events Subscribed To

| Integration event | Origin | Action |
|---|---|---|
| `dashboard.rebuild.requested.v1` | Dashboard | Publish `neat.activity.recorded.v1` for every log of the user (read-only) |

## Frontend (`Modules/Neat`)

- **Home**: the card "Actividad de hoy" (`UI/activity-card`), with −1 / +1 per activity.
- **`/activity`** (from "Gestionar" in the card): the same card with edit and delete, the form and the history.
- **Evolución** (Dashboard): kcal per week. The MCP tool `get_nutrition_history` returns the same weeks.
