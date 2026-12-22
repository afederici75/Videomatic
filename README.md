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

## Name your Vault and set the token

The app does not start until it knows your Obsidian vault and has an Access token. Both are settings, which
you keep in user secrets, shared by the app, the Worker and the command line (see [Settings](#settings)):

```
dotnet user-secrets set Vault:Path /home/you/Documents/MyVault --id videomatic
dotnet user-secrets set Videomatic:Token "$(openssl rand -base64 32)" --id videomatic
dotnet user-secrets set Media:AudioPath /home/you/audio --id videomatic
```

`Vault:Path` is the full path of the folder that holds `.obsidian`. `Vault:Folder` (`Videomatic` by default) is
the one folder the app writes into. `Media:AudioPath` is a folder that exists, where audio is downloaded until
it is transcribed; in a container, a mounted `/audio`.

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
videomatic videos submit https://youtu.be/BaOAjmj1Sdk
videomatic videos list
videomatic videos get 1
```

## Settings

The app, the Worker and the command line read their settings the way any .NET app does, each source
overriding the one before:

1. `appsettings.json` next to the program. It holds the defaults and never a secret.
2. User secrets, in development. `--id videomatic` is shared by all three programs.
3. Environment variables, with `__` for `:`, such as `Videomatic__Token` or `Vault__Path`. This is how a
   container is set up.

Under `aspire run`, the development tools supply the database connection and the app's address. If `yt-dlp` is
not on the path, name it: `"YtDlp": { "Path": "/full/path/to/yt-dlp" }`.

`Videomatic:Token` is the Access token. The app compares what it is sent with it, and the command line sends it.
`Videomatic:Address` is where the command line finds the app.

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
