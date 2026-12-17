/** Host half of dsh-custom-screenshot: authenticated local capture route. */
import { spawn, spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const PLUGIN_DIR = dirname(fileURLToPath(import.meta.url));
export const CAPTURE_PATH = '/api/custom-screenshot/capture';
const MAX_STDOUT_BYTES = 64 * 1024 * 1024;
const MAX_CAPTURE_MS = 10 * 60 * 1000;
const COMPILE_TIMEOUT_MS = 30 * 1000;

export const inject = ['connection'];

/**
 * Register the owner-only local route used by the composer camera button and
 * the configurable DSH shortcut.
 * @param ctx - plugin-owned Host context.
 */
export function apply(ctx) {
  const state = {
    child: null,
    disposed: false,
    hotkey: null,
    hotkeyRestartTimer: null,
    hotkeyStderr: '',
  };

  ctx.effect(() => () => {
    state.disposed = true;
    killChild(state);
    killHotkeyAgent(state);
  }, 'dsh-custom-screenshot: capture helper lifecycle');

  ctx.effect(() => ctx.connection.fetch.register({
    path: CAPTURE_PATH,
    methods: ['POST'],
    requestBody: 'buffered',
    fetch: request => handleCapture(request, state),
  }), 'dsh-custom-screenshot: local capture route');

  // Keep a tiny windowless helper alive so Ctrl+Alt+S works from other apps.
  // It parks the global hotkey while DSH has focus; the DSH shortcut handles
  // that case, avoiding duplicate overlays.
  if (process.platform === 'win32') {
    startHotkeyAgent(state);
  }
}

async function handleCapture(request, state) {
  const headers = {
    'cache-control': 'no-store',
    'x-content-type-options': 'nosniff',
  };
  if (state.disposed) {
    return jsonResponse(503, { error: 'unavailable' }, headers);
  }
  if (state.child !== null) {
    return jsonResponse(409, { error: 'busy' }, headers);
  }

  let result;
  try {
    result = await runHelper(request.signal, state);
  } catch (error) {
    if (error?.code !== 'BUSY' && !state.disposed) {
      console.warn('[dsh-custom-screenshot] capture failed:', error instanceof Error ? error.message : String(error));
    }
    return jsonResponse(error?.code === 'BUSY' ? 409 : 500, { error: 'capture-failed' }, headers);
  }

  if (result.status === 'cancelled') {
    return new Response(null, { status: 204, headers });
  }
  if (result.status !== 'copied') {
    if (!state.disposed) console.warn('[dsh-custom-screenshot] capture helper reported an error');
    return jsonResponse(500, { error: 'capture-failed' }, headers);
  }

  return jsonResponse(200, {
    status: 'copied',
    width: result.width,
    height: result.height,
    sourceWidth: result.sourceWidth,
    sourceHeight: result.sourceHeight,
    bytes: result.bytes,
  }, headers);
}

function jsonResponse(status, value, headers) {
  return new Response(JSON.stringify(value), {
    status,
    headers: { ...headers, 'content-type': 'application/json; charset=utf-8' },
  });
}

function killChild(state) {
  const child = state.child;
  if (child === null) return;
  state.child = null;
  try {
    child.kill();
  } catch {
    // The helper may already have exited.
  }
}

function startHotkeyAgent(state) {
  if (state.disposed || state.hotkey !== null) return;
  let executable;
  try {
    executable = resolveHelper();
  } catch (error) {
    console.warn('[dsh-custom-screenshot] global hotkey helper could not start:', error instanceof Error ? error.message : String(error));
    scheduleHotkeyRestart(state);
    return;
  }

  const rootPid = Number.isInteger(process.ppid) && process.ppid > 0 ? process.ppid : 0;
  let agent;
  try {
    agent = spawn(executable, [
      '--hotkey-agent',
      '--dsh-pid', String(rootPid),
      '--watch-stdin',
    ], {
      windowsHide: true,
      stdio: ['pipe', 'ignore', 'pipe'],
    });
  } catch (error) {
    console.warn('[dsh-custom-screenshot] global hotkey helper could not start:', error instanceof Error ? error.message : String(error));
    scheduleHotkeyRestart(state);
    return;
  }

  state.hotkey = agent;
  state.hotkeyStderr = '';
  agent.stderr.on('data', (chunk) => {
    if (state.hotkey !== agent) return;
    if (state.hotkeyStderr.length < 4096) {
      state.hotkeyStderr += chunk.toString('utf8');
    }
  });
  agent.on('error', (error) => {
    if (state.hotkey === agent) state.hotkey = null;
    if (state.disposed) return;
    console.warn('[dsh-custom-screenshot] global hotkey helper failed:', error instanceof Error ? error.message : String(error));
    scheduleHotkeyRestart(state);
  });
  agent.on('close', (code) => {
    if (state.hotkey === agent) state.hotkey = null;
    if (state.disposed) return;
    const detail = state.hotkeyStderr.trim().split(/\r?\n/u).slice(-1)[0];
    if (detail) console.warn('[dsh-custom-screenshot] global hotkey helper:', detail);
    else if (code !== 0) console.warn(`[dsh-custom-screenshot] global hotkey helper exited (code ${String(code)}).`);
    scheduleHotkeyRestart(state);
  });
}

function scheduleHotkeyRestart(state) {
  if (state.disposed || state.hotkeyRestartTimer !== null) return;
  state.hotkeyRestartTimer = setTimeout(() => {
    state.hotkeyRestartTimer = null;
    startHotkeyAgent(state);
  }, 2000);
  state.hotkeyRestartTimer.unref?.();
}

function killHotkeyAgent(state) {
  if (state.hotkeyRestartTimer !== null) {
    clearTimeout(state.hotkeyRestartTimer);
    state.hotkeyRestartTimer = null;
  }
  const agent = state.hotkey;
  if (agent === null) return;
  state.hotkey = null;
  try {
    agent.kill();
  } catch {
    // The helper may already have exited.
  }
}

function runHelper(signal, state) {
  if (signal.aborted) return Promise.resolve({ status: 'cancelled' });
  if (state.child !== null) {
    const busy = new Error('A screenshot overlay is already active.');
    busy.code = 'BUSY';
    return Promise.reject(busy);
  }

  let executable;
  try {
    executable = resolveHelper();
  } catch (error) {
    return Promise.reject(error);
  }

  return new Promise((resolve, reject) => {
    let child;
    try {
      child = spawn(executable, [], {
        windowsHide: true,
        stdio: ['ignore', 'pipe', 'pipe'],
      });
    } catch (error) {
      reject(error);
      return;
    }
    state.child = child;
    const stdoutChunks = [];
    let stdoutBytes = 0;
    let stderr = '';
    let settled = false;
    let aborted = false;
    let timer = null;

    const cleanup = () => {
      if (timer !== null) clearTimeout(timer);
      if (state.child === child) state.child = null;
      signal.removeEventListener('abort', onAbort);
    };
    const finish = (callback, value) => {
      if (settled) return;
      settled = true;
      cleanup();
      callback(value);
    };
    const failWith = (error) => {
      if (state.child === child) {
        state.child = null;
        try { child.kill(); } catch { /* already exited */ }
      }
      finish(reject, error);
    };
    const onAbort = () => {
      aborted = true;
      try { child.kill(); } catch { /* already exited */ }
    };
    signal.addEventListener('abort', onAbort, { once: true });
    if (signal.aborted) onAbort();

    timer = setTimeout(() => {
      failWith(new Error('Capture overlay timed out.'));
    }, MAX_CAPTURE_MS);
    timer.unref?.();

    child.stdout.on('data', (chunk) => {
      stdoutBytes += chunk.length;
      if (stdoutBytes > MAX_STDOUT_BYTES) {
        failWith(new Error('Capture result exceeded the local size limit.'));
        return;
      }
      stdoutChunks.push(chunk);
    });
    child.stderr.on('data', (chunk) => {
      if (stderr.length < 4096) stderr += chunk.toString('utf8');
    });
    child.on('error', (error) => {
      finish(reject, error);
    });
    child.on('close', (code) => {
      if (aborted || signal.aborted) {
        finish(resolve, { status: 'cancelled' });
        return;
      }
      const stdout = Buffer.concat(stdoutChunks).toString('utf8').trim();
      let parsed;
      try {
        parsed = JSON.parse(stdout);
      } catch {
        const detail = stderr.trim().split(/\r?\n/u).slice(-1)[0] || `exit code ${String(code)}`;
        finish(reject, new Error(`Capture helper returned an unreadable result (${detail}).`));
        return;
      }
      if (parsed?.status === 'cancelled') {
        finish(resolve, { status: 'cancelled' });
        return;
      }
      if (parsed?.status !== 'copied') {
        finish(resolve, { status: 'error' });
        return;
      }
      try {
        finish(resolve, {
          status: 'copied',
          width: positiveInteger(parsed.width, 'width'),
          height: positiveInteger(parsed.height, 'height'),
          sourceWidth: positiveInteger(parsed.sourceWidth, 'sourceWidth'),
          sourceHeight: positiveInteger(parsed.sourceHeight, 'sourceHeight'),
          bytes: positiveInteger(parsed.bytes, 'bytes'),
        });
      } catch (error) {
        finish(reject, error);
      }
    });
  });
}

function positiveInteger(value, name) {
  if (!Number.isInteger(value) || value <= 0) throw new Error(`Capture helper returned an invalid ${name}.`);
  return value;
}

function resolveHelper() {
  const sourcePath = join(PLUGIN_DIR, 'native', 'ScreenshotOverlay.cs');
  const prebuilt = join(PLUGIN_DIR, 'native', 'ScreenshotOverlay.exe');
  if (existsSync(prebuilt)) return prebuilt;
  if (!existsSync(sourcePath)) throw new Error('Screenshot helper files are missing.');

  const source = readFileSync(sourcePath);
  const hash = createHash('sha256').update(source).digest('hex').slice(0, 16);
  const cacheDirectory = join(tmpdir(), 'dsh-custom-screenshot-helper', hash);
  const cachedExecutable = join(cacheDirectory, 'ScreenshotOverlay.exe');
  if (existsSync(cachedExecutable)) return cachedExecutable;

  const csc = [
    join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework64', 'v4.0.30319', 'csc.exe'),
    join(process.env.WINDIR || 'C:\\Windows', 'Microsoft.NET', 'Framework', 'v4.0.30319', 'csc.exe'),
  ].find(candidate => existsSync(candidate));
  if (csc === undefined) throw new Error('The Windows C# compiler is unavailable.');

  mkdirSync(cacheDirectory, { recursive: true });
  const compiled = spawnSync(csc, [
    '/nologo',
    '/target:exe',
    '/optimize+',
    '/codepage:65001',
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    `/out:${cachedExecutable}`,
    sourcePath,
  ], {
    windowsHide: true,
    timeout: COMPILE_TIMEOUT_MS,
    encoding: 'utf8',
  });
  if (compiled.error || compiled.status !== 0 || !existsSync(cachedExecutable)) {
    const reason = compiled.error?.message || compiled.stderr?.trim() || `compiler exit code ${String(compiled.status)}`;
    throw new Error(`Could not prepare the capture helper: ${reason}`);
  }
  return cachedExecutable;
}
