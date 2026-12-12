# How an event travels

This page follows one change from the moment it is made to the moment its work is done, including every way it can go wrong. [Domain event handlers](domain-event-handlers.md) says how to write a handler; this says what the app does around it.

## The path of an event

Take a new `Video`. These steps are in order, and each names where it happens.

| # | Where | What happens |
|---|---|---|
| 1 | `Api` or command line | A command creates the `Video`. `Create` registers `VideoCreatedEvent` and `VideoImportStartedEvent`. |
| 2 | Save, in one transaction | The `Video` and a **saved event** for each domain event are written together, so a change is never kept without its event. The save also sends PostgreSQL's `NOTIFY`, once the transaction has committed. |
| 3 | `Worker`, a lane | The lane was waiting. The `NOTIFY` wakes it, and it **claims** the oldest due saved event of its own types, holding it for a minute. |
| 4 | The lane | It hands the event to its handlers. In a slow lane it renews the hold, and the `Job`'s lease, every 20 seconds while the handler runs. |
| 5 | The handler | It does the work and saves what changed, which raises the next events (such as `VideoDetailsFetchedEvent`). Back to step 2 for each. |
| 6 | The lane | It marks the event published, or hands it out again, as below. |
| 7 | `Worker`, the removal | Events published more than 7 days ago are removed every hour. An event that was given up stays. |

The saved events are the record: the `NOTIFY` is only a wake-up. If the `Worker` was down, nothing is lost, and it carries on from the table when it starts.

## Lanes

A **lane** is one reader of the saved events, with its own pace. Each event type belongs to exactly one lane, or its handlers would run twice.

| Lane | Takes | Handlers | Why apart |
|---|---|---|---|
| Network | `VideoImportStartedEvent`, `VideoDetailsFetchedEvent` | Slow: they ask YouTube | One at a time, so YouTube is asked gently, and a slow answer holds up nothing else |
| Quick | every other type | Fast: they change the database | A Delete or a failure never waits behind an Import |

The graphics lane, for transcription, comes later. Which lane an event is in is decided in the `Worker`'s set-up, not by the handler.

A **quick** lane keeps what a handler saves and the mark that its event is published in one transaction: all or nothing. A **slow** lane keeps each save at once, as the claim on a `Job` must be seen before the work starts, and marks the event once the handler has returned.

## When something goes wrong

There are three kinds of trouble, and each has its own answer. Which one applies depends on what failed.

### The handler throws

Any exception, such as the database being out of reach. The lane records it on the saved event and tries the event again 5 seconds later. After **3 attempts** the event is **Dead**: it stays in the table with its error and is never tried again. This is the only way an event goes Dead.

### The work failed, as a result

A slow step that cannot do its work, such as YouTube refusing to answer, does not throw. The handler records a failed attempt on the `Job` and returns. The `Job` counts its own attempts, 3 of them, and waits longer after each: 1 minute, then 5. The lane then asks what the `Job`'s next start is and **hands the same event out again at that time**. This costs the event none of its 3 tries. When the last attempt fails, the `Job` gives up, and the quick lane fails the `Video`.

A refusal that will last, such as a private video, gives the `Job` up at once.

### The app stops, or the Worker dies

| What happened | What the next start finds | What it does |
|---|---|---|
| The app is **shut down** while a handler runs | The lane cancelled the handler, handed the `Job` back with `JobReleased` and let go of the event | The event is due at once. The handler claims the `Job` again, and the released attempt was never counted. |
| The `Worker` is **killed** | The event's hold and the `Job`'s lease run out a minute after the last renewal | The event is read again. If the `Job`'s lease still holds, the handler returns without claiming, and the lane hands the event out again when the lease ends, so the event is never tried against a lease and made Dead. |
| It was killed during the **last attempt** | The `Job` is Running, its lease has run out, and no attempt is left | The handler gives the `Job` up with "The app stopped during the last attempt.", and the `Video` fails. |

For this to work **every handler must be safe to run twice**: it checks the state first and does nothing if the work is done.

## A Delete

A Delete never waits for an Import. While a slow handler runs, its lane checks the `Job` at each renewal. If the `Video` is Deleting, the `Job` is Stopped, and the lane cancels the handler, which removes what it wrote and returns. The event is marked published, with no failed attempt.

## What to read next

- Writing a handler: [domain event handlers](domain-event-handlers.md).
- What a failure is called and how it travels: [failures](failures.md).
- What a span shows for each step: [telemetry](telemetry.md).
