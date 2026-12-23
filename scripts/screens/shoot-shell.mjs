// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shoots the shell screens of Ratio with headless Edge over the DevTools protocol (no extra package): signs the owner in and then
 * sets the theme only through the app's own appearance select, so the select shows the theme that is rendered.
 * Arguments: base URL, output folder, Edge path, DevTools port, browser profile folder, owner password.
 */
import { spawn } from 'node:child_process';
import { writeFileSync } from 'node:fs';

const [baseUrl, outDir, edgePath, port, profile, password] = process.argv.slice(2);
const THEME_SELECT = '#kc-appearance-theme-select';
const REQUEST_GUARD_HEADER = 'X-Ratio-Request';
const SETTLE_MS = 3500;
const SHORT_MS = 600;
const WIDE = [1100, 720];
const NARROW = [420, 800];
const THEMES = ['light', 'dark'];
const PAGES = [['/ratio', 'main'], ['/memory', 'memory'], ['/settings', 'settings'], ['/profile', 'profile']];

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

const browser = spawn(edgePath, [
  '--headless=new', '--disable-gpu', '--lang=de-DE', `--remote-debugging-port=${port}`, `--user-data-dir=${profile}`, '--no-first-run', 'about:blank',
]);

async function connect() {
  for (let attempt = 0; attempt < 40; attempt++) {
    try {
      const page = (await (await fetch(`http://127.0.0.1:${port}/json`)).json()).find((target) => target.type === 'page');
      if (page) return page;
    } catch {
      /* the browser is still starting */
    }
    await sleep(500);
  }
  throw new Error('Edge did not offer a page');
}

const socket = new WebSocket((await connect()).webSocketDebuggerUrl);
await new Promise((resolve) => (socket.onopen = resolve));
const waits = new Map();
let nextId = 0;
socket.onmessage = (message) => {
  const data = JSON.parse(message.data);
  waits.get(data.id)?.(data);
};
const send = (method, params = {}) =>
  new Promise((resolve) => {
    waits.set(++nextId, resolve);
    socket.send(JSON.stringify({ id: nextId, method, params }));
  });
const evaluate = async (expression) => (await send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true })).result?.result?.value;

async function open(path, [width, height]) {
  await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: 1, mobile: false });
  await send('Page.navigate', { url: baseUrl + path });
  await sleep(SETTLE_MS);
}

async function chooseTheme(theme, size) {
  await open('/profile', size);
  await evaluate(`(() => { const select = document.querySelector('${THEME_SELECT}'); select.value = '${theme}'; select.dispatchEvent(new Event('change', { bubbles: true })); })()`);
  await sleep(SHORT_MS);
}

async function shoot(path, name, theme, size) {
  await open(path, size);
  await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: 900, y: 600 });
  await sleep(SHORT_MS);
  const rendered = await evaluate(`document.documentElement.getAttribute('data-theme')`);
  if (rendered !== theme) throw new Error(`${name}: rendered theme ${rendered}, expected ${theme}`);
  if (path === '/profile') {
    const shown = await evaluate(`(() => { const select = document.querySelector('${THEME_SELECT}'); return select.value + '|' + select.selectedOptions[0].text.trim(); })()`);
    if (!shown.startsWith(`${theme}|`)) throw new Error(`${name}: the select shows ${shown}, expected ${theme}`);
    console.log(`${name}: select shows "${shown.split('|')[1]}"`);
  }
  writeFileSync(`${outDir}/${name}`, Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).result.data, 'base64'));
  console.log(`${name}: ok`);
}

try {
  await send('Page.enable');
  await open('/', WIDE);
  const call = (route) =>
    evaluate(`fetch('/api/session/${route}', { method: 'POST', headers: { 'Content-Type': 'application/json', '${REQUEST_GUARD_HEADER}': '1' }, body: JSON.stringify({ password: '${password}' }) }).then((response) => response.status)`);
  console.log('setup', await call('setup'), 'login', await call('login'));
  for (const theme of THEMES) {
    await chooseTheme(theme, WIDE);
    for (const [path, name] of PAGES) await shoot(path, `ratio-shell-${name}-${theme}.png`, theme, WIDE);
  }
  await chooseTheme('light', NARROW);
  await shoot('/ratio', 'ratio-shell-main-narrow-light.png', 'light', NARROW);
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
} finally {
  browser.kill();
  process.exit();
}
