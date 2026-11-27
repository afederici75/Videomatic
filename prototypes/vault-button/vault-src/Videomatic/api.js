// PROTOTYPE, wipe me. Calls to the app, with the token Obsidian keeps for this device.
const ADDRESS = '__ADDRESS__';
const SECRET = 'videomatic-token';

export const token = app => app.secretStorage.getSecret(SECRET) || '';
export const saveToken = (app, value) => app.secretStorage.setSecret(SECRET, value);

export async function call({ app, obsidian }, method, path, body) {
  let timer;
  const timeout = new Promise((_, reject) => {
    timer = window.setTimeout(() => reject(new Error('timed out')), 5000);
  });
  const request = obsidian.requestUrl({
    url: ADDRESS + path,
    method,
    headers: { Authorization: `Bearer ${token(app)}` },
    contentType: 'application/json',
    body: body === undefined ? undefined : JSON.stringify(body),
    throw: false,
  });
  try {
    return await Promise.race([request, timeout]);
  } finally {
    window.clearTimeout(timer);
  }
}

export const address = ADDRESS;
