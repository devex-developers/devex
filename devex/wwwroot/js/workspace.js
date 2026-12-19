(function () {
  const bootstrapEl = document.getElementById('workspace-bootstrap');
  if (!bootstrapEl) return;

  let bootstrap;
  try {
    bootstrap = JSON.parse(bootstrapEl.textContent || '{}');
  } catch {
    return;
  }

  const scenarioCode = bootstrap.scenarioCode;
  const userId = bootstrap.userId || 'anon';
  const starterFiles = Array.isArray(bootstrap.files) ? bootstrap.files : [];
  const storageKey = `devex:ws:${userId}:${scenarioCode}`;
  const prefsKey = `devex:ws:prefs:v2:${userId}`;
  const draftEndpoint = `/api/workspace/${encodeURIComponent(scenarioCode)}/draft`;
  const AUTOSAVE_DEBOUNCE_MS = 1750;
  const RETRY_BASE_MS = 3000;
  const MAX_RETRY_ATTEMPTS = 5;

  const workspaceRootEl = document.getElementById('workspace-root');
  const appShellEl = document.getElementById('dx-app-shell');
  const workbenchEl = document.getElementById('ws-workbench');
  const consolePanelEl = document.getElementById('ws-console-panel');
  const vSplitterEl = document.getElementById('ws-v-splitter');
  const hSplitterEl = document.getElementById('ws-h-splitter');

  const briefCollapseBtn = document.getElementById('ws-brief-collapse');
  const briefExpandBtn = document.getElementById('ws-brief-expand');
  const zenToggleBtn = document.getElementById('ws-zen-toggle');
  const consoleToggleBtn = document.getElementById('ws-console-toggle');
  const consoleCopyBtn = document.getElementById('ws-console-copy');
  const consoleClearBtn = document.getElementById('ws-console-clear');

  const fileTabsEl = document.getElementById('ws-file-tabs');
  const readonlyBannerEl = document.getElementById('ws-readonly-banner');
  const filePathEl = document.getElementById('ws-file-path');
  const saveStateEl = document.getElementById('ws-save-state');
  const headerSaveStateEl = document.getElementById('ws-header-save-state');
  const headerSaveTextEl = document.getElementById('ws-header-save-text');
  const cursorPosEl = document.getElementById('ws-cursor-pos');
  const editorLoadingEl = document.getElementById('ws-editor-loading');
  const monacoHostEl = document.getElementById('monaco-editor-host');
  const fallbackEditorEl = document.getElementById('fallback-editor');
  const editorStageEl = document.getElementById('ws-editor-stage');
  const toastEl = document.getElementById('ws-toast');
  const squadBadgeEl = document.getElementById('ws-squad-badge');

  const resetDialog = document.getElementById('ws-reset-dialog');
  const resetCancelBtn = document.getElementById('ws-reset-cancel');
  const resetConfirmBtn = document.getElementById('ws-reset-confirm');

  const runBtn = document.getElementById('ws-run-btn');
  const testBtn = document.getElementById('ws-test-btn');
  const resetBtn = document.getElementById('ws-reset-btn');
  const fontDecBtn = document.getElementById('ws-font-dec');
  const fontIncBtn = document.getElementById('ws-font-inc');
  const wrapToggleBtn = document.getElementById('ws-wrap-toggle');
  const themeToggleBtn = document.getElementById('ws-theme-toggle');

  const leftTabs = Array.from(document.querySelectorAll('[data-left-tab]'));
  const briefPane = document.getElementById('ws-pane-brief');
  const testsPane = document.getElementById('ws-pane-tests');
  const testBadgeEl = document.getElementById('ws-test-badge');
  const testProgressFillEl = document.getElementById('ws-test-progress-fill');
  const testSummaryEl = document.getElementById('ws-test-summary');
  const testFilterBarEl = document.getElementById('ws-test-filter-bar');
  const failedFilterNumEl = document.getElementById('ws-failed-filter-num');
  const testFilterBtns = Array.from(document.querySelectorAll('[data-test-filter]'));
  const testListEl = document.getElementById('ws-test-list');

  const consoleTabs = Array.from(document.querySelectorAll('[data-console-tab]'));
  const outputPane = document.getElementById('ws-console-output');
  const problemsPane = document.getElementById('ws-console-problems');
  const stdoutPre = document.getElementById('ws-stdout-pre');
  const problemsCountEl = document.getElementById('ws-problems-count');
  const problemsListEl = document.getElementById('ws-problems-list');
  const consoleMetaEl = document.getElementById('ws-console-meta');

  const MONACO_CDN_BASE = 'https://cdn.jsdelivr.net/npm/monaco-editor@0.52.2/min/vs';

  const fileState = new Map();
  const starterMap = new Map();
  const monacoModels = new Map();

  let activePath = null;
  let editor = null;
  let monacoApi = null;
  let usingFallback = false;

  let fontSize = 13.5;
  let wordWrap = false;
  let darkTheme = true;
  let activeTestFilter = 'all';
  let saveTimer = null;
  let retryTimer = null;
  let retryAttempt = 0;
  let saveInFlight = false;
  let inFlightSavePromise = null;
  let pendingSaveAfterFlight = false;
  let isApplyingExternalChange = false;
  let lastSavedAtIso = null;
  let saveGeneration = 0;
  let unloadDispatched = false;
  let toastTimer = null;
  let executionInFlight = false;

  function applyEditorTheme() {
    if (workspaceRootEl) {
      workspaceRootEl.classList.toggle('is-editor-light', !darkTheme);
    }
    if (themeToggleBtn) {
      themeToggleBtn.textContent = darkTheme ? '☀' : '☾';
      themeToggleBtn.title = darkTheme ? 'Switch to light editor theme' : 'Switch to dark editor theme';
    }
    if (monacoApi) {
      monacoApi.editor.setTheme(darkTheme ? 'vs-dark' : 'vs');
    }
    if (fallbackEditorEl) {
      fallbackEditorEl.style.background = darkTheme ? '#1E1E1E' : '#FFFFFF';
      fallbackEditorEl.style.color = darkTheme ? '#E6EDF3' : '#0B1220';
    }
  }

  function applyTestFilter() {
    if (!testListEl) return;
    testFilterBtns.forEach(btn => {
      const isActive = btn.dataset.testFilter === activeTestFilter;
      btn.classList.toggle('is-active', isActive);
      btn.setAttribute('aria-pressed', String(isActive));
    });
    Array.from(testListEl.children).forEach(item => {
      if (activeTestFilter === 'failed') {
        item.hidden = !item.classList.contains('is-fail');
      } else {
        item.hidden = false;
      }
    });
  }

  function loadPrefs() {
    try {
      return JSON.parse(localStorage.getItem(prefsKey) || '{}');
    } catch {
      return {};
    }
  }

  function savePrefs(patch) {
    try {
      const next = Object.assign(loadPrefs(), patch);
      localStorage.setItem(prefsKey, JSON.stringify(next));
    } catch {
      // ignore
    }
  }

  function showToast(message, isPass) {
    if (!toastEl) return;
    toastEl.textContent = message;
    toastEl.className = 'dx-ws-toast' + (isPass ? ' is-pass' : '');
    toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => {
      toastEl.hidden = true;
    }, 2600);
  }

  let unreadSquadCount = Number(bootstrap.unreadTeamUpdatesCount) || 0;

  function handleTeamUpdateNudge(teamUpdate) {
    if (!teamUpdate || !(teamUpdate.count > 0)) return;
    const addedCount = Number(teamUpdate.count) || 1;
    unreadSquadCount += addedCount;
    if (squadBadgeEl) {
      squadBadgeEl.textContent = unreadSquadCount > 99 ? '99+' : String(unreadSquadCount);
      squadBadgeEl.hidden = unreadSquadCount <= 0;
    }
    if (window.dx && typeof window.dx.incrementNavUnreadCount === 'function') {
      window.dx.incrementNavUnreadCount(addedCount);
    }
    if (!toastEl) return;
    toastEl.innerHTML = '';
    const msgSpan = document.createElement('span');
    msgSpan.style.fontWeight = '400';
    const label = teamUpdate.latestAuthorName
      ? `${teamUpdate.latestAuthorName} (${teamUpdate.latestAuthorTitle || 'Team'})`
      : (teamUpdate.latestAuthorTitle || 'Team');
    msgSpan.innerHTML = `<strong></strong> `;
    msgSpan.firstChild.textContent = `${label}:`;
    msgSpan.append(teamUpdate.preview || 'Posted a team update');
    const link = document.createElement('a');
    link.className = 'dx-ws-toast-link';
    link.href = teamUpdate.dashboardUrl || `/dashboard?scenario=${encodeURIComponent(scenarioCode)}`;
    link.textContent = 'View in Dashboard';
    toastEl.appendChild(msgSpan);
    toastEl.appendChild(link);
    toastEl.className = 'dx-ws-toast is-nudge';
    toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => {
      toastEl.hidden = true;
    }, 5500);
  }

  function relayoutEditor() {
    if (editor) {
      requestAnimationFrame(() => editor.layout());
      setTimeout(() => editor && editor.layout(), 240);
    }
  }

  // Collapsible Brief/Tests Drawer, Console & Focus Mode
  function setLeftPaneOpen(open) {
    if (!workbenchEl) return;
    workbenchEl.classList.toggle('is-left-collapsed', !open);
    if (briefExpandBtn) briefExpandBtn.hidden = open;
    savePrefs({ leftOpen: open });
    updateZenButtonState();
    relayoutEditor();
  }

  function setConsoleCollapsed(collapsed) {
    if (!consolePanelEl) return;
    consolePanelEl.classList.toggle('is-collapsed', collapsed);
    savePrefs({ consoleCollapsed: collapsed });
    updateZenButtonState();
    relayoutEditor();
  }

  function updateZenButtonState() {
    if (!zenToggleBtn || !workbenchEl || !consolePanelEl) return;
    const isZen = workbenchEl.classList.contains('is-left-collapsed')
      && consolePanelEl.classList.contains('is-collapsed');
    zenToggleBtn.setAttribute('aria-pressed', String(isZen));
  }

  function toggleZenMode() {
    if (!workbenchEl || !consolePanelEl) return;
    const isCurrentlyZen = workbenchEl.classList.contains('is-left-collapsed')
      && consolePanelEl.classList.contains('is-collapsed');
    if (isCurrentlyZen) {
      setLeftPaneOpen(true);
      setConsoleCollapsed(false);
    } else {
      setLeftPaneOpen(false);
      setConsoleCollapsed(true);
    }
  }

  // Draggable Splitters (Fitts's Law & user control)
  function initSplitters() {
    if (vSplitterEl && workbenchEl) {
      let dragging = false;
      vSplitterEl.addEventListener('mousedown', e => {
        e.preventDefault();
        dragging = true;
        vSplitterEl.classList.add('is-dragging');
        workbenchEl.classList.add('is-resizing');
      });
      window.addEventListener('mousemove', e => {
        if (!dragging) return;
        const rect = workbenchEl.getBoundingClientRect();
        const width = Math.min(560, Math.max(240, e.clientX - rect.left));
        workbenchEl.style.setProperty('--left-width', `${width}px`);
        if (editor) editor.layout();
      });
      window.addEventListener('mouseup', () => {
        if (!dragging) return;
        dragging = false;
        vSplitterEl.classList.remove('is-dragging');
        workbenchEl.classList.remove('is-resizing');
        const current = workbenchEl.style.getPropertyValue('--left-width');
        if (current) savePrefs({ leftWidth: current });
      });
      vSplitterEl.addEventListener('dblclick', () => {
        workbenchEl.style.setProperty('--left-width', '350px');
        savePrefs({ leftWidth: '350px' });
        relayoutEditor();
      });
    }

    if (hSplitterEl && workbenchEl && consolePanelEl) {
      let dragging = false;
      hSplitterEl.addEventListener('mousedown', e => {
        e.preventDefault();
        if (consolePanelEl.classList.contains('is-collapsed')) {
          setConsoleCollapsed(false);
        }
        dragging = true;
        hSplitterEl.classList.add('is-dragging');
        workbenchEl.classList.add('is-resizing');
      });
      window.addEventListener('mousemove', e => {
        if (!dragging) return;
        const rect = workbenchEl.getBoundingClientRect();
        const maxH = Math.max(200, rect.height * 0.6);
        const height = Math.min(maxH, Math.max(96, rect.bottom - e.clientY - 24));
        workbenchEl.style.setProperty('--console-height', `${height}px`);
        if (editor) editor.layout();
      });
      window.addEventListener('mouseup', () => {
        if (!dragging) return;
        dragging = false;
        hSplitterEl.classList.remove('is-dragging');
        workbenchEl.classList.remove('is-resizing');
        const current = workbenchEl.style.getPropertyValue('--console-height');
        if (current) savePrefs({ consoleHeight: current });
      });
      hSplitterEl.addEventListener('dblclick', () => {
        workbenchEl.style.setProperty('--console-height', '200px');
        savePrefs({ consoleHeight: '200px' });
        relayoutEditor();
      });
    }
  }

  function applySavedPrefs() {
    const p = loadPrefs();
    if (typeof p.leftOpen === 'boolean') setLeftPaneOpen(p.leftOpen);
    if (typeof p.consoleCollapsed === 'boolean') setConsoleCollapsed(p.consoleCollapsed);
    if (typeof p.leftWidth === 'string' && workbenchEl) {
      workbenchEl.style.setProperty('--left-width', p.leftWidth);
    }
    if (typeof p.consoleHeight === 'string' && workbenchEl) {
      workbenchEl.style.setProperty('--console-height', p.consoleHeight);
    }
    if (typeof p.fontSize === 'number') fontSize = Math.min(20, Math.max(11, p.fontSize));
    if (typeof p.wordWrap === 'boolean') {
      wordWrap = p.wordWrap;
      if (wrapToggleBtn) wrapToggleBtn.setAttribute('aria-pressed', String(wordWrap));
    }
    if (typeof p.darkTheme === 'boolean') {
      darkTheme = p.darkTheme;
    }
    applyEditorTheme();
  }

  function setSaveIndicator(state, label, updatedAtIso) {
    if (saveStateEl) {
      saveStateEl.textContent = label;
    }
    if (headerSaveTextEl) {
      headerSaveTextEl.textContent = label;
    }
    if (headerSaveStateEl) {
      headerSaveStateEl.dataset.state = state;
      let titleText = 'Starter code loaded';
      if (state === 'saved') {
        if (updatedAtIso) {
          const dt = new Date(updatedAtIso);
          titleText = Number.isNaN(dt.getTime())
            ? 'Saved to server'
            : `Saved to server · ${dt.toLocaleTimeString()}`;
        } else {
          titleText = 'Saved to server';
        }
      } else if (state === 'dirty') {
        titleText = 'Unsaved changes — click or press Ctrl/Cmd+S to save now';
      } else if (state === 'saving') {
        titleText = 'Saving code to server...';
      } else if (state === 'error') {
        titleText = 'Save failed — retrying automatically (click to retry now)';
      }
      headerSaveStateEl.title = titleText;
    }
  }

  function hasUnsavedChanges() {
    for (const meta of fileState.values()) {
      if (!meta.isReadOnly && meta.content !== meta.savedContent) {
        return true;
      }
    }
    return false;
  }

  function collectEditableFilesSnapshot() {
    const list = [];
    const map = new Map();
    fileState.forEach((meta, path) => {
      if (!meta.isReadOnly) {
        list.push({ path, content: meta.content, language: 'csharp' });
        map.set(path, meta.content);
      }
    });
    return { list, map };
  }

  function loadLegacyLocalStorageDraft() {
    try {
      const raw = localStorage.getItem(storageKey);
      if (!raw) return null;
      const parsed = JSON.parse(raw);
      return parsed && typeof parsed === 'object' && !Array.isArray(parsed) ? parsed : null;
    } catch {
      return null;
    }
  }

  function clearLegacyLocalStorageDraft() {
    try {
      localStorage.removeItem(storageKey);
    } catch {
      // ignore
    }
  }

  function findFileMetaCaseInsensitive(targetPath) {
    if (!targetPath) return null;
    if (fileState.has(targetPath)) return fileState.get(targetPath);
    const lower = targetPath.toLowerCase();
    for (const [path, meta] of fileState.entries()) {
      if (path.toLowerCase() === lower) return meta;
    }
    return null;
  }

  async function persistDraftsToServer(force = false) {
    clearTimeout(saveTimer);
    saveTimer = null;
    clearTimeout(retryTimer);
    retryTimer = null;

    if (!force && !hasUnsavedChanges() && retryAttempt === 0) {
      setSaveIndicator(
        lastSavedAtIso ? 'saved' : 'idle',
        lastSavedAtIso ? 'Saved' : 'Starter loaded',
        lastSavedAtIso);
      return true;
    }

    if (saveInFlight) {
      pendingSaveAfterFlight = true;
      return false;
    }

    const gen = saveGeneration;
    const snapshot = collectEditableFilesSnapshot();
    if (snapshot.list.length === 0) {
      return true;
    }

    saveInFlight = true;
    setSaveIndicator('saving', 'Saving...');

    let res = null;
    const savePromise = window.dx.api('PUT', draftEndpoint, {
      files: snapshot.list,
      language: 'csharp'
    });
    inFlightSavePromise = savePromise;
    try {
      res = await savePromise;
    } catch {
      res = { ok: false, status: 0, data: null };
    } finally {
      saveInFlight = false;
      if (inFlightSavePromise === savePromise) {
        inFlightSavePromise = null;
      }
    }

    if (gen !== saveGeneration) {
      return false;
    }

    if (res && res.ok && res.data) {
      retryAttempt = 0;
      lastSavedAtIso = res.data.updatedAt || new Date().toISOString();
      snapshot.map.forEach((sentContent, path) => {
        const meta = fileState.get(path);
        if (meta) meta.savedContent = sentContent;
      });
      clearLegacyLocalStorageDraft();
      renderFileTabs();

      if (pendingSaveAfterFlight || hasUnsavedChanges()) {
        const flushNow = pendingSaveAfterFlight;
        pendingSaveAfterFlight = false;
        if (hasUnsavedChanges()) {
          if (flushNow) {
            return persistDraftsToServer(true);
          }
          setSaveIndicator('dirty', 'Unsaved changes');
          saveTimer = setTimeout(() => {
            void persistDraftsToServer(false);
          }, AUTOSAVE_DEBOUNCE_MS);
          return true;
        }
      }

      setSaveIndicator('saved', 'Saved', lastSavedAtIso);
      if (res.data.teamUpdate) {
        handleTeamUpdateNudge(res.data.teamUpdate);
      }
      return true;
    }

    pendingSaveAfterFlight = false;
    const status = res ? Number(res.status || 0) : 0;
    const isNonRetryableClientError = status >= 400 && status < 500 && status !== 408 && status !== 429;
    if (isNonRetryableClientError) {
      retryAttempt = 0;
      if (status === 413) {
        setSaveIndicator('error', 'Draft too large');
      } else if (status === 401 || status === 403) {
        setSaveIndicator('error', 'Session expired — sign in');
      } else {
        setSaveIndicator('error', 'Save failed — click to retry');
      }
      return false;
    }

    retryAttempt += 1;
    if (retryAttempt > MAX_RETRY_ATTEMPTS) {
      setSaveIndicator('error', 'Save failed — click to retry');
      return false;
    }

    setSaveIndicator('error', 'Save failed — retrying');
    const delay = Math.min(10000, RETRY_BASE_MS * retryAttempt);
    retryTimer = setTimeout(() => {
      void persistDraftsToServer(false);
    }, delay);
    return false;
  }

  function saveNow() {
    clearTimeout(saveTimer);
    saveTimer = null;
    clearTimeout(retryTimer);
    retryTimer = null;

    if (hasUnsavedChanges() || retryAttempt > 0) {
      return persistDraftsToServer(true);
    }

    setSaveIndicator(
      lastSavedAtIso ? 'saved' : 'idle',
      lastSavedAtIso ? 'Saved' : 'Starter loaded',
      lastSavedAtIso);
    return Promise.resolve(true);
  }

  function onFileContentEdited() {
    if (isApplyingExternalChange) return;
    clearTimeout(saveTimer);
    saveTimer = null;
    clearTimeout(retryTimer);
    retryTimer = null;
    renderFileTabs();

    if (!hasUnsavedChanges()) {
      if (!saveInFlight) {
        setSaveIndicator(
          lastSavedAtIso ? 'saved' : 'idle',
          lastSavedAtIso ? 'Saved' : 'Starter loaded',
          lastSavedAtIso);
      }
      return;
    }

    setSaveIndicator('dirty', 'Unsaved changes');
    saveTimer = setTimeout(() => {
      void persistDraftsToServer(false);
    }, AUTOSAVE_DEBOUNCE_MS);
  }

  function initFiles() {
    starterFiles.forEach(f => {
      const content = f.content || '';
      starterMap.set(f.virtualPath, content);
      fileState.set(f.virtualPath, {
        virtualPath: f.virtualPath,
        content,
        savedContent: content,
        isReadOnly: Boolean(f.isReadOnly),
        isEntryPoint: Boolean(f.isEntryPoint)
      });
    });

    const entry = starterFiles.find(f => f.isEntryPoint) || starterFiles[0];
    activePath = entry ? entry.virtualPath : null;
  }

  async function hydrateInitialDrafts() {
    setSaveIndicator('idle', 'Loading...');

    let res = null;
    try {
      res = await window.dx.api('GET', draftEndpoint);
    } catch {
      res = { ok: false, status: 0, data: null };
    }

    if (res && res.ok && res.data && res.data.hasDraft && Array.isArray(res.data.files) && res.data.files.length > 0) {
      isApplyingExternalChange = true;
      res.data.files.forEach(draftFile => {
        const meta = findFileMetaCaseInsensitive(draftFile.path);
        if (meta && !meta.isReadOnly && typeof draftFile.content === 'string') {
          meta.content = draftFile.content;
          meta.savedContent = draftFile.content;
        }
      });
      isApplyingExternalChange = false;
      clearLegacyLocalStorageDraft();
      lastSavedAtIso = res.data.updatedAt || null;
      setSaveIndicator('saved', 'Saved', lastSavedAtIso);
      renderFileTabs();
      return;
    }

    const legacy = loadLegacyLocalStorageDraft();
    let appliedLegacy = false;
    if (legacy) {
      isApplyingExternalChange = true;
      fileState.forEach((meta, path) => {
        if (!meta.isReadOnly && typeof legacy[path] === 'string') {
          meta.content = legacy[path];
          appliedLegacy = true;
        }
      });
      isApplyingExternalChange = false;
    }

    if (res && res.ok && res.data) {
      if (appliedLegacy && hasUnsavedChanges()) {
        setSaveIndicator('saving', 'Saving...');
        renderFileTabs();
        void persistDraftsToServer(true);
        return;
      }

      if (legacy) {
        clearLegacyLocalStorageDraft();
      }
      setSaveIndicator('idle', 'Starter loaded');
      renderFileTabs();
      return;
    }

    if (appliedLegacy && hasUnsavedChanges()) {
      retryAttempt = 1;
      setSaveIndicator('error', 'Save failed — retrying');
      retryTimer = setTimeout(() => {
        void persistDraftsToServer(false);
      }, RETRY_BASE_MS);
    } else {
      setSaveIndicator('error', 'Load failed — using starter');
    }
    renderFileTabs();
  }

  function isFileModified(path) {
    const meta = fileState.get(path);
    if (!meta || meta.isReadOnly) return false;
    return meta.content !== meta.savedContent;
  }

  function renderFileTabs() {
    if (!fileTabsEl) return;
    fileTabsEl.innerHTML = '';

    fileState.forEach((meta, path) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'dx-ws-file-tab' + (path === activePath ? ' is-active' : '');
      btn.setAttribute('role', 'tab');
      btn.setAttribute('aria-selected', String(path === activePath));
      btn.dataset.path = path;

      const label = document.createElement('span');
      label.textContent = path.split('/').pop() || path;
      btn.title = path;
      btn.appendChild(label);

      if (meta.isReadOnly) {
        const lock = document.createElement('span');
        lock.className = 'dx-ws-file-lock';
        lock.textContent = '🔒';
        lock.title = 'Read-only';
        btn.appendChild(lock);
      } else if (isFileModified(path)) {
        const dirty = document.createElement('span');
        dirty.className = 'dx-ws-file-dirty';
        dirty.title = 'Unsaved changes';
        btn.appendChild(dirty);
      }

      btn.addEventListener('click', () => selectFile(path));
      fileTabsEl.appendChild(btn);
    });
  }

  function selectFile(path, lineNumber, columnNumber) {
    const meta = fileState.get(path);
    if (!meta) return;
    activePath = path;

    if (readonlyBannerEl) readonlyBannerEl.hidden = !meta.isReadOnly;
    if (filePathEl) filePathEl.textContent = path;

    if (editor && monacoModels.has(path)) {
      editor.setModel(monacoModels.get(path));
      editor.updateOptions({ readOnly: meta.isReadOnly });
      if (lineNumber && lineNumber > 0) {
        editor.revealLineInCenter(lineNumber);
        editor.setPosition({ lineNumber, column: columnNumber || 1 });
        editor.focus();
      }
    } else if (usingFallback && fallbackEditorEl) {
      fallbackEditorEl.value = meta.content;
      fallbackEditorEl.readOnly = meta.isReadOnly;
    }

    renderFileTabs();
  }

  function stepFileTab(delta) {
    const paths = Array.from(fileState.keys());
    if (paths.length <= 1) return;
    const idx = Math.max(0, paths.indexOf(activePath));
    const nextIdx = (idx + delta + paths.length) % paths.length;
    selectFile(paths[nextIdx]);
  }

  function selectFileByIndex(oneBasedIndex) {
    const paths = Array.from(fileState.keys());
    const target = paths[oneBasedIndex - 1];
    if (target) selectFile(target);
  }

  function switchLeftTab(tabName) {
    leftTabs.forEach(t => {
      const active = t.dataset.leftTab === tabName;
      t.classList.toggle('is-active', active);
      t.setAttribute('aria-selected', String(active));
    });
    if (briefPane) briefPane.hidden = tabName !== 'brief';
    if (testsPane) testsPane.hidden = tabName !== 'tests';
  }

  function switchConsoleTab(tabName) {
    consoleTabs.forEach(t => {
      const active = t.dataset.consoleTab === tabName;
      t.classList.toggle('is-active', active);
      t.setAttribute('aria-selected', String(active));
    });
    if (outputPane) outputPane.hidden = tabName !== 'output';
    if (problemsPane) problemsPane.hidden = tabName !== 'problems';
  }

  function clearDiagnostics() {
    if (monacoApi) {
      monacoModels.forEach(model => {
        monacoApi.editor.setModelMarkers(model, 'devex-csharp', []);
      });
    }
    if (problemsCountEl) {
      problemsCountEl.textContent = '0';
      problemsCountEl.classList.remove('is-fail');
    }
    if (problemsListEl) {
      problemsListEl.innerHTML = '<p class="dx-ws-muted-note">No compiler errors or warnings.</p>';
    }
  }

  function renderDiagnostics(diagnostics) {
    clearDiagnostics();
    if (!Array.isArray(diagnostics) || diagnostics.length === 0) return;

    const markersByPath = new Map();
    diagnostics.forEach(d => {
      const list = markersByPath.get(d.file) || [];
      list.push(d);
      markersByPath.set(d.file, list);
    });

    if (monacoApi) {
      markersByPath.forEach((items, filePath) => {
        const model = monacoModels.get(filePath);
        if (!model) return;
        const markers = items.map(d => ({
          startLineNumber: Math.max(1, d.line || 1),
          startColumn: Math.max(1, d.column || 1),
          endLineNumber: Math.max(1, d.line || 1),
          endColumn: Math.max(2, (d.column || 1) + 12),
          message: `${d.code}: ${d.message}`,
          severity: d.severity === 'warning'
            ? monacoApi.MarkerSeverity.Warning
            : monacoApi.MarkerSeverity.Error
        }));
        monacoApi.editor.setModelMarkers(model, 'devex-csharp', markers);
      });
    }

    const errorCount = diagnostics.filter(d => d.severity === 'error').length;
    if (problemsCountEl) {
      problemsCountEl.textContent = String(diagnostics.length);
      problemsCountEl.classList.toggle('is-fail', errorCount > 0);
    }

    if (problemsListEl) {
      problemsListEl.innerHTML = '';
      diagnostics.forEach(d => {
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'dx-ws-problem-item';

        const badge = document.createElement('span');
        badge.className = `dx-ws-problem-badge dx-ws-problem-badge--${d.severity === 'warning' ? 'warning' : 'error'}`;
        badge.textContent = d.code || d.severity.toUpperCase();

        const body = document.createElement('div');
        const msg = document.createElement('div');
        msg.textContent = d.message;
        const loc = document.createElement('div');
        loc.className = 'dx-ws-problem-loc';
        loc.textContent = `${d.file} (${d.line}:${d.column})`;

        body.appendChild(msg);
        body.appendChild(loc);
        btn.appendChild(badge);
        btn.appendChild(body);

        btn.addEventListener('click', () => {
          if (fileState.has(d.file)) selectFile(d.file, d.line, d.column);
        });

        problemsListEl.appendChild(btn);
      });
    }
  }

  function setBusy(busy, isTestRun, label) {
    executionInFlight = busy;
    if (runBtn) {
      runBtn.disabled = busy;
      runBtn.classList.toggle('is-loading', busy && !isTestRun);
    }
    if (testBtn) {
      testBtn.disabled = busy;
      testBtn.classList.toggle('is-loading', busy && isTestRun);
    }
    if (testListEl) {
      testListEl.classList.toggle('is-running', busy && isTestRun);
    }
    if (consoleMetaEl && label) consoleMetaEl.textContent = label;
  }

  function collectSubmittedFiles() {
    const files = [];
    fileState.forEach((meta, path) => files.push({ path, content: meta.content }));
    return files;
  }

  async function executeAction(endpoint, isTestRun) {
    if (executionInFlight) return;
    if (hasUnsavedChanges() || retryAttempt > 0) {
      void saveNow();
    }
    setConsoleCollapsed(false);
    setBusy(true, isTestRun, isTestRun ? 'Running unit tests...' : 'Compiling & running...');
    if (stdoutPre) {
      stdoutPre.className = 'dx-ws-pre dx-mono';
      stdoutPre.textContent = isTestRun
        ? 'Executing C# unit tests inside isolated sandbox...'
        : 'Compiling and running C# code inside isolated sandbox...';
    }

    try {
      const res = await window.dx.api('POST', endpoint, { files: collectSubmittedFiles() });

      if (!res.ok || !res.data) {
        const msg = (res.data && res.data.error) || `Request failed (HTTP ${res.status}).`;
        if (stdoutPre) {
          stdoutPre.className = 'dx-ws-pre dx-mono is-err';
          stdoutPre.textContent = msg;
        }
        if (consoleMetaEl) consoleMetaEl.textContent = `Error (HTTP ${res.status})`;
        return;
      }

      const data = res.data;
      renderDiagnostics(data.diagnostics || []);

      const timingParts = [];
      if (data.compileMs > 0) timingParts.push(`build ${data.compileMs}ms`);
      if (data.executionMs > 0) timingParts.push(`run ${data.executionMs}ms`);
      if (data.backend) timingParts.push(data.backend);
      if (data.cached) timingParts.push('cached');
      const timingSummary = timingParts.join(' · ');

      if (!data.compiled) {
        if (stdoutPre) {
          stdoutPre.className = 'dx-ws-pre dx-mono is-err';
          stdoutPre.textContent = data.stderr || 'Compilation failed. Check the Problems tab for details.';
        }
        if (consoleMetaEl) consoleMetaEl.textContent = `Build failed · ${timingSummary}`;
        if (Array.isArray(data.diagnostics) && data.diagnostics.length > 0) {
          switchConsoleTab('problems');
        }
        if (isTestRun && testSummaryEl) {
          testSummaryEl.className = 'dx-ws-test-summary is-fail';
          testSummaryEl.textContent = 'Build failed — fix compiler errors to run unit tests.';
        }
        if (data.teamUpdate) {
          handleTeamUpdateNudge(data.teamUpdate);
        }
        return;
      }

      if (data.timedOut || data.memoryExceeded) {
        if (stdoutPre) {
          stdoutPre.className = 'dx-ws-pre dx-mono is-err';
          stdoutPre.textContent = data.stderr || (data.timedOut ? 'Execution timed out (5s limit).' : 'Memory limit exceeded.');
        }
        if (consoleMetaEl) consoleMetaEl.textContent = `${data.timedOut ? 'Timed out' : 'Memory limit'} · ${timingSummary}`;
        switchConsoleTab('output');
        return;
      }

      if (isTestRun) {
        renderTestResults(data, timingSummary);
      } else {
        const combined = [data.stdout, data.stderr].filter(Boolean).join('\n').trim();
        if (stdoutPre) {
          stdoutPre.className = `dx-ws-pre dx-mono ${data.success ? 'is-ok' : 'is-err'}`;
          stdoutPre.textContent = combined || '(Program exited with no output)';
        }
        if (consoleMetaEl) {
          consoleMetaEl.textContent = `${data.success ? 'Exited 0' : `Exited ${data.exitCode}`} · ${timingSummary}`;
        }
        switchConsoleTab('output');
      }

      if (data.teamUpdate) {
        handleTeamUpdateNudge(data.teamUpdate);
      }
    } finally {
      setBusy(false, isTestRun);
    }
  }

  function renderTestResults(data, timingSummary) {
    const tests = Array.isArray(data.tests) ? data.tests : [];
    const passed = Number(data.passedCount) || 0;
    const total = Number(data.totalCount) || tests.length;
    const pct = total > 0 ? Math.round((passed / total) * 100) : 0;
    const allPassed = total > 0 && passed === total;

    if (testBadgeEl) {
      testBadgeEl.textContent = `${passed}/${total}`;
      testBadgeEl.classList.toggle('is-pass', allPassed);
      testBadgeEl.classList.toggle('is-fail', !allPassed);
    }

    if (testProgressFillEl) {
      testProgressFillEl.style.width = `${pct}%`;
    }

    if (testSummaryEl) {
      testSummaryEl.className = `dx-ws-test-summary ${allPassed ? 'is-pass' : 'is-fail'}`;
      testSummaryEl.textContent = allPassed
        ? `✓ All ${total} unit tests passed! (${timingSummary})`
        : `${passed} of ${total} passed · ${total - passed} failed (${timingSummary})`;
    }

    if (testListEl && tests.length > 0) {
      testListEl.innerHTML = '';
      tests.forEach((t, idx) => {
        const item = document.createElement('div');
        item.className = `dx-ws-test-item is-animated ${t.passed ? 'is-pass' : 'is-fail'}`;
        item.style.setProperty('--i', String(idx));

        const icon = document.createElement('span');
        icon.className = 'dx-ws-test-icon';
        icon.textContent = t.passed ? '✓' : '✕';

        const info = document.createElement('div');
        info.className = 'dx-ws-test-info';

        const head = document.createElement('div');
        head.className = 'dx-ws-test-head';
        const idEl = document.createElement('span');
        idEl.className = 'dx-mono dx-ws-test-id';
        idEl.textContent = `${t.id} · ${t.durationMs}ms`;
        const catEl = document.createElement('span');
        catEl.className = 'dx-ws-test-cat';
        catEl.textContent = t.category || 'TEST';
        head.appendChild(idEl);
        head.appendChild(catEl);

        const nameEl = document.createElement('div');
        nameEl.className = 'dx-ws-test-name';
        nameEl.textContent = t.name;

        info.appendChild(head);
        info.appendChild(nameEl);

        if (!t.passed && t.message) {
          const msgEl = document.createElement('div');
          msgEl.className = 'dx-ws-test-msg';
          msgEl.textContent = t.message;
          info.appendChild(msgEl);
        }

        item.appendChild(icon);
        item.appendChild(info);
        testListEl.appendChild(item);
      });
    }

    const failedCount = Math.max(0, total - passed);
    if (testFilterBarEl) {
      testFilterBarEl.hidden = failedCount === 0;
      if (failedFilterNumEl) failedFilterNumEl.textContent = String(failedCount);
      if (failedCount === 0) activeTestFilter = 'all';
    }
    applyTestFilter();

    const consoleLines = [];
    consoleLines.push(allPassed
      ? `PASS: ${passed}/${total} unit tests passed.`
      : `FAIL: ${passed}/${total} unit tests passed, ${total - passed} failed.`);
    if (data.stdout) consoleLines.push('\n--- Standard Output ---\n' + data.stdout);
    if (data.stderr) consoleLines.push('\n--- Standard Error ---\n' + data.stderr);

    if (stdoutPre) {
      stdoutPre.className = `dx-ws-pre dx-mono ${allPassed ? 'is-ok' : 'is-err'}`;
      stdoutPre.textContent = consoleLines.join('\n');
    }
    if (consoleMetaEl) {
      consoleMetaEl.textContent = `Tests: ${passed}/${total} · ${timingSummary}`;
    }

    setLeftPaneOpen(true);
    switchLeftTab('tests');
    switchConsoleTab('output');

    if (allPassed) {
      showToast(`✓ All ${total} unit tests passed!`, true);
    }
  }

  function enableFallbackEditor() {
    usingFallback = true;
    if (editorLoadingEl) editorLoadingEl.hidden = true;
    if (monacoHostEl) monacoHostEl.hidden = true;
    if (fallbackEditorEl) {
      fallbackEditorEl.hidden = false;
      fallbackEditorEl.addEventListener('input', () => {
        if (!activePath || isApplyingExternalChange) return;
        const meta = fileState.get(activePath);
        if (!meta || meta.isReadOnly) return;
        meta.content = fallbackEditorEl.value;
        onFileContentEdited();
      });
      fallbackEditorEl.addEventListener('keydown', e => {
        if (e.key === 'Tab') {
          e.preventDefault();
          const start = fallbackEditorEl.selectionStart;
          const end = fallbackEditorEl.selectionEnd;
          if (e.shiftKey) {
            const lineStart = fallbackEditorEl.value.lastIndexOf('\n', start - 1) + 1;
            const prefix = fallbackEditorEl.value.slice(lineStart, lineStart + 4);
            const spaces = prefix.match(/^ {1,4}/)?.[0].length || 0;
            if (spaces > 0) {
              fallbackEditorEl.value = fallbackEditorEl.value.slice(0, lineStart) + fallbackEditorEl.value.slice(lineStart + spaces);
              fallbackEditorEl.selectionStart = Math.max(lineStart, start - spaces);
              fallbackEditorEl.selectionEnd = Math.max(lineStart, end - spaces);
              fallbackEditorEl.dispatchEvent(new Event('input'));
            }
          } else {
            fallbackEditorEl.value = fallbackEditorEl.value.substring(0, start) + '    ' + fallbackEditorEl.value.substring(end);
            fallbackEditorEl.selectionStart = fallbackEditorEl.selectionEnd = start + 4;
            fallbackEditorEl.dispatchEvent(new Event('input'));
          }
        }
      });
    }
    if (activePath) selectFile(activePath);
  }

  function initMonaco(hydrationPromise) {
    let settled = false;
    const fallbackTimeout = setTimeout(async () => {
      if (!settled) {
        settled = true;
        await hydrationPromise;
        enableFallbackEditor();
      }
    }, 6000);

    const loaderScript = document.createElement('script');
    loaderScript.src = `${MONACO_CDN_BASE}/loader.js`;
    loaderScript.async = true;

    loaderScript.onerror = async () => {
      if (!settled) {
        settled = true;
        clearTimeout(fallbackTimeout);
        await hydrationPromise;
        enableFallbackEditor();
      }
    };

    loaderScript.onload = async () => {
      if (typeof window.require !== 'function') {
        if (!settled) {
          settled = true;
          clearTimeout(fallbackTimeout);
          await hydrationPromise;
          enableFallbackEditor();
        }
        return;
      }

      window.MonacoEnvironment = {
        getWorkerUrl: function () {
          const proxy = `self.MonacoEnvironment = { baseUrl: '${MONACO_CDN_BASE}/..' }; importScripts('${MONACO_CDN_BASE}/base/worker/workerMain.js');`;
          return `data:text/javascript;charset=utf-8,${encodeURIComponent(proxy)}`;
        }
      };

      window.require.config({ paths: { vs: MONACO_CDN_BASE } });
      window.require(['vs/editor/editor.main'], async monaco => {
        if (settled) return;
        settled = true;
        clearTimeout(fallbackTimeout);
        await hydrationPromise;
        monacoApi = monaco;

        fileState.forEach((meta, path) => {
          const uri = monaco.Uri.parse(`inmemory://devex/${scenarioCode}/${path}`);
          const model = monaco.editor.createModel(meta.content, 'csharp', uri);
          model.onDidChangeContent(() => {
            if (meta.isReadOnly || isApplyingExternalChange) return;
            meta.content = model.getValue();
            onFileContentEdited();
          });
          monacoModels.set(path, model);
        });

        editor = monaco.editor.create(monacoHostEl, {
          model: activePath ? monacoModels.get(activePath) : null,
          language: 'csharp',
          theme: darkTheme ? 'vs-dark' : 'vs',
          automaticLayout: true,
          fontSize,
          wordWrap: wordWrap ? 'on' : 'off',
          fontFamily: '"JetBrains Mono", ui-monospace, SFMono-Regular, Menlo, Consolas, monospace',
          fontLigatures: true,
          minimap: { enabled: false },
          scrollBeyondLastLine: false,
          smoothScrolling: true,
          cursorBlinking: 'smooth',
          cursorSmoothCaretAnimation: 'on',
          tabSize: 4,
          insertSpaces: true,
          roundedSelection: true,
          renderWhitespace: 'selection',
          padding: { top: 12, bottom: 12 }
        });

        editor.onDidChangeCursorPosition(e => {
          if (cursorPosEl) {
            cursorPosEl.textContent = `Ln ${e.position.lineNumber}, Col ${e.position.column}`;
          }
        });

        editor.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyCode.KeyS, () => {
          saveNow();
        });
        editor.addCommand(monaco.KeyMod.WinCtrl | monaco.KeyMod.Alt | monaco.KeyCode.LeftArrow, () => {
          stepFileTab(-1);
        });
        editor.addCommand(monaco.KeyMod.WinCtrl | monaco.KeyMod.Alt | monaco.KeyCode.RightArrow, () => {
          stepFileTab(1);
        });
        editor.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyCode.Enter, () => {
          executeAction(`/api/workspace/${encodeURIComponent(scenarioCode)}/run`, false);
        });
        editor.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyMod.Shift | monaco.KeyCode.Enter, () => {
          executeAction(`/api/workspace/${encodeURIComponent(scenarioCode)}/test`, true);
        });

        if (typeof ResizeObserver !== 'undefined' && editorStageEl) {
          new ResizeObserver(() => editor && editor.layout()).observe(editorStageEl);
        }

        if (editorLoadingEl) editorLoadingEl.hidden = true;
        if (activePath) selectFile(activePath);
        relayoutEditor();
      }, async () => {
        if (!settled) {
          settled = true;
          clearTimeout(fallbackTimeout);
          await hydrationPromise;
          enableFallbackEditor();
        }
      });
    };

    document.head.appendChild(loaderScript);
  }

  // Controls
  if (briefCollapseBtn) {
    briefCollapseBtn.addEventListener('click', () => setLeftPaneOpen(false));
  }

  if (briefExpandBtn) {
    briefExpandBtn.addEventListener('click', () => setLeftPaneOpen(true));
  }

  if (zenToggleBtn) {
    zenToggleBtn.addEventListener('click', toggleZenMode);
  }

  if (consoleToggleBtn) {
    consoleToggleBtn.addEventListener('click', () => {
      setConsoleCollapsed(!consolePanelEl.classList.contains('is-collapsed'));
    });
  }

  if (consoleCopyBtn && stdoutPre) {
    consoleCopyBtn.addEventListener('click', async () => {
      const text = stdoutPre.textContent || '';
      if (!text.trim()) return;
      try {
        await navigator.clipboard.writeText(text);
        showToast('Console output copied');
      } catch {
        showToast('Unable to copy to clipboard');
      }
    });
  }

  if (consoleClearBtn && stdoutPre) {
    consoleClearBtn.addEventListener('click', () => {
      stdoutPre.className = 'dx-ws-pre dx-mono';
      stdoutPre.textContent = '';
      if (consoleMetaEl) consoleMetaEl.textContent = 'Cleared';
    });
  }

  leftTabs.forEach(t => t.addEventListener('click', () => switchLeftTab(t.dataset.leftTab)));
  consoleTabs.forEach(t => t.addEventListener('click', () => {
    setConsoleCollapsed(false);
    switchConsoleTab(t.dataset.consoleTab);
  }));

  if (runBtn) {
    runBtn.addEventListener('click', () =>
      executeAction(`/api/workspace/${encodeURIComponent(scenarioCode)}/run`, false));
  }

  if (testBtn) {
    testBtn.addEventListener('click', () =>
      executeAction(`/api/workspace/${encodeURIComponent(scenarioCode)}/test`, true));
  }

  async function performReset() {
    const gen = ++saveGeneration;
    clearTimeout(saveTimer);
    saveTimer = null;
    clearTimeout(retryTimer);
    retryTimer = null;
    pendingSaveAfterFlight = false;
    retryAttempt = 0;

    isApplyingExternalChange = true;
    fileState.forEach((meta, path) => {
      if (meta.isReadOnly) return;
      const original = starterMap.get(path) || '';
      meta.content = original;
      meta.savedContent = original;
      if (monacoModels.has(path)) monacoModels.get(path).setValue(original);
    });
    if (usingFallback && fallbackEditorEl && activePath) {
      fallbackEditorEl.value = fileState.get(activePath).content;
    }
    isApplyingExternalChange = false;

    clearLegacyLocalStorageDraft();
    clearDiagnostics();
    renderFileTabs();
    setSaveIndicator('saving', 'Saving...');

    if (inFlightSavePromise) {
      try {
        await inFlightSavePromise;
      } catch {
        // ignore in-flight save failure before resetting on server
      }
      if (gen !== saveGeneration) {
        return;
      }
    }

    let res = null;
    try {
      res = await window.dx.api('DELETE', draftEndpoint);
    } catch {
      res = { ok: false, status: 0, data: null };
    }

    if (gen !== saveGeneration) {
      return;
    }

    if (res && res.ok) {
      lastSavedAtIso = null;
      setSaveIndicator('idle', 'Reset to starter');
      showToast('Starter code restored');
      return;
    }

    setSaveIndicator('error', 'Save failed — retrying');
    retryTimer = setTimeout(async () => {
      if (gen !== saveGeneration || hasUnsavedChanges()) return;
      try {
        const retryRes = await window.dx.api('DELETE', draftEndpoint);
        if (gen !== saveGeneration || hasUnsavedChanges()) return;
        if (retryRes && retryRes.ok) {
          lastSavedAtIso = null;
          setSaveIndicator('idle', 'Reset to starter');
        }
      } catch {
        // leave indicator in error state until next edit or manual action
      }
    }, RETRY_BASE_MS);
  }

  if (resetBtn) {
    resetBtn.addEventListener('click', () => {
      if (resetDialog && typeof resetDialog.showModal === 'function') {
        resetDialog.showModal();
      } else if (window.confirm('Reset all editable files back to the original starter code?')) {
        performReset();
      }
    });
  }

  if (resetCancelBtn && resetDialog) {
    resetCancelBtn.addEventListener('click', () => resetDialog.close());
    resetDialog.addEventListener('click', e => {
      if (e.target === resetDialog) resetDialog.close();
    });
  }

  if (resetConfirmBtn && resetDialog) {
    resetConfirmBtn.addEventListener('click', () => {
      resetDialog.close();
      performReset();
    });
  }

  testFilterBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      activeTestFilter = btn.dataset.testFilter || 'all';
      applyTestFilter();
    });
  });

  if (fontDecBtn) {
    fontDecBtn.addEventListener('click', () => {
      fontSize = Math.max(11, fontSize - 1);
      savePrefs({ fontSize });
      if (editor) editor.updateOptions({ fontSize });
      if (fallbackEditorEl) fallbackEditorEl.style.fontSize = `${fontSize}px`;
    });
  }

  if (fontIncBtn) {
    fontIncBtn.addEventListener('click', () => {
      fontSize = Math.min(20, fontSize + 1);
      savePrefs({ fontSize });
      if (editor) editor.updateOptions({ fontSize });
      if (fallbackEditorEl) fallbackEditorEl.style.fontSize = `${fontSize}px`;
    });
  }

  if (wrapToggleBtn) {
    wrapToggleBtn.addEventListener('click', () => {
      wordWrap = !wordWrap;
      savePrefs({ wordWrap });
      wrapToggleBtn.setAttribute('aria-pressed', String(wordWrap));
      if (editor) editor.updateOptions({ wordWrap: wordWrap ? 'on' : 'off' });
      if (fallbackEditorEl) fallbackEditorEl.style.whiteSpace = wordWrap ? 'pre-wrap' : 'pre';
    });
  }

  if (themeToggleBtn) {
    themeToggleBtn.addEventListener('click', () => {
      darkTheme = !darkTheme;
      savePrefs({ darkTheme });
      applyEditorTheme();
    });
  }

  // Global IDE keyboard shortcuts
  // (Standard editing shortcuts — Undo ⌘Z, Redo ⇧⌘Z/Ctrl+Y, Copy/Cut/Paste ⌘C/X/V,
  //  Select All ⌘A, Find/Replace ⌘F/⌥⌘F, Comment ⌘/ — are natively handled by Monaco.)
  document.addEventListener('keydown', e => {
    // Ctrl + Option/Alt + Left/Right: previous / next file tab (VS Code Web / Firebase Studio)
    if (e.ctrlKey && e.altKey && !e.metaKey && !e.shiftKey) {
      if (e.key === 'ArrowLeft') {
        e.preventDefault();
        stepFileTab(-1);
        return;
      }
      if (e.key === 'ArrowRight') {
        e.preventDefault();
        stepFileTab(1);
        return;
      }
    }

    // Option/Alt + 1..9: jump directly to file tab 1..9 (uses e.code for macOS Option compatibility)
    if (e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey && /^Digit[1-9]$/.test(e.code)) {
      const idx = Number(e.code.slice(5));
      if (idx <= fileState.size) {
        e.preventDefault();
        selectFileByIndex(idx);
      }
      return;
    }

    if (!(e.ctrlKey || e.metaKey)) return;
    const key = e.key.toLowerCase();

    if (key === 's') {
      e.preventDefault();
      saveNow();
      return;
    }

    if (e.key === '\\') {
      e.preventDefault();
      setLeftPaneOpen(workbenchEl.classList.contains('is-left-collapsed'));
      return;
    }

    if (key === 'j') {
      e.preventDefault();
      setConsoleCollapsed(!consolePanelEl.classList.contains('is-collapsed'));
      return;
    }

    if (e.key === 'Enter') {
      if (editor && editor.hasTextFocus()) return;
      e.preventDefault();
      if (e.shiftKey) {
        executeAction(`/api/workspace/${encodeURIComponent(scenarioCode)}/test`, true);
      } else {
        executeAction(`/api/workspace/${encodeURIComponent(scenarioCode)}/run`, false);
      }
    }
  });

  function flushOnUnload() {
    if (unloadDispatched || !hasUnsavedChanges()) return;
    unloadDispatched = true;
    setTimeout(() => { unloadDispatched = false; }, 1500);

    clearTimeout(saveTimer);
    saveTimer = null;
    clearTimeout(retryTimer);
    retryTimer = null;

    const snapshot = collectEditableFilesSnapshot();
    if (snapshot.list.length === 0) return;

    const bodyJson = JSON.stringify({
      files: snapshot.list,
      language: 'csharp'
    });
    const headers = { 'Content-Type': 'application/json' };
    const csrfToken = window.dx && typeof window.dx.getCsrfToken === 'function'
      ? window.dx.getCsrfToken()
      : '';
    if (csrfToken) {
      headers['RequestVerificationToken'] = csrfToken;
    }

    try {
      const byteSize = new Blob([bodyJson]).size;
      fetch(draftEndpoint, {
        method: 'PUT',
        headers,
        body: bodyJson,
        credentials: 'same-origin',
        keepalive: byteSize <= 60000
      }).catch(() => { });
    } catch {
      // ignore unload fetch failures
    }
  }

  if (headerSaveStateEl) {
    headerSaveStateEl.addEventListener('click', () => {
      const state = headerSaveStateEl.dataset.state;
      if (state === 'error' || state === 'dirty') {
        void saveNow();
      }
    });
  }

  window.addEventListener('beforeunload', flushOnUnload);
  window.addEventListener('pagehide', flushOnUnload);
  window.addEventListener('pageshow', () => { unloadDispatched = false; });

  initFiles();
  applySavedPrefs();
  initSplitters();
  renderFileTabs();
  const hydrationPromise = hydrateInitialDrafts();
  initMonaco(hydrationPromise);
})();
