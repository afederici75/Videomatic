# Dispatch, outbox and job queue: what we could build on

Research for [issue #2](https://github.com/afederici75/Videomatic/issues/2). Checked 2026-11-26. It gathers facts; the choice belongs to [issue #7](https://github.com/afederici75/Videomatic/issues/7).

How to read the marks:

- **Not found**: I searched the documentation or source and saw no such feature. It is not proof of absence.
- **Unverified**: not confirmed from a primary source, or inferred and not tested.
- **Judgement**: my assessment, not a documented fact.

Nothing was built or run. This machine has no .NET 11 SDK yet, so ".NET 11" below means what the NuGet package declares.

## What matters most for the decision

1. **Long jobs are the trap.** Most libraries assume a handler finishes quickly. A download or a transcription can outlast their default limits, which then cancel the job or offer it again ([table](#long-job-defaults)).
2. **Priority is rare.** Wolverine, LiteBus, Mocha, CAP, SlimMessageBus and Brighter showed no per-message priority. Rebus, TickerQ and RabbitMQ have one; Hangfire and Quartz offer limited forms.
3. **PostgreSQL gives building blocks, not a queue.** Retries and dead-lettering come from a library or from our code.
4. **Nothing in the stated scope needs a broker** (judgement). Adding RabbitMQ would not remove the need for an outbox.
5. **Ready-made outboxes exist**, but most forward messages to a transport. Delivering to handlers inside the same app is built into Wolverine (local queues) and LiteBus (in-process dispatcher); others need a PostgreSQL or in-memory transport, or your own delivery code.
6. **Licences differ.** MIT or Apache 2.0: Mediator, Wolverine, LiteBus, Mocha, CAP, SlimMessageBus, Brighter, Rebus, Quartz, OutboxKit. Conditional or commercial: MediatR, TickerQ, MassTransit 9, NServiceBus. LGPL or commercial: Hangfire.
7. **.NET 11 is two weeks old** (EF Core 11.0.0 on 2026-11-10, [Npgsql 11.0.0](https://www.nuget.org/packages/Npgsql/11.0.0) on 11-20). Several candidates ship no .NET 11 build in a stable release.
8. **With MediatR or Mediator, pipeline behaviors do not wrap event handlers.** They apply to requests only. Logging and telemetry for events need another seam (relevant to [issue #10](https://github.com/afederici75/Videomatic/issues/10)).

## Comparison

### What each one is

| Option | Latest stable (date) | Licence | .NET 11 build | In-app dispatch | Outbox on PostgreSQL / EF Core |
|---|---|---|---|---|---|
| [MediatR](https://www.nuget.org/packages/MediatR/15.0.0) | 15.0.0 (11-12) | RPL 1.5 or commercial, free tier with key | yes | yes | no |
| [Mediator](https://www.nuget.org/packages/Mediator.Abstractions/3.0.2) (source-generated) | 3.0.2 (03-22) | MIT | no (.NET 8 asset) | yes | no |
| [Wolverine](https://www.nuget.org/packages/WolverineFx/6.65.1) | 6.65.1 (11-23) | MIT | only in [7.0.0-rc.1](https://www.nuget.org/packages/WolverineFx/7.0.0-rc.1) (11-24) | yes | yes / yes |
| [LiteBus](https://www.nuget.org/packages/LiteBus/7.2.0) | 7.2.0 (11-15) | MIT | only in 8.0 preview | yes | yes / yes |
| [Mocha](https://www.nuget.org/packages/Mocha/16.7.7) | 16.7.7 (11-21) | MIT | yes | yes | yes / yes |
| [CAP](https://www.nuget.org/packages/DotNetCore.CAP.PostgreSql/10.0.2) | 10.0.2 (08-01) | MIT | no (.NET 10) | publish/subscribe only | yes / yes |
| [SlimMessageBus](https://www.nuget.org/packages/SlimMessageBus.Host.Outbox.PostgreSql/3.6.1) | 3.6.1 (11-02) | Apache 2.0 | no (.NET 10) | yes (memory transport) | yes / yes |
| [Brighter](https://www.nuget.org/packages/Paramore.Brighter/10.8.2) | 10.8.2 (11-23) | MIT | no (.NET 10) | yes | yes, for an external bus / yes |
| [Rebus](https://www.nuget.org/packages/Rebus/8.11.0) + [Rebus.PostgreSql](https://www.nuget.org/packages/Rebus.PostgreSql/9.1.1) | 8.11.0 (11-26); 9.1.1 (2024-05) | MIT | core yes; PostgreSQL part .NET Standard 2.0 | no mediator | yes / unverified |
| [Quartz.NET](https://www.nuget.org/packages/Quartz/4.8.1) (jobs) | 4.8.1 (11-21) | Apache 2.0 | yes | no | no; scheduling can join your transaction |
| [Hangfire](https://www.nuget.org/packages/Hangfire.Core/1.8.25) (jobs) + [PostgreSQL storage](https://www.nuget.org/packages/Hangfire.PostgreSql/1.21.1) | 1.8.25 (08-28); 1.21.1 (02-11) | [LGPL 3 or commercial](https://www.hangfire.io/pricing/); storage LGPL 3 | no (.NET Standard) | no | no; storage can enlist in a transaction (unverified with EF Core) |
| [TickerQ](https://www.nuget.org/packages/TickerQ/11.5.1) (jobs) | 11.5.1 (10-27) | commercial, free tier | yes | no | no; EF Core job store |
| [RabbitMQ](https://www.rabbitmq.com/release-information) (broker) | 4.4.1 (11-16) | MPL 2.0 | [client](https://www.nuget.org/packages/RabbitMQ.Client/7.3.0) .NET 8 asset | no | no |

Dates without a year are 2026.

### What each one does for jobs

| Option | Delayed | Priority | One at a time per resource | Retry and dead letter | After a restart |
|---|---|---|---|---|---|
| MediatR, Mediator | no | no | no | no | nothing is stored |
| Wolverine | yes | no per-message priority (not found); separate queues run independently | `Sequential()` queue | cooldown, scheduled retry, requeue, pause; dead-letter table with replay | messages in durable queues are reloaded |
| LiteBus | yes | [documented as absent](https://github.com/litenova/LiteBus/blob/v7.2.0/site/content/docs/catalog/durable-core/scheduling-metadata.md) | dispatch concurrency defaults to 1; separate lanes not found | backoff with jitter, dead letter, requeue | leases are released or expire |
| Mocha | yes | not found | concurrency limit per queue | retry and redelivery; fault queue | locks are released after 5 minutes |
| CAP | yes | not found | 1 consumer thread by default; per-group limit | up to 50 retries, then "failed", deleted after 15 days | retry scan after 4 minutes |
| SlimMessageBus (PostgreSQL transport) | not found | not found | [consumer instance count](https://github.com/zarusz/SlimMessageBus/blob/master/docs/intro.md) | 10 attempts, then marked aborted | lock expires |
| Brighter (PostgreSQL transport) | [through its scheduler](https://brightercommand.gitbook.io/paramore-brighter-documentation/transports/postgresqlmessagebroker) | not found | 1 performer by default | retries **forever** by default; dead letter optional | visibility timeout expires |
| Rebus (PostgreSQL transport) | yes | yes | [1 worker, parallelism 1](https://github.com/rebus-org/Rebus/wiki/Workers-and-parallelism) | [5 attempts, then error queue](https://github.com/rebus-org/Rebus/wiki/Automatic-retries-and-error-handling) | transaction rolls back |
| Quartz.NET | yes | only [breaks ties between jobs due at the same instant](https://github.com/quartznet/quartznet/blob/v4.8.1/docs/documentation/quartz-4.x/tutorial/more-about-triggers.md) | execution groups with a limit; no-concurrency attribute | [retry policies](https://www.quartz-scheduler.net/documentation/quartz-4.x/how-tos/retrying-failed-jobs.html); no dead-letter queue (can pause when exhausted) | opt-in recovery of interrupted jobs |
| Hangfire + PostgreSQL | yes | by queue name, alphabetical | a server with 1 worker per queue | [10 retries, then "failed", manual retry](https://docs.hangfire.io/en/latest/background-processing/dealing-with-exceptions.html) | [requeued](https://docs.hangfire.io/en/latest/background-methods/using-cancellation-tokens.html) |
| TickerQ (README claims, unverified) | yes | yes | per-host concurrency | retries | recovery |
| RabbitMQ | [from 4.4](https://www.rabbitmq.com/docs/quorum-queues) | strict, 32 levels, from 4.3 | single active consumer | delivery limit and dead-letter exchange, to be configured | unacknowledged messages return |

### Tracing and pipeline behaviors

| Option | OpenTelemetry | Cross-cutting hook |
|---|---|---|
| MediatR | none found in source | behaviors, requests only |
| Mediator | built in only from [3.1.0-rc.1](https://github.com/martinothamar/Mediator/blob/v3.1.0-rc.1/README.md) | behaviors, requests only |
| Wolverine | [built in](https://wolverinefx.net/guide/logging) | generated middleware; [FluentValidation package](https://wolverinefx.net/guide/handlers/fluent-validation) |
| LiteBus | instrumentation packages | pre, validator, post and error stages |
| Mocha | [package](https://github.com/ChilliCream/graphql-platform/blob/16.7.7/website/content/docs/mocha/observability.md) | mediator and bus middleware |
| CAP | [package](https://github.com/dotnetcore/CAP/blob/v10.0.2/docs/content/user-guide/en/monitoring/opentelemetry.md), carries trace context | subscriber filters |
| SlimMessageBus | not checked | interceptors; FluentValidation plugin |
| Brighter | [built in](https://brightercommand.gitbook.io/paramore-brighter-documentation/health-checks-and-observability/telemetry) | handler attributes |
| Rebus | not checked | not checked |
| Quartz.NET | [built in](https://github.com/quartznet/quartznet/blob/v4.8.1/docs/documentation/quartz-4.x/packages/opentelemetry-integration.md) | job middleware |
| Hangfire | [beta instrumentation package](https://www.nuget.org/packages/OpenTelemetry.Instrumentation.Hangfire) | job filters |

**Aspire.** None of these needs a special Aspire package to read a PostgreSQL connection string. Wolverine [documents Aspire connection names](https://github.com/JasperFx/wolverine/blob/main/docs/guide/aspire.md), Mocha [documents Aspire registration](https://github.com/ChilliCream/graphql-platform/blob/16.7.7/website/content/docs/mocha/transports/postgres.md), Quartz ships [Aspire packages](https://www.nuget.org/packages/Quartz.Aspire/4.8.1), and RabbitMQ has [Aspire.Hosting.RabbitMQ 17.0.0](https://www.nuget.org/packages/Aspire.Hosting.RabbitMQ/17.0.0). Whether Aspire can run the whole setup is [issue #6](https://github.com/afederici75/Videomatic/issues/6).

## Long-job defaults

These must be changed, or worked around, before a handler runs for many minutes. The effect on a real long job is **unverified** (read from documentation and source, not tested).

| Option | Default | What happens |
|---|---|---|
| Wolverine | [60 s execution timeout](https://wolverinefx.net/guide/handlers/timeout) | the handler's cancellation token fires |
| SlimMessageBus transport | [30 s lock](https://github.com/zarusz/SlimMessageBus/blob/master/src/SlimMessageBus.Host.PostgreSql/Configuration/PostgreSqlMessageBusSettings.cs); no renewal found | another consumer may take the message |
| Brighter transport | [30 s visibility timeout](https://brightercommand.gitbook.io/paramore-brighter-documentation/transports/postgresqlmessagebroker) | message reappears; docs advise 2-3 times the processing time |
| CAP | 240 s fallback window | the source [warns](https://github.com/dotnetcore/CAP/blob/v10.0.2/src/DotNetCore.CAP/Processor/IProcessor.NeedRetry.cs) of unsafe behaviour when a consumer runs longer |
| Mocha transport | [5-minute lock](https://github.com/ChilliCream/graphql-platform/blob/16.7.7/src/Mocha/src/Mocha.Transport.Postgres/Tasks/OrphanedMessageCleanupTask.cs); no renewal found | lock is cleared although the handler may still be running |
| Hangfire.PostgreSql | [30-minute invisibility timeout, sliding renewal off](https://github.com/hangfire-postgres/Hangfire.PostgreSql/blob/master/src/Hangfire.PostgreSql/PostgreSqlStorageOptions.cs) | job can be fetched again |
| RabbitMQ | [30-minute consumer timeout](https://www.rabbitmq.com/docs/consumers) | message is redelivered |
| Rebus PostgreSQL transport | [holds a database transaction for the whole handler](https://github.com/rebus-org/Rebus.PostgreSql/blob/master/Rebus.PostgreSql/PostgreSql/Transport/PostgresqlTransport.cs) | no timeout, but long transactions hinder vacuum |
| LiteBus | 1-minute lease, [renewed while the handler runs](https://github.com/litenova/LiteBus/blob/v7.2.0/site/content/docs/catalog/durable-core/lease-retry-dead-letter.md) | designed for this |

**Judgement:** whichever library is chosen, a long job is safer as a row with its own state (the aggregate state machine) that a handler claims and resumes, than as one message held open for an hour. Progress percentages are state updates, not queue messages; Quartz has a [progress call](https://github.com/quartznet/quartznet/blob/v4.8.1/src/Quartz/IJobExecutionContext.cs), and the other options were not checked for one.

## How much there is to understand

All of this section is **judgement**.

| Shape | Concepts to learn | What we still write | Main gap or risk |
|---|---|---|---|
| A. Mediator or MediatR, plus our own outbox and queue on PostgreSQL | few, and all visible in our code; PostgreSQL locking | outbox, dispatcher, retry, dead letter, delay, priority, lanes, pause, recovery, cleanup, trace links | most code and tests; subtle concurrency bugs are ours |
| B. Mediator or MediatR, plus Quartz or Hangfire whose store joins our transaction | low to medium: one job model | turning an event into a job; a view of failures | priority (Quartz); two retry models; transaction joining untested with EF Core 11 |
| C. Wolverine alone | high: handler conventions, generated code, queues, inbox and outbox, durability modes, error policies, timeouts | little | size; no priority; fast major versions |
| D. LiteBus alone | medium: pipeline stages, outbox, inbox, processors, message contract registration | priority and lanes, if needed | young durable messaging; fast major versions |
| E. Mocha alone | medium to high: bus topology, mediator, outbox, inbox | priority, if needed | young; lock limit for long work |
| F. Mediator plus an outbox library (CAP, SlimMessageBus, Brighter) | medium to high: two dispatch models plus a transport | wiring between them | two sets of rules for retries and behaviors |

Adding RabbitMQ to any shape adds exchanges, queues, acknowledgements, policies and a service to upgrade.

## Notes per option

### MediatR and the source-generated Mediator

Both only dispatch in memory. Neither stores, retries, delays or schedules anything.

| | MediatR | Mediator |
|---|---|---|
| Wiring | reflection at run time | [source generator](https://github.com/martinothamar/Mediator/blob/main/README.md); missing handlers are reported at build time; generator goes only in the host project |
| Return type, default lifetime | `Task`; transient | `ValueTask`; singleton |
| Event handlers, default | one after another, [stops at the first exception](https://github.com/LuckyPennySoftware/MediatR/blob/v15.0.0/src/MediatR/NotificationPublishers/ForeachAwaitPublisher.cs) | one after another, [runs all, then throws an aggregate](https://github.com/martinothamar/Mediator/blob/main/src/Mediator/Publishers/ForeachAwaitPublisher.cs) |
| Release pace | 14.1 (March) to 15.0 (November) | 3.0.2 in March, 3.1 still a release candidate; one person wrote most commits |

**MediatR licence.** Versions before 13.0.0 are Apache 2.0; [12.5.0](https://www.nuget.org/packages/MediatR/12.5.0) can still be pinned, with no support or security updates ([agreement §1.3](https://luckypennysoftware.com/license)). From 13.0.0 the choice is [RPL 1.5 or the commercial agreement](https://github.com/LuckyPennySoftware/MediatR/blob/v15.0.0/LICENSE.md).

The free Community tier requires ([pricing](https://mediatr.io), [FAQ](https://luckypennysoftware.com/faq), [agreement §4.2(g)](https://luckypennysoftware.com/license)):

- annual gross revenue (or non-profit budget) under USD 5,000,000, and never more than USD 10,000,000 of outside capital; no government bodies; no institutional use by universities; client work only if the client also qualifies;
- self-service registration for a licence key, set in code or in `MEDIATR_LICENSE_KEY`. The FAQ says keys last 12 months and eligibility is reconfirmed yearly;
- cooperation if eligibility is checked, notice and a paid licence if it is lost, and acceptance of the agreement (which includes binding arbitration).

A missing or expired key only produces log messages; there is no licence server, and non-production use needs no key ([FAQ](https://luckypennysoftware.com/faq)). The package depends on a JSON web token library for the key check.

Two inconsistencies to be aware of:

- The agreement's opening says no licence is granted to individual users, while its §2.2 and §4.2(g)2, the pricing page and the FAQ say individuals can hold a Community licence.
- §4.2(g)9 says Community licences need no renewal, while the FAQ says keys are renewed yearly.

The RPL route exempts ["Personal Use" and "Research"](https://opensource.org/license/rpl-1-5/) from its source-publishing duty; other use, including internal use in an organisation, triggers it. Whether an install shared by several users is personal use, and what the commercial agreement allows if others build or receive the app (§4.2(f)), are legal questions **not answered here**.

### Wolverine

- One library for dispatch, durable local queues, [inbox and outbox](https://wolverinefx.net/guide/durability/), [EF Core transactions](https://wolverinefx.net/guide/durability/efcore/outbox-and-inbox) and [domain events taken from tracked entities](https://wolverinefx.net/guide/durability/efcore/domain-events).
- [Error policies](https://wolverinefx.net/guide/handlers/error-handling) include retry with cooldown, scheduled retry, requeue, dead letter and "pause this listener for N minutes" (useful when YouTube refuses requests). A local queue can pause only if it is durable. Whether a pause survives a restart is unverified.
- [Local queues](https://wolverinefx.net/guide/messaging/transports/local) run in parallel by default; `Sequential()` makes one run one at a time. [Group-wise sequential processing](https://wolverinefx.net/guide/messaging/partitioning) also exists.
- [Version 7.0](https://wolverinefx.net/guide/migration) changes defaults: production requires [code generated at build time](https://wolverinefx.net/guide/codegen), dead letters expire after 10 days, and the PostgreSQL inbox is partitioned. Its migration guide still calls 7.0 in development.
- Major versions: 5.0 (2025-10), 6.0 (2026-05), 7.0 release candidate (2026-11).
- The library is MIT and needs no paid product. Paid support is offered, and its documentation refers to a separate monitoring product whose terms I did not verify.

### LiteBus

- Commands, queries and events with a staged pipeline, plus [outbox](https://github.com/litenova/LiteBus/blob/v7.2.0/site/content/docs/catalog/durable-core/outbox-processor.md), inbox, [in-process delivery of outbox events](https://github.com/litenova/LiteBus/blob/v7.2.0/site/content/docs/catalog/dispatch/outbox-in-process.md), PostgreSQL and EF Core storage, [leases with heartbeat, retries and dead letter](https://github.com/litenova/LiteBus/blob/v7.2.0/site/content/docs/catalog/durable-core/lease-retry-dead-letter.md).
- Its [domain event guidance](https://github.com/litenova/LiteBus/blob/v7.2.0/site/content/docs/catalog/durable-core/domain-events-unit-of-work.md) matches a DDD design: aggregates record events, the application stages them before commit.
- A dispatched event with no handler fails and is eventually dead-lettered, unless that check is turned off.
- Running several outbox processors with different filters, as separate lanes, was not found; with one, a long handler delays everything behind it.
- Churn: 5.0 (May), 6.0 (July, first PostgreSQL storage packages under the current names), 7.0 (October), 8.0 in preview. Mostly one author.

### Mocha

- Source-generated mediator and a message bus with a [PostgreSQL transport](https://github.com/ChilliCream/graphql-platform/blob/16.7.7/website/content/docs/mocha/transports/postgres.md), [outbox, inbox, retries](https://github.com/ChilliCream/graphql-platform/blob/16.7.7/website/content/docs/mocha/reliability.md) and [scheduling](https://github.com/ChilliCream/graphql-platform/blob/16.7.7/website/content/docs/mocha/scheduling.md).
- An in-app durable event travels outbox, then PostgreSQL queue, then consumer.
- Young: the first stable outbox packages are from April 2026.

### Importable outbox libraries

| Library | Fit for events handled inside our app |
|---|---|
| [CAP](https://github.com/dotnetcore/CAP/tree/v10.0.2) | needs a transport; the [in-memory one is community-provided](https://github.com/dotnetcore/CAP/blob/v10.0.2/docs/content/user-guide/en/transport/in-memory-queue.md). Whether nothing is lost across that hop is unverified. Consumers are [at-least-once](https://github.com/dotnetcore/CAP/blob/v10.0.2/docs/content/user-guide/en/cap/idempotence.md). Has a dashboard |
| [SlimMessageBus outbox](https://github.com/zarusz/SlimMessageBus/blob/master/docs/plugin_outbox.md) | the plugin works with a transport. Its memory transport, when publishing without blocking, [logs consumer errors and moves on](https://github.com/zarusz/SlimMessageBus/blob/master/docs/provider_memory.md) unless an error handler is added, so durable retry likely needs the PostgreSQL transport (unverified) |
| [Brighter](https://brightercommand.gitbook.io/paramore-brighter-documentation/outbox-and-inbox/brighteroutboxsupport) | outbox is for messages to an external bus; in-app delivery means running its [PostgreSQL broker](https://brightercommand.gitbook.io/paramore-brighter-documentation/transports/postgresqlmessagebroker) |
| [Rebus.PostgreSql](https://github.com/rebus-org/Rebus.PostgreSql) | outbox and transport in one package; last release May 2024; the [outbox guide](https://github.com/rebus-org/Rebus/wiki/Outbox) is written for another database |
| [OutboxKit](https://github.com/YakShaveFx/outboxkit) 0.3.3 | only the polling loop; we implement the delivery interface. Pre-1.0, and its own README suggests larger libraries first |
| Wolverine, LiteBus, Mocha | outbox is one part of the whole library (above) |

Not detailed because of cost and scope: [MassTransit 9](https://massient.com) is commercial (organisations under USD 1,000,000 revenue "may qualify" for a free licence without support; the open-source 8.x line loses support on 2026-12-31). [NServiceBus](https://particular.net/pricing) is RPL 1.5 or commercial, free for development; the terms of its small free production tier were unclear on the pricing page (unverified).

### Job libraries beside a mediator

- **Quartz.NET 4** (4.0 released September 2026) is a scheduler with a PostgreSQL job store. With [`EnlistTransaction`](https://www.quartz-scheduler.net/documentation/quartz-4.x/tutorial/job-stores.html), a job can be scheduled in the same transaction as the aggregate change, which does the outbox's work for in-app follow-ups. An EF Core package described in the repository's documentation is not on NuGet yet.
- **Hangfire** is long established and has a dashboard. [Mutex and semaphore throttling](https://docs.hangfire.io/en/latest/background-processing/throttling.html) belongs to a paid package that does not support community storage; one worker per queue gives the same effect on one machine. Queues listed to one worker and [named in priority order](https://docs.hangfire.io/en/latest/background-processing/configuring-queues.html) would give simple priority lanes (unverified).
- **TickerQ** moved from open source to a [source-available commercial licence](https://github.com/Arcenox-co/TickerQ/blob/main/LICENSE.md). Free for individuals and for companies under USD 5,000,000, with a 12-month certificate that must be renewed to keep using it in production.
- **PGMQ** ([repository](https://github.com/pgmq/pgmq), PostgreSQL licence, 1.13.2) is a queue made of SQL objects, installed as an extension or by script: visibility timeout, read counter, delay, archive. Automatic dead-lettering and priority were not found. A [.NET client](https://github.com/brianpursley/Npgmq) is MIT.

## Does PostgreSQL provide a queue? Is a broker only for integration events?

**PostgreSQL has no ready-made queue.** It provides:

- [`FOR UPDATE SKIP LOCKED`](https://www.postgresql.org/docs/current/sql-select.html): documented for "multiple consumers accessing a queue-like table".
- [`NOTIFY`](https://www.postgresql.org/docs/current/sql-notify.html) / [`LISTEN`](https://www.postgresql.org/docs/current/sql-listen.html): a signal sent on commit to sessions listening at that moment; payload under 8000 bytes. It is a wake-up call, not storage. Committing a transaction that notified takes a [lock that serialises such commits](https://github.com/postgres/postgres/blob/REL_19_STABLE/src/backend/commands/async.c), still so in PostgreSQL 19.
- [Advisory locks](https://www.postgresql.org/docs/current/explicit-locking.html) and [logical decoding](https://www.postgresql.org/docs/current/logicaldecoding-explanation.html).

**Retry and dead-lettering do not come for free.** With plain tables we write attempt counts, backoff, a failed state and replay. The libraries above supply them, each with different defaults.

**Broker.** A broker is useful for handing messages to other applications. Nothing in the [map](https://github.com/afederici75/Videomatic/issues/1) names such a consumer, so on these facts RabbitMQ does not yet earn its place (judgement). Further facts:

- The database commit and the broker publish are separate operations, so [an outbox is still needed](https://wolverinefx.net/guide/durability/).
- Retries and dead letters are not automatic either: quorum queues have a default [delivery limit of 20, after which a message is dropped unless a dead-letter exchange is configured](https://www.rabbitmq.com/docs/quorum-queues). [Dead-lettering](https://www.rabbitmq.com/docs/dlx) is set up by policy.
- It does offer strict priority, delayed delivery (4.4) and delayed retry (4.3) natively. The older delayed-message plugin is [no longer maintained](https://github.com/rabbitmq/rabbitmq-delayed-message-exchange).
- Free community support is per minor version and short: [4.4 until 2027-07-31](https://www.rabbitmq.com/release-information).

PostgreSQL 19 was [released on 2026-11-19](https://www.postgresql.org/docs/release/19.0/); Aspire 17.0.0 still [defaults to the 18.6 image](https://github.com/microsoft/aspire/blob/v17.0.0/src/Aspire.Hosting.PostgreSQL/PostgresContainerImageTags.cs) (and to [RabbitMQ 4.4](https://github.com/microsoft/aspire/blob/v17.0.0/src/Aspire.Hosting.RabbitMQ/RabbitMQContainerImageTags.cs)).

## Making an outbox fast and safe on PostgreSQL

"Applies" lists only what I confirmed; a missing name means not confirmed.

| Technique | Why | Applies |
|---|---|---|
| Write the outbox row in the same transaction as the state change | no lost or phantom events | every outbox above; the first C# port |
| Claim rows with [`SKIP LOCKED`](https://www.postgresql.org/docs/current/sql-select.html) | workers do not block or double-claim | LiteBus, Mocha, SlimMessageBus, Rebus.PostgreSql, CAP (delayed messages; its retry scan has no locking clause), Wolverine and Brighter queue transports, Hangfire.PostgreSql |
| Claim with a lease (owner and expiry), then work outside the transaction; renew while working | [long transactions stop vacuum](https://www.postgresql.org/docs/current/routine-vacuuming.html) | renewed: LiteBus, Wolverine, Hangfire (opt-in). Expiry only: Mocha, SlimMessageBus, Brighter. Opposite: Rebus transport |
| Deliver right after commit; keep polling only as a safety net | low latency, little idle load | Wolverine, CAP, Mocha, SlimMessageBus, LiteBus (opt-in) |
| Wake workers with `NOTIFY`, still polling | same, across processes; mind the commit lock | Wolverine (opt-in), Mocha, SlimMessageBus transport (opt-in), LiteBus (optional trigger) |
| [Partial index](https://www.postgresql.org/docs/current/indexes-partial.html) over unfinished rows | index stays small | SlimMessageBus outbox (others not checked) |
| Delete finished rows, or purge them on a schedule | bounded table | delete: Mocha outbox. Purge: CAP (1 day), SlimMessageBus (1 hour), Wolverine inbox (5 minutes), LiteBus, [Brighter archiver](https://brightercommand.gitbook.io/paramore-brighter-documentation/outbox-and-inbox/outboxarchiver). First port: no purge found |
| [Partition by time and drop old partitions](https://www.postgresql.org/docs/current/ddl-partitioning.html) | avoids bulk-delete vacuum cost | none confirmed (Wolverine partitions its inbox by status) |
| Tune [autovacuum](https://www.postgresql.org/docs/current/routine-vacuuming.html) and fill factor for the busy table; [avoid updating indexed columns](https://www.postgresql.org/docs/current/storage-hot.html) | less bloat | ours to do; none confirmed |
| Make handlers idempotent, or record handled message ids (inbox) | delivery is at least once | inbox: Wolverine, LiteBus, Mocha, Brighter. CAP leaves it to the handler |
| Let one publisher run at a time with an advisory lock | keeps order simple | [Brighter](https://brightercommand.gitbook.io/paramore-brighter-documentation/outbox-and-inbox/distributedlock/postgresdistributedlock), OutboxKit |
| Never treat a sequence number as "everything before this is visible": numbers [have gaps](https://www.postgresql.org/docs/current/functions-sequence.html) and are taken before commit. A reader that keeps a position can hold it below the [oldest running transaction](https://www.postgresql.org/docs/current/functions-info.html) | prevents skipped events | **technique not backed by primary documentation** (only the functions are) |
| Keep an append-only event journal with a stored position per subscriber, instead of marking or deleting rows | no per-row updates; history stays | **technique not backed by primary documentation** |
| Read the write-ahead log instead of polling ([Npgsql supports it](https://www.npgsql.org/doc/replication.html); [`pg_logical_emit_message`](https://www.postgresql.org/docs/current/functions-admin.html) needs no table) | push delivery at volume | not seen in these libraries (not exhaustively checked). [Delivery is at least once and an abandoned slot retains log until the disk or the database suffers](https://www.postgresql.org/docs/current/logicaldecoding-explanation.html) |

**Judgement:** at one machine's volume, the rows that matter are the same transaction, short claims with leases, a wake-up signal, cleanup and idempotent handlers. Partitioning, log reading and journals solve throughput or history problems that are not in scope.

## What the first C# port's hand-written version cost

It used the source-generated Mediator and its own outbox on SQLite. Counted from the repository; "code lines" exclude blanks, comments, `using` lines and lone braces.

| Part | Files | All lines | Code lines |
|---|---|---|---|
| Outbox, events, routing, publisher, workers and gates | 45 | 1,593 | 515 |
| Their tests | 5 | 481 | 292 |
| Logging, tracing and validation behaviors | 11 | 444 | 173 |

The first row includes in-memory test doubles and actor tracking, and excludes the context's save override that writes the rows.

It had: priority and order columns, delayed rows, 3 attempts with doubling delay then "dead", one worker per resource, a gate to pause YouTube, rows left pending on shutdown, and trace links across rows.

It did not need, or lacked: claiming and leases (one process, one worker per resource), a wake-up signal (it polled every 500 ms), and removal of processed rows. A PostgreSQL version would be about this size plus whichever of those are wanted (judgement).

## Unverified, and questions for the decision

Unverified:

- No package was built or run on .NET 11. Packages without a .NET 11 asset, and their compatibility with EF Core 11 and Npgsql 11, are untested.
- Long-job behaviour and Quartz or Hangfire transaction joining with EF Core are untested.
- Some Wolverine statements come from its main-branch documentation, which covers 7.0.
- "Not found" entries, and all TickerQ feature claims.
- Licence readings are not legal advice.

Questions:

1. Is priority (a user's request ahead of background work) needed in the first slice, or at all?
2. Is a long download or transcription one message, or a job row that handlers advance?
3. Will others build or receive the app? That affects the MediatR and Hangfire terms.
4. Will anything outside this app consume its events?
5. Is a release candidate acceptable to get a .NET 11 build (Wolverine 7, LiteBus 8)?
