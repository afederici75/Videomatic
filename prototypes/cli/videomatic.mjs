// PROTOTYPE, wipe me. A fake Videomatic CLI for deciding how it looks and what it asks the app.
// Nothing is downloaded and there is no server: progress is worked out from the clock.
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

const stateFile = path.join(import.meta.dirname, 'state.json');
const speed = Number(process.env.SPEED ?? 1);
const kinds = ['details', 'download', 'transcribe'];
const names = { details: 'Details', download: 'Download', transcribe: 'Transcribe' };
const length = { details: 3, download: 10, transcribe: 20 }; // seconds
const refused = 'The download stopped: the server refused the request.';
const titles = [
  'How Tides Really Work', 'A Short History of the Metric System', 'Sourdough Without the Myths',
  'Why Bridges Hum', 'The Map Projection Problem', 'Orbital Mechanics in Plain Words',
];

// ---------- the pretend app ----------

const load = () => (fs.existsSync(stateFile) ? JSON.parse(fs.readFileSync(stateFile, 'utf8')) : []);
const save = videos => fs.writeFileSync(stateFile, JSON.stringify(videos, null, 1));
const now = () => (Date.now() / 1000) * speed;

/** Each kind of job runs one at a time, in the order the videos were queued. */
function snapshot() {
  const time = now();
  const free = { details: 0, download: 0, transcribe: 0 };
  const videos = load();
  const views = new Map();
  for (const video of [...videos].sort((a, b) => a.queued - b.queued)) {
    let ready = video.queued;
    let blocked = false;
    const jobs = kinds.map(kind => {
      const job = { kind, state: 'waiting', progress: 0, attempt: 1, seconds: null, error: null };
      if (blocked) return job;
      if (video.done.includes(kind)) return { ...job, state: 'succeeded', progress: 100, seconds: length[kind] };
      const start = Math.max(ready, free[kind]);
      // An address containing "fail" is refused three times at 40% of the download.
      const fails = kind === 'download' && video.url.includes('fail') && !video.retried;
      const takes = fails ? length[kind] * 0.4 * 3 : length[kind];
      const end = start + takes;
      free[kind] = end;
      ready = end;
      if (time < start) {
        blocked = true;
        return { ...job, waitingForTurn: start > video.queued + 0.5 };
      }
      if (time < end) {
        blocked = true;
        const passed = fails ? (time - start) % (length[kind] * 0.4) : time - start;
        const attempt = fails ? 1 + Math.floor((time - start) / (length[kind] * 0.4)) : 1;
        return { ...job, state: 'running', attempt, progress: Math.floor((100 * passed) / length[kind]) };
      }
      if (fails) {
        blocked = true;
        return { ...job, state: 'failed', attempt: 3, progress: 40, error: refused };
      }
      return { ...job, state: 'succeeded', progress: 100, seconds: length[kind] };
    });
    const state = jobs.some(j => j.state === 'failed') ? 'failed'
      : jobs.every(j => j.state === 'succeeded') ? 'ready' : 'importing';
    const known = jobs[0].state === 'succeeded';
    views.set(video.id, {
      id: video.id, providerVideoId: video.providerVideoId, url: video.url,
      title: known ? video.title : null, state, jobs,
    });
  }
  return videos.map(video => views.get(video.id));
}

const youtubeId = url => url.match(/(?:youtu\.be\/|youtube\.com\/(?:watch\?(?:.*&)?v=|shorts\/|live\/|embed\/))([\w-]{4,})/)?.[1];

const api = {
  /** POST /videos */
  submit(url) {
    const providerId = youtubeId(url);
    if (!providerId) die('Only YouTube addresses are accepted.');
    const videos = load();
    const providerVideoId = `youtube:${providerId}`;
    const existing = videos.find(v => v.providerVideoId === providerVideoId);
    if (existing) return { created: false, id: existing.id };
    const id = Math.random().toString(36).slice(2, 8).padEnd(6, '0');
    const title = titles[[...providerId].reduce((sum, c) => sum + c.charCodeAt(0), 0) % titles.length];
    videos.push({ id, providerVideoId, url, title, queued: now(), done: [] });
    save(videos);
    return { created: true, id };
  },
  /** GET /videos */
  list: () => snapshot(),
  /** GET /videos/{id} */
  get: id => snapshot().find(v => v.id === id) ?? die(`No video has the ID ${id}.`),
  /** POST /videos/{id}/retry */
  retry(id) {
    const view = api.get(id);
    if (view.state !== 'failed') return false;
    const videos = load();
    const video = videos.find(v => v.id === id);
    Object.assign(video, {
      retried: true, queued: now(),
      done: view.jobs.filter(j => j.state === 'succeeded').map(j => j.kind),
    });
    save(videos);
    return true;
  },
};

// ---------- signing in ----------

const tokenFile = path.join(import.meta.dirname, 'config', 'access-token'); // the app's side
const signInFile = path.join(import.meta.dirname, 'signed-in.json'); // the command line's side

/** The pretend app writes its token at first start. */
function appToken() {
  if (!fs.existsSync(tokenFile)) {
    fs.mkdirSync(path.dirname(tokenFile), { recursive: true });
    fs.writeFileSync(tokenFile, `${crypto.randomBytes(24).toString('base64url')}\n`, { mode: 0o600 });
  }
  return fs.readFileSync(tokenFile, 'utf8').trim();
}

/** Reads one line without showing it. */
function secret(prompt) {
  process.stdout.write(prompt);
  if (!process.stdin.isTTY) return Promise.resolve(fs.readFileSync(0, 'utf8').split('\n')[0].trim());
  return new Promise(done => {
    let typed = '';
    process.stdin.setRawMode(true).setEncoding('utf8').on('data', chunk => {
      for (const key of chunk) {
        if (key === '\r' || key === '\n' || key === '\x03') {
          process.stdin.setRawMode(false).pause();
          process.stdout.write('\n');
          if (key === '\x03') process.exit(130);
          return done(typed.trim());
        }
        typed = key === '\x7f' ? typed.slice(0, -1) : typed + key;
      }
    });
  });
}

async function login(address) {
  if (!address.startsWith('https://')) die('The address must start with https://');
  const token = await secret('Access token: ');
  if (token !== appToken()) die('The app refused that token.');
  fs.writeFileSync(signInFile, JSON.stringify({ server: address, token }), { mode: 0o600 });
  console.log(`${green('Signed in')} to ${address}.`);
}

function requireSignIn() {
  if (!fs.existsSync(signInFile)) die('Not signed in. Run: videomatic login <app address>');
  const { token } = JSON.parse(fs.readFileSync(signInFile, 'utf8'));
  if (token !== appToken()) die('The app refused the saved token. Run: videomatic login <app address>');
}

// ---------- what the person types ----------

const shortId = video => video.providerVideoId.split(':')[1];

/** The YouTube ID or any address of the video. The app's own ID is never shown. */
function find(typed) {
  const wanted = youtubeId(typed) ?? typed;
  return api.list().find(v => shortId(v) === wanted) ?? die(`No video in the library matches ${typed}.`);
}

// ---------- the screen ----------

const tty = process.stdout.isTTY;
const paint = code => text => (tty ? `\x1b[${code}m${text}\x1b[0m` : text);
const bold = paint(1), dim = paint(2), red = paint(31), green = paint(32), cyan = paint(36);
const spinner = '⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏';

function die(message) {
  console.error(red(message));
  process.exit(2);
}

function bar(progress, width = 24) {
  const filled = Math.round((progress * width) / 100);
  return cyan('█'.repeat(filled)) + dim('░'.repeat(width - filled));
}

function jobLine(job, frame) {
  const name = names[job.kind].padEnd(12);
  if (job.state === 'succeeded') return `  ${green('✓')} ${name}${dim(`${job.seconds}s`)}`;
  if (job.state === 'failed') return `  ${red('✗')} ${name}${red('failed after 3 attempts')}\n      ${job.error}`;
  if (job.state === 'waiting') {
    return dim(`  · ${name}${job.waitingForTurn ? 'waiting for another video' : ''}`);
  }
  const again = job.attempt > 1 ? dim(`  attempt ${job.attempt} of 3`) : '';
  const shown = job.kind === 'details' ? '' : `${bar(job.progress)} ${String(job.progress).padStart(3)}%`;
  return `  ${cyan(spinner[frame % spinner.length])} ${name}${shown}${again}`;
}

const screen = (video, frame) => [
  video.title ? `${bold(video.title)}  ${dim(shortId(video))}` : bold(shortId(video)),
  '',
  ...video.jobs.map(job => jobLine(job, frame)),
  '',
].join('\n');

async function watch(id) {
  const { url, ...video } = api.get(id);
  const typed = shortId(video);
  let drawn = 0;
  let frame = 0;
  const draw = text => {
    if (drawn) process.stdout.write(`\x1b[${drawn}A\x1b[0J`);
    process.stdout.write(`${text}\n`);
    drawn = text.split('\n').length;
  };
  const restore = () => tty && process.stdout.write('\x1b[?25h');
  process.on('SIGINT', () => {
    restore();
    console.log(`\nStopped watching. The import carries on.\nSee it again: videomatic add ${url}`);
    process.exit(0);
  });
  if (tty) process.stdout.write('\x1b[?25l');
  for (;;) {
    const video = api.get(id);
    const finished = video.state !== 'importing';
    if (tty) draw(screen(video, frame) + (finished ? '' : `\n${dim('Ctrl+C stops watching. The import carries on.')}`));
    if (finished) {
      if (!tty) console.log(screen(video, frame));
      restore();
      if (video.state === 'ready') console.log(green('Ready.') + ' Its note is in your vault.');
      else console.log(`${red('Failed.')} Try again: videomatic retry ${typed}`);
      process.exit(video.state === 'ready' ? 0 : 1);
    }
    frame += 1;
    await new Promise(done => setTimeout(done, 120));
  }
}

function list() {
  const videos = api.list();
  if (!videos.length) return console.log('No videos yet. Add one: videomatic add <address>');
  console.log(dim(`${'ID'.padEnd(14)}${'State'.padEnd(22)}Title`));
  for (const video of videos) {
    const job = video.jobs.find(j => j.state === 'running') ?? video.jobs.find(j => j.state === 'waiting');
    let state;
    if (video.state === 'ready') state = green('Ready'.padEnd(22));
    else if (video.state === 'failed') state = red('Failed'.padEnd(22));
    else {
      const label = job.state === 'waiting' ? 'Waiting'
        : { details: 'Reading details', download: `Downloading ${job.progress}%`, transcribe: `Transcribing ${job.progress}%` }[job.kind];
      state = cyan(label.padEnd(22));
    }
    console.log(`${shortId(video).padEnd(14)}${state}${video.title ?? dim('(not read yet)')}`);
    const failed = video.jobs.find(j => j.state === 'failed');
    if (failed) console.log(dim(`${' '.repeat(36)}${failed.error}`));
  }
}

const usage = `videomatic login <app address>  sign in, once per machine
videomatic add <address>     add a video and watch it; a known one is only watched
videomatic list              every video and its state
videomatic retry <video>     restart a failed import

  <video> is the YouTube ID or the address

  --no-wait   with add or retry: do not watch
  reset       (prototype only) forget every video`;

const args = process.argv.slice(2);
const wait = !args.includes('--no-wait');
const [command, value] = args.filter(a => a !== '--no-wait');
const required = () => value ?? die(usage);
appToken();
if (['add', 'list', 'retry'].includes(command)) requireSignIn();

if (command === 'login') {
  await login(required());
} else if (command === 'add') {
  const { created, id } = api.submit(required());
  if (!created) console.log(dim('Already in the library.'));
  if (wait) await watch(id);
  else console.log(shortId(api.get(id)));
} else if (command === 'list') {
  list();
} else if (command === 'retry') {
  const { id } = find(required());
  if (!api.retry(id)) console.log(dim('This video has not failed. Nothing to retry.'));
  else if (wait) await watch(id);
} else if (command === 'reset') {
  fs.rmSync(stateFile, { force: true });
  console.log('Forgotten.');
} else {
  console.log(usage);
}
