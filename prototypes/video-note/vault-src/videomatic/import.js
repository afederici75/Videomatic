// PROTOTYPE, wipe me. Run by the Import and Retry buttons.
const API = 'http://localhost:5099';
const { variant, ask, retry } = context.args;
const meta = engine.getPlugin('obsidian-meta-bind-plugin').api;

async function post(path, body) {
  let timer;
  const timeout = new Promise((_, reject) => { timer = window.setTimeout(() => reject(new Error('timed out')), 5000); });
  const request = obsidian.requestUrl({
    url: API + path,
    method: 'POST',
    contentType: 'application/json',
    body: JSON.stringify(body),
    throw: false,
  });
  try {
    return await Promise.race([request, timeout]);
  } finally {
    window.clearTimeout(timer);
  }
}

try {
  if (retry) {
    const id = app.metadataCache.getCache(context.file.path)?.frontmatter?.videomatic_id;
    const response = await post(`/jobs/${encodeURIComponent(id)}/retry`, {});
    new obsidian.Notice(response.status < 300 ? 'Queued again' : `The app answered ${response.status}`);
  } else {
    const field = ask ? null : meta.parseBindTarget('memory^url', context.file.path);
    const typed = ask
      ? await engine.prompt.text({ title: 'Import a video', content: 'Paste the video URL' })
      : meta.getMetadata(field);
    const url = String(typed ?? '').trim();
    if (!url) {
      new obsidian.Notice('Paste a URL first');
    } else {
      const response = await post('/imports', { url, variant });
      if (response.status === 202) new obsidian.Notice('Import queued');
      else if (response.status === 200) new obsidian.Notice('Already in the library');
      else new obsidian.Notice(response.json?.error ?? `The app answered ${response.status}`);
      if (field && response.status < 300) meta.setMetadata(field, '');
    }
  }
} catch (error) {
  new obsidian.Notice(`The app is not reachable: ${error.message}`);
}
