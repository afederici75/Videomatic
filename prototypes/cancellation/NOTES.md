# PROTOTYPE: do real downloads and transcriptions stop when asked?

Throwaway. Run on 2026-11-26: .NET 11, Whisper.net 1.9.1 (`large-v3-turbo`, CUDA, greedy), yt-dlp 2026.11.23
with Node 22, rootless Podman 5.8.9, Docker Compose 5.5.1 as the compose provider, RTX 5080 laptop GPU.

## Answer

Yes. Both stop promptly and the next run is normal. Two gaps: the start of a very long transcription cannot be
stopped, and an app killed outside a container leaves its tools running, which can corrupt a download.

## Run

Needs `run/media/long.mp3` (143 min of speech here), `run/media/short.mp3` (its first 90 s),
`run/media8/long.mp3` (the long one four times), the model in `~/.cache/videomatic/whisper`, and
`run/url.env` holding `URL=<an openly shared video>`.

    podman build -t localhost/proto-cancel:latest .
    dotnet build -c Release Probe
    ./guard.sh cancel podman run ...   # GPU; arguments "cancel" or "window"
    ./guard.sh compose ./compose.sh
    ./guard.sh compose-long ./compose-long.sh
    ./host.sh && ./host2.sh            # no GPU

`guard.sh` refuses to start with over 1.5 GB of video memory in use or a virtual machine running, and kills the
containers under 3 GB free. Peak seen: 2.8 GB; back to 80 MiB after every run.

## Transcription

| Moment of the cancel | Time until the work had really stopped |
| --- | --- |
| while ffmpeg decodes | under 0.02 s |
| while segments arrive | under 0.2 s |
| preparing a 15 min recording, before the first segment | up to 0.3 s |
| preparing 60 min | up to 1.6 s |
| preparing 143 min | up to 5.6 s |
| preparing 9.5 h, stopped through Compose | over 10 s: killed, exit 137 |

- The loop throws at once, but the native work carries on; `DisposeAsync` returns when it has stopped.
- The slow stretch is before the first segment and grows with length. That it is the audio preparation is an
  inference from the timing.
- `await using` is required. A plain `using` threw "Cannot dispose while processing" and left about 390 MiB of
  video memory held.
- The next run on the same loaded model gave the same text after each cancel tried, including 40 in quick
  succession and 15 during preparation.

## Download

- Cancelling kills yt-dlp and its children in 0.02 s in the container, 0.1 s on the host. No processes or zombies
  left. A `.part` file stays.
- Running again resumes it; the result was byte for byte the clean download.
- About 15 download runs with the VPN on, none refused.

## Stop through Compose (10 s grace)

| During | Stop took | Exit | Left behind |
| --- | --- | --- | --- |
| decoding | 0.2 s | 0 | nothing |
| preparing 143 min | 6.0 s | 0 | nothing |
| transcribing | 0.4 s | 0 | nothing |
| downloading | 0.2 s | 0 | `.part` |
| preparing 9.5 h | 10.5 s | 137 | the decoded audio, 1.1 GB |

## Kill

- Container: every process goes with it. The decoded audio (274 MB for 143 min) or the `.part` file stays. The next
  decode overwrote the old file; the next download resumed correctly.
- On the host (debugging): yt-dlp and ffmpeg carry on without the app.
- A second download into the same folder, beside a left-over one that was itself resuming, **reported success with
  a corrupted file** of the right duration, which the left-over one then kept growing. Beside a left-over one that
  started fresh, the result happened to be correct.
- `ProcessStartInfo.KillOnParentExit = true` (new in .NET 11) fixed it: yt-dlp and ffmpeg died with the app, and a
  full download with it on finished normally.

## Suggested for the build

1. `await using` for the Whisper processor.
2. Run tools with `KillOnParentExit`, and kill the whole process tree on cancel, then wait for the exit.
3. A fresh media folder for each attempt, deleted afterwards; clear left-overs at startup. This gives up resuming,
   which saves seconds.
4. `stop_grace_period` of 40 s on the app's service, above .NET's 30 s.

## Not tried

The 40 s grace period; fresh folders; whether tools started by yt-dlp itself die with it when the app is killed on
the host; cancelling a model download; the standalone yt-dlp binary; how long the 9.5 h preparation really takes;
Ctrl+C and stop under `aspire run`.
