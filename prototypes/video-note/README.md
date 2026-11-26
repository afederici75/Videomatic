# PROTOTYPE: the video note

Throwaway. Question: [How does a video note look and update during an import?](https://github.com/afederici75/Videomatic/issues/8)

```
node app.mjs            # keeps the last run
node app.mjs --reset    # starts over
node app.mjs --slow=3   # longer stages
```

Then in Obsidian: **Open folder as vault**, pick `prototypes/video-note/vault`, trust it, open **Start here**.

- The app and its progress are fake. Nothing is downloaded.
- Plugins are copied from the everyday vault (read only). Set `PLUGINS_FROM` to use another folder.
- No token and no HTTPS: those are decided already.

## Verdict (2026-11-26)

Design **A**, one note per video, with one change not built here: the write that adds the
transcript also removes the progress box. Details are in the ticket's resolution.
B and C stay here only for reference.
