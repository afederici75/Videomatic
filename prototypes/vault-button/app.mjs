// PROTOTYPE, wipe me. A fake Videomatic app for testing the vault button, polling and the token.
//   node app.mjs           HTTPS, needs the files from make-cert.sh
//   HTTP=1 node app.mjs    plain HTTP
// Delete the `token` file and restart to make every device's token wrong.
import crypto from 'node:crypto';
import fs from 'node:fs';
import http from 'node:http';
import https from 'node:https';
import os from 'node:os';
import path from 'node:path';

const here = import.meta.dirname;
const vault = process.env.VAULT ?? path.join(here, 'vault');
const tokenFile = path.join(here, 'token');
const pluginsFrom = process.env.PLUGINS_FROM ?? path.join(os.homedir(), 'Documents/PRAXIS/.obsidian/plugins');
const port = Number(process.env.PORT ?? 5099);

// The local network address. HTTPS uses the private certificate from make-cert.sh.
const plain = process.env.HTTP === '1';
const lanAddress = () => Object.entries(os.networkInterfaces())
  .filter(([name]) => /^(wl|en|eth)/.test(name))
  .flatMap(([, addresses]) => addresses)
  .find(a => a.family === 'IPv4' && !a.internal)?.address ?? 'localhost';
const address = process.env.ADDRESS ?? `${plain ? 'http' : 'https'}://${lanAddress()}:${port}`;

if (!fs.existsSync(tokenFile)) {
  fs.writeFileSync(tokenFile, `test-${crypto.randomBytes(4).toString('hex')}\n`, { mode: 0o600 });
}
const token = fs.readFileSync(tokenFile, 'utf8').trim();

// ---------- vault ----------

function setUpVault() {
  const config = path.join(vault, '.obsidian');
  // A vault that already has settings (such as a synced one) is left alone, as the app would.
  if (!fs.existsSync(config)) {
    const ids = ['obsidian-meta-bind-plugin', 'js-engine'];
    for (const id of ids) {
      const target = path.join(config, 'plugins', id);
      fs.mkdirSync(target, { recursive: true });
      for (const name of ['main.js', 'manifest.json', 'styles.css']) {
        fs.copyFileSync(path.join(pluginsFrom, id, name), path.join(target, name));
      }
    }
    const write = (name, value) => fs.writeFileSync(path.join(config, name), JSON.stringify(value, null, 2));
    write('community-plugins.json', ids);
    write('plugins/obsidian-meta-bind-plugin/data.json', { enableJs: true });
  }

  const source = path.join(here, 'vault-src/Videomatic');
  const target = path.join(vault, 'Videomatic');
  fs.mkdirSync(target, { recursive: true });
  for (const name of fs.readdirSync(source)) {
    const file = path.join(target, name);
    if (name === 'Import.md' && fs.existsSync(file)) continue;
    const text = fs.readFileSync(path.join(source, name), 'utf8');
    fs.writeFileSync(file, text.replaceAll('__ADDRESS__', () => address));
  }
}

// ---------- API ----------

const videos = [];

function state(video) {
  const seconds = (Date.now() - video.added) / 1000;
  if (seconds < 3) return { status: 'Queued' };
  if (seconds < 23) return { status: 'Downloading', progress: Math.round((seconds - 3) * 5) };
  if (seconds < 43) return { status: 'Transcribing', progress: Math.round((seconds - 23) * 5) };
  return { status: 'Ready' };
}

const seen = new Map();

/** Prints every change and every command, but not each of the once-a-second asks. */
function log(request, status) {
  const client = request.socket.remoteAddress.replace('::ffff:', '');
  const key = `${client} ${request.method} ${request.url}`;
  const entry = seen.get(key) ?? { count: 0 };
  entry.count += 1;
  if (request.method !== 'GET' || entry.status !== status || entry.count % 60 === 0) {
    const agent = request.headers['user-agent'] ?? '';
    console.log(`${new Date().toLocaleTimeString()} ${key} -> ${status} (#${entry.count}) ${agent}`);
  }
  entry.status = status;
  seen.set(key, entry);
}

const authorized = request => {
  const given = Buffer.from(request.headers.authorization ?? '');
  const wanted = Buffer.from(`Bearer ${token}`);
  return given.length === wanted.length && crypto.timingSafeEqual(given, wanted);
};

async function handle(request) {
  if (!authorized(request)) return [401, { error: 'The token was rejected' }];
  if (request.url !== '/videos') return [404, { error: 'No such address' }];
  if (request.method === 'GET') {
    return [200, videos.map(video => ({ url: video.url, ...state(video) }))];
  }
  if (request.method === 'POST') {
    let body = '';
    for await (const chunk of request) {
      body += chunk;
      if (body.length > 10000) return [413, { error: 'Too long' }];
    }
    let url;
    try { url = String(JSON.parse(body).url ?? ''); } catch { return [400, { error: 'Not JSON' }]; }
    if (!url) return [400, { error: 'No URL' }];
    videos.unshift({ url, added: Date.now() });
    console.log(`          added: ${JSON.stringify(url)}`);
    return [202, {}];
  }
  return [405, { error: 'Not allowed' }];
}

setUpVault();
const certificate = name => fs.readFileSync(path.join(here, 'cert', name));
const server = plain
  ? http.createServer()
  : https.createServer({ key: certificate('server.key'), cert: certificate('server.crt') });
server.on('request', async (request, response) => {
  const [status, body] = await handle(request);
  log(request, status);
  response.writeHead(status, { 'content-type': 'application/json' });
  response.end(JSON.stringify(body));
}).on('tlsClientError', (error, socket) => {
  const client = String(socket.remoteAddress).replace('::ffff:', '');
  console.log(`${new Date().toLocaleTimeString()} ${client} HTTPS failed: ${error.code ?? error.message}`);
}).listen(port, '0.0.0.0', () => {
  console.log(`Fake app: ${address}\nVault:    ${vault}\nToken:    in ${tokenFile}`);
});
