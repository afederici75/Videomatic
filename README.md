# Videomatic

One person's library of videos and their transcripts, read in Obsidian.
What it does and how it is being built: [the first slice](docs/first-slice.md).

So far the app takes a YouTube address, asks YouTube about the video, writes a Video note with its
details, and lists the video as DetailsFetched. The note's file is still named by the video's ID.

## Needs

- .NET 11 SDK
- The Aspire CLI, 17.0
- Podman, with the user's socket on (`systemctl --user enable --now podman.socket`)
- `yt-dlp` (2026.11.23 tested) on the path, and Node, which it runs YouTube's scripts with (22 tested)

## Name your Vault

The app does not start until it knows your Obsidian vault. In `appsettings.json` (see
[Settings](#settings)), give the full path of the folder that holds `.obsidian`:

```json
"Vault": { "Path": "/home/you/Documents/MyVault", "Folder": "Videomatic" }
```

`Folder` is the one folder the app writes into. If there is no settings file yet, the first start
writes it and then stops, saying what is missing.

## Run it

```
aspire run
```

This starts the database and the dashboard as containers, and the app directly on this computer.
Open the dashboard from the link it prints.

In a second terminal:

```
alias videomatic='dotnet run --project src/Cli --'
export Videomatic__Address=http://localhost:5080
export Videomatic__Token=$(cat ~/.config/videomatic/install/access-token)
videomatic videos submit https://youtu.be/BaOAjmj1Sdk
videomatic videos list
videomatic videos get 1
```

## Settings

The first start writes two files to `~/.config/videomatic/install/`
(set `VIDEOMATIC_CONFIG` to use another folder):

- `appsettings.json`: the settings. Environment variables override it. Under `aspire run`, the
  development tools supply the database connection and the app's address this way. If `yt-dlp` is not
  on the path, name it: `"YtDlp": { "Path": "/full/path/to/yt-dlp" }`.
- `access-token`: the Access token. Delete it and restart the app to replace it.

The command line reads `Videomatic:Address` and `Videomatic:Token` from its configuration: `appsettings.json` next to the program, then user secrets (`dotnet user-secrets set Videomatic:Token ... --project src/Cli`), then environment variables such as `Videomatic__Token`, each overriding the one before. The token is never kept in `appsettings.json`.

## Test it

```
dotnet test
```

The tests start a throwaway PostgreSQL container. They use the user's Podman socket unless
`DOCKER_HOST` points elsewhere.

After changing what the database keeps:

```
dotnet tool restore
dotnet ef migrations add <name> --project src/Infrastructure --output-dir Persistence/Migrations
```
