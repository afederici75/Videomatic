# Videomatic

One person's library of videos and their transcripts, read in Obsidian.
What it does and how it is being built: [the first slice](docs/first-slice.md).

So far the app takes a YouTube address, fetches the video's details and writes its note into your
Obsidian vault. Nothing is downloaded or transcribed yet, so a Video with a note stays Importing.

## Needs

- .NET 11 SDK
- The Aspire CLI, 17.0
- Podman, with the user's socket on (`systemctl --user enable --now podman.socket`)
- [yt-dlp](https://github.com/yt-dlp/yt-dlp) 2026.11.23 and Node.js 22, both on the path
- An Obsidian vault, opened in Obsidian at least once

## Run it

Tell the app where your vault is, in `~/.config/videomatic/install/appsettings.json`:

```json
"Vault": {
  "Path": "/home/you/Documents/My vault",
  "Folder": "Videomatic"
}
```

The path is the vault's root, the folder holding `.obsidian`. The app writes only into `Folder`
inside it, and does not start without a vault it can read and write. The first start creates the
settings file; if the app stops because no vault is configured, add the path and start it again.

```
aspire run
```

This starts the database and the dashboard as containers, and the app directly on this computer.
Open the dashboard from the link it prints.

In a second terminal:

```
alias videomatic='dotnet run --project src/Cli --'
cat ~/.config/videomatic/install/access-token
videomatic login http://localhost:5080
videomatic add https://youtu.be/BaOAjmj1Sdk
videomatic list
```

## Settings

The first start writes two files to `~/.config/videomatic/install/`
(set `VIDEOMATIC_CONFIG` to use another folder):

- `appsettings.json`: the settings. Environment variables override it (`Vault__Path` for
  `Vault:Path`). Under `aspire run`, the development tools supply the database connection and the
  app's address this way. `YtDlp:Path` names the yt-dlp program when it is not on the path.
- `access-token`: the Access token. Delete it and restart the app to replace it.

The command line remembers its sign-in in `~/.config/videomatic/cli.json`.

## Test it

```
dotnet test
```

The tests start a throwaway PostgreSQL container. They use the user's Podman socket unless
`DOCKER_HOST` points elsewhere. YouTube is faked. To also ask it about one short video, run
`VIDEOMATIC_REAL_YOUTUBE=1 dotnet test`.

After changing what the database keeps:

```
dotnet tool restore
dotnet ef migrations add <name> --project src/Infrastructure --output-dir Persistence/Migrations
```
