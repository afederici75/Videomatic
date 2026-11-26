# PROTOTYPE: does the chosen queue cope with long jobs and restarts?

Throwaway. Run `./run.sh all` (about 20 minutes, Podman and .NET 11, no GPU).
The work is faked with waits and small files; the queue, database, events and traces are real.

Versions: .NET 11.0, `Mediator` 3.0.2, EF Core / Npgsql 11.0.0, PostgreSQL 18.6.

## Answer

Yes. One change to the sketched design (no event wrappers) and a few rules.

## Results

| Scenario | What happened |
| --- | --- |
| order | three imports; one job at a time per lane, lanes overlapped; one trace per import |
| order, replay | all 12 events delivered again: no new jobs, no errors; same video submitted again changed nothing |
| long | 300 s job holding its thread: 19 renewals, 1 attempt, a second process did not take it |
| crash | killed mid-job: picked up 60 s after restart, attempt 2 |
| crash3 | killed on all 3 attempts: job and video Failed; retry succeeded, trace linked to the first |
| shutdown | cancellable job: released at once, attempt not counted |
| blocking | job ignoring cancellation: shutdown took 30 s, attempt used, pickup waited for the lease |
| fail | 3 attempts with 5 s and 15 s delays; a private video failed at once; waiting jobs did not block the lane |
| note | killed between note write and database save: ran again, note not duplicated |
| pause-naive | database frozen 90 s as the job ended: result lost, whole job redone, attempt used |
| pause-patient | same, retrying the save: 1 attempt |
| pause-long | database frozen 90 s mid-job: renewals recovered, 1 attempt |
| steal | frozen worker lost its job to a second one, woke up and could not save |
| http | see below |

## What the build needs

- **Events are notifications:** `Domain` references `Mediator.Abstractions` and `IDomainEvent` extends
  `INotification`. The first design kept `Domain` free of packages and wrapped each event; `Mediator`
  has no generic notifications, so that needed one wrapper record per event (it ran, in commit
  4b4a58c). The rule was dropped. `order` and `fail` were rerun without wrappers. Discovery across
  the three projects works.
- `ServiceLifetime.Scoped` (the default is singleton), so handlers share the job's database context.
- The custom notification publisher, pipeline behaviors and `Send(object)` for a rebuilt command all work.
- An event handler's changes and "delivered" are saved in one transaction.
- Claim: look at the lane's Running row first; a unique index allows one per lane. The lease token is
  a concurrency token.
- `Job` needs a rule for an expired lease on the last attempt, or nothing ever fails it.
- Retry saving a finished job's outcome while the database is away.
- Catch everything in worker loops; an escaped exception stops the host.
- Slow work must honour cancellation.
- Traces: filter Npgsql commands and batches during queue checks and renewals, and turn physical-open
  spans off. (The only stray roots left came from this prototype's database reset.)
- Clear `LastError` on success or retry (seen left over here).

## HTTP timeouts

| Client | Answer after 45 s | Answer after 130 s | 130 s download |
| --- | --- | --- | --- |
| plain `HttpClient` | ok | cut at 100 s | ok streamed, cut at 100 s buffered |
| Aspire service defaults | cut at 30 s, **sent 3 times** | same | ok |
| resilience removed, no timeout | ok | ok | ok |

Delete the global `AddStandardResilienceHandler()` line from `ServiceDefaults`, add it per client where
wanted, and give long calls an infinite timeout plus a cancellation token. The tested fix removed the
handler per client (an experimental API); deleting the line was not run.

## Not tried

Real Whisper and yt-dlp (cancellation, child processes left after a crash), stopping through Compose,
replaying the failure and retry events, the traces in the Aspire dashboard.
