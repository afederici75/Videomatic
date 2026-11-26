// PROTOTYPE, wipe me. A fake Videomatic app for deciding how a video note looks and updates.
// It builds a test vault, serves a fake API on localhost and pretends to import videos.
//   node app.mjs            keep the vault and jobs from the last run
//   node app.mjs --reset    start over
//   --slow=3                make every stage three times longer
import fs from 'node:fs';
import http from 'node:http';
import os from 'node:os';
import path from 'node:path';

const here = import.meta.dirname;
const vault = path.join(here, 'vault');
const stateFile = path.join(here, 'state.json');
const pluginsFrom = process.env.PLUGINS_FROM ?? path.join(os.homedir(), 'Documents/PRAXIS/.obsidian/plugins');
const port = Number(process.env.PORT ?? 5099);
const slow = Number(process.argv.find(a => a.startsWith('--slow='))?.slice(7) ?? 1);

const folders = { A: 'A - Quiet note', B: 'B - File is the record', C: 'C - Two files' };
const stages = { queued: 5, details: 0, downloading: 20, transcribing: 40 }; // seconds
const titles = [
  'How Tides Really Work', 'A Short History of the Metric System', 'Sourdough Without the Myths',
  'Why Bridges Hum', 'The Map Projection Problem', 'Repairing a Mechanical Keyboard',
  'Orbital Mechanics in Plain Words', 'What Makes Soil Alive',
];

if (process.argv.includes('--reset')) {
  for (const target of [...Object.values(folders), 'Start here.md', 'videomatic']) {
    fs.rmSync(path.join(vault, target), { recursive: true, force: true });
  }
  fs.rmSync(stateFile, { force: true });
}

// ---------- files ----------

const full = relative => path.join(vault, relative);
const read = relative => (fs.existsSync(full(relative)) ? fs.readFileSync(full(relative), 'utf8') : null);

function write(relative, text, job) {
  const target = full(relative);
  fs.mkdirSync(path.dirname(target), { recursive: true });
  const temporary = path.join(path.dirname(target), `.${path.basename(target)}.tmp`);
  fs.writeFileSync(temporary, text);
  fs.renameSync(temporary, target);
  if (job) {
    job.writes += 1;
    log(`${job.variant} ${job.id}: write #${job.writes} ${path.basename(relative)} (${job.status} ${job.progress}%)`);
  }
}

const log = line => console.log(`${new Date().toLocaleTimeString()}  ${line}`);

const yaml = value => (typeof value === 'number' ? String(value) : JSON.stringify(value));

function frontMatter(properties) {
  const lines = Object.entries(properties)
    .filter(([, value]) => value !== null && value !== undefined)
    .map(([key, value]) => (Array.isArray(value)
      ? `${key}:\n${value.map(item => `  - ${yaml(item)}`).join('\n')}`
      : `${key}: ${yaml(value)}`));
  return `---\n${lines.join('\n')}\n---\n`;
}

/** Changes only the named properties; anything the user added stays. A null value removes one. */
function setProperties(text, properties) {
  const match = text.match(/^---\n([\s\S]*?)\n---\n/);
  const lines = match ? match[1].split('\n') : [];
  for (const [key, value] of Object.entries(properties)) {
    const start = lines.findIndex(line => line.startsWith(`${key}:`));
    let length = 0;
    if (start >= 0) {
      length = 1;
      while (/^\s+/.test(lines[start + length] ?? '')) length += 1;
    }
    const replacement = value === null ? [] : [`${key}: ${yaml(value)}`];
    lines.splice(start >= 0 ? start : lines.length, length, ...replacement);
  }
  return `---\n${lines.join('\n')}\n---\n${match ? text.slice(match[0].length) : text}`;
}

// ---------- note content ----------

const facts = job => ({
  videomatic_id: job.id,
  title: job.title,
  url: job.url,
  channel: job.channel,
  uploaded: job.uploaded,
  duration: job.duration,
});

const transcript = job => [
  ['0:00', 0, 'Welcome. Today we take one idea that sounds simple and look at why it is not. By the end you should be able to explain it to someone else.'],
  ['1:12', 72, 'The usual explanation leaves out the most interesting part. It is not wrong, but it stops one step too early, and that step changes the picture.'],
  ['4:38', 278, 'Here is the experiment you can try at home. All you need is a bowl of water, a ruler and about ten minutes of patience.'],
  ['9:05', 545, 'So what should you take away? Measure first, then explain. Most of the confusion comes from doing it the other way around.'],
].map(([label, seconds, text]) => `[${label}](${job.url}&t=${seconds}s) ${text}`).join('\n\n');

const panel = (job, style) => `\`\`\`js-engine
const widgets = await engine.importJs('videomatic/widgets.js');
widgets.panel({ app, obsidian, container, component, id: '${job.id}', style: '${style}' });
\`\`\``;

const retryButton = variant => `\`\`\`meta-bind-button
label: Retry
style: primary
actions:
  - type: js
    file: videomatic/import.js
    args:
      variant: ${variant}
      retry: true
\`\`\``;

const myNotes = '## My notes\n\n';
const pending = '_The transcript will appear here._';

function statusRegion(job) {
  const filled = Math.round(job.progress / 5);
  const bar = `\`${'█'.repeat(filled)}${'░'.repeat(20 - filled)}\``;
  const time = new Date().toLocaleTimeString();
  const body = {
    queued: '> [!info] Queued\n> Waiting for its turn.',
    details: '> [!info] Reading the video details',
    downloading: `> [!info] Downloading · ${job.progress}%\n> ${bar}\n> Updated ${time}`,
    transcribing: `> [!info] Transcribing · ${job.progress}%\n> ${bar}\n> Updated ${time}`,
    ready: `> [!success] Ready · ${time}`,
    failed: `> [!failure] Failed after 3 attempts\n> ${job.error}\n\n${retryButton('B')}`,
  }[job.status];
  return `%% videomatic:start %%\n${body}\n%% videomatic:end %%`;
}

/** What each design writes to the vault whenever its job changes. */
const designs = {
  // A: written when the details are known, then once more with the transcript.
  A(job, changed) {
    if (!job.title) return;
    if (!job.note) {
      job.note = `${folders.A}/Videos/${job.title}.md`;
      write(job.note, `${frontMatter({ ...facts(job), tags: ['youtube'] })}
# ${job.title}

${panel(job, 'full')}

${myNotes}
## Transcript

${pending}
`, job);
    }
    if (changed && job.status === 'ready') appendTranscript(job);
  },

  // B: written at submit, renamed once the title is known, rewritten on every state and 10% step.
  B(job, changed) {
    if (!job.note) {
      job.note = `${folders.B}/Videos/${job.id}.md`;
      write(job.note, `${frontMatter({ videomatic_id: job.id, url: job.url, status: job.status, progress: 0, tags: ['youtube'] })}
# ${job.id}

${statusRegion(job)}

${myNotes}
## Transcript

${pending}
`, job);
      return;
    }
    const step = Math.floor(job.progress / 10);
    if (!changed && step === job.writtenStep) return;
    job.writtenStep = step;
    let text = read(job.note);
    if (text === null) return log(`B ${job.id}: note was moved or deleted, not recreated`);
    if (job.title && job.note.endsWith(`/${job.id}.md`)) {
      const renamed = `${folders.B}/Videos/${job.title}.md`;
      fs.renameSync(full(job.note), full(renamed));
      job.note = renamed;
      text = text.replace(`# ${job.id}\n`, () => `# ${job.title}\n`);
      text = setProperties(text, facts(job));
    }
    text = setProperties(text, {
      status: job.status,
      progress: job.progress,
      error: job.error,
      updated: new Date().toISOString().slice(0, 19),
    });
    text = text.replace(/%% videomatic:start %%[\s\S]*?%% videomatic:end %%/, () => statusRegion(job));
    write(job.note, text, job);
    if (changed && job.status === 'ready') appendTranscript(job);
  },

  // C: the note is written once, then only `status` changes. The transcript is its own file.
  C(job, changed) {
    if (!job.title) return;
    if (!job.note) {
      job.note = `${folders.C}/Videos/${job.title}.md`;
      write(job.note, `${frontMatter({ ...facts(job), status: job.status, tags: ['youtube'] })}
# ${job.title}

${panel(job, 'compact')}

${myNotes}`, job);
    }
    if (!changed) return;
    let text = read(job.note);
    if (text === null) return log(`C ${job.id}: note was moved or deleted, not recreated`);
    text = setProperties(text, { status: job.status });
    if (job.status === 'ready') {
      const file = `${folders.C}/Transcripts/${job.title} transcript.md`;
      if (read(file) === null) {
        write(file, `${frontMatter({ videomatic_id: job.id, tags: ['transcript'] })}\n${transcript(job)}\n`, job);
      }
      if (!text.includes('## Transcript')) {
        text = `${text.trimEnd()}\n\n## Transcript\n\n![[${file.slice(0, -3)}]]\n`;
      }
    }
    write(job.note, text, job);
  },
};

/** A transcript is written once. An existing one, with its highlights, is never replaced. */
function appendTranscript(job) {
  const text = read(job.note);
  if (text === null || !text.includes(pending)) return;
  write(job.note, text.replace(pending, () => transcript(job)), job);
}

// ---------- fake jobs ----------

let jobs = fs.existsSync(stateFile) ? JSON.parse(fs.readFileSync(stateFile, 'utf8')) : null;

function newJob(variant, url, id) {
  return { id, variant, url, status: 'queued', progress: 0, seconds: 0, error: null, title: null, note: null, writes: 0, frozen: false };
}

function addDetails(job) {
  const used = Object.values(jobs).filter(other => other.variant === job.variant && other.title).length;
  const title = titles[used % titles.length];
  job.title = used < titles.length ? title : `${title} ${used + 1}`;
  Object.assign(job, { channel: 'Kitchen Table Science', uploaded: '2026-10-14', duration: '12:04' });
}

function advance(job) {
  if (job.frozen || job.status === 'ready' || job.status === 'failed') return;
  const before = job.status;
  job.seconds += 1;
  const length = stages[job.status] * slow;
  job.progress = ['downloading', 'transcribing'].includes(job.status)
    ? Math.min(100, Math.round((100 * job.seconds) / length)) : 0;
  if (job.status === 'downloading' && job.url.includes('fail') && !job.retried && job.progress >= 40) {
    job.status = 'failed';
    job.error = 'The download stopped: the server refused the request.';
  } else if (job.seconds >= length) {
    job.status = { queued: 'details', details: 'downloading', downloading: 'transcribing', transcribing: 'ready' }[job.status];
    if (job.status === 'downloading') addDetails(job);
    job.seconds = 0;
    job.progress = job.status === 'ready' ? 100 : 0;
  }
  designs[job.variant](job, before !== job.status);
  if (before !== job.status && job.status === 'ready') log(`${job.variant} ${job.id}: READY after ${job.writes} file writes`);
}

const save = () => fs.writeFileSync(stateFile, JSON.stringify(jobs, null, 1));

/** One example per state, frozen so it can be looked at for as long as needed. */
function seed() {
  jobs = {};
  for (const variant of Object.keys(folders)) {
    for (const state of ['queued', 'transcribing', 'ready', 'failed']) {
      if (state === 'queued' && variant !== 'B') continue; // A and C have no note before the details
      const id = `${variant.toLowerCase()}-${state}`;
      const job = { ...newJob(variant, `https://www.youtube.com/watch?v=${id}`, id), frozen: true };
      jobs[id] = job;
      designs[variant](job, true);
      if (state === 'queued') continue;
      addDetails(job);
      Object.assign(job, { status: 'downloading', progress: 0 });
      designs[variant](job, true);
      Object.assign(job, {
        status: state,
        progress: { transcribing: 43, ready: 100, failed: 40 }[state],
        error: state === 'failed' ? 'The download stopped: the server refused the request.' : null,
      });
      designs[variant](job, true);
      if (state === 'ready') addUserText(job);
    }
  }
}

function addUserText(job) {
  const file = job.variant === 'C' ? `${folders.C}/Transcripts/${job.title} transcript.md` : job.note;
  write(file, read(file).replace('It is not wrong, but it stops one step too early', '==It is not wrong, but it stops one step too early=='));
  write(job.note, read(job.note).replace(myNotes, `${myNotes}- Compare with what I read last week.\n- Try the bowl experiment.\n\n`));
}

// ---------- vault ----------

function setUpVault() {
  const config = path.join(vault, '.obsidian');
  fs.mkdirSync(path.join(config, 'plugins'), { recursive: true });
  const ids = ['obsidian-meta-bind-plugin', 'js-engine'];
  for (const id of ids) {
    const target = path.join(config, 'plugins', id);
    fs.mkdirSync(target, { recursive: true });
    for (const name of ['main.js', 'manifest.json', 'styles.css']) {
      fs.copyFileSync(path.join(pluginsFrom, id, name), path.join(target, name));
    }
  }
  const once = (name, value) => {
    const target = path.join(config, name);
    if (!fs.existsSync(target)) fs.writeFileSync(target, JSON.stringify(value, null, 2));
  };
  once('community-plugins.json', ids);
  once('core-plugins.json', { 'file-explorer': true, properties: true, bases: true, 'command-palette': true, switcher: true });
  once('app.json', { propertiesInDocument: 'visible', alwaysUpdateLinks: true });
  once('plugins/obsidian-meta-bind-plugin/data.json', { enableJs: true });
  fs.cpSync(path.join(here, 'vault-src'), vault, { recursive: true });

  const field = "```meta-bind\nINPUT[text(placeholder('Paste a video URL')):memory^url]\n```";
  const button = (variant, label, ask) => `\`\`\`meta-bind-button
label: ${label}
style: primary
actions:
  - type: js
    file: videomatic/import.js
    args:
      variant: ${variant}
      ask: ${ask}
\`\`\``;
  const table = (variant, columns) => {
    const file = `${folders[variant]}/Videos.base`;
    if (read(file) === null) {
      write(file, `filters:\n  and:\n    - file.inFolder("${folders[variant]}/Videos")\nviews:\n  - type: table\n    name: Videos\n    order:\n${columns.map(c => `      - ${c}`).join('\n')}\n`);
    }
    return `![[${file}]]`;
  };
  const pages = {
    [`${folders.A}/Import.md`]: `# Import (A)

${field}

${button('A', 'Import', false)}

## Imports

\`\`\`js-engine
const widgets = await engine.importJs('videomatic/widgets.js');
widgets.list({ app, obsidian, container, component, variant: 'A' });
\`\`\`
`,
    [`${folders.B}/Import.md`]: `# Import (B)

${field}

${button('B', 'Import', false)}

## Videos

${table('B', ['file.name', 'note.status', 'note.progress', 'note.channel'])}
`,
    [`${folders.C}/Import.md`]: `# Import (C)

${button('C', 'Import a video…', true)}

## Videos

${table('C', ['file.name', 'note.status', 'note.channel', 'note.duration'])}
`,
    'Start here.md': `# PROTOTYPE: how does a video note look and update?

Three designs. Open each **Import** page, then the example notes in its \`Videos\` folder.

| | [[${folders.A}/Import\\|A · Quiet note]] | [[${folders.B}/Import\\|B · File is the record]] | [[${folders.C}/Import\\|C · Two files]] |
| --- | --- | --- | --- |
| Progress | asked from the app, live | written into the file | asked from the app, live |
| Status in properties | none | status, progress, error, updated | status only |
| Note appears | when details are known | at once, renamed later | when details are known |
| Writes per import | 2 | about 24 | about 4 |
| Transcript | in the note | in the note | its own file, embedded |
| URL is entered | field on a page | field on a page | pop-up |
| App is off | no progress shown | last written value | status only |

## Try

1. Paste any URL on an Import page, then open the new note.
2. While it runs, type under **My notes**.
3. Use a URL containing \`fail\` to see a failure, then **Retry**.
4. In the terminal, press Ctrl+C. Look again. Start the app again.
`,
  };
  for (const [file, text] of Object.entries(pages)) if (read(file) === null) write(file, text);
}

setUpVault();
if (!jobs) {
  seed();
  save();
}

// ---------- API ----------

const server = http.createServer((request, response) => {
  const url = new URL(request.url, 'http://localhost');
  const reply = (status, body) => {
    response.writeHead(status, { 'content-type': 'application/json' });
    response.end(JSON.stringify(body));
  };
  const [resource, id, action] = url.pathname.split('/').filter(Boolean);

  if (request.method === 'GET' && resource === 'jobs') {
    if (id) return jobs[id] ? reply(200, jobs[id]) : reply(404, { error: 'No such job' });
    return reply(200, Object.values(jobs).filter(job => job.variant === url.searchParams.get('variant')));
  }
  if (request.method === 'POST' && resource === 'jobs' && action === 'retry' && jobs[id]) {
    const job = jobs[id];
    Object.assign(job, { status: 'queued', progress: 0, seconds: 0, error: null, frozen: false, retried: true });
    log(`${job.variant} ${job.id}: retry`);
    designs[job.variant](job, true);
    save();
    return reply(202, job);
  }
  if (request.method === 'POST' && resource === 'imports') {
    let body = '';
    request.on('data', chunk => { body += chunk; });
    request.on('end', () => {
      let input;
      try { input = JSON.parse(body); } catch { return reply(400, { error: 'Not JSON' }); }
      if (!folders[input.variant] || !/^https?:\/\/[^\s"'`<>]+$/.test(input.url ?? '')) {
        return reply(400, { error: 'That is not a URL' });
      }
      const same = Object.values(jobs).find(job => job.variant === input.variant && job.url === input.url);
      if (same) return reply(200, same);
      const job = newJob(input.variant, input.url, `${input.variant.toLowerCase()}-${Date.now().toString(36)}`);
      jobs[job.id] = job;
      log(`${job.variant} ${job.id}: queued ${job.url}`);
      designs[job.variant](job, true);
      save();
      reply(202, job);
    });
    return;
  }
  reply(404, { error: 'Not found' });
});

server.listen(port, '127.0.0.1', () => {
  log(`Fake app on http://localhost:${port}`);
  log(`Test vault: ${vault}`);
});

setInterval(() => {
  for (const job of Object.values(jobs)) advance(job);
  save();
}, 1000);
