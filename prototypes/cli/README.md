# PROTOTYPE: the API and CLI

Throwaway. Question: [What do the API and CLI look like for the first slice?](https://github.com/afederici75/Videomatic/issues/11)

```
cat config/access-token                          # the app's token, made at first run
./videomatic login https://videos.example.com
./videomatic add https://youtu.be/BaOAjmj1Sdk
./videomatic add https://youtu.be/fail0000001    # an import that fails
./videomatic list
./videomatic retry <YouTube ID or address>
./videomatic reset                               # forget every video
SPEED=5 ./videomatic add <address>               # five times faster
```

- Nothing is downloaded and there is no server: progress is worked out from the clock.
- Signing in is checked against `config/access-token`; any `https://` address is accepted.

## Endpoints

| Endpoint | Command | Used by the note and Import page |
| --- | --- | --- |
| `POST /videos` | `add` | submit an address; a known video is returned, so repeating is safe |
| `GET /videos` | `list` | list imports |
| `GET /videos?video=<YouTube ID or address>` | `retry` | |
| `GET /videos/{id}` | `add` | one video's state, jobs, progress and error |
| `POST /videos/{id}/retry` | `retry` | retry |

`retry` takes the YouTube ID or address; the app finds the video, so the command line
parses no addresses (the mock still does it itself).

## Verdict (2026-11-26)

Kept as mocked here. A separate `watch` command was dropped: `add` on a known video already shows
its progress. Details are in the ticket's resolution.
