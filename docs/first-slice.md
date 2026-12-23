# The first slice

A video address goes in. A Job queue imports it. A Video note with its Transcript comes out in the Vault. The command line and an Obsidian page both drive it.

This page says what is true now. Where an older ticket says otherwise, this page wins. The links give the reasons. The words are defined in the [glossary](../GLOSSARY.md), the lasting decisions are in [`adr/`](adr/), and the coding rules are in the [coding guides](coding/general.md) and [`CLAUDE.md`](../CLAUDE.md).

## How it behaves

### Videos and Jobs

- Only openly shared YouTube videos. Other addresses are rejected.
- Submitting a new Video asks YouTube about it first, which takes a few seconds and is one of two requests for a good video, as the details Job asks again. Nothing is saved, and no Job starts, if the video is live, scheduled or still processing, or if `yt-dlp` fails for any reason (private, removed, age-restricted or blocked videos, no connection, a bot check, a rate limit). The person is told why: for a live video the app says so, and for a failure it shows what `yt-dlp` said. A known Video is refused as a duplicate without asking.
- A Video exists from the moment its address is submitted. It is Submitted, then Details fetched once they are in its note, then Audio downloaded, then Ready; or its Import stops and it is Failed. A Delete takes it through Deleting, and then removes it.
- Submitting a new or Failed Video starts its Import from the beginning, and a Deleted one is new again. A known one keeps its record. Submitting one whose Import is under way, or that is Ready, by its ID or in any link style, is refused as a duplicate and changes nothing, unless its note is gone (below). Submitting a Deleting one is always refused.
- Three Jobs import a Video, in order: details, audio download, transcription. A fourth kind Deletes it. Slow work runs in [lanes](coding/events-and-lanes.md), one step at a time in each: details and download share the network lane, and transcription has the graphics lane. A Delete never waits behind an Import.
- A Video gets its three import Jobs when it is submitted, and has at most one Job of each kind. Only the one its state calls for runs.
- A Job is Waiting, Running, Succeeded, Failed or Stopped. An Import Job has 3 attempts with growing delays, so a short loss of the connection fails nothing. Live, scheduled or still processing videos, and lasting refusals (private, removed, sign-in needed, members only, paid, blocked in this country), fail at once. Anything unrecognised gets the 3 attempts.
- A crash uses an attempt. A normal shutdown does not: the Job carries on at the next start.
- A Job succeeds only once its result is saved, including any Video note write. One that runs again uses the note already there.
- A Video is Ready once the Transcript is in its note, even with no speech (the note says so). The audio is then deleted.
- When a Job gives up, the app removes the note, with anything written in it, and the audio, and only then marks the Video Failed. What stays is the record and the reason. Submitting the Video again is the one way to try again.
- Progress is a number overwritten on the Job, with a message saying what it is doing or why it waits, and no event or history. A Job also keeps how long it took.

Why: [domain model](https://github.com/afederici75/Videomatic/issues/9), [what the database keeps](https://github.com/afederici75/Videomatic/issues/16), [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### Delete

- Asked for by `videomatic delete`, by the Delete or Abort button, or by removing the note. It works while the Import is under way, and while the Video is Ready or Failed.
- The typed command and the Delete button ask first. Abort acts at once.
- A Delete that cannot reach the Vault or the media folder is refused and changes nothing.
- Otherwise the Video is saved as Deleting, which stops its Import Jobs. Work still running on it is cancelled, within 20 seconds, and removes what it wrote. The delete Job removes the note and the audio, and then the Video's record. What is already gone counts as removed.
- A part that fails is run again, with no limit on attempts and also after a restart, until the Delete has finished. Nothing is put back, and the person never has to ask again. Meanwhile the Video shows Deleting and why.
- The note is removed for good: the app keeps no copy and moves it to no trash. Links to it are left alone.
- Nothing of a Deleted Video is kept, not even its record. Submitting it again, or a playlist that still holds it, imports it as a new Video.

Why: [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32), [why the database changes first and last](adr/0004-deletes-finish-by-themselves.md).

### The Video note

- Created when the details are known, named after the title, all in one folder. Titles are made safe and unique as file names: characters some file system refuses or Obsidian links use (`\ / : * ? " < > | # ^ [ ]`) become spaces, leading and trailing dots and spaces go, the name is cut to 150 bytes between characters, a name Windows reserves gets the Provider's ID in front, and an empty one is the Provider's ID. A name already there, in any capitals, gets ` 2`, ` 3` and so on.
- Properties, written once: the Provider's ID, title, address, channel, upload date, duration and the `youtube` tag. No state or progress.
- Body, with no title heading, as Obsidian shows the file name above the note: a button that reads Abort while the Import is under way and Delete once Ready, progress box (while the Import is under way), My notes, Transcript with timestamp links. The button is added in step 6.
- The details are written to the note once and kept on the Video as fetched ([why](adr/0005-details-live-on-the-video.md)). The app never copies them back from the note, so a title the person edits there changes nothing else. `list` and `get` show the Video's title, so a moved note or an unreachable Vault makes no difference. A Video with no title saved, such as one Imported before the details were kept, is shown by its YouTube ID.
- The app writes once more, with the Transcript: it removes the progress box, or adds the Transcript at the end if its placeholder is gone. It never replaces a Transcript or changes what the person wrote.
- Text from outside (titles, Transcripts) must not be able to form code blocks.
- The note is found by the Provider's ID, looking first where the database says it is, so renaming it in the notes folder is fine.
- A note already there with the same ID is left as it is, and the new note is numbered as any name already there is.

### A note that is gone

- Removing a Video note Deletes the Video. A note that was deleted, is in the trash, or lost its ID property is gone. A moved or renamed one is not.
- A Video has a note to lose from when the details Job writes it. Failed and Deleting Videos are not looked at.
- The app does not watch the Vault. It looks:
  - on `videomatic check`;
  - in an automatic check, every hour by default, first an hour after the app starts;
  - when that Video is submitted again, which then imports it from the start;
  - during an Import, before each Job after the details starts and before it writes.
- `list` and the Import page do not look, so they can show a Video whose note is gone until something does.
- A Delete started because a note is gone removes any note it finds, like every Delete.

Why: [the note](https://github.com/afederici75/Videomatic/issues/8) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/video-note/prototypes/video-note)), [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### A Vault out of reach

- A Vault that cannot be reached is not a Vault whose notes are gone. Nothing is Deleted. A missing folder of the app's does not put the Vault out of reach: it is created.
- Jobs that need it wait without using attempts. No Video with a note is marked Failed until the note is removed.
- A Delete is refused. A check removes nothing.
- A waiting Video says why, naming the Vault's path, in `list`, in the progress of `add`, on the Import page and in the progress box. The dashboard's Vault health check fails.

Why: [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### Command line

| Command | What it does |
|---|---|
| `videomatic videos submit <video>` | submits a new or Failed Video for import and says its ID; refused for one whose Import is under way, or that is Ready or Deleting, and for one YouTube gives no details for, with the reason |
| `videomatic videos list` | every Video, with its state and title, and why it failed, waits or is still Deleting |
| `videomatic delete <video>` | asks first, then Deletes; `--yes` skips the question |
| `videomatic check` | shows the Videos whose note is gone, asks, then Deletes them; `--yes` skips the question |

- A Job that is only waiting for its turn gives no reason in `list`.
- `<video>` is the YouTube ID or any address of the video. An ID can start with `-` and must not be read as an option. The app's own ID is never shown.
- `submit`, `list` and `get` print what the app answered, as JSON. `get` includes the Video's Jobs with state, percent, attempts, duration and error, so how far a download has got is there to read. A live view with bars is not part of this version: only the download and the transcription have a percent worth drawing.
- `delete` says the Video is Deleted, or, if the Delete cannot finish at once, that it is Deleting and why.
- If the app cannot be reached, it says so.
- Exit codes: 0 success (for `add`, Ready), 1 Import failed, 2 anything else.
- The command line is an API client: it calls the app with the same commands and responses the app declares. It does not parse YouTube addresses and sends no telemetry.

### API

Plain HTTP on the local network. Every endpoint needs the Access token.

| Endpoint | Used by |
|---|---|
| `POST /videos` | `submit`, Import page |
| `GET /videos` | `list`, Import page |
| `GET /videos/{id}` | `videos get`, `delete`, progress box |
| `DELETE /videos/{id}` | `delete`, Delete and Abort buttons; does nothing if Deleting or already gone |

- A refused request answers with problem details and the reason: 400 for what names no video, 409 for adding one whose Import is under way, or that is Ready or Deleting. Adding a video YouTube gives no details for is a 400 with the reason.
- A Video carries its ID, the Provider's ID, address, title once known, state, the reason when it failed, waits or is still Deleting, and its Jobs with state, progress, attempt, duration and error.
- Progress is asked for about once a second. No streaming.
- The progress box asks by the Provider's ID, which its note holds, because the app's own numbers restart in a rebuilt database.
- How the API carries `check` is decided in step 6.

Why: [API and command line](https://github.com/afederici75/Videomatic/issues/11) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/cli/prototypes/cli)), [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### Obsidian

- The settings name the Vault's root (`Vault:Path`, empty by default) and the one folder in it the app writes into (`Vault:Folder`, `Videomatic` by default), with notes in `Videos/` inside it. A missing folder is created at start. The app never writes to `.obsidian`.
- The app refuses to start if no Vault is configured; if the path is not a full one, or holds no `.obsidian`; if the Vault cannot be read or written; if the folder is not one name that starts without a dot; or if a folder name differs from its own only in capitals.
- Scripts are overwritten at every start and hold the app's address, taken from settings. The Import page is created only if missing.
- Import page: an address field that is not saved, a button, and the Imports with live state and reason. A submission that is refused saves no Video, so it is not in the list: the page shows the reason beside the field. A Failed one has an Add again button. From step 6 it also has Delete, and one whose Import is under way has Abort. It asks for the Access token when the device has none or it is rejected, and keeps it in Obsidian's secret storage. It ends with a plain-text setup reminder.
- Progress box: a script asks the app and writes nothing. It says progress is unknown if the app cannot be reached, and to set the token if there is none. It says why a Video waits. A Failed Video has no note, so it shows only on the Import page and in `list`.
- Buttons and scripts reach the app through Obsidian's `requestUrl`.
- By hand, per device: install Meta Bind and JS Engine, turn on JavaScript, sync all other file types, enter the token (once per Vault), and restart Obsidian after the scripts change. The README says all of this.
- Done when it works on the computer and a Galaxy tablet, synced by Obsidian Sync.

Why: [vault setup](https://github.com/afederici75/Videomatic/issues/15), [vault button](https://github.com/afederici75/Videomatic/issues/20) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/vault-button/prototypes/vault-button)).

### Install, token and settings

- One person per Install.
- The Access token is a setting, `Videomatic:Token`, kept in user secrets or the environment and never logged. The app does not start without it. Changing it and restarting replaces it.
- Whoever holds the token is the one person, named with standard claims. Each row records who made and last changed it, and when.
- Settings are read as any .NET app reads them: `appsettings.json` next to the program, then user secrets, then environment variables, each overriding the one before. How often the automatic check runs is one of them. `YtDlp:Path` names the `yt-dlp` program, which is otherwise looked for on the path. `Media:AudioPath` is the folder audio is downloaded into, a mounted one such as `/audio`; the Worker does not start if it does not exist.

## How it is built

### Projects and packages

- Projects: `SharedKernel`, `SharedKernel.EntityFrameworkCore`, `Domain`, `Application`, `Infrastructure`, `Api`, `Worker`, a command line, tests, and Aspire's `AppHost` and `ServiceDefaults`.
- .NET 11, Aspire 17, PostgreSQL 18, EF Core 11 with `Npgsql.EntityFrameworkCore.PostgreSQL`, `MediatR` 12.5.0, FluentValidation, the `Ardalis.Result` and `Ardalis.Specification` packages, and `YamlDotNet` to read note properties back.
- The command line's client is generated: each build of the API writes its OpenAPI document to `src/Cli/Client/openapi.json`, from which Refitter makes a `Refit` interface that the command line calls directly. What to tell the person when a call fails is written by hand.
- Only stable MIT or Apache 2.0 packages. Aspire's PostgreSQL client package is a preview, so health checks and tracing are wired by hand.
- `Domain` and `Application` use only `SharedKernel`'s names for messages, whose interfaces descend from `MediatR`'s.
- Handlers reach data through `IRepository` and `IReadRepository` with specifications. The Entity Framework repository is in `Infrastructure`, and saves as it adds.
- Each command runs in one transaction, which a pipeline behavior commits only if the command succeeds.
- Each project registers itself with one method, such as `AddApplication`.
- The library that draws the progress view is not chosen.

### Domain

One aggregate, `Video`, whose Jobs are child entities, with typed IDs `VideoId` and `JobId`. The Provider's ID is a value object, `ProviderVideoId(Provider, Value)`, printed like `youtube:BaOAjmj1Sdk`.

A Video changes only through these. Any other change throws. Events carry the `VideoId`, never the `Video`. `VideoImportStartedEvent` is made after the first save, which gives the ID, and `VideoDeletedEvent` also carries the Provider's ID and where the note was.

| `Video` | Allowed from | State afterwards | Event | Keeps or forgets | Jobs |
|---|---|---|---|---|---|
| `Create(providerVideoId)` | new | Submitted | `VideoImportStartedEvent` | keeps the Provider's ID | adds the three import Jobs |
| `ImportRestarted()` | any state but Deleting | Submitted | `VideoImportStartedEvent` | forgets the note location and reason; keeps the details until fetched again | replaces them with three new ones |
| `DetailsFetched(details, noteLocation)` | Submitted, with the details Job Running | Details fetched | `VideoDetailsFetchedEvent` | keeps the details and the note location | details succeeds |
| `AudioDownloaded()` | Details fetched, with the download Job Running | Audio downloaded | `AudioDownloadedEvent` | | download succeeds |
| `Transcribed()` | Audio downloaded, with the transcription Job Running | Ready | `VideoTranscribedEvent` | | transcription succeeds |
| `Failed()` | Submitted, Details fetched, Audio downloaded, with a Failed Job | Failed | `VideoFailedEvent` | keeps that Job's error as the reason and the details, forgets the note location | stops the Waiting ones |
| `Deleting()` | Submitted, Details fetched, Audio downloaded, Ready, Failed | Deleting | `VideoDeletingEvent` | forgets the reason | stops the Waiting and Running ones, adds the delete Job |
| `Deleted()` | Deleting, with the delete Job Running | none: it is removed in the same save | `VideoDeletedEvent` | | removed with it |

A Job holds its kind (details, download, transcription or Delete), state, attempts, earliest next start, lease, start time, duration, progress and last error. The handler of the event that calls for a kind does its work. Only its `Video` changes it, and only these ways:

| `Video` | The Job goes | Event |
|---|---|---|
| `JobClaimed(kind)` | to Running, using an attempt: from Waiting and due, or from Running with an expired lease and attempts left | `JobClaimedEvent` |
| `JobLeaseRenewed(kind)` | stays Running | none |
| `JobProgressReported(kind, progress)` | stays Running | none |
| `JobAttemptFailed(kind, error)` | from Running to Waiting, or to Failed on the last attempt | `JobAttemptFailedEvent`, or only `JobGaveUpEvent` on the last attempt |
| `JobGaveUp(kind, error)`, refused for the delete Job | from Running to Failed | `JobGaveUpEvent` |
| `JobReleased(kind, message)` | from Running to Waiting, due at once, with the attempt given back | `JobReleasedEvent` |

- A Job is claimed only in the state that calls for it: details when Submitted, download when Details fetched, transcription when Audio downloaded, delete when Deleting.
- An import Job has 3 attempts, waiting 1 minute and then 5. The delete Job has no last attempt: it waits 1 minute, then 5 each time. A lease lasts 1 minute. The delays were picked, not measured.
- A Job's waiting time counts from when it becomes the next one.
- A Job's progress is a percentage with a message, and it always has one: 0 and "Waiting" when added or waiting for another attempt, 0 and "Starting" when claimed, 100 and "Done" when it succeeds. A released Job says why it waits. One that gives up or is stopped keeps the percentage it reached.
- Every event carries the `VideoId` and the `ProviderVideoId`, and Job events the `JobId` too. A Job being added, succeeding or stopping files no event of its own.

Commands from the person: `SubmitVideoCommand`, `DeleteVideoCommand`; those of the check are named in step 6. Nothing inside the app sends a command: what it does by itself, event handlers do.

| Event | What happens next |
|---|---|
| `VideoImportStartedEvent` | fetch the details and create the note (network lane) |
| `VideoDetailsFetchedEvent` | download the audio (network lane) |
| `AudioDownloadedEvent` | transcribe, and add the Transcript to the note (graphics lane) |
| `VideoTranscribedEvent` | delete the audio (quick lane) |
| `VideoDeletingEvent` | remove the note and the audio, then the record (quick lane) |
| `JobGaveUpEvent` | remove the note and the audio, then mark the Video Failed (quick lane) |
| every other event | nothing: the `Video` adds and moves its own Jobs |

The database keeps the Video's ID, Provider's ID, state, reason, title, channel, upload date and duration once fetched, note location and Jobs, with who made and changed each row; the Transcript lives only in the note. The address is not kept: it is built from the Provider's ID.

### Queue and events

How an event travels, and every way it can go wrong: [events and lanes](coding/events-and-lanes.md).

- The saved events are the queue, in our own PostgreSQL table. No queue library or broker. A change and its events are saved in one transaction, which writes only what changed, and always the Video's row.
- Background work runs in the `Worker`, a process apart from the `Api`, so that slow work cannot take the API down. While it is down, the API still records everything.
- Lanes read the saved events. A lane is woken by PostgreSQL's `NOTIFY` or by the earliest due time, with no fixed interval. The `NOTIFY` is only a wake-up: the table is the record.
- A slow step is an event handler: it claims a Job through its Video, does the work and saves the result. It sends no command. A step that fails is a failed attempt of its Job, and the same event is handed out again when the next attempt is due.
- The database refuses to save a Video whose state changed since it was loaded, also when only progress or a lease is being saved. So work that finishes after a Delete is thrown away. A save of Jobs that a new submission has replaced is refused too, as is the second of two Deletes or new submissions made at once:

  | Whose save is refused | What happens |
  |---|---|
  | An event handler | the event is tried again, and the handler checks the state first |
  | A lane renewing a lease | tried again at the next renewal |
  | `delete` or `add` | "The Video changed meanwhile. Try again." (should be rare, not measured) |
- A lane holds an event, and a step its Job, by a lease of 1 minute. A slow lane renews both every 20 seconds, and cancels the step if the Job is no longer Running. A unique index allows one Running Job of each kind.
- A handler run again after a crash gives up a Job whose lease ran out on the last attempt. The delete Job has no last attempt.
- Details Jobs start at least 5 seconds apart: after one that took longer, the next starts at once. The 5 seconds were picked: downloads 5 to 10 seconds apart were not refused, and nothing shorter was tried.
- An event is published at least once. In a quick lane a handler's saves and "published" are kept together; in a slow lane each save is kept at once. A handler that throws is tried again 5 seconds later, and after 3 attempts the event is given up and stays with its error. The 5 seconds and the 3 attempts were picked, not measured.
- A row is deleted 7 days after it was published, by a removal that runs when the `Worker` starts and every hour after. One that was given up stays. The hour was picked, not measured.
- The database record exists before anything is made elsewhere, and says Deleting before anything is removed, and is removed only afterwards ([decision](adr/0004-deletes-finish-by-themselves.md)).
- Repeats are harmless through, in order: state checks, unique keys, and files written under a temporary name then renamed.
- Background work runs in a scope of its own and, as there is no request to say who it is, acts as `videomatic-worker`. Lanes outlast any failure. A Job's last error is cleared on success or when its Video is submitted again.
- Slow work must honour cancellation.
- No HTTP retry or timeout for all clients. Long calls get cancellation and no fixed timeout.

Why: [foundation](https://github.com/afederici75/Videomatic/issues/7), [queue test](https://github.com/afederici75/Videomatic/issues/13) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/job-queue/prototypes/job-queue)), [services and long-running work](https://github.com/afederici75/Videomatic/issues/66).

### Telemetry

- A pipeline behavior gives each command a span: its name, who sent it (`user.name`), how it ended, why it was refused, and the exception of a crash. Event handlers get a span each through our own `INotificationPublisher`. Queries add no span of their own. Every trace is kept, so there is no logging behavior: the span holds what start and finish lines would say.
- Handlers and event handlers tag their span with the IDs they know, one line each, through `ApplicationTelemetry`: `videomatic.video.id`, `.video.provider`, `.video.provider_id`, `videomatic.job.id`, `.job.kind`, `.job.attempt`.
- There are no generic metrics. A step adds the ones it needs, recorded where the number is known, preferably in an event handler.
- Spans carry names, IDs, outcome and, for Jobs, the attempt; never other message contents. Errors are recorded in full, so Transcript text and the Access token are never put in one. A refusal's reason never repeats what was sent.
- The shared kernel logs only what goes wrong. A log line about a Video or a Job names it in its message. An event's lines say its number, its attempt and how long that took.
- One trace per Import, carried on the saved events. Submitting a Video again starts a new trace.
- Each attempt to publish an event has a span of its own, under the span the event was saved in, and its handlers' spans fall inside it.
- An attempt at a Job falls inside the span that publishes its event, so the claim, the work and the record of a failure are in one place.
- Not traced: reading the queue, the removal of old events, lease renewals, health checks and database connection opening. Their errors are still logged.
- Information: what an event handler says happened. Warning: an attempt that will retry, or a rejected request. Error: a Job or an event gives up, or a crash.
- The dashboard shows the trace, traces filtered by Video ID (such as `@videomatic.video.provider_id:BaOAjmj1Sdk`), the standard web request metrics, the metrics the steps add (such as how long Jobs waited), and health checks for the database and the Vault.

Why: [logging and telemetry](https://github.com/afederici75/Videomatic/issues/10).

## Build steps

Each step is one GitHub issue, built in a fresh session on its own branch, test first, and merged by pull request after the demo is tried. A step is done when its tests pass and its demo works with everything real. In development the app runs directly on the computer; the development tools start the database and dashboard as containers.

| Step | Adds | Demo | Tests cover |
|---|---|---|---|
| 1. Connect | Access token, `submit`, `list`, database, dashboard | A Video is added and listed as Submitted; the dashboard shows the trace | token accepted or refused; submit, repeat submit, non-YouTube address; list |
| 2. Note | background Jobs, video details, the note, progress in `add`, Failed and adding again, waiting for the Vault | A note appears; a Failed Video shows why and can be added again; a Job survives a restart; with the Vault out of reach, `list` says why a Video waits | attempts, failing, adding again, restart recovery, Vault out of reach; note contents; titles that cannot form code blocks |
| 3. Download | audio download | A progress bar, and the audio file on disk | progress, errors; a failed Import leaves no audio; cancelling stops the download tool |
| 4. Transcript | transcription on the graphics card | The Transcript is in the note and the Video is Ready | the person's text survives; no speech; audio deleted |
| 5. Obsidian | Import page, vault scripts, progress box | A Video is added and watched in Obsidian | the right files land in the Vault |
| 6. Delete and check | `delete`, `check` and the automatic check, notes that are gone, Delete and Abort buttons | Delete removes a note and audio; Abort in Obsidian stops an Import; `check` finds a note removed by hand | Delete in each state; an interrupted Delete finishes after a restart; refused with the Vault out of reach; gone and moved notes; adding a Deleted Video |
| 7. Everyday use | Compose deploy, setup steps in the README | It runs without development tools, on the computer and the tablet | by hand: containers, graphics card, file access, tablet |

Tests use xUnit, a real PostgreSQL in a throwaway container and real files in a temporary folder. YouTube and transcription are faked, time is faked, and the app and command line are real. Obsidian and dashboard traces are checked by eye. There is no build server. Tests against real YouTube (one short video) or the graphics card (one short clip) run only when asked.

Why: [build steps](https://github.com/afederici75/Videomatic/issues/12), [testing](https://github.com/afederici75/Videomatic/issues/21).

### What each step needs to know

**Step 1**
- Throwaway database containers need `DOCKER_HOST` pointing at the user's Podman socket: set it or document it.
- New Aspire projects target .NET 10 and need retargeting.
- Add a project that runs directly on the computer with `AddDotnetProject`.

**Step 2**
- yt-dlp (2026.11.23 tested) needs a JavaScript runtime. Name it with `--js-runtimes node`; `deno` is not installed.
- No cookies or PO token plugin are needed at one download at a time, 5 to 10 s apart, with the VPN off ([download test](https://github.com/afederici75/Videomatic/issues/14)).
- A Failed Video starts over on the same record. YouTube is asked first, so one it still refuses stays Failed with its old reason.
- What yt-dlp says decides whether a Job gives up at once: private, removed, "Video unavailable", age sign-in, members only, paid, blocked in this country, and live events not yet begun. A bot check, and anything that says "try again later", is not among them. The words were taken from yt-dlp's messages, not from tries against YouTube.
- An unmounted Vault must never look like an empty one, so a folder counts as the Vault only while it holds `.obsidian`.

**Step 3** ([cancellation test](https://github.com/afederici75/Videomatic/issues/19))
- Start tools with `ProcessStartInfo.KillOnParentExit`. On cancel, kill the process tree and wait for the exit.
- Use a fresh media folder per attempt, delete it afterwards, and clear left-overs at startup. Reusing one can report success on a corrupted file.

**Step 4** ([Aspire test](https://github.com/afederici75/Videomatic/issues/6))
- Start by proving transcription directly on the computer: NVIDIA's CUDA runtime and cuBLAS libraries are not installed.
- Whisper.net 1.9.1 on CUDA, greedy decoding, `large-v3-turbo`. Dispose the processor with `await using`.
- Check free graphics memory and ask before any real GPU run.

**Step 6**
- Prove first, on the computer and the tablet, that moving or renaming a note and letting Obsidian Sync carry it never makes the note look gone.
- Prove that the note's button can ask for a confirmation on both.
- A Delete stops a running download or transcription. The start of a very long recording cannot be stopped quickly, so the Delete waits for it.

**Step 7** ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/aspire-setup/prototypes/aspire-setup))
- Aspire generates the Compose files. Volumes for the Vault, media, config and database. The database port is published.
- Mounts and the graphics card need `label=disable`. Add the GPU device, set `POSTGRES_DB`, name the release dashboard image and set restart policies.
- `stop_grace_period` of 40 s (not yet tried). A very long recording's start cannot be cancelled in 10 s.
- Compose waits for the database to start, not to be ready.
- Map the health endpoint outside Development. Limit the dashboard to this machine.
- The container needs a JavaScript runtime for yt-dlp.
- Start at boot needs system changes (`podman-restart.service` and lingering are off).

## Not in this slice

A transcript endpoint, a configuration endpoint, HTTPS (the token travels unencrypted on the local network until then), job priority, and filters and pages for `list`.

**Later slices, in no set order:** playlist syncing (it imports again a Video Deleted while the playlist still holds it; whether it adds Failed ones again, and how a person stops a whole playlist's Imports, are open), filters and pages for `list`, summaries, saved media, handling YouTube refusals, HTTPS, a configuration endpoint with an Obsidian setup note, Installs on one machine taking turns, access from outside the local network, trying a phone, tables in Obsidian, and installing on a home server.
