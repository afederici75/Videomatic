// PROTOTYPE, wipe me. Asks the app once a second, and asks for the token when it is needed.
export async function imports({ app, obsidian, engine, container, component }) {
  const api = await engine.importJs('Videomatic/api.js');
  const status = container.createDiv();
  const form = container.createDiv();
  const list = container.createDiv();
  let timer;
  let stopped = false;
  let answers = 0;
  component.register(() => { stopped = true; window.clearTimeout(timer); });

  // Built once, so a redraw never wipes what is being typed.
  const input = form.createEl('input', { type: 'password', placeholder: 'Access token' });
  const save = form.createEl('button', { text: 'Save token' });
  save.onclick = () => {
    try {
      api.saveToken(app, input.value.trim());
      input.value = '';
      window.clearTimeout(timer);
      tick();
    } catch (error) {
      new obsidian.Notice(`The token could not be saved: ${error.message}`);
    }
  };

  const show = (text, needsToken) => {
    status.setText(text);
    form.style.display = needsToken ? '' : 'none';
  };

  async function tick() {
    let wait = 1000;
    try {
      if (!api.token(app)) {
        list.empty();
        show('This device has no access token.', true);
      } else {
        const response = await api.call({ app, obsidian }, 'GET', '/videos');
        if (stopped) return;
        if (response.status === 401) {
          list.empty();
          show('The app rejected the token. Enter the current one.', true);
          wait = 5000;
        } else if (response.status === 200) {
          answers += 1;
          show(`Connected to ${api.address} · answer ${answers} at ${new Date().toLocaleTimeString()}`, false);
          list.empty();
          for (const video of response.json) {
            const percent = video.progress === undefined ? '' : ` ${video.progress}%`;
            list.createDiv({ text: `${video.status}${percent} · ${video.url}` });
          }
        } else {
          show(`The app answered ${response.status}`, false);
        }
      }
    } catch (error) {
      if (stopped) return;
      list.empty();
      show(`The app at ${api.address} is not reachable: ${error.message}`, false);
      wait = 5000;
    }
    if (!stopped) timer = window.setTimeout(tick, wait);
  }

  tick();
}
