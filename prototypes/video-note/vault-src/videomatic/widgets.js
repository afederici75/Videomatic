// PROTOTYPE, wipe me. Live views that ask the app for progress and never write to a note.
const API = 'http://localhost:5099';
const labels = {
  queued: 'Queued', details: 'Reading details', downloading: 'Downloading',
  transcribing: 'Transcribing', ready: 'Ready', failed: 'Failed',
};
const order = ['queued', 'details', 'downloading', 'transcribing', 'ready'];

async function call(obsidian, path, method = 'GET') {
  let timer;
  const timeout = new Promise((_, reject) => { timer = window.setTimeout(() => reject(new Error('timed out')), 5000); });
  try {
    return await Promise.race([obsidian.requestUrl({ url: API + path, method, throw: false }), timeout]);
  } finally {
    window.clearTimeout(timer);
  }
}

/** Asks again and again until the note is closed. `draw` returns the wait before the next ask. */
function poll(obsidian, component, path, draw) {
  let timer;
  let stopped = false;
  component.register(() => { stopped = true; window.clearTimeout(timer); });
  const tick = async () => {
    let wait = 10000;
    try {
      const response = await call(obsidian, path);
      if (stopped) return;
      wait = draw(response.status === 200 ? response.json : null, `The app answered ${response.status}`);
    } catch {
      if (stopped) return;
      draw(null, 'The app is not reachable');
    }
    timer = window.setTimeout(tick, wait);
  };
  tick();
}

const muted = (parent, text) => {
  const element = parent.createDiv({ text });
  element.style.color = 'var(--text-muted)';
  element.style.fontSize = 'var(--font-smaller)';
  return element;
};

const progressBar = (parent, value) => {
  const bar = parent.createEl('progress');
  bar.max = 100;
  bar.value = value;
  bar.style.width = '100%';
};

function retry(parent, obsidian, id) {
  const button = parent.createEl('button', { text: 'Retry' });
  button.onclick = async () => {
    button.disabled = true;
    try {
      await call(obsidian, `/jobs/${encodeURIComponent(id)}/retry`, 'POST');
    } catch (error) {
      new obsidian.Notice(`The app is not reachable: ${error.message}`);
      button.disabled = false;
    }
  };
}

export function panel({ obsidian, container, component, id, style }) {
  const box = container.createDiv();
  poll(obsidian, component, `/jobs/${encodeURIComponent(id)}`, (job, problem) => {
    box.empty();
    if (!job) {
      muted(box, `${problem}. Progress is unknown.`);
      return 10000;
    }
    const finished = job.status === 'ready' || job.status === 'failed';
    if (style === 'compact') {
      if (job.status === 'failed') {
        box.createDiv({ text: `✗ ${job.error}` });
        retry(box, obsidian, id);
      } else if (job.status !== 'ready') {
        box.createDiv({ text: `${labels[job.status]} · ${job.progress}%` });
        progressBar(box, job.progress);
      }
      return finished ? 5000 : 1000;
    }
    box.style.border = '1px solid var(--background-modifier-border)';
    box.style.borderRadius = '8px';
    box.style.padding = '12px';
    if (job.status === 'ready') {
      box.createDiv({ text: '✓ Ready' });
      return 5000;
    }
    const reached = order.indexOf(job.status === 'failed' ? 'downloading' : job.status);
    for (const [index, step] of order.slice(0, -1).entries()) {
      const failedHere = job.status === 'failed' && index === reached;
      const mark = failedHere ? '✗' : index < reached ? '✓' : index === reached ? '▶' : '○';
      const percent = index === reached && job.progress ? ` · ${job.progress}%` : '';
      box.createDiv({ text: `${mark} ${labels[step]}${percent}` });
    }
    if (job.status === 'failed') {
      box.createDiv({ text: job.error });
      retry(box, obsidian, id);
    } else {
      progressBar(box, job.progress);
      muted(box, `Live · ${new Date().toLocaleTimeString()}`);
    }
    return finished ? 5000 : 1000;
  });
}

export function list({ app, obsidian, container, component, variant }) {
  const box = container.createDiv();
  poll(obsidian, component, `/jobs?variant=${encodeURIComponent(variant)}`, (jobs, problem) => {
    box.empty();
    if (!jobs) {
      muted(box, `${problem}.`);
      return 10000;
    }
    for (const job of [...jobs].reverse()) {
      const row = box.createDiv();
      row.style.display = 'flex';
      row.style.gap = '1em';
      row.style.padding = '4px 0';
      const name = row.createEl(job.note ? 'a' : 'span', { text: job.title ?? job.url });
      name.style.flex = '1';
      if (job.note) name.onclick = () => app.workspace.openLinkText(job.note, '');
      const percent = ['downloading', 'transcribing'].includes(job.status) ? ` ${job.progress}%` : '';
      row.createSpan({ text: `${labels[job.status]}${percent}` });
    }
    return 1000;
  });
}
