# AGENTS.md — Module: NEAT

## 1. Module purpose

Activity outside the training: templates created once and a counter of times per day. See `Neat.md` for the aggregates, the endpoints and the event contracts.

## 2. Non-obvious business rules

- **The server sets the date.** `LogActivity` and `UndoActivity` receive no date: it is `UserCalendar.Today(IClock.UtcNow)`, the day in Europe/Madrid. With the UTC day, something done at 00:30 would count as yesterday. Only `CorrectActivity` accepts a date, and never a future one.
- **The log is a copy of the template.** Name, kcal and minutes are copied when the day is started. Updating the template does not touch any log, **not even the one of today**: the next +1 of the day uses the kcal it started with.
- **One log per template and day** (unique index). Moving a log onto a day that already has one answers 409: they are not merged.
- **Deleting is two steps**, as in BodyMetrics: `log.Delete()` (or a `RemoveOne()` that returns `true`) raises the event, then `repository.Remove(log)`. Without the first, the Dashboard never knows.
- **Any change publishes the same `recorded` event** with every value. A correction of the date is also an upsert by `ActivityLogId`.
- **Soft deleted templates** are hidden by a query filter; their logs stay and can still be corrected. Their name can be used again. The kcal of today are added from the logs, not from the visible templates: deleting one keeps what was done.
- **+1 is a read and a write**, without a concurrency token: two devices at the same instant could lose one, or the second first tap of the day hit the unique index (500). The frontend blocks the buttons while it saves; accepted for a personal counter.
- **The frontend does not add on its own**: after each tap it reads the templates again, so a page left open since yesterday shows the right day.

## 3. Database (schema `neat`)

| Table | Indexes |
|---|---|
| `neat_ActivityTemplates` | `Ux_ActivityTemplates_ActiveNamePerUser` (`UserId`, `lower(Name)`) where not deleted |
| `neat_ActivityLogs` (FK to the template, restrict) | `Ux_ActivityLogs_TemplateId_Date`, `Ix_ActivityLogs_UserId_Date` |

Migrations `2026122410xx`. Every module shares the `VersionInfo` table: a new version must not exist in any other module.

## 4. Structure

Same layers as the other modules. Commands in `Application/Commands/{Templates,Activities}`, queries in `Application/Queries`. Registered with `AddNeatModule` and `MapNeatEndpoints` (`Api/NeatModule.cs`). Tests: `testing/LightWeight.Neat.UnitTests` (domain and application only).
