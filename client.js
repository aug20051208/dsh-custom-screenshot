window.__ModuleLoader__.load({
  id: 'dsh-custom-screenshot',
  factory(require) {
    const React = require('react');
    const h = React.createElement;
    const NS = 'dshCustomScreenshot';
    const COMMAND_ID = 'custom-screenshot.capture';
    const CAPTURE_PATH = '/api/custom-screenshot/capture';
    const SLOT_ID = 'dsh-custom-screenshot';

    const MESSAGES = {
      zh: {
        'button.label': '截图提问',
        'button.tooltip': '截图提问（{shortcut}）',
        'button.tooltipNoShortcut': '截图提问',
        'shortcut.label': '截图提问',
        'notice.failed': '截图失败，请重试',
        'toast.copied': '截图已复制，按 Ctrl+V 粘贴到输入框',
      },
      en: {
        'button.label': 'Screenshot question',
        'button.tooltip': 'Screenshot question ({shortcut})',
        'button.tooltipNoShortcut': 'Screenshot question',
        'shortcut.label': 'Screenshot question',
        'notice.failed': 'Screenshot failed. Please try again.',
        'toast.copied': 'Screenshot copied — press Ctrl+V to paste.',
      },
    };

    const CSS = [
      '.dsh-custom-screenshot-root{position:relative;display:inline-flex;align-items:center;flex:none;}',
      '.dsh-custom-screenshot-toast{position:absolute;left:50%;bottom:calc(100% + 10px);transform:translateX(-50%);',
      'white-space:nowrap;display:inline-flex;align-items:center;min-height:32px;padding:6px 12px;border-radius:10px;',
      'background:var(--dsw-alias-label-primary);color:var(--dsw-alias-bg-base,#fff);font-size:12px;line-height:18px;',
      'box-shadow:0 6px 18px rgba(15,23,42,.22);pointer-events:none;z-index:40;}',
      '.dsh-custom-screenshot-button{display:grid;place-items:center;flex:none;width:32px;height:32px;padding:0;',
      'border:none;border-radius:999px;background:var(--dsw-specific-selector);color:var(--dsw-alias-label-primary);',
      'cursor:pointer;transition:background-color 100ms ease,opacity 100ms ease;}',
      '@media (hover:hover){.dsh-custom-screenshot-button:hover:not(:disabled){background:var(--dsw-alias-interactive-bg-hover-solid);}}',
      '.dsh-custom-screenshot-button:active:not(:disabled){opacity:.78;}',
      '.dsh-custom-screenshot-button:focus-visible{outline:var(--dsw-focus-ring-width,2px) solid var(--dsw-focus-ring-color,var(--dsw-alias-state-business-primary));outline-offset:2px;}',
      '.dsh-custom-screenshot-button:disabled{opacity:.5;cursor:default;}',
      '.dsh-custom-screenshot-button svg{display:block;}',
    ].join('');

    function CameraIcon() {
      return h('svg', {
        width: 17,
        height: 17,
        viewBox: '0 0 24 24',
        fill: 'none',
        stroke: 'currentColor',
        strokeWidth: 1.8,
        strokeLinecap: 'round',
        strokeLinejoin: 'round',
        'aria-hidden': 'true',
        focusable: 'false',
      },
      h('path', { d: 'M4 8.5h2.1l1.35-2.25h9.1L17.9 8.5H20a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9.5a1 1 0 0 1 1-1Z' }),
      h('circle', { cx: 12, cy: 14, r: 3.4 }),
      h('path', { d: 'M18.5 11.6h.01' }));
    }

    function createController(ctx, t) {
      const listeners = new Set();
      const targets = [];
      let state = { busy: false, shortcutKeys: '', hint: '' };
      let disposed = false;
      let activeSessionId = null;
      let activeAbort = null;
      let hintTimer = null;

      function getSnapshot() {
        return state;
      }

      function subscribe(listener) {
        listeners.add(listener);
        return () => { listeners.delete(listener); };
      }

      function publish() {
        if (disposed) return;
        for (const listener of [...listeners]) {
          try { listener(); } catch { /* isolate observers */ }
        }
      }

      function setBusy(busy) {
        if (state.busy === busy) return;
        state = { ...state, busy };
        publish();
      }

      function clearHint() {
        if (hintTimer !== null) {
          clearTimeout(hintTimer);
          hintTimer = null;
        }
        if (state.hint !== '') {
          state = { ...state, hint: '' };
          publish();
        }
      }

      function showHint(kind) {
        if (hintTimer !== null) clearTimeout(hintTimer);
        state = { ...state, hint: kind };
        publish();
        hintTimer = setTimeout(() => {
          hintTimer = null;
          if (disposed) return;
          state = { ...state, hint: '' };
          publish();
        }, 3600);
      }

      function readShortcutKeys() {
        try {
          const catalog = ctx.shortcuts.catalog.getSnapshot();
          const row = catalog.find((entry) => entry.id === COMMAND_ID);
          return row && Array.isArray(row.keys) ? row.keys.join('') : '';
        } catch {
          return '';
        }
      }

      function syncShortcut() {
        const shortcutKeys = readShortcutKeys();
        if (shortcutKeys === state.shortcutKeys) return;
        state = { ...state, shortcutKeys };
        publish();
      }

      const offCatalog = ctx.shortcuts.catalog.subscribe(syncShortcut);

      function targetFor(sessionId) {
        for (let index = targets.length - 1; index >= 0; index -= 1) {
          if (targets[index].sessionId === sessionId) return targets[index];
        }
        return undefined;
      }

      function activeTarget() {
        return targetFor(activeSessionId) ?? targets[targets.length - 1];
      }

      function registerTarget(sessionId, inputActions, element) {
        if (disposed) return () => {};
        const entry = { sessionId, inputActions, element };
        targets.push(entry);
        activeSessionId = sessionId;
        const composerCard = element && typeof element.closest === 'function'
          ? element.closest('[data-composer-card]')
          : element;
        const onFocus = (event) => {
          if (element && element.contains(event.target)) activeSessionId = sessionId;
        };
        if (composerCard && typeof composerCard.addEventListener === 'function') {
          composerCard.addEventListener('focusin', onFocus, true);
          composerCard.addEventListener('pointerdown', onFocus, true);
        }
        return () => {
          const index = targets.indexOf(entry);
          if (index >= 0) targets.splice(index, 1);
          if (composerCard && typeof composerCard.removeEventListener === 'function') {
            composerCard.removeEventListener('focusin', onFocus, true);
            composerCard.removeEventListener('pointerdown', onFocus, true);
          }
          if (activeSessionId === sessionId) {
            const fallback = targets[targets.length - 1];
            activeSessionId = fallback ? fallback.sessionId : null;
          }
        };
      }

      function conversationService() {
        return (typeof ctx.get === 'function' ? ctx.get('conversation') : undefined) ?? ctx.conversation;
      }

      function resolveSession(sessionId) {
        try {
          const binding = ctx.sessions.binding(sessionId);
          if (!binding) return null;
          const scope = ctx.sessions.scope(sessionId);
          if (!scope) return null;
          const conversation = conversationService();
          if (!conversation || !conversation.input) return null;
          const input = conversation.input.for(scope);
          if (!input || !input.state) return null;
          return { binding, session: binding.session, conversation, input };
        } catch {
          return null;
        }
      }

      function notify(input, level, text) {
        try { input.notify(level, text); } catch { /* session ended */ }
      }

      function focusInput(input) {
        try { input.focus(); } catch { /* session ended */ }
      }

      async function capture(sessionId) {
        if (disposed || state.busy) return;
        const live = resolveSession(sessionId);
        if (!live) return;

        clearHint();
        setBusy(true);
        const abort = new AbortController();
        activeAbort = abort;
        try {
          const response = await fetch(new URL(CAPTURE_PATH, document.baseURI).href, {
            method: 'POST',
            credentials: 'include',
            cache: 'no-store',
            headers: { 'content-type': 'application/json' },
            body: '{}',
            signal: abort.signal,
          });
          if (disposed) return;
          if (response.status === 204) return;
          if (!response.ok) throw new Error('Screenshot capture request failed with HTTP ' + String(response.status));
          const result = await response.json();
          if (!result || result.status !== 'copied') {
            throw new Error('Screenshot capture did not copy an image.');
          }
          // The overlay confirmed the selection by copying the processed image
          // to the Windows clipboard. Deliberately do not add a draft here:
          // the user reviews the overlay, then pastes with Ctrl+V themselves.
          const current = resolveSession(sessionId);
          if (current) focusInput(current.input);
          showHint('copied');
        } catch (error) {
          if (!disposed && !(error && error.name === 'AbortError')) {
            try { console.warn('[dsh-custom-screenshot] capture failed', error); } catch { /* ignore */ }
            const current = resolveSession(sessionId);
            if (current) notify(current.input, 'error', t('notice.failed'));
          }
        } finally {
          if (activeAbort === abort) activeAbort = null;
          if (!disposed) {
            setBusy(false);
            const current = resolveSession(sessionId);
            if (current) focusInput(current.input);
          }
        }
      }

      function captureActive() {
        if (disposed || state.busy) return;
        const target = activeTarget();
        if (!target) return;
        void capture(target.sessionId);
      }

      function canRunShortcut() {
        return !disposed && !state.busy && activeTarget() !== undefined;
      }

      function dispose() {
        if (disposed) return;
        disposed = true;
        try { offCatalog(); } catch { /* ignore */ }
        if (activeAbort) {
          try { activeAbort.abort(); } catch { /* ignore */ }
          activeAbort = null;
        }
        if (hintTimer !== null) {
          clearTimeout(hintTimer);
          hintTimer = null;
        }
        targets.length = 0;
        listeners.clear();
      }

      return {
        getSnapshot,
        subscribe,
        registerTarget,
        capture,
        captureActive,
        canRunShortcut,
        syncShortcut,
        dispose,
      };
    }

    function CaptureButton(props) {
      const { capture, subscribe, getSnapshot, registerTarget, t } = props;
      const snapshot = React.useSyncExternalStore(subscribe, getSnapshot, getSnapshot);
      const rootRef = React.useRef(null);

      React.useEffect(() => {
        if (!rootRef.current) return undefined;
        return registerTarget(props.inputActions, rootRef.current);
      }, [registerTarget, props.inputActions]);

      const tooltip = snapshot.shortcutKeys
        ? t('button.tooltip', { shortcut: snapshot.shortcutKeys })
        : t('button.tooltipNoShortcut');
      const hint = snapshot.hint === 'copied' ? t('toast.copied') : '';

      return h('span', { ref: rootRef, className: 'dsh-custom-screenshot-root' },
        h('style', null, CSS),
        hint ? h('span', {
          className: 'dsh-custom-screenshot-toast',
          role: 'status',
          'aria-live': 'polite',
        }, hint) : null,
        h('button', {
          type: 'button',
          className: 'dsh-custom-screenshot-button',
          'aria-label': tooltip,
          'aria-busy': snapshot.busy ? 'true' : undefined,
          title: tooltip,
          disabled: snapshot.busy,
          onMouseDown: (event) => { if (event.button === 0) event.preventDefault(); },
          onClick: () => { void capture(); },
        }, h(CameraIcon)));
    }

    return {
      inject: ['slots', 'shortcuts', 'locale', 'sessions'],
      apply(ctx) {
        ctx.effect(() => ctx.locale.register(NS, {
          zh: MESSAGES.zh,
          en: MESSAGES.en,
        }), 'dsh-custom-screenshot: dictionaries');
        const t = ctx.locale.bind(NS);
        const controller = createController(ctx, t);
        ctx.effect(() => () => { controller.dispose(); }, 'dsh-custom-screenshot: controller');

        ctx.effect(() => ctx.shortcuts.register({
          id: COMMAND_ID,
          label: () => t('shortcut.label'),
          aliases: ['screenshot', '截图', '截图提问'],
          defaults: {
            'desktop:windows': { code: 'KeyS', modifiers: ['control', 'alt'] },
          },
          regions: ['page', 'editable', 'terminal'],
          modals: [],
          resolve: (context) => {
            if (context && context.modal !== null && context.modal !== undefined) {
              return { status: 'blocked', reason: 'modal' };
            }
            if (!controller.canRunShortcut()) {
              return { status: 'blocked', reason: 'unavailable' };
            }
            return { status: 'handled', run: () => { controller.captureActive(); } };
          },
        }), 'dsh-custom-screenshot: shortcut');
        controller.syncShortcut();

        ctx.slots.inject('conversation.input.left', () => ctx.slots.register({
          name: 'conversation.input.left',
          id: SLOT_ID,
          order: 20,
          locale: NS,
          inject: (sessionId) => ({
            capture: () => controller.capture(sessionId),
            subscribe: controller.subscribe,
            getSnapshot: controller.getSnapshot,
            registerTarget: (inputActions, element) => controller.registerTarget(sessionId, inputActions, element),
          }),
        }, CaptureButton));
      },
    };
  },
});
