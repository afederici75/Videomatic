# Telemetry

Telemetry is how the running app **explains itself**: what it did, to what, and how it ended. It has three parts: traces (spans), logs and metrics.

Every trace is kept, and the dashboard runs in production too. Searching a video's ID in the tag `videomatic.video.provider_id` finds everything that happened to it.

The rule that keeps the code clean: **a handler starts no span and writes no boilerplate.** The pipeline and the publishers start the spans. The handler only adds what they cannot know.

## Where a trace starts

Each process has something that starts its first span:

| Process | Starts the first span | Then |
|---|---|---|
| `Api` | ASP.NET Core, for each request except a health check | The tracing behavior's span for the command nests under it. A query adds no span of its own. |
| `Worker` (planned) | The event publisher, for each saved event it picks up | The handlers' spans nest under it. |

A health check is left out, as it is asked for over and over and would bury everything else. Reads (`GET`) are traced. Once progress is polled about once a second, they may have to be left out again.

Nothing is traced that a person did not ask for, apart from the events that follow what they asked. The `Worker` has no request, so its spans continue the trace the event was saved in, which the `Api` started.

## Spans

A span is one step of the work, with a start and an end, nested inside the step that caused it. Submitting a video looks like this in the dashboard:

```
POST /videos                            ← the request, from ASP.NET Core
└─ SubmitVideoCommand                   ← the command
   └─ Publish VideoImportStartedEvent     ← its event, published afterwards
      └─ FetchDetailsHandler            ← one handler
```

Handlers start none. These do, under `ApplicationTelemetry.Name`:

| Span | Started by | Carries |
|---|---|---|
| `SubmitVideoCommand`, one per command | the tracing behavior | `user.name`, `outcome`, an Error status on [failure](failures.md#how-each-shows) |
| `Publish {Type}`, one per event | the event publisher | an Error status if a handler threw |
| `FetchDetailsHandler`, one per handler | the notification publisher | what the handler tags |

- **Queries add no span of their own.** The tracing behavior applies to commands only.
- Messages carry nothing for telemetry, and the domain knows nothing of it.
- An event's outbox row keeps the span it was saved in, and the span that publishes it starts under that one. So an event's handlers show under the command that raised it, even after a restart.

## Telling a span what only the handler knows

The pipeline knows the command's name and who sent it. It cannot know which `Video` a handler loaded, or which `Job` it claimed. Only the handler does, so it tags the current span itself:

```csharp
var video = await videos.GetByIdAsync(new VideoId(command.VideoId), cancellationToken);
Activity.Current.TagVideo(video);
```

`Activity.Current` is the span that is running: the command's, or the handler's own. `TagVideo` is safe to call when nothing is listening: it does nothing.

Do it as soon as the ID is known, so that a span that fails afterwards still says what it was about. A value no helper covers is tagged directly with `Activity.Current?.SetTag(name, value)`. When a second place needs it, it becomes a helper below.

## Tags

A tag is a name and a value on a span. The helpers in `ApplicationTelemetry` say which `Video` and `Job` a span is about:

| Helper | Tags |
|---|---|
| `TagVideo(providerVideoId)`, before the `Video` is saved | `videomatic.video.provider`, `.provider_id` |
| `TagVideo(video)` | the above, and `videomatic.video.id` |
| `TagJob(jobId)` | `videomatic.job.id` |
| `TagJob(job)` | the above, `.kind` and `.attempt` |

- A new tag goes in `ApplicationTelemetry`, as `videomatic.<thing>.<field>`, with its helper. OpenTelemetry's own names, such as `user.name`, stay as they are.
- **IDs only**, never what the person wrote.

## Logging

- Through **source-generated methods**, in a `static partial` class per feature, such as `VideoEventHandlerLogging`. They cost nothing when the level is off.
- A handler logs its own decisions, such as that there was nothing to do. No handler exists only to log.
- A line names its IDs as values: `"Video {VideoId} ({Provider} {ProviderVideoId}) has its details"`.
- Information for a decision, Warning for what will be tried again, Error for what was given up. A failure is logged [once](failures.md#how-each-shows).
- The `Api` also says one line for each request, such as `GET /videos responded 200 in 12 ms`, health checks left out.
- Nothing that may quote what was sent.

## Metrics

A metric is a number measured over time, such as how long requests take. It is cheap, so it is kept for **every** request, including health checks, which have no trace.

`ServiceDefaults` turns on two sets for every process: ASP.NET Core's, which times each request by method, route and status (`http.server.request.duration`), and the runtime's, such as memory and garbage collection. The dashboard shows them as charts, with percentiles.

So **how fast a `GET` is** is read from there: the duration of `GET /videos`, its 95th percentile, and how many failed.

A metric of our own, such as how many `Job`s are waiting, is added by the slice that needs it, as a `Meter` under `ApplicationTelemetry.Name`. None yet.
