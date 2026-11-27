# Import

```meta-bind
INPUT[text(placeholder('Paste a video URL')):memory^url]
```

```meta-bind-button
label: Import
style: primary
actions:
  - type: js
    file: Videomatic/import.js
```

## Imports

```js-engine
const widgets = await engine.importJs('Videomatic/widgets.js');
await widgets.imports({ app, obsidian, engine, container, component });
```

---
Needs the Meta Bind and JS Engine plugins with JavaScript on, and all other file types synced.
