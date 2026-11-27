# The first slice

A video address goes in. A Job queue imports it. A Video note with its Transcript comes out in the Vault. The command line and an Obsidian page both drive it.

This page says what is true now. Where an older ticket says otherwise, this page wins. The links give the reasons. The words are defined in the [glossary](../GLOSSARY.md), the lasting decisions are in [`adr/`](adr/), and the coding rules are in [`CLAUDE.md`](../CLAUDE.md).

## How it behaves

### Videos and Jobs

**To be settled before step 2** ([#25](https://github.com/afederici75/Videomatic/issues/25)): what aborts an Import, what an aborted Video leaves behind, whether Failed and Retry stay as described here, whether Retry and `add` are one, and what Ctrl+C does.

- Only openly shared YouTube videos. Other addresses are rejected.
- A Video exists from the moment its address is submitted. It is Importing, then Ready or Failed.
- Submitting a known Video, by its ID or in any link style, is refused as a duplicate and changes nothing.
- Three Jobs run in order: details, audio download, transcription. Each kind has its own lane, running one at a time.
- A Job is Waiting, Running, Succeeded or Failed. It has 3 attempts with growing delays. Private, removed and still-live videos fail at once.
- A crash uses an attempt. A normal shutdown does not.
- A Job succeeds only once its result is saved, including any Video note write.
- A Video is Ready once the Transcript is in its note, even with no speech (the note says so). The audio is then deleted.
- Retry restarts only the failed Job, with 3 fresh attempts.
- Progress is a number overwritten on the Job, with no event or history. A Job also keeps how long it took.

Why: [domain model](https://github.com/afederici75/Videomatic/issues/9), [what the database keeps](https://github.com/afederici75/Videomatic/issues/16).

### The Video note

- Created when the details are known, named after the title. Titles are made safe and unique as file names.
- Properties, written once: the Provider's ID, title, address, channel, upload date, duration and the `youtube` tag. No state or progress.
- Body: title, progress box (while Importing), My notes, Transcript with timestamp links.
- The app reads back only the ID and the title. A Video with no readable title is shown by its YouTube ID.
- The app writes once more, with the Transcript: it removes the progress box, or adds the Transcript at the end if its placeholder is gone. It never replaces a Transcript or changes what the person wrote.
- Text from outside (titles, Transcripts) must not be able to form code blocks.
- The note is found by the Provider's ID, looking first where the database says it is, so moving or renaming it is fine.

### A missing note

- A note that was deleted, is in the trash, or lost its ID property is missing.
- Each Job after the details checks for the note before it starts and before it writes. If it is missing, the Video fails at once and nothing recreates the note.
- Retry runs the whole Import again with a new note. If the old note was restored first, Retry redoes only the failed Job.
- How a Ready Video whose note is gone is imported again is open ([#25](https://github.com/afederici75/Videomatic/issues/25)).
- A Vault that cannot be reached is an ordinary failure with 3 attempts.

Why: [the note](https://github.com/afederici75/Videomatic/issues/8) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/video-note/prototypes/video-note)), [missing notes](https://github.com/afederici75/Videomatic/issues/18).

### Command line

| Command | What it does |
|---|---|
| `videomatic login <app address>` | asks for the Access token without showing it, once per machine |
| `videomatic add <video>` | imports a new Video and shows progress; a known one is refused |
| `videomatic list` | every Video with its state, and the error of a Failed one |
| `videomatic retry <video>` | Retries and shows progress |
| `videomatic delete <video>` | asks first, then Deletes; `--yes` skips the question |

- `<video>` is the YouTube ID or any address of the video. An ID can start with `-` and must not be read as an option. The app's own ID is never shown.
- `--no-wait` on `add` and `retry` skips watching.
- Progress view: the title (the YouTube ID until known), then Details, Download and Transcribe. A finished line shows its time; the running one a bar and percentage (Details has no bar), and the attempt after the first. A queued Job says it is waiting. A failed one shows the error and the retry command.
- What Ctrl+C does is open ([#25](https://github.com/afederici75/Videomatic/issues/25)).
- If the app cannot be reached, it says so and keeps trying.
- Exit codes: 0 Ready, 1 Import failed, 2 anything else.
- The command line is an API client: it sends the same commands and queries the app answers, and its own handlers carry them to the app. It does not parse YouTube addresses and sends no telemetry.

### API

Plain HTTP on the local network. Every endpoint needs the Access token.

| Endpoint | Used by |
|---|---|
| `POST /videos` | `add`, Import page |
| `GET /videos` | `list`, Import page |
| `GET /videos?video=<YouTube ID or address>` | `retry`, `delete`, progress box |
| `GET /videos/{id}` | progress in `add` |
| `POST /videos/{id}/retry` | `retry`, Retry button; does nothing unless Failed |
| `DELETE /videos/{id}` | `delete` |

- A refused request answers with problem details: 400 for what names no video, 409 for a known one.
- A Video carries its ID, the Provider's ID, address, title once known, state, and its Jobs with state, progress, attempt, duration and error.
- Progress is asked for about once a second. No streaming.
- The progress box asks by the Provider's ID, which its note holds, because the app's own numbers restart in a rebuilt database.

### Delete

- Removes the database records, any leftover audio, and the note (to the Vault's `.trash`).
- Refused while Importing, since there is no cancel.
- Links to the note are left alone. A note already deleted by hand does not stop it. The note has no Delete button.

Why: [API and command line](https://github.com/afederici75/Videomatic/issues/11) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/cli/prototypes/cli)), [delete](https://github.com/afederici75/Videomatic/issues/17).

### Obsidian

- The app writes into one Vault folder (`Videomatic/` by default, changeable in settings), with notes in `Videomatic/Videos/`. It never writes to `.obsidian`, and refuses to start if a folder name differs from its own only in capitals.
- Scripts are overwritten at every start and hold the app's address, taken from settings. The Import page is created only if missing.
- Import page: an address field that is not saved, a button, and the Imports with live state. It asks for the Access token when the device has none or it is rejected, and keeps it in Obsidian's secret storage. It ends with a plain-text setup reminder.
- Progress box: a script asks the app and writes nothing. It says progress is unknown if the app cannot be reached, and to set the token if there is none. A Failed Video shows the error and a Retry button.
- Buttons and scripts reach the app through Obsidian's `requestUrl`.
- By hand, per device: install Meta Bind and JS Engine, turn on JavaScript, sync all other file types, enter the token (once per Vault), and restart Obsidian after the scripts change. The README says all of this.
- Done when it works on the computer and a Galaxy tablet, synced by Obsidian Sync.

Why: [vault setup](https://github.com/afederici75/Videomatic/issues/15), [vault button](https://github.com/afederici75/Videomatic/issues/20) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/vault-button/prototypes/vault-button)).

### Install, token and settings

- One person per Install.
- The Access token is generated at first start into a file in the config folder, and never logged. Deleting the file and restarting replaces it.
- Whoever holds the token is the one person, named with standard claims. Each row records who made and last changed it, and when.
- Settings are one `appsettings.json` in that folder, created with defaults on first start. Environment variables override it.

## How it is built

### Projects and packages

- Projects: `SharedKernel`, `Domain`, `Application`, `Infrastructure`, `Api`, a command line, tests, and Aspire's `AppHost` and `ServiceDefaults`.
- .NET 11, Aspire 17, PostgreSQL 18, EF Core 11 with `Npgsql.EntityFrameworkCore.PostgreSQL`, `MediatR` 12.5.0, FluentValidation, and the `Ardalis.Result` and `Ardalis.Specification` packages.
- Only stable MIT or Apache 2.0 packages. Aspire's PostgreSQL client package is a preview, so health checks and tracing are wired by hand.
- `Domain` and `Application` use only `SharedKernel`'s names for messages, whose interfaces descend from `MediatR`'s.
- Handlers reach data through `IRepository` and `IReadRepository` with specifications. The Entity Framework repository is in `Infrastructure`, and saves as it adds.
- Each command runs in one transaction, which a pipeline behavior commits only if the command succeeds.
- Each project registers itself with one method, such as `AddApplication`.
- The library that draws the progress view is not chosen.

### Domain

`Video` and `Job` aggregates, with typed IDs `VideoId` and `JobId`. The Provider's ID is a value object, `ProviderVideoId(Provider, Value)`, printed like `youtube:BaOAjmj1Sdk`. A Job holds its command (class name and data), lane, attempts, delay and progress. Rules on attempts and failing live on `Job`.

Commands from the person: `SubmitVideoCommand`, `RetryVideoCommand`, `DeleteVideoCommand`. Sent by the worker: `FetchDetailsCommand`, `DownloadAudioCommand`, `TranscribeVideoCommand`.

| Event | What happens next |
|---|---|
| `VideoSubmittedEvent` | queue the details Job |
| `VideoDetailsFetchedEvent` | queue the download Job |
| `AudioDownloadedEvent` | queue the transcription Job |
| `VideoTranscribedEvent` | delete the audio |
| `JobGaveUpEvent` | mark the Video Failed |
| `VideoRetriedEvent` | restart the failed Job |

The details command creates the note and the transcription command adds the Transcript. The database keeps the Video's ID, Provider's ID, address, state, note location and Jobs, with who made and changed each row; details and Transcript live only in the note.

### Queue and events

- Our own outbox and Job table. No queue library or broker.
- An event handler does no slow work and never sends a command. The worker claims a Job row, rebuilds the command and sends it. The Video and Job are saved in one transaction.
- Outbox rows are written with the state change, delivered right after saving with a check every few seconds, and deleted after 7 days. A handler's changes and "delivered" are saved together.
- A claim is a lease of about 1 minute, renewed while the work runs. The lease token is a concurrency token, and a unique index allows one Running Job per lane.
- The worker marks a Job Failed if its lease expired on the last attempt.
- Keep retrying the save of a finished Job while the database is away.
- Repeats are harmless through, in order: state checks, unique keys, and files written under a temporary name then renamed.
- Background work runs in a scope of its own and says who it is, as there is no request to say it. Worker loops catch everything. A Job's last error is cleared on success or Retry.
- Slow work must honour cancellation.
- No HTTP retry or timeout for all clients: remove the global resilience line. Long calls get cancellation and no fixed timeout.

Why: [foundation](https://github.com/afederici75/Videomatic/issues/7), [queue test](https://github.com/afederici75/Videomatic/issues/13) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/job-queue/prototypes/job-queue)).

### Telemetry

- Pipeline behaviors do it, one for each concern: tracing and logging around commands, with queries logged only for debugging. Event handlers get the same through our own `INotificationPublisher`. Handlers contain no tracing or logging code.
- There are no generic metrics. A step adds the ones it needs, recorded where the number is known, preferably in an event handler.
- Logs and spans carry names, IDs (those typed as IDs in a request or its result), outcome and, for Jobs, the attempt; never message contents. Errors are recorded in full, so Transcript text and the Access token are never put in one.
- One trace per Import, carried on outbox and Job rows. After a Retry, new work joins the Retry's trace, linked to the earlier one.
- Not traced: `GET` requests, queue checks, lease renewals, health checks and database connection opening. Their errors are still logged.
- Information: start and finish. Warning: an attempt that will retry, or a rejected request. Error: a Job gives up, or a crash.
- The dashboard shows the trace, logs filtered by Video ID, the standard web request metrics, the metrics the steps add (such as how long Jobs waited), and a database health check.

Why: [logging and telemetry](https://github.com/afederici75/Videomatic/issues/10).

## Build steps

Each step is one GitHub issue, built in a fresh session on its own branch, test first, and merged by pull request after the demo is tried. A step is done when its tests pass and its demo works with everything real. In development the app runs directly on the computer; the development tools start the database and dashboard as containers.

| Step | Adds | Demo | Tests cover |
|---|---|---|---|
| 1. Connect | Access token, `login`, `add`, `list`, database, dashboard | A Video is added and listed as Importing; the dashboard shows the trace | token accepted or refused; add, repeat add, non-YouTube address; list |
| 2. Note | background Jobs, video details, the note, progress in `add`, `retry` | A note appears; a failed Video shows its error and can be retried; a Job survives a restart | attempts, Retry, restart recovery; note contents; titles that cannot form code blocks |
| 3. Download | audio download | A progress bar, and the audio file on disk | progress, errors; cancelling stops the download tool |
| 4. Transcript | transcription on the graphics card | The Transcript is in the note and the Video is Ready | the person's text survives; no speech; audio deleted |
| 5. Obsidian | Import page, vault scripts, progress box | A Video is added and watched in Obsidian | the right files land in the Vault |
| 6. Fix-ups | `delete`, missing notes | Delete removes the Video and its note; a note deleted mid-Import fails the Video | Delete; missing and moved notes |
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

**Step 3** ([cancellation test](https://github.com/afederici75/Videomatic/issues/19))
- Start tools with `ProcessStartInfo.KillOnParentExit`. On cancel, kill the process tree and wait for the exit.
- Use a fresh media folder per attempt, delete it afterwards, and clear left-overs at startup. Reusing one can report success on a corrupted file.

**Step 4** ([Aspire test](https://github.com/afederici75/Videomatic/issues/6))
- Start by proving transcription directly on the computer: NVIDIA's CUDA runtime and cuBLAS libraries are not installed.
- Whisper.net 1.9.1 on CUDA, greedy decoding, `large-v3-turbo`. Dispose the processor with `await using`.
- Check free graphics memory and ask before any real GPU run.

**Step 7** ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/aspire-setup/prototypes/aspire-setup))
- Aspire generates the Compose files. Volumes for the Vault, media, config and database. The database port is published.
- Mounts and the graphics card need `label=disable`. Add the GPU device, set `POSTGRES_DB`, name the release dashboard image and set restart policies.
- `stop_grace_period` of 40 s (not yet tried). A very long recording's start cannot be cancelled in 10 s.
- Compose waits for the database to start, not to be ready.
- Map the health endpoint outside Development. Limit the dashboard to this machine.
- The container needs a JavaScript runtime for yt-dlp.
- Start at boot needs system changes (`podman-restart.service` and lingering are off).

## Not in this slice

Cancel, a transcript endpoint, a configuration endpoint, HTTPS (the token travels unencrypted on the local network until then) and job priority.

**Later slices, in no set order:** playlist syncing, summaries, saved media, handling YouTube refusals, HTTPS, a configuration endpoint with an Obsidian setup note, Installs on one machine taking turns, access from outside the local network, trying a phone, tables in Obsidian, and installing on a home server.
