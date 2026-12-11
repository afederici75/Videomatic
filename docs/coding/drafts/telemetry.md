# Telemetry

> **Draft.** Still being reworked. Follow it until a better version replaces it.

Every trace is kept, and the dashboard runs in production too. Searching one tag, such as `@YouTube:Un1Y6Ig19Nc`, finds all that happened to a video.

A handler adds only the IDs, in one line as soon as it knows them. The rest comes from the pipeline and the publisher:

```csharp
await _videos.AddAsync(video, cancellationToken);
Activity.Current.TagVideo(video);
```

## Spans

Handlers start none. These do, under `ApplicationTelemetry.Name`:

| Span | Started by | Carries |
|---|---|---|
| `SubmitVideoCommand`, one per command | the tracing behavior | `user.name`, `outcome`, an Error status on [failure](failures.md#how-each-shows) |
| `Publish {Type}`, one per event | the event publisher | an Error status if a handler threw |
| `FetchDetailsHandler`, one per handler | the notification publisher | what the handler tags |

- Queries leave no trace.
- Messages carry nothing for telemetry, and the domain knows nothing of it.
- Work saved for later, such as an event's outbox row, implements `ITraceable`: it keeps the span it was saved in, and the work's span starts under it. So an event's handlers show under the command that raised it, even after a restart.

## Tags

| Helper | Tags |
|---|---|
| `TagVideo(providerVideoId)`, before the Video is saved | `videomatic.video.provider`, `.provider_id` |
| `TagVideo(video)` | the above, and `videomatic.video.id` |
| `TagJob(jobId)` | `videomatic.job.id` |
| `TagJob(job)` | the above, `.kind` and `.attempt` |

- A new tag goes in `ApplicationTelemetry`, as `videomatic.<thing>.<field>`, with its helper. OpenTelemetry's own names, such as `user.name`, stay as they are.
- IDs only, never what the person wrote.

## Logging

- Through source-generated methods, in a `static partial` class per feature, such as `VideoEventHandlerLogging`.
- A handler logs its own decisions, such as that there was nothing to do. No handler exists only to log.
- A line names its IDs as values: `"Video {VideoId} ({Provider} {ProviderVideoId}) has its details"`.
- Information for a decision, Warning for what will be tried again, Error for what was given up. A failure is logged [once](failures.md#how-each-shows).
- Nothing that may quote what was sent.

## Metrics

None yet. A slice that needs one adds a `Meter` under `ApplicationTelemetry.Name`.
