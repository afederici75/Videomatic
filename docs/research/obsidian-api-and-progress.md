# Calling the API from Obsidian and showing live progress

Research for [issue #3](https://github.com/afederici75/Videomatic/issues/3), done 2026-11-26.
The prototype in [issue #8](https://github.com/afederici75/Videomatic/issues/8) decides the design.

## Basis and markings

| Component | Version checked |
| --- | --- |
| Meta Bind | 1.5.1 (installed; [source tag][mb]) |
| JS Engine | 0.4.0 (installed; [source tag][je]) |
| Obsidian desktop | 1.15.1 (installed Flatpak, Electron 43) |
| Obsidian typings and docs | [API typings][api], [developer docs][dev], [help][help] at the commits linked |

- **Documented**: official documentation says it.
- **Source**: read in plugin source, API typings or the installed app bundle. No code was run.
- **TEST**: not established. Needs a hands-on check; see the [list](#hands-on-tests-for-issue-8).

The Meta Bind and JS Engine documentation repositories were last changed in 2025, before these releases. Where they and the source differ, the source is reported.

## Short answer

1. Meta Bind has **no HTTP action**. A button calls the API by running JavaScript (`inlineJS` or `js`) through JS Engine, using Obsidian's `requestUrl`.
2. A user's token can stay out of notes in Obsidian's `SecretStorage`. Any script or plugin in the vault can read it.
3. Fields bound to properties update from Obsidian's metadata cache, which re-reads files changed by other programs. Meta Bind's documentation promises refresh on property changes but says nothing about another program rewriting the file.
4. If a note the server writes also has a Meta Bind control bound to its properties, **the plugin can overwrite newer server values with cached ones**.
5. A `js-engine` block can poll the API and draw progress without touching the file. Meta Bind is then optional for the display.
6. Obsidian's table views (Bases) show only what is in files and their properties. They cannot show polled values.

## Options compared

### Sending a command

| Way | HTTP | Input | Credential | Notes |
| --- | --- | --- | --- | --- |
| Button, `inlineJS` | `requestUrl` | memory field or prompt | `SecretStorage` | Code is copied into every note that has the button |
| Button, `js` (vault `.js` file) | `requestUrl` | same, plus `args` | same | One copy of the code. `.js` files are not synced by default |
| `js-engine` block with its own HTML button | `requestUrl` or `fetch` | own `<input>` | same | No Meta Bind needed; runs when the note renders |
| `open` or `command` action | none | none | none | Opens a link or runs an existing command. A command of our own would need a plugin |
| Our own Obsidian plugin | `requestUrl` or `fetch` | any | settings tab | Not part of this ticket's two plugins; we would have to build and distribute it |

### Showing live status

| | A. Server rewrites properties | B. Script polls, draws its own HTML | C. Script polls, writes Meta Bind `memory^` | D. Script receives a push stream |
| --- | --- | --- | --- | --- |
| File writes during import | every update | none | none | none |
| Duplicates database data in the vault | yes | no | no | no |
| Works with only the note open, API unreachable | shows last written value | can say "unreachable" | can say "unreachable" | can say "unreachable" |
| Reaches a phone through Obsidian Sync | yes, if Obsidian runs on this machine | no; phone must reach the API | no; same | no; same |
| Visible in Bases tables | yes | no | no | no |
| Needs JS in the vault | no (plain `INPUT`/`VIEW`) | yes | yes | yes |
| Needs CORS on the API | no | no with `requestUrl` | no with `requestUrl` | yes for `fetch` or `EventSource` |
| Main risk | overwrites, Sync churn, stale value after a crash | block lifecycle | same, plus editable bar | headers, reconnects, mobile |

### Keeping the token

| Place | Leaves the device with the vault | Survives restart | Readable by vault scripts |
| --- | --- | --- | --- |
| `app.secretStorage` | no (TEST) | yes | yes |
| `app.saveLocalStorage` | no (TEST) | yes | yes |
| Meta Bind `memory^` | no | no | yes |
| Note, property, vault file, plugin `data.json` | yes, or can | yes | yes |

## 1. Sending a command from a button

### What the button can do

Meta Bind 1.5.1 has 14 action types: `command`, `js`, `open`, `input`, `sleep`, `templaterCreateNote`, `runTemplaterFile`, `updateMetadata`, `createNote`, `replaceInNote`, `regexpReplaceInNote`, `replaceSelf`, `insertIntoNote`, `inlineJS` ([source][mb-buttonconfig]). None makes an HTTP request.

`inlineJS` and `js` need JS Engine installed and "Enable JavaScript" switched on in Meta Bind ([documented][mbd-inline]). That setting defaults to off ([source][mb-settings]); it is on in the target vault. The script gets `app`, `engine`, `component`, `context`, `obsidian` and `container` (undefined for a button) ([source][je-globals]), plus `context.args`, `context.buttonConfig` and `context.buttonContext` ([documented][mbd-js]).

### Input such as a pasted URL

A text field bound to `memory^` keeps the value out of the file; it is lost on restart or after nothing has used it for a while ([documented][mbd-bind]). The script reads it with the [Meta Bind API][mb-api]. `engine.prompt.text(...)` is the alternative when no field is wanted ([source][je-prompt]).

### The request

[`requestUrl`][api-requesturl] takes `url`, `method`, `contentType`, `body`, `headers` and `throw`, and works "without any CORS restrictions". `throw` defaults to true for status 400 and above; set it to false to handle 401 yourself. The typings offer **no timeout, cancellation or streaming**. In the installed desktop app the request is made by Electron's main process and the reply is delivered only once the whole body has arrived (source: installed bundle).

Sketch (untested):

````markdown
```meta-bind
INPUT[text(placeholder('Paste a video URL')):memory^url]
```

```meta-bind-button
label: Import
style: primary
actions:
  - type: inlineJS
    code: |
      const mb = engine.getPlugin('obsidian-meta-bind-plugin').api;
      const url = String(mb.getMetadata(mb.parseBindTarget('memory^url', context.file.path)) ?? '').trim();
      const token = app.secretStorage.getSecret('videomatic-token');
      if (!url || !token) {
        new obsidian.Notice(url ? 'No token on this device' : 'Paste a URL first');
        return;
      }
      const request = obsidian.requestUrl({
        url: 'http://localhost:5080/imports',   // placeholder address
        method: 'POST',
        contentType: 'application/json',
        headers: { Authorization: `Bearer ${token}` },
        body: JSON.stringify({ url }),
        throw: false,
      });
      const timeout = new Promise((_, reject) =>
        window.setTimeout(() => reject(new Error('timed out')), 10000));
      try {
        const res = await Promise.race([request, timeout]);
        new obsidian.Notice(res.status < 300 ? 'Import queued' : `API answered ${res.status}`);
      } catch (e) {
        new obsidian.Notice(`API not reachable: ${e.message}`);
      }
```
````

Behaviour to design around:

- **Errors are quiet.** JS Engine catches script errors and turns them into its own message instead of rethrowing ([source][je-run]), so Meta Bind's "error while running button action" notice does not appear. Catch errors in the script and show a `Notice`.
- **Double clicks.** The button is disabled until its actions finish ([source][mb-buttonui]). A request that never answers keeps it disabled, hence the race above.
- **A timeout does not cancel.** The server may still accept the request, so a retry should not create a second job (an idempotency key, or de-duplication by URL).
- **Do not start long-lived work in a button.** The component handed to a button script is unloaded as soon as the script returns ([source][mb-jsrun]). Polling belongs in a code block.
- **Where the code lives.** A `js` action runs a vault `.js` file, so generated notes carry only a reference. Obsidian Sync syncs images, audio, video and PDFs by default; other file types need "Sync all other types" ([documented][help-sync]). Meta Bind also has button templates stored in its plugin settings ([documented][mbd-buttons]).

## 2. A credential per user, outside the synced note

[`SecretStorage`][api-secret] (Obsidian 1.11.4 and later) has `setSecret(id, value)`, `getSecret(id)` and `listSecrets()`; ids are lowercase letters, digits and dashes. The [developer guide][dev-secret] says values are kept in local storage keyed to the vault, not in plugin `data.json`, and are meant to be shared between plugins. Since [1.11.5][log-1115] they are encrypted on disk with the operating system's store; on Linux that needs KWallet or libsecret. The installed Flatpak is permitted to talk to both (TEST that it does).

Setup needs no plugin of ours: the user adds the secret in the [Keychain settings section][log-1114] (TEST that a secret can be added there by hand), or presses a button:

```js
const token = await engine.prompt.text({ title: 'Videomatic token', content: 'Paste your personal token' });
if (token) app.secretStorage.setSecret('videomatic-token', token.trim());
```

The prompt shows the typed text in clear ([source][je-inputmodal]). [`saveLocalStorage`][api-local] is an unencrypted alternative, also per vault.

- No official page states that secrets never sync. Local storage implies each device needs its own setup (TEST).
- **This is not isolation.** Every `js-engine` block runs when its note renders ([source][je-main]), and any script can read any secret. In a vault shared between users, whoever can edit a note can take the token of whoever opens it. A dedicated plugin would not stop other scripts from reading the same store.
- **The note writer is part of this.** Titles, descriptions and transcripts come from outside. If the API copies them into notes unescaped, a fenced `js-engine` or `meta-bind-button` block in that text could become live code.

## 3. Fields bound to note properties

### What exists

- `INPUT[progressBar(minValue(0), maxValue(100)):videomatic_progress]`, in a code block only ([documented][mbd-progress], [source][mb-fieldconfig]).
- View fields `math`, `text`, `link`, `image` ([source][mb-viewtypes]). There is no progress-bar view field.
- The progress bar is an **input**: click, drag and arrow keys change the value and write it back ([source][mb-progressui]). No read-only argument exists. Fields write only on interaction ([documented][mbd-inputs]).
- A read-only bar is possible with a JS view field, which writes nothing without a `save to` line ([documented][mbd-views]). It needs JavaScript enabled. Sketch (TEST):

````markdown
```meta-bind-js-view
{videomatic_progress} as pct
---
const bar = document.createElement('progress');
bar.max = 100;
bar.value = context.bound.pct ?? 0;
return bar;
```
````

### Do they refresh when another program rewrites the file?

- Meta Bind documentation: view fields "update as soon as the value of the frontmatter fields change" ([documented][mbd-views]), and input fields follow frontmatter changes ([documented][mbd-inputs]). **No statement about another program writing the file** was found.
- Meta Bind source: it listens to `metadataCache.on('changed')` and pushes the new frontmatter to every bound field ([source][mb-obssource]). That event fires whenever Obsidian has re-indexed a file ([typings][api-changed]).
- Obsidian help: it "automatically refreshes your vault to keep up with any external changes" ([documented][help-storage]).

So it should work, with no polling on Meta Bind's side. Latency, and writes coming from a container into a mounted vault, are TEST.

### Overwrite hazard

From [the metadata manager][mb-manager] and [the Obsidian source adapter][mb-obssource]:

1. After a Meta Bind field or button writes any property of a note, external updates for that note are **discarded**, not queued, for 5 cycles of 200 ms (about 1 s).
2. When Meta Bind saves, it copies **its whole cached frontmatter** over the file's (`Object.assign` inside [`processFrontMatter`][api-pfm]).

A server write that lands in that second, or between the file changing and Obsidian re-indexing it, can be reverted by the next save. If the discarded update was the last one ("done"), the field stays stale until another change. Reproduce in the prototype (TEST). The simple rule: **in a note the server writes, bind no Meta Bind control to a property**; use `memory^` for controls.

Other effects to test:

- Meta Bind unloads a note's fields on a vault `delete` event and on `rename` ([source][mb-obsmb]). If the server saves by writing a temporary file and renaming it, check what events Obsidian raises.
- A half-written file may parse as empty frontmatter, which would blank the fields for a moment.
- The installed app has a notice "has been modified externally, merging changes automatically"; check when it appears while the note is being edited.

## 4. A script that polls, without writing the file

A `js-engine` block runs when rendered; its `component` is the block's render child ([source][je-mdrc]), so cleanup registered on it runs when the block unloads. `context.metadata` is a snapshot taken at that moment. The note needs only a stable identifier, which cannot drift.

Sketch (untested):

````markdown
```js-engine
const id = context.metadata?.frontmatter?.videomatic_id;
const text = container.createDiv({ text: 'Connecting' });
const bar = container.createEl('progress');
bar.max = 100;

let timer, stopped = false;
component.register(() => { stopped = true; window.clearTimeout(timer); });

async function tick() {
  let delay = 2000;
  try {
    const token = app.secretStorage.getSecret('videomatic-token');
    const res = await obsidian.requestUrl({
      url: `http://localhost:5080/jobs/${encodeURIComponent(id)}`,   // placeholder
      headers: { Authorization: `Bearer ${token}` },
      throw: false,
    });
    if (stopped) return;
    if (res.status === 200) {
      const job = res.json;                       // assumed shape
      bar.value = job.percent;
      text.setText(`${job.state}: ${job.step} ${job.percent}%`);
      if (job.finished) return;
    } else {
      text.setText(`API answered ${res.status}`);
      delay = 10000;
    }
  } catch {
    if (stopped) return;
    text.setText('API not reachable');
    delay = 10000;
  }
  timer = window.setTimeout(tick, delay);
}
tick();
```
````

A chain of `setTimeout` calls avoids overlapping requests. A hung request stalls the chain unless raced against a timeout as in section 1. The block returns nothing because it draws into `container` ([documented][jed-usage]).

**Meta Bind variant.** Replace the DOM updates with `mb.setMetadata(mb.parseBindTarget('memory^pct', context.file.path), job.percent)` and show `INPUT[progressBar:memory^pct]` or `VIEW[{memory^pct}]`. Memory is never saved ([source][mb-sources]). The bar is still draggable; the next poll puts it back.

**Sharing one poller.** Several open notes or panes mean several pollers. A single shared one is not offered by JS Engine's startup scripts as they stand: their component is unloaded when the script returns ([source][je-simple]), so lifetime would be ours to manage.

**Background windows.** Obsidian [1.15.1][log-1151] states that `setTimeout` and `setInterval` now run on time in minimized and hidden windows.

### Push instead of polling

ASP.NET Core can [stream server-sent events][ms-sse]. On the Obsidian side:

- `requestUrl` returns only a complete response, so it cannot read a stream.
- `EventSource` has [no way to set headers][mdn-es]; the browser `WebSocket` constructor takes [only a URL and protocols][ws-spec]. The token would go in the URL, a cookie or the first message.
- A streaming `fetch` can send the header but is subject to CORS. The desktop app is served from `app://obsidian.md` (source: installed bundle). The mobile origin is TEST; the mobile framework's [defaults][cap] are `capacitor://localhost` (iOS) and `https://localhost` (Android).

Polling every second or two is enough to test the idea. Push is worth it only if polling proves too slow or costly.

## 5. Behaviour in the four conditions

| Condition | Properties in the file | Polling or push |
| --- | --- | --- |
| Frequent writes | Each change is re-indexed and pushed to fields; Meta Bind has no throttle on incoming changes (source). Widens the overwrite window. Editor merge behaviour is TEST. [File recovery][help-recovery] snapshots are at least 5 minutes apart | No file activity. Load is on the API: one request per open block per interval |
| Obsidian Sync | Changed notes are uploaded and recorded in [version history][help-history], which [counts toward storage][help-limits]. Markdown conflicts are [merged automatically by default][help-conflict], which can duplicate text. Upload rate for rapid writes is TEST | Nothing to sync. Code blocks sync with the note; community plugins and their settings only if [enabled in sync settings][help-sync] |
| Phone | Both plugins declare mobile support (manifests). Files sync [only while Obsidian is running][help-faq], so server writes reach a phone only if Obsidian on this machine (or [headless sync][help-headless]) uploads them | `localhost` would mean the phone. The API needs an address the phone can reach, and each device its own token. Plain HTTP on iOS and Android is TEST |
| API unreachable | Fields keep the last written value with no warning; after a crash a note can sit at 40%. A server-written timestamp would expose this, at the cost of more writes | The script knows and can say so, then retry slowly. Values are blank after reopening the note |

A refused connection should reject the request quickly; a silent one has no built-in timeout (see section 1).

## 6. What Obsidian's own table views can show

**Bases** (core plugin, enabled in the vault):

- Rows are files; columns are note properties, file properties and formulas. "All the data in Obsidian Bases is stored in your local Markdown files and their properties" ([documented][help-bases]). It can be [embedded in a note][help-embed] with a `base` block.
- It can therefore show option A's values and cannot show anything held in `memory^` or fetched by a script.
- [Formulas][help-functions] include `repeat()` for a text bar and `html()`. Example (TEST): `"█".repeat((videomatic_progress / 10).round())`. Whether `html()` can draw a `<progress>` element is TEST.
- The help notes that `file.properties` and `file.backlinks` [do not refresh automatically][help-bsyntax]. Live refresh of an ordinary property column after an external write is not stated (TEST).
- A custom view type needs a plugin ([`registerBasesView`][api-bases]).

**Markdown tables** can hold inline `VIEW[...]` fields. The progress bar is block-only unless Meta Bind's "ignore code block restrictions" setting is on ([source][mb-fieldconfig], [source][mb-factory]). A `js-engine` block can build a whole table from API data.

## What the evidence favours

This is input for issue #8, not a decision.

- **Command:** a button running one shared `.js` file (or short `inlineJS`), `requestUrl`, token in `SecretStorage`, URL in a `memory^` field.
- **Live progress:** a polling `js-engine` block (B), keyed by an id property. It matches the wish not to copy database data into properties.
- **Tables:** if Bases must list jobs, write a few coarse properties only on state changes (queued, running, done, failed). That is deliberate duplication and can be stale if a write is lost; percentages stay out of the file.
- **Open trade-off:** B shows nothing on a device that cannot reach the API.

## Hands-on tests for issue 8

1. Button `POST` and polling `GET` against the containerised API on this machine, with the Flatpak app.
2. Secret survives restart, is not carried to a second device by Sync, and uses the system keyring.
3. Property fields after an external write from the container: latency; in-place write versus rename; note open in editing and reading view.
4. The overwrite hazard: bound control used while the server writes.
5. Polling block: stops on note close; behaviour when scrolled out of view, when the note body or properties are rewritten, when the cursor enters the block, and with two panes.
6. API stopped, slow and hung: what the user sees; recovery without reopening the note.
7. Phone: plugins load, `requestUrl` over plain HTTP to the machine's address, keyboard and paste.
8. If push is wanted: `fetch` streaming from the app origin with CORS (including a custom-scheme origin in ASP.NET Core), plain HTTP to a non-localhost address, and any local-network permission block.
9. Bases: refresh after external writes; text and HTML bar formulas.
10. Escaping outside text so it cannot create executable blocks.

## Limits of this research

- Nothing was executed. Source findings, the overwrite hazard in particular, are readings of the code.
- Installed-bundle findings apply to desktop 1.15.1 and are not a public API.
- No mobile device was examined.

[mb]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/tree/8784bf7b52353b867de99840b751d9b5f5a40d78
[mb-buttonconfig]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/config/ButtonConfig.ts#L22
[mb-settings]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/Settings.ts#L112
[mb-jsrun]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/obsidian/src/ObsInternalAPI.ts#L85
[mb-buttonui]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/utils/components/ButtonComponent.svelte#L34
[mb-api]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/api/API.ts#L630
[mb-manager]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/metadata/MetadataManager.ts
[mb-sources]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/metadata/InternalMetadataSources.ts
[mb-obssource]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/obsidian/src/ObsMetadataSource.ts
[mb-obsmb]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/obsidian/src/ObsMB.ts#L118
[mb-progressui]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/fields/inputFields/fields/ProgressBar/ProgressBarComponent.svelte
[mb-fieldconfig]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/config/FieldConfigs.ts#L149
[mb-viewtypes]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/config/FieldConfigs.ts#L518
[mb-factory]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin/blob/8784bf7b52353b867de99840b751d9b5f5a40d78/packages/core/src/fields/inputFields/InputFieldFactory.ts#L120
[mbd-buttons]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/guides/buttons.md
[mbd-inline]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/reference/buttonActions/inlineJS.mdx
[mbd-js]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/reference/buttonActions/runJavaScript.mdx
[mbd-bind]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/guides/bindTargets.md
[mbd-inputs]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/guides/inputFields.md
[mbd-views]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/guides/viewFields.mdx
[mbd-progress]: https://github.com/mProjectsCode/obsidian-meta-bind-plugin-docs/blob/ffed3a4af091ded029de6bcf16de027df55a9aa3/src/content/docs/reference/inputFields/progressbar.mdx
[je]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/tree/da0269e64ca7a32da28d85771e16f6f9d90219bb
[je-globals]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/api/Internal.ts#L271
[je-simple]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/api/Internal.ts#L117
[je-run]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/engine/JsExecution.ts#L253
[je-mdrc]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/JsMDRC.ts
[je-main]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/main.ts#L41
[je-prompt]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/api/PromptAPI.ts
[je-inputmodal]: https://github.com/mProjectsCode/obsidian-js-engine-plugin/blob/da0269e64ca7a32da28d85771e16f6f9d90219bb/packages/jsEngine/src/api/prompts/InputModalComponent.svelte
[jed-usage]: https://github.com/mProjectsCode/obsidian-js-engine-plugin-docs/blob/1f8e7602b8c04dff4369f1a92cd8308dc873e672/src/content/docs/guides/usage.md
[api]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts
[api-requesturl]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts#L7847
[api-secret]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts#L8144
[api-local]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts#L1406
[api-pfm]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts#L4456
[api-changed]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts#L6521
[api-bases]: https://github.com/obsidianmd/obsidian-api/blob/737629a51f6b4d30f8336fa3d38f3df006e322d4/obsidian.d.ts#L7289
[dev]: https://github.com/obsidianmd/obsidian-developer-docs/tree/da382ee87130bc0aba10f6309ebc0f67a4ed4da0/en
[dev-secret]: https://github.com/obsidianmd/obsidian-developer-docs/blob/da382ee87130bc0aba10f6309ebc0f67a4ed4da0/en/Plugins/Guides/Store%20secrets.md
[help]: https://github.com/obsidianmd/obsidian-help/tree/1a4e17ca0127317143947ca608d2774a48b927e3/en
[help-storage]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Files%20and%20folders/How%20Obsidian%20stores%20data.md
[help-sync]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Obsidian%20Sync/Sync%20settings%20and%20selective%20syncing.md
[help-conflict]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Obsidian%20Sync/Troubleshoot%20Obsidian%20Sync.md
[help-history]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Obsidian%20Sync/Version%20history.md
[help-limits]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Obsidian%20Sync/Plans%20and%20storage%20limits.md
[help-faq]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Obsidian%20Sync/Frequently%20asked%20questions.md
[help-headless]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Obsidian%20Sync/Headless%20Sync.md
[help-recovery]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Plugins/File%20recovery.md
[help-bases]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Bases/Introduction%20to%20Bases.md
[help-embed]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Bases/Create%20a%20base.md
[help-functions]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Bases/Functions.md
[help-bsyntax]: https://github.com/obsidianmd/obsidian-help/blob/1a4e17ca0127317143947ca608d2774a48b927e3/en/Bases/Bases%20syntax.md
[log-1114]: https://obsidian.md/changelog/2026-01-12-desktop-v1.11.4/
[log-1115]: https://obsidian.md/changelog/2026-01-20-desktop-v1.11.5/
[log-1151]: https://obsidian.md/changelog/2026-11-03-desktop-v1.15.1/
[ms-sse]: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses?view=aspnetcore-10.0#server-sent-events-sse
[mdn-es]: https://developer.mozilla.org/en-US/docs/Web/API/EventSource/EventSource
[ws-spec]: https://websockets.spec.whatwg.org/
[cap]: https://capacitorjs.com/docs/config
