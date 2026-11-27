// PROTOTYPE, wipe me. Run by the Import button.
const api = await engine.importJs('Videomatic/api.js');
const meta = engine.getPlugin('obsidian-meta-bind-plugin').api;
const field = meta.parseBindTarget('memory^url', context.file.path);
const url = String(meta.getMetadata(field) ?? '').trim();

if (!api.token(app)) {
  new obsidian.Notice('Set the access token on this page first');
} else if (!url) {
  new obsidian.Notice('Paste a URL first');
} else {
  try {
    const response = await api.call({ app, obsidian }, 'POST', '/videos', { url });
    if (response.status === 202) {
      new obsidian.Notice('Import queued');
      meta.setMetadata(field, '');
    } else if (response.status === 401) {
      new obsidian.Notice('The app rejected the token');
    } else {
      new obsidian.Notice(`The app answered ${response.status}`);
    }
  } catch (error) {
    new obsidian.Notice(`The app is not reachable: ${error.message}`);
  }
}
