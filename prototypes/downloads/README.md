# Throwaway test: anonymous audio downloads

Question: can openly shared videos be downloaded anonymously, at the pace the
app plans, without refusals? ([ticket](https://github.com/afederici75/Videomatic/issues/14))

    warp-cli disconnect
    python3 run.py list     # collect video IDs from a local playlist settings file
    python3 run.py run      # download; reconnects WARP when it ends
    python3 run.py report

`data/` (video IDs, results, logs) is ignored and stays on the test machine.

## Run of 2026-11-26

Home connection, VPN off, no cookies, no user config. yt-dlp 2026.11.23,
yt-dlp-ejs 0.8.0, Node 22.23.1. Per video: one call for the details, one for
the audio (`bestaudio[abr<=96]`), then 5 to 10 s of pause.

| Measure | Result |
| --- | --- |
| Videos tried | 204 |
| Downloaded in full | 200 |
| Unavailable (private, removed, account closed) | 4 |
| Refusals, 403s, 429s | 0 |
| Warnings on successful downloads | 0 |
| Running time | 65 min |
| Pace | 186 downloads an hour |
| Audio | 74.5 h, 2.2 GB; videos 1.4 to 153 min, median 15 |
| Details call | median 2.9 s, max 13.8 s |
| Audio call | median 8.4 s, max 22.0 s |

No slowdown over the run (median audio call 8.2 s in the first quarter, 8.5 s
in the last).
