# The first slice

A video address goes in. A Job queue imports it. A Video note with its Transcript comes out in the Vault. The command line and an Obsidian page both drive it.

This page says what is true now. Where an older ticket says otherwise, this page wins. The links give the reasons. The words are defined in the [glossary](../GLOSSARY.md), the lasting decisions are in [`adr/`](adr/), and the coding rules are in [`CLAUDE.md`](../CLAUDE.md).

## How it behaves

### Videos and Jobs

- Only openly shared YouTube videos. Other addresses are rejected.
- A Video exists from the moment its address is submitted. It is Importing, then Ready or Failed. A Delete takes it through Deleting to Deleted.
- Submitting a new, Failed or Deleted Video starts its Import from the beginning. A known one keeps its record. Submitting one that is Importing, Ready or Deleting, by its ID or in any link style, is refused as a duplicate and changes nothing, unless its note is gone (below).
- Three Jobs import a Video, in order: details, audio download, transcription. A fourth kind Deletes it. Each kind has its own lane, running one at a time.
- YouTube is left 5 to 10 s between videos, as in the [download test](https://github.com/afederici75/Videomatic/issues/14).
- A Job is Waiting, Running, Succeeded or Failed. How an Import Job fails is below.
- A crash uses an attempt. A normal shutdown does not: the Job carries on at the next start.
- A Job succeeds only once its result is saved, including any Video note write. One that runs again uses the note already there.
- A Video is Ready once the Transcript is in its note, even with no speech (the note says so). The audio is then deleted.
- When a Job gives up, the app removes the note this Import made, with anything written in it, and the audio, and only then marks the Video Failed. A note that was there already is kept. What stays is the record and the reason. Submitting the Video again is the one way to try again.
- Progress is a number overwritten on the Job, with no event or history. A Job also keeps how long it took.

Why: [domain model](https://github.com/afederici75/Videomatic/issues/9), [what the database keeps](https://github.com/afederici75/Videomatic/issues/16), [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### Failures

The same rules hold for every Import Job.

- 3 attempts, waiting 1 minute and then 5. The values are fixed; they were chosen, not measured. A short loss of the connection fails nothing.
- Fail at once: a video that is live, scheduled, or just ended and still being processed.
- Fail at once: a lasting refusal from YouTube, such as private, removed, sign-in needed, members only, paid, or blocked in this country.
- Fail only on a real refusal. Unlisted videos, and age-restricted ones that download, are accepted.
- Anything unrecognised gets the 3 attempts, including rate limits and "confirm you're not a bot".

Why: [build step 2](https://github.com/afederici75/Videomatic/issues/25).

### Delete

- Asked for by `videomatic delete`, by the Delete or Abort button, or by removing the note. It works while the Video is Importing, Ready or Failed.
- The typed command and the Delete button ask first. Abort acts at once.
- A Delete that cannot reach the Vault or the media folder is refused and changes nothing.
- Otherwise the Video is saved as Deleting, and its Job stops the running Import Job, removes the note and the audio, and then marks the Video Deleted. What is already gone counts as removed.
- A part that fails is run again, with no limit on attempts and also after a restart, until the Delete has finished. Nothing is put back, and the person never has to ask again. Meanwhile the Video shows Deleting and why.
- The note is removed for good: the app keeps no copy and moves it to no trash. Links to it are left alone.
- A Deleted Video keeps only its record: the Provider's ID, the state, and who changed it and when. Nothing brings it back unless the person submits it again.

Why: [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32), [why the database changes first and last](adr/0004-deletes-finish-by-themselves.md).

### The Video note

- Created when the details are known, named after the title. Titles are made safe and unique as file names.
- Properties, written once: `videomatic_id` (the Provider's ID), `title`, `url`, `channel`, `uploaded`, `duration` (like `"12:04"`) and the `youtube` tag. One the Provider does not give is left out. No state or progress.
- Body: title, a button that reads Abort while Importing and Delete once Ready, progress box (while Importing), My notes, Transcript with timestamp links. The Transcript section starts empty. The progress box is added in step 5 and the button in step 6.
- The app reads back only the ID and the title. A Video with no readable title is shown by its YouTube ID. `list` and the API read the title only from where the note was last seen, so a moved note shows none.
- The app writes once more, with the Transcript: it removes the progress box, or adds the Transcript at the end if its placeholder is gone. It never replaces a Transcript or changes what the person wrote.
- Text from outside (titles, Transcripts) must not be able to form code blocks.
- The note is found by the Provider's ID, looking first where the database says it is, so moving or renaming it is fine. Hidden folders, the trash among them, are not looked in.

### A note that is gone

- Removing a Video note Deletes the Video. A note that was deleted, is in the trash, or lost its ID property is gone. A moved or renamed one is not. Notes that go with a removed Vault folder are the exception (below).
- A Video has a note to lose from when the details Job writes it. Failed, Deleting and Deleted Videos are not looked at.
- The app does not watch the Vault. It looks:
  - on `videomatic check`;
  - in an automatic check, every hour by default, first an hour after the app starts;
  - when that Video is submitted again, which then imports it from the start;
  - during an Import, before each Job after the details starts and before it writes.
- `list` and the Import page do not look, so they can show a Video whose note is gone until something does.
- A Delete started because a note is gone removes no note, so one that turns up again survives, as an ordinary note.

Why: [the note](https://github.com/afederici75/Videomatic/issues/8) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/video-note/prototypes/video-note)), [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### The Vault and its folder

- A setting gives the Vault's root, which in containers is where the mount points. Another names the one folder in it that the app writes into (`Videomatic` by default).
- A folder counts as the Vault only while it holds Obsidian's `.obsidian` folder, so that the empty folder a disconnected drive may leave behind is never taken for it. A new Vault is opened in Obsidian once before the app can use it.
- The app refuses to start if no Vault is configured, or it cannot be read or written.
- A missing Vault folder is created, with `Videos/` inside, at start or while running. That does not put the Vault out of reach.

### A removed folder

- When the app finds the Vault folder missing, it creates it and, by itself, imports again every Video whose note went with it.
- Failed Videos are included. Deleting and Deleted ones are left alone.
- A note moved elsewhere in the Vault is left alone.
- Removing a single note still Deletes only that Video. The check must not Delete the Videos of a removed folder.
- The Videos are submitted before the folder is created, so that after a crash the missing folder still says there is something to do.
- Removing only `Videos/` creates it again and imports nothing. Whether it should import again or Delete those Videos is open (step 6).

Why: [build step 2](https://github.com/afederici75/Videomatic/issues/25).

### A Vault out of reach

- Any failure to read or write the Vault after the start puts it out of reach. A Vault that cannot be reached is not a Vault whose notes are gone. Nothing is Deleted.
- Jobs that need it wait without using attempts. No Video with a note is marked Failed until the note is removed.
- A Delete is refused. A check removes nothing.
- A waiting Video says why, naming the Vault's path, in `list`, in the progress of `add`, on the Import page and in the progress box. The dashboard's Vault health check fails.

Why: [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### Command line

| Command | What it does |
|---|---|
| `videomatic login <app address>` | asks for the Access token without showing it, once per machine |
| `videomatic add <video>` | imports a new, Failed or Deleted Video and shows progress; refused for one that is Importing, Ready or Deleting |
| `videomatic list` | every Video not Deleted, with its state, and why it failed, waits or is still Deleting |
| `videomatic delete <video>` | asks first, then Deletes; `--yes` skips the question |
| `videomatic check` | shows the Videos whose note is gone, asks, then Deletes them; `--yes` skips the question |

- `<video>` is the YouTube ID or any address of the video. An ID can start with `-` and must not be read as an option. The app's own ID is never shown.
- Progress view: the title (the YouTube ID until known), then Details, Download and Transcribe. A finished line shows its time; the running one a bar and percentage (Details has no bar), and the attempt after the first. A waiting Job says why. A failed one shows the error. If the Video is Deleted while being watched, `add` says so. Output that goes to a file or another program gets only how it ended, besides saying when the app cannot be reached.
- Until the later steps are built, `add` succeeds once the note is written, and shows only the Details line. Step 3 moves the finish line to the download, and step 4 to Ready:

```
How Tides Really Work
  ✓ Details   3s
Note written. This version stops here.
```

- Ctrl+C only closes the command line, like a closed terminal or a lost connection: the Import carries on, and the server is never stopped by it. `add` says so, and from step 6 shows the `delete` command.
- `delete` says the Video is Deleted, or, if the Delete cannot finish at once, that it is Deleting and why.
- If the app cannot be reached, it says so and keeps trying.
- Exit codes: 0 success (for `add`, Ready), 1 Import failed, 2 anything else.
- The command line is an API client: it sends the same commands and queries the app answers, and its own handlers carry them to the app. It does not parse YouTube addresses and sends no telemetry.

### API

Plain HTTP on the local network. Every endpoint needs the Access token.

| Endpoint | Used by |
|---|---|
| `POST /videos` | `add`, Import page |
| `GET /videos` | `list`, Import page |
| `GET /videos?video=<YouTube ID or address>` | `delete`, progress box |
| `GET /videos/{id}` | progress in `add` |
| `DELETE /videos/{id}` | `delete`, Delete and Abort buttons; does nothing if Deleting or Deleted |

- A refused request answers with problem details and the reason: 400 for what names no video, 409 for adding one that is Importing, Ready or Deleting.
- A Video carries its ID, the Provider's ID, address, title once known, state, the reason when it failed, waits or is still Deleting, and its Jobs with state, progress, attempt, duration and error.
- Progress is asked for about once a second. No streaming.
- The progress box asks by the Provider's ID, which its note holds, because the app's own numbers restart in a rebuilt database.
- How the API carries `check` is decided in step 6.

Why: [API and command line](https://github.com/afederici75/Videomatic/issues/11) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/cli/prototypes/cli)), [aborting and deleting](https://github.com/afederici75/Videomatic/issues/32).

### Obsidian

- The app writes into one Vault folder (`Videomatic/` by default, changeable in settings), with notes in `Videomatic/Videos/`. It never writes to `.obsidian`, and refuses to start if a folder name differs from its own only in capitals.
- Scripts are overwritten at every start and hold the app's address, taken from settings. The Import page is created only if missing.
- Import page: an address field that is not saved, a button, and the Imports with live state and reason. A Failed one has an Add again button. From step 6 it also has Delete, and an Importing one has Abort. It asks for the Access token when the device has none or it is rejected, and keeps it in Obsidian's secret storage. It ends with a plain-text setup reminder.
- Progress box: a script asks the app and writes nothing. It says progress is unknown if the app cannot be reached, and to set the token if there is none. It says why a Video waits. A Failed Video has no note, so it shows only on the Import page and in `list`.
- Buttons and scripts reach the app through Obsidian's `requestUrl`.
- By hand, per device: install Meta Bind and JS Engine, turn on JavaScript, sync all other file types, enter the token (once per Vault), and restart Obsidian after the scripts change. The README says all of this.
- Done when it works on the computer and a Galaxy tablet, synced by Obsidian Sync.

Why: [vault setup](https://github.com/afederici75/Videomatic/issues/15), [vault button](https://github.com/afederici75/Videomatic/issues/20) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/vault-button/prototypes/vault-button)).

### Install, token and settings

- One person per Install.
- The Access token is generated at first start into a file in the config folder, and never logged. Deleting the file and restarting replaces it.
- Whoever holds the token is the one person, named with standard claims. Each row records who made and last changed it, and when.
- Settings are one `appsettings.json` in that folder, created with defaults on first start. Environment variables override it. Among them are `Vault:Path`, `Vault:Folder`, `YtDlp:Path` and how often the automatic check runs.

## How it is built

### Projects and packages

- Projects: `SharedKernel`, `Domain`, `Application`, `Infrastructure`, `Api`, a command line, tests, and Aspire's `AppHost` and `ServiceDefaults`.
- .NET 11, Aspire 17, PostgreSQL 18, EF Core 11 with `Npgsql.EntityFrameworkCore.PostgreSQL`, `MediatR` 12.5.0, FluentValidation, and the `Ardalis.Result` and `Ardalis.Specification` packages.
- Only stable MIT or Apache 2.0 packages. Aspire's PostgreSQL client package is a preview, so health checks and tracing are wired by hand.
- `Domain` and `Application` use only `SharedKernel`'s names for messages, whose interfaces descend from `MediatR`'s.
- Handlers reach data through `IRepository` and `IReadRepository` with specifications. The Entity Framework repository is in `Infrastructure`, and saves as it adds.
- Each command runs in one transaction, which a pipeline behavior commits only if the command succeeds. A Job's command is the exception: its slow work holds no transaction, and the worker saves what it changed together with the Job.
- Each project registers itself with one method, such as `AddApplication`.
- `Spectre.Console` 0.57.2 draws the progress view; `System.CommandLine` reads the commands. `YamlDotNet` reads a note's properties.

### Domain

`Video` and `Job` aggregates, with typed IDs `VideoId` and `JobId`. The Provider's ID is a value object, `ProviderVideoId(Provider, Value)`, printed like `youtube:BaOAjmj1Sdk`. A Job holds its command (class name and data), lane, attempts, delay and progress. Rules on attempts and failing live on `Job`. Submitting a Failed or Deleted Video returns the same record to Importing and raises `VideoSubmittedEvent` again.

Commands from the person: `SubmitVideoCommand`, `DeleteVideoCommand`; those of the check are named in step 6. Sent by the worker: `FetchDetailsCommand`, `DownloadAudioCommand`, `TranscribeVideoCommand`, `FinishDeleteCommand`. Sent when the Vault folder is found missing: `ResubmitForRemovedVaultFolderCommand`.

| Event | What happens next |
|---|---|
| `VideoSubmittedEvent` | queue the details Job |
| `VideoDetailsFetchedEvent` | queue the download Job |
| `AudioDownloadedEvent` | queue the transcription Job |
| `VideoTranscribedEvent` | delete the audio |
| `JobGaveUpEvent` | remove the note and the audio, then mark the Video Failed |
| `VideoDeletingEvent` | queue the delete Job |

The details command creates the note and the transcription command adds the Transcript. The database keeps the Video's ID, Provider's ID, address, state, reason, note location and Jobs, with who made and changed each row; details and Transcript live only in the note.

### Queue and events

- Our own outbox and Job table. No queue library or broker.
- An event handler does no slow work and never sends a command. The worker claims a Job row, rebuilds the command and sends it. The Video and Job are saved in one transaction.
- Outbox rows are written with the state change, delivered right after saving with a check every few seconds, and deleted after 7 days. A handler's changes and "delivered" are saved together.
- A claim is a lease of about 1 minute, renewed while the work runs. The lease token is a concurrency token, and a unique index allows one Running Job per lane.
- The worker marks a Job Failed if its lease expired on the last attempt. The delete Job has no last attempt.
- Keep retrying the save of a finished Job while the database is away.
- The database record exists before anything is made elsewhere, and says Deleting before anything is removed, and Deleted only afterwards ([decision](adr/0004-deletes-finish-by-themselves.md)).
- Repeats are harmless through, in order: state checks, unique keys, and files written under a temporary name then renamed.
- Background work runs in a scope of its own and says who it is, as there is no request to say it. Worker loops catch everything. A Job's last error is cleared on success or when its Video is submitted again.
- Slow work must honour cancellation.
- No HTTP retry or timeout for all clients: remove the global resilience line. Long calls get cancellation and no fixed timeout.

Why: [foundation](https://github.com/afederici75/Videomatic/issues/7), [queue test](https://github.com/afederici75/Videomatic/issues/13) ([prototype](https://github.com/afederici75/Videomatic/tree/prototype/job-queue/prototypes/job-queue)).

### Telemetry

- Pipeline behaviors do it, one for each concern: tracing and logging around commands, with queries logged only for debugging. Event handlers get the same through our own `INotificationPublisher`. Handlers contain no tracing or logging code.
- There are no generic metrics. A step adds the ones it needs, recorded where the number is known, preferably in an event handler.
- Logs and spans carry names, IDs (those typed as IDs in a request or its result), outcome and, for Jobs, the attempt; never message contents. Errors are recorded in full, so Transcript text and the Access token are never put in one.
- One trace per Import, carried on outbox and Job rows. Submitting a Video again starts a new trace.
- Not traced: `GET` requests, queue checks, lease renewals, health checks and database connection opening. Their errors are still logged.
- Information: start and finish. Warning: an attempt that will retry, or a rejected request. Error: a Job gives up, or a crash.
- The dashboard shows the trace, logs filtered by Video ID, the standard web request metrics, the metrics the steps add (such as how long Jobs waited), and health checks for the database and the Vault.

Why: [logging and telemetry](https://github.com/afederici75/Videomatic/issues/10).

## Build steps

Each step is one GitHub issue, built in a fresh session on its own branch, test first, and merged by pull request after the demo is tried. A step is done when its tests pass and its demo works with everything real. In development the app runs directly on the computer; the development tools start the database and dashboard as containers.

| Step | Adds | Demo | Tests cover |
|---|---|---|---|
| 1. Connect | Access token, `login`, `add`, `list`, database, dashboard | A Video is added and listed as Importing; the dashboard shows the trace | token accepted or refused; add, repeat add, non-YouTube address; list |
| 2. Note | background Jobs, video details, the note, progress in `add`, Failed and adding again, waiting for the Vault, a removed Vault folder | A note appears; a Failed Video shows why and can be added again; a Job survives a restart; with the Vault out of reach, `list` says why a Video waits; a removed folder comes back with its notes | attempts, failing, a live video, adding again, restart recovery, Vault out of reach, removed folder; note contents; titles that cannot form code blocks |
| 3. Download | audio download | A progress bar, and the audio file on disk | progress, errors; a failed Import leaves no audio; cancelling stops the download tool |
| 4. Transcript | transcription on the graphics card | The Transcript is in the note and the Video is Ready | the person's text survives; no speech; audio deleted |
| 5. Obsidian | Import page, vault scripts, progress box | A Video is added and watched in Obsidian | the right files land in the Vault |
| 6. Delete and check | `delete`, `check` and the automatic check, notes that are gone, Delete and Abort buttons | Delete removes a note and audio; Abort in Obsidian stops an Import; `check` finds a note removed by hand | Delete in each state; an interrupted Delete finishes after a restart; refused with the Vault out of reach; gone and moved notes; a gone note's Delete removes no note; adding a Deleted Video |
| 7. Everyday use | Compose deploy, setup steps in the README | It runs without development tools, on the computer and the tablet | by hand: containers, graphics card, file access, tablet |

Tests use xUnit, a real PostgreSQL in a throwaway container and real files in a temporary folder. YouTube and transcription are faked, time is faked, and the app and command line are real. Obsidian and dashboard traces are checked by eye. There is no build server. Tests against real YouTube (one short video) or the graphics card (one short clip) run only when asked.

Why: [build steps](https://github.com/afederici75/Videomatic/issues/12), [testing](https://github.com/afederici75/Videomatic/issues/21).

### What each step needs to know

**Step 1**
- Throwaway database containers need `DOCKER_HOST` pointing at the user's Podman socket: set it or document it.
- New Aspire projects target .NET 10 and need retargeting.
- Add a project that runs directly on the computer with `AddDotnetProject`.

**Step 3** ([cancellation test](https://github.com/afederici75/Videomatic/issues/19))
- yt-dlp (2026.11.23 tested) needs a JavaScript runtime. Name it with `--js-runtimes node`; `deno` is not installed. No cookies or PO token plugin are needed at one download at a time, 5 to 10 s apart, with the VPN off ([download test](https://github.com/afederici75/Videomatic/issues/14)).
- The age-restricted video that was allowed had no audio-only format, so `bestaudio[abr<=96]/bestaudio/best` fetched video too (53 MB for 142 s). The fallback should prefer a small format with sound. Not tried.
- How downloads share the pause between videos is open.
- Not tried with the real program: scheduled and still-processing streams, members only, paid, country blocks, and transcribing a file that has video in it.
- Start tools with `ProcessStartInfo.KillOnParentExit`. On cancel, kill the process tree and wait for the exit.
- Use a fresh media folder per attempt, delete it afterwards, and clear left-overs at startup. Reusing one can report success on a corrupted file.

**Step 4** ([Aspire test](https://github.com/afederici75/Videomatic/issues/6))
- Start by proving transcription directly on the computer: NVIDIA's CUDA runtime and cuBLAS libraries are not installed.
- Whisper.net 1.9.1 on CUDA, greedy decoding, `large-v3-turbo`. Dispose the processor with `await using`.
- Check free graphics memory and ask before any real GPU run.

**Step 6**
- Decide what removing only `Videos/` does.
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

**Later slices, in no set order:** playlist syncing (it skips Deleted Videos; whether it adds Failed ones again, and how a person stops a whole playlist's Imports, are open), filters and pages for `list`, summaries, saved media, handling YouTube refusals, HTTPS, a configuration endpoint with an Obsidian setup note, Installs on one machine taking turns, access from outside the local network, trying a phone, tables in Obsidian, and installing on a home server.
