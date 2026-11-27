# PROTOTYPE: the vault button, polling and the token

Throwaway. Question: [Does a vault button reach the app over HTTPS from the computer and tablet?](https://github.com/afederici75/Videomatic/issues/20)

```
node app.mjs
```

Then in Obsidian: **Open folder as vault**, pick `prototypes/vault-button/vault`, trust it, open
**Videomatic/Import**. The token is in the `token` file next to the app.

- The app is fake. Nothing is downloaded.
- `HTTP=1 node app.mjs` serves plain HTTP, which is what the tablet test used.
- HTTPS on the local network address with a private certificate: run `./make-cert.sh <IP>` first,
  then `./trust-cert.sh cert/ca.crt <nssdb folder>` on the computer (`./check-trust.sh` tests it). A real domain certificate and DNS are tested later.
- `VAULT` points at another vault. If it already has `.obsidian`, nothing there is written.
- Plugins are copied from the everyday vault (read only). Set `PLUGINS_FROM` to use another folder.

## Verdict (2026-11-26)

The button, progress and token work on the computer and the tablet over plain HTTP, which the
first slice now uses. Obsidian on Android refuses a certificate the person installs, so HTTPS
waits for a publicly trusted one. Details are in the ticket's resolution.
