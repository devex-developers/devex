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
  const isPreviewMode = Boolean(bootstrap.isPreviewMode);
  const starterFiles = Array.isArray(bootstrap.files) ? bootstrap.files : [];
  const storageKey = `devex:ws:${userId}:${scenarioCode}`;
  const prefsKey = `devex:ws:prefs:v2:${userId}`;
  const draftEndpoint = `/api/workspace/${encodeURIComponent(scenarioCode)}/draft`;
  const submissionsEndpoint = `/api/workspace/${encodeURIComponent(scenarioCode)}/submissions`;
  const AUTOSAVE_DEBOUNCE_MS = 1750;
  const RETRY_BASE_MS = 3000;
  const MAX_RETRY_ATTEMPTS = 5;

  const workspaceRootEl = document.getElementById('workspace-root');
  const appShellEl = document.getElementById('dx-app-shell');
  const workbenchEl = document.getElementById('ws-workbench');
  const previewBannerEl = document.getElementById('ws-preview-banner');
  const previewCloseBtn = document.getElementById('ws-preview-close');
  if (previewBannerEl) {
    try {
      if (sessionStorage.getItem('devex:wsPreviewBannerDismissed') === '1') {
        previewBannerEl.hidden = true;
      }
    } catch { /* ignore */ }
    if (previewCloseBtn) {
      previewCloseBtn.addEventListener('click', () => {
        previewBannerEl.hidden = true;
        try { sessionStorage.setItem('devex:wsPreviewBannerDismissed', '1'); } catch { /* ignore */ }
        relayoutEditor();
      });
    }
  }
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
  const teamToggleBtn = document.getElementById('ws-team-toggle');
  const teamBackdropEl = document.getElementById('ws-team-backdrop');
  const teamDrawerEl = document.getElementById('ws-team-drawer');
  const teamTitleEl = document.getElementById('ws-team-title');
  const teamSubEl = document.getElementById('ws-team-sub');
  const teamMarkReadBtn = document.getElementById('ws-team-mark-read');
  const teamCloseBtn = document.getElementById('ws-team-close');
  const teamStreamEl = document.getElementById('ws-team-stream');
  const teamComposerEl = document.getElementById('ws-team-composer');
  const teamFormEl = document.getElementById('ws-team-form');
  const teamSummaryInput = document.getElementById('ws-team-summary');
  const teamBlockersInput = document.getElementById('ws-team-blockers');
  const teamErrorEl = document.getElementById('ws-team-error');
  const teamCharCountEl = document.getElementById('ws-team-char-count');
  const teamSendBtn = document.getElementById('ws-team-send');

  const resetDialog = document.getElementById('ws-reset-dialog');
  const resetCancelBtn = document.getElementById('ws-reset-cancel');
  const resetConfirmBtn = document.getElementById('ws-reset-confirm');

  const submitDialog = document.getElementById('ws-submit-dialog');
  const submitTitleEl = document.getElementById('ws-submit-title');
  const submitAttemptPillEl = document.getElementById('ws-submit-attempt-pill');
  const submitDescEl = document.getElementById('ws-submit-desc');
  const submitContextEl = document.getElementById('ws-submit-context');
  const revisionNoteInput = document.getElementById('ws-revision-note-input');
  const revisionNoteCountEl = document.getElementById('ws-revision-note-count');
  const submitCancelBtn = document.getElementById('ws-submit-cancel');
  const submitConfirmBtn = document.getElementById('ws-submit-confirm');

  const restoreDialog = document.getElementById('ws-restore-dialog');
  const restoreBodyEl = document.getElementById('ws-restore-body');
  const restoreCancelBtn = document.getElementById('ws-restore-cancel');
  const restoreConfirmBtn = document.getElementById('ws-restore-confirm');

  const runBtn = document.getElementById('ws-run-btn');
  const testBtn = document.getElementById('ws-test-btn');
  const resetBtn = document.getElementById('ws-reset-btn');
  const editorOptsWrap = document.getElementById('ws-editor-opts-wrap');
  const editorOptsBtn = document.getElementById('ws-editor-opts-btn');
  const editorOptsMenu = document.getElementById('ws-editor-opts-menu');
  const fontSizeValEl = document.getElementById('ws-font-size-val');
  const fontDecBtn = document.getElementById('ws-font-dec');
  const fontIncBtn = document.getElementById('ws-font-inc');
  const wrapToggleBtn = document.getElementById('ws-wrap-toggle');
  const themeToggleBtn = document.getElementById('ws-theme-toggle');

  const leftTabs = Array.from(document.querySelectorAll('[data-left-tab]'));
  const briefPane = document.getElementById('ws-pane-brief');
  const testsPane = document.getElementById('ws-pane-tests');
  const historyPane = document.getElementById('ws-pane-history');
  const prDrawerEl = document.getElementById('ws-pr-drawer');
  const prDrawerTitleEl = document.getElementById('ws-pr-drawer-title');
  const prBackdropEl = document.getElementById('ws-pr-backdrop');
  const prCloseBtn = document.getElementById('ws-pr-close');
  const prTopBtn = document.getElementById('ws-pr-top-btn');
  const prTopLabelEl = document.getElementById('ws-pr-top-label');
  const prErrorEl = document.getElementById('ws-pr-error');
  const prReviewingEl = document.getElementById('ws-pr-reviewing');
  const prReviewingSubEl = document.getElementById('ws-pr-reviewing-sub');
  const prStepCiEl = document.getElementById('ws-pr-step-ci');
  const prStepReviewEl = document.getElementById('ws-pr-step-review');
  const prLoadingEl = document.getElementById('ws-pr-loading');
  const prOpenViewEl = document.getElementById('ws-pr-open-view');
  const prDefaultBranchEl = document.getElementById('ws-pr-default-branch');
  const prOpenFormEl = document.getElementById('ws-pr-open-form');
  const prTitleInputEl = document.getElementById('ws-pr-title-input');
  const prDescInputEl = document.getElementById('ws-pr-desc-input');
  const prOpenSubmitBtn = document.getElementById('ws-pr-open-submit');
  const prActiveViewEl = document.getElementById('ws-pr-active-view');
  const prHeaderEl = document.getElementById('ws-pr-header');
  const prMergedBannerEl = document.getElementById('ws-pr-merged-banner');
  const prActionsEl = document.getElementById('ws-pr-actions');
  const prPushBtn = document.getElementById('ws-pr-push-btn');
  const prMergeBtn = document.getElementById('ws-pr-merge-btn');
  const prReviewPillEl = document.getElementById('ws-pr-review-pill');
  const prDiffPillEl = document.getElementById('ws-pr-diff-pill');
  const prSubtabBtns = Array.from(document.querySelectorAll('[data-pr-subtab]'));
  const prReviewViewEl = document.getElementById('ws-pr-review-view');
  const prDiffViewEl = document.getElementById('ws-pr-diff-view');
  const prCommentsEl = document.getElementById('ws-pr-comments');
  const prCommentFormEl = document.getElementById('ws-pr-comment-form');
  const prCommentInputEl = document.getElementById('ws-pr-comment-input');
  const prCommentSubmitBtn = document.getElementById('ws-pr-comment-submit');
  const prEndpoint = `/api/workspace/${encodeURIComponent(scenarioCode)}/pull-request`;
  let prDrawerOpen = false;
  let prLoaded = false;
  let prData = null;

  const boardToggleBtn = document.getElementById('ws-board-toggle');
  const boardCountEl = document.getElementById('ws-board-count');
  const activeTicketStorageKey = scenarioCode ? `devex_active_ticket_${scenarioCode}` : '';
  const boardBackdropEl = document.getElementById('ws-board-backdrop');
  const boardDrawerEl = document.getElementById('ws-board-drawer');
  const boardSubEl = document.getElementById('ws-board-sub');
  const boardCloseBtn = document.getElementById('ws-board-close');
  const boardProgressFillEl = document.getElementById('ws-board-progress-fill');
  const boardErrorEl = document.getElementById('ws-board-error');
  const boardLoadingEl = document.getElementById('ws-board-loading');
  const boardGridViewEl = document.getElementById('ws-board-grid-view');
  const boardSearchInput = document.getElementById('ws-board-search');
  const boardFilterBtns = Array.from(document.querySelectorAll('[data-ws-board-filter]'));
  const boardKanbanEl = document.getElementById('ws-board-kanban');
  const boardDetailViewEl = document.getElementById('ws-board-detail-view');
  const boardDetailBackBtn = document.getElementById('ws-board-detail-back');
  const boardDetailKeyEl = document.getElementById('ws-board-detail-key');
  const boardDetailReqEl = document.getElementById('ws-board-detail-req');
  const boardDetailSubStatusEl = document.getElementById('ws-board-detail-substatus');
  const boardDetailMetaEl = document.getElementById('ws-board-detail-meta');
  const boardDetailStatusControlsEl = document.getElementById('ws-board-detail-status-controls');
  const boardDetailReadonlyStatusEl = document.getElementById('ws-board-detail-readonly-status');
  const boardDetailStatusBtns = Array.from(document.querySelectorAll('[data-ws-detail-status]'));
  const boardDetailNoteToggleBtn = document.getElementById('ws-board-note-toggle');
  const boardDetailNoteInput = document.getElementById('ws-board-detail-note');
  const boardDetailTitleEl = document.getElementById('ws-board-detail-title');
  const boardDetailDescEl = document.getElementById('ws-board-detail-desc');
  const boardDetailCriteriaSecEl = document.getElementById('ws-board-detail-criteria-sec');
  const boardDetailCriteriaEl = document.getElementById('ws-board-detail-criteria');
  const boardDetailHistoryEl = document.getElementById('ws-board-detail-history');
  const specReqCards = Array.from(document.querySelectorAll('.dx-ws-req-card[data-req-id]'));
  let initialUrlTaskFocused = false;
  const boardPopoverEl = document.getElementById('ws-board-status-popover');
  const boardPopoverItems = boardPopoverEl
    ? Array.from(boardPopoverEl.querySelectorAll('[data-ws-popover-status]'))
    : [];
  const boardEndpoint = `/api/simulations/${encodeURIComponent(scenarioCode)}/tasks`;
  let boardDrawerOpen = false;
  let boardLoaded = false;
  let boardReadOnly = false;
  let boardTasks = [];
  let boardProgress = bootstrap.taskProgress || null;
  let activeTicketId = '';
  let activeBoardFilter = 'all';
  let activeBoardTaskId = null;
  let draggedBoardTaskId = null;
  let boardPopoverTaskId = null;
  let boardPopoverTrigger = null;
  const expandedBoardAcIds = new Set();
  const historyBadgeEl = document.getElementById('ws-history-badge');
  const revisionBannerEl = document.getElementById('ws-revision-banner');
  const revisionBannerTextEl = document.getElementById('ws-revision-banner-text');
  const revisionBannerCloseBtn = document.getElementById('ws-revision-banner-close');
  const historyListViewEl = document.getElementById('ws-history-list-view');
  const historyDetailViewEl = document.getElementById('ws-history-detail-view');
  const historyOverviewEl = document.getElementById('ws-history-overview');
  const histBestScoreEl = document.getElementById('ws-hist-best-score');
  const histTotalAttemptsEl = document.getElementById('ws-hist-total-attempts');
  const histLatestStatusEl = document.getElementById('ws-hist-latest-status');
  const histBestBarEl = document.getElementById('ws-hist-best-bar');
  const historyEmptyEl = document.getElementById('ws-history-empty');
  const histFirstPrBtn = document.getElementById('ws-hist-first-pr');
  const historyListEl = document.getElementById('ws-history-list');
  const histBackBtn = document.getElementById('ws-hist-back-btn');
  const histRestoreBtn = document.getElementById('ws-hist-restore-btn');
  const histDetailContentEl = document.getElementById('ws-hist-detail-content');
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
  const submissionDetailCache = new Map();

  let historyData = null;
  let historyLoaded = false;
  let activeDetailId = null;
  let revisingFrom = null;
  let pendingRestoreTarget = null;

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

  const THEME_SUN_SVG = '<svg width="14" height="14" viewBox="0 0 16 16" fill="none" aria-hidden="true"><circle cx="8" cy="8" r="3.2" stroke="currentColor" stroke-width="1.4"/><path d="M8 1.75v1.5M8 12.75v1.5M1.75 8h1.5M12.75 8h1.5M3.58 3.58l1.06 1.06M11.36 11.36l1.06 1.06M12.42 3.58l-1.06 1.06M4.64 11.36l-1.06 1.06" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg>';
  const THEME_MOON_SVG = '<svg width="14" height="14" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M13.2 9.8A5.4 5.4 0 0 1 6.2 2.8a5.4 5.4 0 1 0 7 7Z" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round"/></svg>';

  function applyEditorTheme() {
    if (workspaceRootEl) {
      workspaceRootEl.classList.toggle('is-editor-light', !darkTheme);
    }
    if (themeToggleBtn) {
      themeToggleBtn.innerHTML = darkTheme ? THEME_SUN_SVG : THEME_MOON_SVG;
      themeToggleBtn.title = darkTheme ? 'Switch to light editor theme' : 'Switch to dark editor theme';
      themeToggleBtn.setAttribute('aria-label', themeToggleBtn.title);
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

  function hideToast() {
    if (!toastEl) return;
    clearTimeout(toastTimer);
    toastEl.hidden = true;
  }

  function createToastCloseBtn() {
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'dx-ws-toast-close';
    btn.setAttribute('aria-label', 'Dismiss notification');
    btn.textContent = '×';
    btn.addEventListener('click', hideToast);
    return btn;
  }

  function showToast(message, isPass) {
    if (!toastEl) return;
    toastEl.innerHTML = '';
    const textSpan = document.createElement('span');
    textSpan.textContent = message;
    toastEl.append(textSpan, createToastCloseBtn());
    toastEl.className = 'dx-ws-toast' + (isPass ? ' is-pass' : '');
    toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(hideToast, 3200);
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
    const link = document.createElement('button');
    link.type = 'button';
    link.className = 'dx-ws-toast-link';
    link.style.background = 'none';
    link.style.border = '0';
    link.style.padding = '0';
    link.style.font = 'inherit';
    link.style.cursor = 'pointer';
    link.textContent = 'Open Team';
    link.addEventListener('click', () => {
      hideToast();
      setTeamDrawerOpen(true);
    });
    toastEl.append(msgSpan, link, createToastCloseBtn());
    toastEl.className = 'dx-ws-toast is-nudge';
    toastEl.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(hideToast, 5500);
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
        const width = Math.min(700, Math.max(240, e.clientX - rect.left));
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
    if (fontSizeValEl) fontSizeValEl.textContent = `${fontSize}px`;
    if (typeof p.wordWrap === 'boolean') {
      wordWrap = p.wordWrap;
      if (wrapToggleBtn) {
        wrapToggleBtn.setAttribute('aria-pressed', String(wordWrap));
        wrapToggleBtn.setAttribute('aria-checked', String(wordWrap));
      }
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
    if (isPreviewMode) {
      setSaveIndicator('idle', 'Preview (not saved)');
      return true;
    }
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
      language: 'csharp',
      activeTaskId: activeTicketId || null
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
      if (res.data.taskUpdate) {
        syncTaskFromServer(res.data.taskUpdate);
      }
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
    if (isPreviewMode) {
      setSaveIndicator('idle', 'Preview (not saved)');
      return Promise.resolve(true);
    }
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
    if (isPreviewMode) {
      renderFileTabs();
      setSaveIndicator('idle', 'Preview (not saved)');
      return;
    }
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
    if (isPreviewMode) {
      setSaveIndicator('idle', 'Preview (not saved)');
      renderFileTabs();
      return;
    }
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
      if (active && typeof t.scrollIntoView === 'function') {
        t.scrollIntoView({ block: 'nearest', inline: 'nearest' });
      }
    });
    if (briefPane) briefPane.hidden = tabName !== 'brief';
    if (testsPane) testsPane.hidden = tabName !== 'tests';
    if (historyPane) historyPane.hidden = tabName !== 'history';
    if (tabName === 'history' && !historyLoaded) {
      void loadSubmissionHistory();
    }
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

  function setBusy(busy, mode, label) {
    executionInFlight = busy;
    const resolvedMode = typeof mode === 'boolean' ? (mode ? 'test' : 'run') : mode;
    if (runBtn) {
      runBtn.disabled = busy;
      runBtn.classList.toggle('is-loading', busy && resolvedMode === 'run');
    }
    if (testBtn) {
      testBtn.disabled = busy;
      testBtn.classList.toggle('is-loading', busy && resolvedMode === 'test');
    }
    if (testListEl) {
      testListEl.classList.toggle('is-running', busy && (resolvedMode === 'test' || resolvedMode === 'submit'));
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
        idEl.className = 'dx-id dx-ws-test-id';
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

    if (isPreviewMode) {
      setSaveIndicator('idle', 'Preview (not saved)');
      showToast('Starter code reset locally (Preview Mode).');
      return;
    }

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

  function setEditorOptsOpen(open) {
    if (!editorOptsMenu || !editorOptsBtn) return;
    editorOptsMenu.hidden = !open;
    editorOptsBtn.setAttribute('aria-expanded', String(open));
  }

  if (editorOptsBtn && editorOptsMenu) {
    editorOptsBtn.addEventListener('click', e => {
      e.stopPropagation();
      setEditorOptsOpen(editorOptsMenu.hidden);
    });
    document.addEventListener('click', e => {
      if (editorOptsWrap && !editorOptsWrap.contains(e.target)) {
        setEditorOptsOpen(false);
      }
    });
    document.addEventListener('keydown', e => {
      if (e.key === 'Escape' && !editorOptsMenu.hidden) {
        setEditorOptsOpen(false);
        editorOptsBtn.focus();
      }
    });
  }

  if (resetBtn) {
    resetBtn.addEventListener('click', () => {
      setEditorOptsOpen(false);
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
      if (fontSizeValEl) fontSizeValEl.textContent = `${fontSize}px`;
      if (editor) editor.updateOptions({ fontSize });
      if (fallbackEditorEl) fallbackEditorEl.style.fontSize = `${fontSize}px`;
    });
  }

  if (fontIncBtn) {
    fontIncBtn.addEventListener('click', () => {
      fontSize = Math.min(20, fontSize + 1);
      savePrefs({ fontSize });
      if (fontSizeValEl) fontSizeValEl.textContent = `${fontSize}px`;
      if (editor) editor.updateOptions({ fontSize });
      if (fallbackEditorEl) fallbackEditorEl.style.fontSize = `${fontSize}px`;
    });
  }

  if (wrapToggleBtn) {
    wrapToggleBtn.addEventListener('click', () => {
      wordWrap = !wordWrap;
      savePrefs({ wordWrap });
      wrapToggleBtn.setAttribute('aria-pressed', String(wordWrap));
      wrapToggleBtn.setAttribute('aria-checked', String(wordWrap));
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
    if (isPreviewMode) return;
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

  function formatSubmissionStatus(status) {
    switch (status) {
      case 'passed': return 'Passed';
      case 'needs_revision': return 'Needs Revision';
      case 'compile_error': return 'Build Error';
      case 'runtime_error': return 'Runtime Error';
      default: return 'Evaluated';
    }
  }

  function formatRelativeTime(iso) {
    if (!iso) return '';
    const dt = new Date(iso);
    if (Number.isNaN(dt.getTime())) return '';
    const diffSec = Math.max(0, Math.round((Date.now() - dt.getTime()) / 1000));
    if (diffSec < 45) return 'just now';
    const diffMin = Math.round(diffSec / 60);
    if (diffMin < 60) return `${diffMin}m ago`;
    const diffHr = Math.round(diffMin / 60);
    if (diffHr < 24) return `${diffHr}h ago`;
    const diffDay = Math.round(diffHr / 24);
    if (diffDay < 14) return `${diffDay}d ago`;
    return dt.toLocaleDateString();
  }

  function formatFullTime(iso) {
    if (!iso) return '';
    const dt = new Date(iso);
    return Number.isNaN(dt.getTime()) ? '' : dt.toLocaleString();
  }

  function createDeltaBadge(delta, suffix) {
    if (typeof delta !== 'number') return null;
    const span = document.createElement('span');
    const cls = delta > 0 ? 'is-up' : (delta < 0 ? 'is-down' : 'is-flat');
    const sign = delta > 0 ? '+' : '';
    span.className = `dx-ws-sub-delta ${cls}`;
    span.textContent = `${sign}${delta}${suffix || ''}`;
    return span;
  }

  function updateRevisionBanner() {
    if (!revisionBannerEl || !revisionBannerTextEl) return;
    if (!revisingFrom) {
      revisionBannerEl.hidden = true;
      return;
    }
    revisionBannerTextEl.innerHTML = '';
    const strong = document.createElement('strong');
    strong.textContent = `Revising from Attempt #${revisingFrom.attemptNumber}`;
    revisionBannerTextEl.appendChild(strong);
    revisionBannerTextEl.append(' — edit your code and click Resubmit when ready.');
    revisionBannerEl.hidden = false;
  }

  function updateHistoryChrome(data) {
    const count = data ? Number(data.totalAttempts || 0) : Number(bootstrap.submissionCount || 0);
    if (historyBadgeEl) {
      historyBadgeEl.textContent = String(count);
      historyBadgeEl.classList.toggle('is-pass', Boolean(data && data.hasPassed));
    }
  }

  function showHistoryListView() {
    activeDetailId = null;
    if (historyListViewEl) historyListViewEl.hidden = false;
    if (historyDetailViewEl) historyDetailViewEl.hidden = true;
  }

  function renderHistoryList(data) {
    updateHistoryChrome(data);
    const submissions = data && Array.isArray(data.submissions) ? data.submissions : [];

    if (historyEmptyEl) historyEmptyEl.hidden = submissions.length > 0;
    if (historyOverviewEl) historyOverviewEl.hidden = submissions.length === 0;

    if (submissions.length > 0) {
      const best = typeof data.bestScore === 'number' ? data.bestScore : 0;
      if (histBestScoreEl) histBestScoreEl.textContent = `${best}/100`;
      if (histTotalAttemptsEl) histTotalAttemptsEl.textContent = String(data.totalAttempts || submissions.length);
      if (histLatestStatusEl) {
        const latestStatus = data.latestStatus || submissions[0].status;
        histLatestStatusEl.className = `dx-ws-sub-status dx-ws-sub-status--${latestStatus}`;
        histLatestStatusEl.textContent = formatSubmissionStatus(latestStatus);
      }
      if (histBestBarEl) {
        histBestBarEl.style.width = `${Math.max(0, Math.min(100, best))}%`;
      }
    }

    if (!historyListEl) return;
    historyListEl.innerHTML = '';

    submissions.forEach((item, index) => {
      const card = document.createElement('button');
      card.type = 'button';
      card.className = 'dx-ws-sub-card';
      card.dataset.submissionId = item.id;

      const top = document.createElement('div');
      top.className = 'dx-ws-sub-card-top';

      const left = document.createElement('div');
      left.className = 'dx-ws-sub-card-left';

      const attempt = document.createElement('span');
      attempt.className = 'dx-num dx-ws-sub-attempt';
      attempt.textContent = `#${item.attemptNumber}`;
      left.appendChild(attempt);

      if (index === 0) {
        const latestTag = document.createElement('span');
        latestTag.className = 'dx-ws-sub-latest';
        latestTag.textContent = 'Latest';
        left.appendChild(latestTag);
      }

      const statusPill = document.createElement('span');
      statusPill.className = `dx-ws-sub-status dx-ws-sub-status--${item.status}`;
      statusPill.textContent = formatSubmissionStatus(item.status);
      left.appendChild(statusPill);

      const scoreWrap = document.createElement('div');
      scoreWrap.className = 'dx-ws-sub-score-wrap';
      const scoreEl = document.createElement('span');
      scoreEl.className = 'dx-num dx-ws-sub-score';
      scoreEl.textContent = `${item.score}/100`;
      scoreWrap.appendChild(scoreEl);

      const deltaBadge = createDeltaBadge(item.scoreDelta);
      if (deltaBadge) scoreWrap.appendChild(deltaBadge);

      top.appendChild(left);
      top.appendChild(scoreWrap);
      card.appendChild(top);

      const meta = document.createElement('div');
      meta.className = 'dx-ws-sub-card-meta';
      const testsSpan = document.createElement('span');
      testsSpan.textContent = item.compiled
        ? `${item.passedTests}/${item.totalTests} tests passed · ${item.rating}`
        : `Build failed · ${item.rating}`;
      const timeSpan = document.createElement('span');
      timeSpan.textContent = formatRelativeTime(item.createdAt);
      timeSpan.title = formatFullTime(item.createdAt);
      meta.appendChild(testsSpan);
      meta.appendChild(timeSpan);
      card.appendChild(meta);

      if (item.revisionNote) {
        const note = document.createElement('p');
        note.className = 'dx-ws-sub-note';
        note.textContent = item.revisionNote;
        card.appendChild(note);
      }

      card.addEventListener('click', () => {
        void openSubmissionDetail(item.id);
      });
      historyListEl.appendChild(card);
    });
  }

  async function loadSubmissionHistory() {
    if (isPreviewMode) return;
    try {
      const res = await window.dx.api('GET', submissionsEndpoint);
      if (res.ok && res.data) {
        historyData = res.data;
        historyLoaded = true;
        renderHistoryList(historyData);
      }
    } catch {
      // keep existing UI state
    }
  }

  function renderSubmissionDetail(detail) {
    if (!histDetailContentEl) return;
    activeDetailId = detail.id;
    histDetailContentEl.innerHTML = '';

    if (histRestoreBtn) {
      histRestoreBtn.disabled = false;
      histRestoreBtn.dataset.submissionId = detail.id;
      histRestoreBtn.dataset.attemptNumber = String(detail.attemptNumber);
      histRestoreBtn.textContent = `↻ Load #${detail.attemptNumber} to Revise`;
    }

    // Hero card
    const hero = document.createElement('div');
    hero.className = 'dx-ws-detail-hero';

    const heroRow = document.createElement('div');
    heroRow.className = 'dx-ws-detail-hero-row';

    const titleGroup = document.createElement('div');
    titleGroup.className = 'dx-ws-detail-title-group';
    const title = document.createElement('h3');
    title.className = 'dx-ws-detail-attempt-title';
    title.textContent = `Attempt #${detail.attemptNumber} · ${detail.rating}`;
    const statusPill = document.createElement('span');
    statusPill.className = `dx-ws-sub-status dx-ws-sub-status--${detail.status}`;
    statusPill.textContent = formatSubmissionStatus(detail.status);
    const ts = document.createElement('span');
    ts.className = 'dx-ws-detail-timestamp';
    ts.textContent = formatFullTime(detail.createdAt);
    titleGroup.appendChild(title);
    titleGroup.appendChild(statusPill);
    titleGroup.appendChild(ts);

    const scoreBox = document.createElement('div');
    scoreBox.className = 'dx-ws-detail-score-box';
    const scoreNum = document.createElement('div');
    scoreNum.className = 'dx-num dx-ws-detail-score-num';
    scoreNum.textContent = String(detail.score);
    const scoreMax = document.createElement('span');
    scoreMax.className = 'dx-ws-detail-score-max';
    scoreMax.textContent = '/100';
    scoreNum.appendChild(scoreMax);
    scoreBox.appendChild(scoreNum);

    const deltaBadge = createDeltaBadge(detail.scoreDelta, ' vs prev');
    if (deltaBadge) scoreBox.appendChild(deltaBadge);

    heroRow.appendChild(titleGroup);
    heroRow.appendChild(scoreBox);
    hero.appendChild(heroRow);

    if (detail.feedback && detail.feedback.summary) {
      const summary = document.createElement('p');
      summary.className = 'dx-ws-detail-summary';
      summary.textContent = detail.feedback.summary;
      hero.appendChild(summary);
    }

    if (detail.revisionNote) {
      const note = document.createElement('p');
      note.className = 'dx-ws-sub-note';
      note.textContent = `Note: ${detail.revisionNote}`;
      hero.appendChild(note);
    }

    histDetailContentEl.appendChild(hero);

    // Evaluation Criteria Breakdown
    const criteria = (detail.feedback && Array.isArray(detail.feedback.criteria)) ? detail.feedback.criteria : [];
    if (criteria.length > 0) {
      const sec = document.createElement('section');
      sec.className = 'dx-ws-detail-section';
      const secTitle = document.createElement('h4');
      secTitle.className = 'dx-ws-detail-section-title';
      secTitle.textContent = 'Evaluation Breakdown';
      sec.appendChild(secTitle);

      const list = document.createElement('div');
      list.className = 'dx-ws-criteria-list';
      criteria.forEach(c => {
        const card = document.createElement('div');
        card.className = 'dx-ws-criterion';
        const head = document.createElement('div');
        head.className = 'dx-ws-criterion-head';
        const lbl = document.createElement('span');
        lbl.textContent = c.label;
        const pts = document.createElement('span');
        pts.className = 'dx-num';
        pts.textContent = `${c.earnedPoints}/${c.maxPoints}`;
        head.appendChild(lbl);
        head.appendChild(pts);

        const bar = document.createElement('div');
        bar.className = 'dx-ws-criterion-bar';
        const fill = document.createElement('div');
        fill.className = `dx-ws-criterion-fill is-${c.status || 'partial'}`;
        const pct = c.maxPoints > 0 ? Math.round((c.earnedPoints / c.maxPoints) * 100) : 0;
        fill.style.width = `${Math.max(0, Math.min(100, pct))}%`;
        bar.appendChild(fill);

        const det = document.createElement('div');
        det.className = 'dx-ws-criterion-detail';
        det.textContent = c.detail || '';

        card.appendChild(head);
        card.appendChild(bar);
        card.appendChild(det);
        list.appendChild(card);
      });
      sec.appendChild(list);
      histDetailContentEl.appendChild(sec);
    }

    // Improvements / Feedback Log
    const improvements = (detail.feedback && Array.isArray(detail.feedback.improvements)) ? detail.feedback.improvements : [];
    const fbSec = document.createElement('section');
    fbSec.className = 'dx-ws-detail-section';
    const fbTitle = document.createElement('h4');
    fbTitle.className = 'dx-ws-detail-section-title';
    fbTitle.textContent = 'Actionable Feedback';
    fbSec.appendChild(fbTitle);

    const fbList = document.createElement('ul');
    fbList.className = 'dx-ws-feedback-list';
    if (improvements.length === 0) {
      const li = document.createElement('li');
      li.className = 'dx-ws-feedback-item is-pass';
      li.textContent = '✓ Great work! No blocking issues detected in this attempt.';
      fbList.appendChild(li);
    } else {
      improvements.forEach(msg => {
        const li = document.createElement('li');
        li.className = 'dx-ws-feedback-item';
        li.textContent = msg;
        fbList.appendChild(li);
      });
    }
    fbSec.appendChild(fbList);
    histDetailContentEl.appendChild(fbSec);

    // Code Quality & Linting Checks
    const qualityChecks = (detail.feedback && Array.isArray(detail.feedback.qualityChecks)) ? detail.feedback.qualityChecks : [];
    if (qualityChecks.length > 0) {
      const qSec = document.createElement('section');
      qSec.className = 'dx-ws-detail-section';
      const qTitle = document.createElement('h4');
      qTitle.className = 'dx-ws-detail-section-title';
      qTitle.textContent = `Code Quality Notes (${qualityChecks.length})`;
      qSec.appendChild(qTitle);

      const qList = document.createElement('div');
      qList.className = 'dx-ws-feedback-list';
      qualityChecks.forEach(q => {
        const row = document.createElement('div');
        row.className = 'dx-ws-quality-item';
        const rule = document.createElement('span');
        rule.className = `dx-mono dx-ws-quality-rule ${q.severity === 'warning' || q.severity === 'error' ? 'is-warning' : ''}`;
        rule.textContent = q.rule || 'LINT';
        const body = document.createElement('div');
        const loc = q.filePath ? `${q.filePath}${q.line ? `:${q.line}` : ''} — ` : '';
        body.textContent = `${loc}${q.message}`;
        row.appendChild(rule);
        row.appendChild(body);
        qList.appendChild(row);
      });
      qSec.appendChild(qList);
      histDetailContentEl.appendChild(qSec);
    }

    // Historical Test Results
    const tests = (detail.feedback && Array.isArray(detail.feedback.tests)) ? detail.feedback.tests : [];
    if (tests.length > 0) {
      const tSec = document.createElement('section');
      tSec.className = 'dx-ws-detail-section';
      const tTitle = document.createElement('h4');
      tTitle.className = 'dx-ws-detail-section-title';
      tTitle.textContent = `Test Log (${detail.passedTests}/${detail.totalTests} passed)`;
      tSec.appendChild(tTitle);

      const tList = document.createElement('div');
      tList.className = 'dx-ws-test-list';
      tests.forEach(t => {
        const item = document.createElement('div');
        item.className = `dx-ws-test-item ${t.passed ? 'is-pass' : 'is-fail'}`;
        const icon = document.createElement('span');
        icon.className = 'dx-ws-test-icon';
        icon.textContent = t.passed ? '✓' : '✕';

        const info = document.createElement('div');
        info.className = 'dx-ws-test-info';
        const head = document.createElement('div');
        head.className = 'dx-ws-test-head';
        const idEl = document.createElement('span');
        idEl.className = 'dx-id dx-ws-test-id';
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
        tList.appendChild(item);
      });
      tSec.appendChild(tList);
      histDetailContentEl.appendChild(tSec);
    }

    // Historical Code Snapshot Viewer
    const snapshot = Array.isArray(detail.codeSnapshot) ? detail.codeSnapshot : [];
    if (snapshot.length > 0) {
      const cSec = document.createElement('section');
      cSec.className = 'dx-ws-detail-section';
      const cTitle = document.createElement('h4');
      cTitle.className = 'dx-ws-detail-section-title';
      cTitle.textContent = `Submitted Code Snapshot (${snapshot.length} file${snapshot.length === 1 ? '' : 's'})`;
      cSec.appendChild(cTitle);

      const box = document.createElement('div');
      box.className = 'dx-ws-snap-box';
      const tabBar = document.createElement('div');
      tabBar.className = 'dx-ws-snap-tabs';
      const pre = document.createElement('pre');
      pre.className = 'dx-ws-snap-pre dx-mono';

      let activeIdx = 0;
      const renderSnapTab = idx => {
        activeIdx = idx;
        Array.from(tabBar.children).forEach((el, i) => {
          el.classList.toggle('is-active', i === activeIdx);
        });
        pre.textContent = snapshot[activeIdx].content || '';
      };

      snapshot.forEach((f, idx) => {
        const tab = document.createElement('button');
        tab.type = 'button';
        tab.className = 'dx-ws-snap-tab' + (idx === 0 ? ' is-active' : '');
        tab.textContent = f.path.split('/').pop() || f.path;
        tab.title = f.path;
        tab.addEventListener('click', () => renderSnapTab(idx));
        tabBar.appendChild(tab);
      });

      pre.textContent = snapshot[0].content || '';
      box.appendChild(tabBar);
      box.appendChild(pre);
      cSec.appendChild(box);
      histDetailContentEl.appendChild(cSec);
    }

    if (historyListViewEl) historyListViewEl.hidden = true;
    if (historyDetailViewEl) historyDetailViewEl.hidden = false;
  }

  async function openSubmissionDetail(submissionId) {
    if (!submissionId) return;
    if (submissionDetailCache.has(submissionId)) {
      renderSubmissionDetail(submissionDetailCache.get(submissionId));
      return;
    }

    if (histDetailContentEl) {
      histDetailContentEl.innerHTML = '<p class="dx-ws-muted-note">Loading submission feedback...</p>';
    }
    if (historyListViewEl) historyListViewEl.hidden = true;
    if (historyDetailViewEl) historyDetailViewEl.hidden = false;

    try {
      const res = await window.dx.api('GET', `${submissionsEndpoint}/${encodeURIComponent(submissionId)}`);
      if (res.ok && res.data) {
        submissionDetailCache.set(submissionId, res.data);
        renderSubmissionDetail(res.data);
      } else {
        showToast((res.data && res.data.error) || 'Could not load submission details');
        showHistoryListView();
      }
    } catch {
      showToast('Could not load submission details');
      showHistoryListView();
    }
  }

  function openSubmitDialog() {
    if (executionInFlight) return;
    const totalAttempts = historyData
      ? Number(historyData.totalAttempts || 0)
      : Number(bootstrap.submissionCount || 0);
    const nextAttempt = totalAttempts + 1;
    const isResubmit = totalAttempts > 0;

    if (submitTitleEl) {
      submitTitleEl.textContent = isResubmit ? 'Resubmit revision' : 'Submit solution';
    }
    if (submitAttemptPillEl) {
      submitAttemptPillEl.textContent = `Attempt #${nextAttempt}`;
    }
    if (submitDescEl) {
      submitDescEl.textContent = isResubmit
        ? 'Your revised C# files will be re-evaluated against all predefined unit tests and code quality checks, and appended to your submission history.'
        : 'Your C# solution will be compiled, evaluated against all predefined unit tests and code quality checks, and saved to your submission history.';
    }
    if (submitConfirmBtn) {
      submitConfirmBtn.textContent = isResubmit ? 'Resubmit & Evaluate' : 'Submit & Evaluate';
    }
    if (submitContextEl) {
      if (revisingFrom) {
        submitContextEl.textContent = `Revising from Attempt #${revisingFrom.attemptNumber}. Your new submission will be logged as Attempt #${nextAttempt}.`;
        submitContextEl.hidden = false;
      } else if (historyData && Array.isArray(historyData.submissions) && historyData.submissions.length > 0) {
        const prev = historyData.submissions[0];
        submitContextEl.textContent = `Previous: Attempt #${prev.attemptNumber} · ${prev.score}/100 (${formatSubmissionStatus(prev.status)}, ${prev.passedTests}/${prev.totalTests} tests).`;
        submitContextEl.hidden = false;
      } else {
        submitContextEl.hidden = true;
      }
    }
    if (revisionNoteInput) {
      revisionNoteInput.value = '';
    }
    if (revisionNoteCountEl) {
      revisionNoteCountEl.textContent = '0/280';
    }

    if (submitDialog && typeof submitDialog.showModal === 'function') {
      submitDialog.showModal();
      if (revisionNoteInput) revisionNoteInput.focus();
    } else {
      void performSubmit('');
    }
  }

  async function performSubmit(revisionNote) {
    if (executionInFlight) return;
    setConsoleCollapsed(false);
    setBusy(true, 'submit', 'Evaluating submission...');
    if (stdoutPre) {
      stdoutPre.className = 'dx-ws-pre dx-mono';
      stdoutPre.textContent = 'Compiling, running unit tests, and evaluating submission...';
    }

    try {
      const payload = {
        files: collectSubmittedFiles(),
        revisionNote: revisionNote && revisionNote.trim() ? revisionNote.trim() : null,
        parentSubmissionId: revisingFrom ? revisingFrom.id : null
      };
      const res = await window.dx.api('POST', submissionsEndpoint, payload);

      if (!res.ok || !res.data || !res.data.submission) {
        const msg = (res.data && res.data.error) || `Submission failed (HTTP ${res.status}).`;
        if (stdoutPre) {
          stdoutPre.className = 'dx-ws-pre dx-mono is-err';
          stdoutPre.textContent = msg;
        }
        if (consoleMetaEl) consoleMetaEl.textContent = `Submit error (HTTP ${res.status})`;
        showToast(msg);
        return;
      }

      const { submission, history, teamUpdate } = res.data;
      historyData = history;
      historyLoaded = true;
      submissionDetailCache.set(submission.id, submission);
      revisingFrom = null;
      updateRevisionBanner();

      // Sync draft saved state since server also synced drafts
      fileState.forEach(meta => {
        if (!meta.isReadOnly) meta.savedContent = meta.content;
      });
      lastSavedAtIso = submission.createdAt || new Date().toISOString();
      setSaveIndicator('saved', 'Saved', lastSavedAtIso);
      renderFileTabs();

      // Update diagnostics & console & tests pane
      const fb = submission.feedback || {};
      renderDiagnostics(fb.diagnostics || []);

      const timingParts = [];
      if (submission.compileMs > 0) timingParts.push(`build ${submission.compileMs}ms`);
      if (submission.executionMs > 0) timingParts.push(`run ${submission.executionMs}ms`);
      const timingSummary = timingParts.join(' · ') || 'evaluated';

      if (submission.compiled && !submission.timedOut && !submission.memoryExceeded) {
        renderTestResults({
          tests: fb.tests || [],
          passedCount: submission.passedTests,
          totalCount: submission.totalTests,
          stdout: fb.stdout || '',
          stderr: fb.stderr || ''
        }, timingSummary);
      } else if (stdoutPre) {
        stdoutPre.className = 'dx-ws-pre dx-mono is-err';
        stdoutPre.textContent = fb.stderr || fb.summary || 'Submission failed to execute.';
        if (consoleMetaEl) consoleMetaEl.textContent = `${formatSubmissionStatus(submission.status)} · ${timingSummary}`;
        if (Array.isArray(fb.diagnostics) && fb.diagnostics.length > 0) {
          switchConsoleTab('problems');
        }
      }

      renderHistoryList(historyData);
      renderSubmissionDetail(submission);
      setLeftPaneOpen(true);
      switchLeftTab('history');
      void loadBoardDrawerData(true);

      const showPostSubmitNotice = () => {
        if (teamUpdate) {
          handleTeamUpdateNudge(teamUpdate);
        } else if (submission.status === 'passed') {
          showToast(`✓ Attempt #${submission.attemptNumber} passed · ${submission.score}/100!`, true);
        } else {
          showToast(`Attempt #${submission.attemptNumber} logged · ${submission.score}/100 — review feedback to revise`);
        }
      };

      if (window.dxFeedbackModal) {
        window.dxFeedbackModal.open(submission, history, {
          opener: prTopBtn || null,
          onRevise: () => { setLeftPaneOpen(false); if (editor) editor.focus(); },
          onHistory: () => { setLeftPaneOpen(true); switchLeftTab('history'); },
          onClose: showPostSubmitNotice
        });
      } else {
        showPostSubmitNotice();
      }
    } finally {
      setBusy(false, 'submit');
    }
  }

  async function performRestoreSubmission(submissionId, attemptNumber) {
    if (!submissionId) return;
    if (histRestoreBtn) histRestoreBtn.disabled = true;

    try {
      const res = await window.dx.api('POST', `${submissionsEndpoint}/${encodeURIComponent(submissionId)}/restore`);
      if (!res.ok || !res.data || !Array.isArray(res.data.files)) {
        showToast((res.data && res.data.error) || 'Failed to restore submission code');
        return;
      }

      const gen = ++saveGeneration;
      clearTimeout(saveTimer);
      saveTimer = null;
      clearTimeout(retryTimer);
      retryTimer = null;
      pendingSaveAfterFlight = false;
      retryAttempt = 0;

      isApplyingExternalChange = true;
      res.data.files.forEach(restoredFile => {
        const meta = findFileMetaCaseInsensitive(restoredFile.path);
        if (meta && !meta.isReadOnly && typeof restoredFile.content === 'string') {
          meta.content = restoredFile.content;
          meta.savedContent = restoredFile.content;
          if (monacoModels.has(meta.virtualPath)) {
            monacoModels.get(meta.virtualPath).setValue(restoredFile.content);
          }
        }
      });
      if (usingFallback && fallbackEditorEl && activePath && fileState.has(activePath)) {
        fallbackEditorEl.value = fileState.get(activePath).content;
      }
      isApplyingExternalChange = false;

      if (gen !== saveGeneration) return;

      clearDiagnostics();
      renderFileTabs();
      lastSavedAtIso = res.data.updatedAt || new Date().toISOString();
      setSaveIndicator('saved', 'Saved', lastSavedAtIso);

      revisingFrom = { id: submissionId, attemptNumber: Number(res.data.attemptNumber || attemptNumber) };
      updateRevisionBanner();
      showToast(`Loaded Attempt #${revisingFrom.attemptNumber} into editor for revision`, true);

      if (editor) editor.focus();
    } catch {
      showToast('Failed to restore submission code');
    } finally {
      if (histRestoreBtn) histRestoreBtn.disabled = false;
    }
  }

  if (histFirstPrBtn) {
    histFirstPrBtn.addEventListener('click', () => {
      setPrDrawerOpen(true);
    });
  }

  if (revisionNoteInput && revisionNoteCountEl) {
    revisionNoteInput.addEventListener('input', () => {
      revisionNoteCountEl.textContent = `${revisionNoteInput.value.length}/280`;
    });
  }

  if (submitCancelBtn && submitDialog) {
    submitCancelBtn.addEventListener('click', () => submitDialog.close());
    submitDialog.addEventListener('click', e => {
      if (e.target === submitDialog) submitDialog.close();
    });
  }

  if (submitConfirmBtn && submitDialog) {
    submitConfirmBtn.addEventListener('click', () => {
      const note = revisionNoteInput ? revisionNoteInput.value : '';
      submitDialog.close();
      void performSubmit(note);
    });
  }

  if (histBackBtn) {
    histBackBtn.addEventListener('click', showHistoryListView);
  }

  if (revisionBannerCloseBtn) {
    revisionBannerCloseBtn.addEventListener('click', () => {
      revisingFrom = null;
      updateRevisionBanner();
    });
  }

  if (histRestoreBtn) {
    histRestoreBtn.addEventListener('click', () => {
      const id = histRestoreBtn.dataset.submissionId || activeDetailId;
      const attemptNum = Number(histRestoreBtn.dataset.attemptNumber || 0);
      if (!id) return;
      pendingRestoreTarget = { id, attemptNumber: attemptNum };
      if (restoreBodyEl) {
        restoreBodyEl.textContent = `This will replace your current editable files with the code snapshot from Attempt #${attemptNum} so you can revise and resubmit from it. Your past submissions remain safely logged.`;
      }
      if (restoreDialog && typeof restoreDialog.showModal === 'function') {
        restoreDialog.showModal();
      } else {
        void performRestoreSubmission(id, attemptNum);
      }
    });
  }

  if (restoreCancelBtn && restoreDialog) {
    restoreCancelBtn.addEventListener('click', () => {
      pendingRestoreTarget = null;
      restoreDialog.close();
    });
    restoreDialog.addEventListener('click', e => {
      if (e.target === restoreDialog) {
        pendingRestoreTarget = null;
        restoreDialog.close();
      }
    });
  }

  if (restoreConfirmBtn && restoreDialog) {
    restoreConfirmBtn.addEventListener('click', () => {
      const target = pendingRestoreTarget;
      pendingRestoreTarget = null;
      restoreDialog.close();
      if (target) {
        void performRestoreSubmission(target.id, target.attemptNumber);
      }
    });
  }

  // Slide-Over Squad Team Drawer
  const teamFeedEndpoint = `/api/team-feed/${encodeURIComponent(scenarioCode)}`;
  let teamDrawerOpen = false;
  let teamChannelData = null;

  function updateSquadBadge(count) {
    unreadSquadCount = Math.max(0, Number(count) || 0);
    if (squadBadgeEl) {
      squadBadgeEl.textContent = unreadSquadCount > 99 ? '99+' : String(unreadSquadCount);
      squadBadgeEl.hidden = unreadSquadCount <= 0;
    }
    if (teamMarkReadBtn) {
      teamMarkReadBtn.hidden = unreadSquadCount <= 0;
    }
  }

  function getPersonaInitials(name) {
    const cleaned = String(name || '').replace(/^Dr\.\s*/i, '').trim();
    const parts = cleaned.split(/\s+/).filter(Boolean);
    const initials = parts.slice(0, 2).map(w => w[0].toUpperCase()).join('');
    return initials || 'TM';
  }

  function formatStatusBadgeLabel(badge) {
    switch (badge) {
      case 'blocked': return 'Blocked';
      case 'ready_for_review': return 'Ready for Review';
      default: return 'On Track';
    }
  }

  function renderTeamDrawerMessages(messages) {
    if (!teamStreamEl) return;
    teamStreamEl.innerHTML = '';

    if (!Array.isArray(messages) || messages.length === 0) {
      const p = document.createElement('p');
      p.className = 'dx-ws-team-note';
      p.textContent = 'No messages yet. Post a quick standup update below to check in with your squad.';
      teamStreamEl.appendChild(p);
      return;
    }

    messages.forEach(msg => {
      const isReport = msg.messageKind === 'status_report';
      const card = document.createElement('article');
      card.className = `dx-ws-team-msg${isReport ? ' is-report' : ''}${!msg.isRead ? ' is-unread' : ''}`;

      const avatar = document.createElement('span');
      avatar.className = `dx-ws-team-avatar dx-ws-team-avatar--${msg.personaRole || 'project_manager'}`;
      avatar.textContent = getPersonaInitials(msg.authorName);

      const body = document.createElement('div');
      body.className = 'dx-ws-team-msg-body';

      const top = document.createElement('div');
      top.className = 'dx-ws-team-msg-top';
      const authorMeta = document.createElement('div');
      authorMeta.className = 'dx-ws-team-author-meta';

      const author = document.createElement('span');
      author.className = 'dx-ws-team-author';
      author.textContent = msg.authorName || 'Teammate';
      authorMeta.appendChild(author);

      if (msg.authorTitle) {
        const roleText = document.createElement('span');
        roleText.className = 'dx-ws-team-role-text';
        roleText.textContent = msg.authorTitle;
        authorMeta.appendChild(roleText);
      }

      if (isReport && msg.statusBadge) {
        const st = document.createElement('span');
        st.className = `dx-ws-team-badge-pill dx-ws-team-badge-pill--${msg.statusBadge}`;
        st.textContent = formatStatusBadgeLabel(msg.statusBadge);
        authorMeta.appendChild(st);
      }

      if (!msg.isRead) {
        const newPill = document.createElement('span');
        newPill.className = 'dx-ws-team-new-pill';
        newPill.textContent = 'Unread';
        authorMeta.appendChild(newPill);
      }

      const time = document.createElement('span');
      time.className = 'dx-ws-team-time';
      time.textContent = formatRelativeTime(msg.createdAt);
      time.title = formatFullTime(msg.createdAt);
      top.appendChild(authorMeta);
      top.appendChild(time);

      const text = document.createElement('p');
      text.className = 'dx-ws-team-text';
      text.textContent = msg.body || '';

      body.appendChild(top);
      body.appendChild(text);

      if (msg.blockers) {
        const blocker = document.createElement('div');
        blocker.className = 'dx-ws-team-blocker';
        blocker.textContent = `Blocker: ${msg.blockers}`;
        body.appendChild(blocker);
      }

      card.appendChild(avatar);
      card.appendChild(body);
      teamStreamEl.appendChild(card);
    });

    teamStreamEl.scrollTop = teamStreamEl.scrollHeight;
  }

  async function loadTeamDrawerChannel() {
    if (!teamStreamEl) return;
    if (!teamChannelData) {
      teamStreamEl.innerHTML = '<p class="dx-ws-team-note">Loading team channel...</p>';
    }

    try {
      const res = await window.dx.api('GET', teamFeedEndpoint);
      if (res.status === 404) {
        teamChannelData = null;
        if (teamComposerEl) teamComposerEl.hidden = true;
        if (teamMarkReadBtn) teamMarkReadBtn.hidden = true;
        teamStreamEl.innerHTML = '';
        const box = document.createElement('div');
        box.className = 'dx-ws-team-empty';
        const p = document.createElement('p');
        p.textContent = 'Enroll in this simulation from the catalog to unlock scripted team updates and post status reports.';
        const a = document.createElement('a');
        a.className = 'dx-ws-btn dx-ws-btn--primary';
        a.href = '/simulations';
        a.style.textDecoration = 'none';
        a.textContent = 'Go to Simulations';
        box.appendChild(p);
        box.appendChild(a);
        teamStreamEl.appendChild(box);
        return;
      }

      if (!res.ok || !res.data || !res.data.channel) {
        teamStreamEl.innerHTML = '<p class="dx-ws-team-note">Unable to load team updates right now.</p>';
        return;
      }

      teamChannelData = res.data;
      const ch = res.data.channel;
      if (teamTitleEl) teamTitleEl.textContent = ch.squadName || 'Team Channel';
      if (teamSubEl) teamSubEl.textContent = `${ch.companyName || ''} · ${ch.ticketId || scenarioCode}`;
      updateSquadBadge(ch.unreadCount);
      if (teamComposerEl) {
        teamComposerEl.hidden = ch.enrollmentStatus === 'completed';
      }
      renderTeamDrawerMessages(res.data.messages || []);
    } catch {
      teamStreamEl.innerHTML = '<p class="dx-ws-team-note">Unable to load team updates right now.</p>';
    }
  }

  function setTeamDrawerOpen(open) {
    teamDrawerOpen = Boolean(open);
    if (teamDrawerOpen) {
      if (prDrawerOpen) setPrDrawerOpen(false);
      if (boardDrawerOpen) setBoardDrawerOpen(false);
      if (window.dxHints) window.dxHints.close(false);
    }
    if (teamDrawerEl) {
      teamDrawerEl.classList.toggle('is-open', teamDrawerOpen);
      teamDrawerEl.setAttribute('aria-hidden', String(!teamDrawerOpen));
    }
    if (teamBackdropEl) {
      teamBackdropEl.hidden = !teamDrawerOpen;
    }
    if (teamToggleBtn) {
      teamToggleBtn.setAttribute('aria-expanded', String(teamDrawerOpen));
    }
    if (teamDrawerOpen) {
      void loadTeamDrawerChannel();
    }
  }

  if (teamToggleBtn) {
    teamToggleBtn.addEventListener('click', () => setTeamDrawerOpen(!teamDrawerOpen));
  }

  if (teamCloseBtn) {
    teamCloseBtn.addEventListener('click', () => setTeamDrawerOpen(false));
  }

  if (teamBackdropEl) {
    teamBackdropEl.addEventListener('click', () => setTeamDrawerOpen(false));
  }

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && teamDrawerOpen) {
      setTeamDrawerOpen(false);
    }
  });

  if (teamMarkReadBtn) {
    teamMarkReadBtn.addEventListener('click', async () => {
      teamMarkReadBtn.disabled = true;
      try {
        const res = await window.dx.api('POST', `${teamFeedEndpoint}/read`);
        if (res.ok && res.data) {
          updateSquadBadge(res.data.channelUnreadCount);
          if (window.dx && typeof window.dx.setNavUnreadCount === 'function') {
            window.dx.setNavUnreadCount(res.data.totalUnreadCount);
          }
          if (teamChannelData && Array.isArray(teamChannelData.messages)) {
            teamChannelData.messages.forEach(m => { m.isRead = true; });
            renderTeamDrawerMessages(teamChannelData.messages);
          }
        }
      } finally {
        teamMarkReadBtn.disabled = false;
      }
    });
  }

  if (teamFormEl) {
    const statusRadios = Array.from(teamFormEl.querySelectorAll('input[name="wsTeamStatus"]'));
    statusRadios.forEach(radio => {
      radio.addEventListener('change', () => {
        if (teamBlockersInput) {
          teamBlockersInput.hidden = radio.value !== 'blocked';
        }
      });
    });

    if (teamSummaryInput && teamCharCountEl) {
      teamSummaryInput.addEventListener('input', () => {
        teamCharCountEl.textContent = `${teamSummaryInput.value.length}/1000`;
      });
    }

    teamFormEl.addEventListener('submit', async e => {
      e.preventDefault();
      if (!teamSummaryInput || !teamSendBtn) return;

      const summary = teamSummaryInput.value.trim();
      const checkedRadio = teamFormEl.querySelector('input[name="wsTeamStatus"]:checked');
      const statusBadge = checkedRadio ? checkedRadio.value : 'on_track';
      const blockers = teamBlockersInput && !teamBlockersInput.hidden
        ? teamBlockersInput.value.trim()
        : '';

      if (teamErrorEl) {
        teamErrorEl.hidden = true;
        teamErrorEl.textContent = '';
      }

      if (summary.length < 10) {
        if (teamErrorEl) {
          teamErrorEl.textContent = 'Please write at least 10 characters for your status update.';
          teamErrorEl.hidden = false;
        }
        return;
      }

      teamSendBtn.disabled = true;
      const origLabel = teamSendBtn.textContent;
      teamSendBtn.textContent = 'Posting...';

      try {
        const res = await window.dx.api('POST', `${teamFeedEndpoint}/status-reports`, {
          statusBadge,
          summary,
          blockers: blockers || null
        });

        if (!res.ok || !res.data) {
          const msg = (res.data && res.data.error) || 'Could not post status update.';
          if (teamErrorEl) {
            teamErrorEl.textContent = msg;
            teamErrorEl.hidden = false;
          }
          return;
        }

        teamSummaryInput.value = '';
        if (teamCharCountEl) teamCharCountEl.textContent = '0/1000';
        if (teamBlockersInput) {
          teamBlockersInput.value = '';
          teamBlockersInput.hidden = true;
        }
        const onTrackRadio = teamFormEl.querySelector('input[name="wsTeamStatus"][value="on_track"]');
        if (onTrackRadio) onTrackRadio.checked = true;

        if (!teamChannelData) {
          await loadTeamDrawerChannel();
        } else {
          const msgs = Array.isArray(teamChannelData.messages) ? teamChannelData.messages : [];
          if (res.data.statusReport) msgs.push(res.data.statusReport);
          if (res.data.teamReply) msgs.push(res.data.teamReply);
          teamChannelData.messages = msgs;
          if (res.data.channel) {
            updateSquadBadge(res.data.channel.unreadCount);
          }
          if (res.data.overview && window.dx && typeof window.dx.setNavUnreadCount === 'function') {
            window.dx.setNavUnreadCount(res.data.overview.totalUnreadCount);
          }
          renderTeamDrawerMessages(msgs);
        }

        showToast('Status report posted to squad', true);
      } finally {
        teamSendBtn.disabled = false;
        teamSendBtn.textContent = origLabel;
      }
    });
  }

  function setPrError(msg) {
    if (!prErrorEl) return;
    prErrorEl.textContent = msg || '';
    prErrorEl.hidden = !msg;
  }

  function updatePrBadges(status) {
    if (prTopBtn) prTopBtn.dataset.prStatus = status || '';
    if (prTopLabelEl) {
      prTopLabelEl.textContent = status === 'in_review' ? 'PR · In Review'
        : status === 'approved' ? 'PR · Approved'
          : status === 'merged' ? 'PR · Merged'
            : status === 'changes_requested' ? 'PR · Changes'
              : 'Open PR';
    }
  }

  function setPrDrawerOpen(open) {
    prDrawerOpen = Boolean(open);
    if (prDrawerOpen) {
      if (teamDrawerOpen) setTeamDrawerOpen(false);
      if (boardDrawerOpen) setBoardDrawerOpen(false);
      if (window.dxHints) window.dxHints.close(false);
    }
    if (prDrawerEl) {
      prDrawerEl.classList.toggle('is-open', prDrawerOpen);
      prDrawerEl.setAttribute('aria-hidden', String(!prDrawerOpen));
    }
    if (prBackdropEl) {
      prBackdropEl.hidden = !prDrawerOpen;
    }
    if (prTopBtn) {
      prTopBtn.setAttribute('aria-expanded', String(prDrawerOpen));
    }
    if (prDrawerOpen && !prLoaded) {
      void loadPullRequestState();
    }
  }

  function appendInlineCodeText(container, text) {
    const raw = String(text || '');
    const regex = /`([^`]+)`/g;
    let lastIndex = 0;
    let match;
    while ((match = regex.exec(raw)) !== null) {
      if (match.index > lastIndex) {
        container.appendChild(document.createTextNode(raw.slice(lastIndex, match.index)));
      }
      const code = document.createElement('code');
      code.className = 'dx-ws-pr-inline-code dx-mono';
      code.textContent = match[1];
      container.appendChild(code);
      lastIndex = regex.lastIndex;
    }
    if (lastIndex < raw.length) {
      container.appendChild(document.createTextNode(raw.slice(lastIndex)));
    }
  }

  function renderPrDiff(filesChanged) {
    if (!prDiffViewEl) return;
    prDiffViewEl.innerHTML = '';
    if (!Array.isArray(filesChanged) || filesChanged.length === 0) {
      prDiffViewEl.innerHTML = '<p class="dx-ws-pr-note">No file changes recorded.</p>';
      return;
    }

    const inlineByLoc = new Map();
    if (prData && Array.isArray(prData.comments)) {
      prData.comments.forEach(c => {
        if (c.commentKind === 'inline' && !c.isResolved && c.filePath && c.lineNumber) {
          const key = `${c.filePath}:${c.lineNumber}`;
          if (!inlineByLoc.has(key)) inlineByLoc.set(key, []);
          inlineByLoc.get(key).push(c);
        }
      });
    }

    const sortedFiles = [...filesChanged].sort((a, b) => Number(Boolean(b.isModified)) - Number(Boolean(a.isModified)));
    const anyModified = sortedFiles.some(f => f.isModified);
    if (!anyModified) {
      const note = document.createElement('p');
      note.className = 'dx-ws-pr-note';
      note.textContent = 'No edits compared to the starter code yet.';
      prDiffViewEl.appendChild(note);
    }

    sortedFiles.forEach(file => {
      const card = document.createElement('details');
      card.className = `dx-ws-pr-diff-file${file.isModified ? '' : ' is-unchanged'}`;
      if (file.isModified) card.open = true;

      const head = document.createElement('summary');
      head.className = 'dx-ws-pr-diff-head';

      const pathWrap = document.createElement('span');
      pathWrap.className = 'dx-ws-pr-diff-path';
      const chev = document.createElement('span');
      chev.className = 'dx-ws-pr-diff-chev';
      chev.setAttribute('aria-hidden', 'true');
      chev.textContent = '▾';
      const pathSpan = document.createElement('span');
      pathSpan.className = 'dx-mono';
      pathSpan.textContent = file.filePath;
      pathWrap.appendChild(chev);
      pathWrap.appendChild(pathSpan);

      const statsSpan = document.createElement('span');
      statsSpan.className = 'dx-mono dx-ws-pr-diff-stats';
      if (file.isModified) {
        const addSpan = document.createElement('span');
        addSpan.className = 'is-add';
        addSpan.textContent = `+${file.addedLines}`;
        const delSpan = document.createElement('span');
        delSpan.className = 'is-del';
        delSpan.textContent = `-${file.removedLines}`;
        statsSpan.appendChild(addSpan);
        statsSpan.appendChild(delSpan);
      } else {
        const unch = document.createElement('span');
        unch.className = 'is-unchanged';
        unch.textContent = 'Unchanged';
        statsSpan.appendChild(unch);
      }

      head.appendChild(pathWrap);
      head.appendChild(statsSpan);
      card.appendChild(head);

      const pre = document.createElement('div');
      pre.className = 'dx-ws-pr-diff-lines dx-mono';
      const lines = file.lines || [];
      const CONTEXT = 3;
      let visible = null;
      if (file.isModified && lines.length > CONTEXT * 2 + 2) {
        visible = new Uint8Array(lines.length);
        for (let i = 0; i < lines.length; i++) {
          const line = lines[i];
          const hasComment = line.newLine != null && inlineByLoc.has(`${file.filePath}:${line.newLine}`);
          if (line.type !== 'context' || hasComment) {
            const start = Math.max(0, i - CONTEXT);
            const end = Math.min(lines.length - 1, i + CONTEXT);
            for (let k = start; k <= end; k++) visible[k] = 1;
          }
        }
      }

      let i = 0;
      while (i < lines.length) {
        if (visible && !visible[i]) {
          let j = i;
          while (j < lines.length && !visible[j]) j++;
          const skipped = j - i;
          if (skipped === 1) {
            visible[i] = 1;
          } else {
            const hunk = document.createElement('div');
            hunk.className = 'dx-ws-pr-diff-hunk';
            hunk.textContent = `··· ${skipped} unchanged lines`;
            pre.appendChild(hunk);
            i = j;
            continue;
          }
        }

        const line = lines[i];
        const row = document.createElement('div');
        row.className = `dx-ws-pr-diff-line is-${line.type}`;
        const num = document.createElement('span');
        num.className = 'dx-ws-pr-diff-num';
        num.textContent = line.newLine != null ? String(line.newLine) : (line.oldLine != null ? String(line.oldLine) : '');
        const prefix = document.createElement('span');
        prefix.className = 'dx-ws-pr-diff-pfx';
        prefix.textContent = line.type === 'add' ? '+' : (line.type === 'del' ? '-' : ' ');
        const text = document.createElement('span');
        text.className = 'dx-ws-pr-diff-txt';
        text.textContent = line.text || '';
        row.appendChild(num);
        row.appendChild(prefix);
        row.appendChild(text);
        pre.appendChild(row);

        const comments = line.newLine != null ? inlineByLoc.get(`${file.filePath}:${line.newLine}`) : null;
        if (comments) {
          comments.forEach(c => {
            const note = document.createElement('div');
            note.className = `dx-ws-pr-inline-anchor is-${c.severity || 'suggestion'}`;
            const strong = document.createElement('strong');
            strong.textContent = `${c.authorName}: `;
            note.appendChild(strong);
            appendInlineCodeText(note, c.body);
            pre.appendChild(note);
          });
        }
        i++;
      }
      card.appendChild(pre);
      prDiffViewEl.appendChild(card);
    });
  }

  function renderPullRequest(pr) {
    prData = pr;
    if (!pr) {
      updatePrBadges(null);
      if (prDrawerTitleEl) prDrawerTitleEl.textContent = 'Pull Request';
      if (prOpenViewEl) prOpenViewEl.hidden = false;
      if (prActiveViewEl) prActiveViewEl.hidden = true;
      return;
    }

    updatePrBadges(pr.status);
    if (prDrawerTitleEl) prDrawerTitleEl.textContent = `Pull Request #${pr.prNumber}`;
    if (prOpenViewEl) prOpenViewEl.hidden = true;
    if (prActiveViewEl) prActiveViewEl.hidden = false;

    if (prHeaderEl) {
      const statusLabel = pr.status === 'merged' ? 'Merged'
        : pr.status === 'approved' ? 'Approved'
          : 'Changes requested';
      const statusDotClass = pr.status === 'merged' ? 'is-merged'
        : pr.status === 'approved' ? 'is-approved'
          : 'is-changes_requested';

      prHeaderEl.innerHTML = '';

      const title = document.createElement('h3');
      title.className = 'dx-ws-pr-title';
      title.textContent = pr.title;

      const statusRow = document.createElement('div');
      statusRow.className = 'dx-ws-pr-status-row';

      const statusEl = document.createElement('span');
      statusEl.className = `dx-ws-pr-status ${statusDotClass}`;
      statusEl.innerHTML = `<span class="dx-ws-pr-status-dot" aria-hidden="true"></span><span>${statusLabel}</span>`;

      const branch = document.createElement('span');
      branch.className = 'dx-ws-pr-branch-inline dx-mono';
      branch.innerHTML = `<svg width="12" height="12" viewBox="0 0 16 16" fill="none" aria-hidden="true"><circle cx="4" cy="3.5" r="1.5" stroke="currentColor" stroke-width="1.3"/><circle cx="4" cy="12.5" r="1.5" stroke="currentColor" stroke-width="1.3"/><circle cx="12" cy="5.5" r="1.5" stroke="currentColor" stroke-width="1.3"/><path d="M4 5v6M12 7c0 2.5-2 3.5-8 3.5" stroke="currentColor" stroke-width="1.3" stroke-linecap="round"/></svg><span></span>`;
      branch.querySelector('span').textContent = `${pr.sourceBranch} → ${pr.targetBranch}`;

      const pushMeta = document.createElement('span');
      pushMeta.className = 'dx-ws-pr-meta-row';
      pushMeta.textContent = `Push #${pr.pushCount}`;

      statusRow.appendChild(statusEl);
      statusRow.appendChild(branch);
      statusRow.appendChild(pushMeta);

      prHeaderEl.appendChild(title);
      prHeaderEl.appendChild(statusRow);

      if (pr.description && pr.description.trim()) {
        const desc = document.createElement('p');
        desc.className = 'dx-ws-pr-description';
        appendInlineCodeText(desc, pr.description.trim());
        prHeaderEl.appendChild(desc);
      }
    }

    if (prMergedBannerEl) {
      if (pr.status === 'merged') {
        prMergedBannerEl.hidden = false;
        prMergedBannerEl.innerHTML = '';
        const textWrap = document.createElement('div');
        textWrap.className = 'dx-ws-pr-merged-text';
        const strong = document.createElement('strong');
        strong.textContent = pr.xpReward ? `Complete · +${pr.xpReward} XP` : 'Scenario complete';
        textWrap.appendChild(strong);

        const dashLink = document.createElement('a');
        dashLink.className = 'dx-ws-pr-merged-link';
        dashLink.href = pr.scenarioCode
          ? `/dashboard/results/${encodeURIComponent(pr.scenarioCode)}`
          : '/dashboard';
        dashLink.textContent = 'View Results →';

        prMergedBannerEl.appendChild(textWrap);
        prMergedBannerEl.appendChild(dashLink);
      } else {
        prMergedBannerEl.hidden = true;
        prMergedBannerEl.innerHTML = '';
      }
    }

    if (prActionsEl) {
      prActionsEl.hidden = pr.status === 'merged';
    }

    if (prReviewPillEl) {
      const blocking = pr.blockingCommentCount || 0;
      if (blocking > 0 && pr.status !== 'merged') {
        prReviewPillEl.hidden = false;
        prReviewPillEl.textContent = `${blocking} blocking`;
        prReviewPillEl.className = 'dx-ws-pr-subtab-pill is-blocking';
      } else {
        prReviewPillEl.hidden = true;
      }
    }

    if (prDiffPillEl) {
      const modCount = Array.isArray(pr.filesChanged) ? pr.filesChanged.filter(f => f.isModified).length : 0;
      if (modCount > 0) {
        prDiffPillEl.hidden = false;
        prDiffPillEl.textContent = String(modCount);
        prDiffPillEl.className = 'dx-ws-pr-subtab-pill';
      } else {
        prDiffPillEl.hidden = true;
      }
    }

    const prCiBarEl = document.getElementById('ws-pr-ci-bar');
    if (prCiBarEl) {
      const total = pr.headTotalTests || 0;
      const passed = pr.headPassedTests || 0;
      const failed = Math.max(0, total - passed);
      const ciPassed = pr.headCompiled && total > 0 && passed === total;

      prCiBarEl.hidden = false;
      prCiBarEl.className = `dx-ws-pr-ci-bar${ciPassed ? ' is-pass' : ' is-fail'}`;
      prCiBarEl.innerHTML = '';

      const details = document.createElement('details');
      details.className = 'dx-ws-pr-ci-details';

      const summary = document.createElement('summary');
      summary.className = 'dx-ws-pr-ci-summary';

      const iconHtml = ciPassed
        ? '<svg class="dx-ws-pr-ci-ico is-pass" width="13" height="13" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3.5 8.5L6.5 11.5L12.5 4.5" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>'
        : '<svg class="dx-ws-pr-ci-ico is-fail" width="13" height="13" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M4.5 4.5L11.5 11.5M11.5 4.5L4.5 11.5" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"/></svg>';

      const labelSpan = document.createElement('span');
      labelSpan.className = 'dx-ws-pr-ci-label';
      labelSpan.textContent = !pr.headCompiled
        ? 'Build failed'
        : `${passed}/${total} checks passing`;

      const bar = document.createElement('span');
      bar.className = 'dx-ws-pr-ci-bar-track';
      bar.setAttribute('aria-hidden', 'true');
      const segCount = total > 0 ? total : 1;
      for (let i = 0; i < segCount; i++) {
        const seg = document.createElement('span');
        seg.className = `dx-ws-pr-ci-seg${!pr.headCompiled ? ' is-fail' : i < passed ? ' is-pass' : ' is-fail'}`;
        bar.appendChild(seg);
      }

      summary.innerHTML = iconHtml;
      summary.appendChild(labelSpan);
      summary.appendChild(bar);
      details.appendChild(summary);

      const detailBody = document.createElement('div');
      detailBody.className = 'dx-ws-pr-ci-body';
      if (!pr.headCompiled) {
        detailBody.textContent = 'Build failed to compile. Check the console output and push again.';
      } else if (failed > 0) {
        detailBody.appendChild(document.createTextNode(`${failed} test${failed === 1 ? '' : 's'} failing. `));
        const testsLink = document.createElement('button');
        testsLink.type = 'button';
        testsLink.className = 'dx-ws-pr-inline-link';
        testsLink.textContent = 'Open Tests tab →';
        testsLink.addEventListener('click', () => {
          setPrDrawerOpen(false);
          setLeftPaneOpen(true);
          switchLeftTab('tests');
        });
        detailBody.appendChild(testsLink);
      } else {
        detailBody.textContent = 'All automated checks passed on the latest push.';
      }
      details.appendChild(detailBody);
      prCiBarEl.appendChild(details);

      const testBadgeEl = document.getElementById('ws-test-badge');
      if (testBadgeEl && total > 0) {
        testBadgeEl.textContent = `${passed}/${total}`;
        testBadgeEl.classList.toggle('is-pass', ciPassed);
      }
    }

    if (prPushBtn) {
      prPushBtn.hidden = !pr.canPush;
      prPushBtn.disabled = !pr.canPush;
      prPushBtn.textContent = 'Push latest code';
      prPushBtn.classList.toggle('dx-ws-pr-action-btn--primary', !pr.canMerge);
    }
    if (prMergeBtn) {
      prMergeBtn.hidden = pr.status === 'merged';
      prMergeBtn.disabled = !pr.canMerge;
      prMergeBtn.textContent = 'Merge pull request';
      prMergeBtn.title = pr.canMerge ? 'Merge this pull request' : 'Resolve failing checks and get approval to merge.';
    }
    if (prCommentFormEl) {
      prCommentFormEl.hidden = pr.status === 'merged';
      const commentInput = document.getElementById('ws-pr-comment-input');
      const commentSubmit = document.getElementById('ws-pr-comment-submit');
      if (commentInput && commentSubmit) {
        commentSubmit.disabled = !commentInput.value.trim();
        if (!commentInput.dataset.prBound) {
          commentInput.dataset.prBound = '1';
          commentInput.addEventListener('input', () => {
            commentSubmit.disabled = !commentInput.value.trim();
          });
        }
      }
    }

    if (prCommentsEl) {
      prCommentsEl.innerHTML = '';
      const seenReviews = new Set();
      const visibleComments = (pr.comments || []).filter(c => {
        if (c.authorRole === 'qa_tester' && c.commentKind === 'review_summary') {
          return false;
        }
        if (c.authorRole === 'project_manager' && c.commentKind === 'review_summary' && pr.status === 'merged') {
          return false;
        }
        if (c.commentKind === 'review_summary') {
          const key = `${c.authorName || ''}|${c.verdict || ''}|${(c.body || '').trim()}`;
          if (seenReviews.has(key)) return false;
          seenReviews.add(key);
        }
        return true;
      });

      visibleComments.forEach(c => {
        const card = document.createElement('article');
        card.className = `dx-ws-pr-comment is-${c.authorRole}${c.isResolved ? ' is-resolved' : ''}`;

        const avatar = document.createElement('div');
        avatar.className = 'dx-ws-pr-avatar';
        avatar.setAttribute('aria-hidden', 'true');
        const parts = (c.authorName || '?').trim().split(/\s+/);
        avatar.textContent = (parts.length >= 2 ? parts[0][0] + parts[parts.length - 1][0] : (parts[0] || '?').slice(0, 2)).toUpperCase();

        const main = document.createElement('div');
        main.className = 'dx-ws-pr-comment-main';

        const head = document.createElement('div');
        head.className = 'dx-ws-pr-comment-head';

        const headLeft = document.createElement('div');
        headLeft.className = 'dx-ws-pr-comment-author';
        const author = document.createElement('span');
        author.className = 'dx-ws-pr-comment-name';
        author.textContent = c.authorName;
        const role = document.createElement('span');
        role.className = 'dx-ws-pr-comment-role';
        role.textContent = c.authorTitle;
        headLeft.appendChild(author);
        if (c.authorTitle) headLeft.appendChild(role);

        if (c.verdict === 'changes_requested') {
          const verdictEl = document.createElement('span');
          verdictEl.className = 'dx-ws-pr-comment-verdict is-changes';
          verdictEl.innerHTML = '<svg width="11" height="11" viewBox="0 0 16 16" fill="none" aria-hidden="true"><circle cx="8" cy="8" r="5.5" stroke="currentColor" stroke-width="1.4"/><path d="M8 5v3.5M8 11h.01" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg><span>requested changes</span>';
          headLeft.appendChild(verdictEl);
        } else if (c.verdict === 'approved') {
          const verdictEl = document.createElement('span');
          verdictEl.className = 'dx-ws-pr-comment-verdict is-approved';
          verdictEl.innerHTML = '<svg width="11" height="11" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3.5 8.5L6.5 11.5L12.5 4.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg><span>approved</span>';
          headLeft.appendChild(verdictEl);
        }

        if (c.createdAt) {
          const timeEl = document.createElement('span');
          timeEl.className = 'dx-ws-pr-comment-time';
          try {
            const d = new Date(c.createdAt);
            if (!isNaN(d.getTime())) {
              timeEl.textContent = d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
            }
          } catch { /* ignore invalid date */ }
          if (timeEl.textContent) headLeft.appendChild(timeEl);
        }
        head.appendChild(headLeft);

        if (c.isResolved) {
          const resTag = document.createElement('span');
          resTag.className = 'dx-ws-pr-tag';
          resTag.textContent = 'Resolved';
          head.appendChild(resTag);
        } else if (c.severity === 'blocking' && c.commentKind === 'inline') {
          const blkTag = document.createElement('span');
          blkTag.className = 'dx-ws-pr-tag is-blocking';
          blkTag.textContent = 'Blocking';
          head.appendChild(blkTag);
        }
        main.appendChild(head);

        const bodyWrap = document.createElement('div');
        bodyWrap.className = 'dx-ws-pr-comment-content';

        if (c.filePath) {
          const locBtn = document.createElement('button');
          locBtn.type = 'button';
          locBtn.className = 'dx-mono dx-ws-pr-loc';
          locBtn.textContent = c.lineNumber ? `${c.filePath}:${c.lineNumber}` : c.filePath;
          locBtn.addEventListener('click', () => {
            if (fileState.has(c.filePath)) {
              setPrDrawerOpen(false);
              selectFile(c.filePath, c.lineNumber || 1, 1);
            }
          });
          bodyWrap.appendChild(locBtn);
        }

        if (c.codeSnippet) {
          const code = document.createElement('pre');
          code.className = 'dx-mono dx-ws-pr-snippet';
          code.textContent = c.codeSnippet;
          bodyWrap.appendChild(code);
        }

        const body = document.createElement('p');
        body.className = 'dx-ws-pr-comment-body';
        let bodyText = c.body || '';
        if (c.authorRole === 'tech_lead' && c.commentKind === 'review_summary') {
          bodyText = bodyText
            .replace(/\b\d+\/\d+\s+(?:unit\s+)?tests?\s+passing\b[.,:;—–-]?\s*/gi, '')
            .replace(/\s{2,}/g, ' ')
            .trim() || bodyText;
        }
        appendInlineCodeText(body, bodyText);
        bodyWrap.appendChild(body);

        main.appendChild(bodyWrap);
        card.appendChild(avatar);
        card.appendChild(main);
        prCommentsEl.appendChild(card);
      });
    }

    renderPrDiff(pr.filesChanged);
  }

  async function loadPullRequestState() {
    setPrError('');
    if (!prLoaded && prLoadingEl) {
      prLoadingEl.hidden = false;
      if (prOpenViewEl) prOpenViewEl.hidden = true;
      if (prActiveViewEl) prActiveViewEl.hidden = true;
    }
    try {
      const res = await window.dx.api('GET', prEndpoint);
      if (!res.ok || !res.data) {
        setPrError((res.data && res.data.error) || 'Failed to load pull request state.');
        return;
      }
      prLoaded = true;
      if (prDefaultBranchEl) prDefaultBranchEl.textContent = res.data.defaultSourceBranch || 'fix/branch';
      if (prTitleInputEl && !prTitleInputEl.value) prTitleInputEl.value = res.data.defaultTitle || '';
      renderPullRequest(res.data.pullRequest || null);
    } catch {
      setPrError('Network error while loading pull request state.');
    } finally {
      if (prLoadingEl) prLoadingEl.hidden = true;
    }
  }

  function sleepMs(ms) {
    return new Promise(resolve => setTimeout(resolve, ms));
  }

  function setPrReviewingStage(stage) {
    if (!prReviewingEl) return;
    if (!stage) {
      prReviewingEl.hidden = true;
      return;
    }
    prReviewingEl.hidden = false;
    const isCodeReview = stage === 'review';
    if (prReviewingSubEl) {
      prReviewingSubEl.textContent = isCodeReview
        ? 'Waiting for Tech Lead code review...'
        : 'Running CI checks and unit tests...';
    }
    if (prStepCiEl) {
      prStepCiEl.classList.toggle('is-active', !isCodeReview);
      prStepCiEl.classList.toggle('is-done', isCodeReview);
    }
    if (prStepReviewEl) {
      prStepReviewEl.classList.toggle('is-active', isCodeReview);
      prStepReviewEl.classList.remove('is-done');
    }
  }

  function setOptimisticBoardInReview() {
    if (!Array.isArray(boardTasks) || boardTasks.length === 0) return;
    let changed = false;
    boardTasks.forEach(t => {
      if (t.isLearnerEligible !== false && t.status !== 'done') {
        t.status = 'in_review';
        t.subStatus = null;
        changed = true;
      }
    });
    if (changed) {
      renderActiveTicketBar();
      renderBoardKanban();
    }
  }

  async function submitOpenOrPushPr(title, description) {
    setPrError('');
    if (hasUnsavedChanges() || retryAttempt > 0) {
      void saveNow();
    }
    const prevStatus = prData ? prData.status : '';
    const targetBtn = prData ? prPushBtn : prOpenSubmitBtn;
    if (targetBtn) targetBtn.disabled = true;
    if (prMergeBtn) prMergeBtn.disabled = true;
    const origLabel = targetBtn ? targetBtn.textContent : '';
    if (targetBtn) targetBtn.textContent = 'In Review...';

    updatePrBadges('in_review');
    setOptimisticBoardInReview();
    setPrReviewingStage('ci');

    const startedAt = Date.now();
    const stageTimer = setTimeout(() => setPrReviewingStage('review'), 1100);

    try {
      const res = await window.dx.api('POST', prEndpoint, {
        title: title || null,
        description: description || null,
        files: collectSubmittedFiles()
      });

      clearTimeout(stageTimer);

      if (!res.ok || !res.data) {
        setPrReviewingStage(null);
        updatePrBadges(prevStatus);
        void loadBoardDrawerData(true);
        setPrError((res.data && res.data.error) || 'Failed to update pull request.');
        return;
      }

      const elapsed = Date.now() - startedAt;
      if (elapsed < 1100) {
        await sleepMs(1100 - elapsed);
      }
      setPrReviewingStage('review');
      await sleepMs(2200);
      setPrReviewingStage(null);

      prLoaded = true;
      renderPullRequest(res.data.pullRequest);
      if (res.data.submissionHistory && typeof renderHistoryList === 'function') {
        renderHistoryList(res.data.submissionHistory);
      }
      void loadBoardDrawerData(true);
      if (res.data.teamUpdate) {
        handleTeamUpdateNudge(res.data.teamUpdate);
      }
      showToast(
        res.data.pullRequest.status === 'approved'
          ? 'PR approved and ready to merge!'
          : 'PR updated. Review requested changes.',
        res.data.pullRequest.status === 'approved');
    } catch {
      clearTimeout(stageTimer);
      setPrReviewingStage(null);
      updatePrBadges(prevStatus);
      void loadBoardDrawerData(true);
      setPrError('Network error while updating pull request.');
    } finally {
      if (targetBtn) {
        targetBtn.disabled = false;
        targetBtn.textContent = origLabel;
      }
    }
  }

  if (prTopBtn) {
    prTopBtn.addEventListener('click', () => {
      setPrDrawerOpen(!prDrawerOpen);
    });
  }

  if (prCloseBtn) {
    prCloseBtn.addEventListener('click', () => setPrDrawerOpen(false));
  }

  if (prBackdropEl) {
    prBackdropEl.addEventListener('click', () => setPrDrawerOpen(false));
  }

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && prDrawerOpen) {
      setPrDrawerOpen(false);
    }
  });

  prSubtabBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      const target = btn.dataset.prSubtab;
      prSubtabBtns.forEach(b => b.classList.toggle('is-active', b === btn));
      if (prReviewViewEl) prReviewViewEl.hidden = target !== 'review';
      if (prDiffViewEl) prDiffViewEl.hidden = target !== 'diff';
    });
  });

  if (prOpenFormEl) {
    prOpenFormEl.addEventListener('submit', e => {
      e.preventDefault();
      void submitOpenOrPushPr(
        prTitleInputEl ? prTitleInputEl.value : '',
        prDescInputEl ? prDescInputEl.value : '');
    });
  }

  if (prDescInputEl && prOpenFormEl) {
    prDescInputEl.addEventListener('keydown', e => {
      if ((e.metaKey || e.ctrlKey) && e.key === 'Enter') {
        e.preventDefault();
        prOpenFormEl.requestSubmit();
      }
    });
  }

  if (prPushBtn) {
    prPushBtn.addEventListener('click', () => {
      void submitOpenOrPushPr(null, null);
    });
  }

  if (prMergeBtn) {
    prMergeBtn.addEventListener('click', async () => {
      setPrError('');
      prMergeBtn.disabled = true;
      const orig = prMergeBtn.textContent;
      prMergeBtn.textContent = 'Merging...';
      try {
        const res = await window.dx.api('POST', `${prEndpoint}/merge`);
        if (!res.ok || !res.data) {
          setPrError((res.data && res.data.error) || 'Failed to merge pull request.');
          prMergeBtn.disabled = false;
          prMergeBtn.textContent = orig;
          return;
        }
        renderPullRequest(res.data.pullRequest);
        boardLoaded = false;
        void loadBoardDrawerData(true);
        if (res.data.teamUpdate) {
          handleTeamUpdateNudge(res.data.teamUpdate);
        }
        showToast(`PR merged! +${res.data.pullRequest.xpReward} XP awarded.`, true);
      } catch {
        setPrError('Network error while merging pull request.');
        prMergeBtn.disabled = false;
        prMergeBtn.textContent = orig;
      }
    });
  }

  if (prCommentInputEl && prCommentFormEl) {
    prCommentInputEl.addEventListener('keydown', e => {
      if ((e.metaKey || e.ctrlKey) && e.key === 'Enter') {
        e.preventDefault();
        if (prCommentSubmitBtn && !prCommentSubmitBtn.disabled) {
          prCommentFormEl.requestSubmit();
        }
      }
    });
  }

  if (prCommentFormEl) {
    prCommentFormEl.addEventListener('submit', async e => {
      e.preventDefault();
      if (!prCommentInputEl || !prCommentSubmitBtn) return;
      const body = prCommentInputEl.value.trim();
      if (body.length < 2) {
        setPrError('Comment must be at least 2 characters.');
        return;
      }
      setPrError('');
      prCommentSubmitBtn.disabled = true;
      const origLabel = prCommentSubmitBtn.textContent;
      prCommentSubmitBtn.textContent = 'Posting...';
      try {
        const res = await window.dx.api('POST', `${prEndpoint}/comments`, { body });
        if (!res.ok || !res.data) {
          setPrError((res.data && res.data.error) || 'Failed to post comment.');
          return;
        }
        prCommentInputEl.value = '';
        renderPullRequest(res.data.pullRequest);
        if (prCommentsEl && prCommentsEl.lastElementChild) {
          prCommentsEl.lastElementChild.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }
      } catch {
        setPrError('Network error while posting comment.');
      } finally {
        prCommentSubmitBtn.textContent = origLabel;
        prCommentSubmitBtn.disabled = !prCommentInputEl.value.trim();
      }
    });
  }

  // Slide-Over Linear-Style Task Board Drawer
  const BOARD_STATUS_META = {
    todo: { label: 'To Do', accent: 'todo', nextStatus: 'in_progress', nextLabel: 'Start →', emptyHint: 'Nothing queued' },
    in_progress: { label: 'In Progress', accent: 'in-progress', nextStatus: 'in_review', nextLabel: 'Review →', emptyHint: 'Drop here to start' },
    in_review: { label: 'In Review', accent: 'in-review', nextStatus: 'done', nextLabel: 'Done ✓', emptyHint: 'Drop when ready for review' },
    done: { label: 'Done', accent: 'done', nextStatus: 'todo', nextLabel: 'Reopen ↺', emptyHint: 'Completed tasks appear here' }
  };

  const BOARD_GROUP_ORDER = ['todo', 'in_progress', 'in_review', 'done'];

  function setBoardError(msg) {
    if (!boardErrorEl) return;
    boardErrorEl.textContent = msg || '';
    boardErrorEl.hidden = !msg;
  }

  function closeBoardPopover() {
    if (!boardPopoverEl) return;
    boardPopoverEl.hidden = true;
    boardPopoverTaskId = null;
    if (boardPopoverTrigger) {
      boardPopoverTrigger.setAttribute('aria-expanded', 'false');
      boardPopoverTrigger = null;
    }
  }

  function openBoardPopover(taskId, triggerBtn) {
    if (!boardPopoverEl || !triggerBtn) return;
    const task = findBoardTask(taskId);
    if (!task) return;

    if (boardPopoverTaskId === taskId && !boardPopoverEl.hidden) {
      closeBoardPopover();
      return;
    }

    closeBoardPopover();
    boardPopoverTaskId = taskId;
    boardPopoverTrigger = triggerBtn;
    triggerBtn.setAttribute('aria-expanded', 'true');

    boardPopoverItems.forEach(item => {
      item.classList.toggle('is-current', item.dataset.wsPopoverStatus === task.status);
    });

    boardPopoverEl.hidden = false;
    const rect = triggerBtn.getBoundingClientRect();
    const drawerRect = boardDrawerEl.getBoundingClientRect();
    const popW = boardPopoverEl.offsetWidth || 158;
    const popH = boardPopoverEl.offsetHeight || 152;
    const relLeft = rect.left - drawerRect.left;
    const relBottom = rect.bottom - drawerRect.top;
    const relTop = rect.top - drawerRect.top;
    const left = Math.min(drawerRect.width - popW - 10, Math.max(10, relLeft));
    const top = relBottom + 6 + popH <= drawerRect.height - 10
      ? relBottom + 6
      : Math.max(52, relTop - popH - 6);
    boardPopoverEl.style.left = `${left}px`;
    boardPopoverEl.style.top = `${top}px`;
  }

  function isBoardTaskOverdue(task) {
    if (!task || task.status === 'done' || !task.dueAt) return false;
    const due = new Date(task.dueAt);
    return !Number.isNaN(due.getTime()) && due.getTime() < Date.now();
  }

  function formatBoardShortDue(iso, task) {
    if (!iso) return '-';
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return iso;
    if (task && task.status !== 'done') {
      const diffMs = d.getTime() - Date.now();
      const absMin = Math.round(Math.abs(diffMs) / 60000);
      if (diffMs < 0) {
        if (absMin < 60) return `Overdue ${absMin}m`;
        const hrs = Math.round(absMin / 60);
        return hrs < 48 ? `Overdue ${hrs}h` : 'Overdue';
      }
      if (absMin < 60) return `Due in ${absMin}m`;
      const hrs = Math.round(absMin / 60);
      if (hrs < 24) return `Due in ${hrs}h`;
    }
    return d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
  }

  function updateBoardProgressChrome(progress) {
    if (!progress) return;
    boardProgress = progress;
    if (boardCountEl) {
      boardCountEl.textContent = `${progress.doneCount}/${progress.totalTasks}`;
    }
    if (boardSubEl) {
      boardSubEl.textContent = `${progress.doneCount} of ${progress.totalTasks} tasks done · ${progress.completionPercent}%`;
    }
    if (boardProgressFillEl) {
      boardProgressFillEl.style.width = `${Math.max(0, Math.min(100, progress.completionPercent || 0))}%`;
    }
  }

  function findBoardTask(taskId) {
    return boardTasks.find(t => t.id === taskId) || null;
  }

  function getLearnerTasks() {
    return boardTasks.filter(t => t.isLearnerEligible !== false);
  }

  function findTaskByIdOrKey(tasks, idOrKey) {
    if (!idOrKey) return null;
    const needle = String(idOrKey).trim().toLowerCase();
    return tasks.find(t =>
      String(t.id || '').toLowerCase() === needle ||
      String(t.taskKey || '').toLowerCase() === needle
    ) || null;
  }

  function pickDefaultActiveTicket(tasks, serverActiveTaskId) {
    const eligible = tasks.filter(t => t.isLearnerEligible !== false);
    if (eligible.length === 0) return '';

    const urlParam = new URLSearchParams(window.location.search).get('task');
    const urlMatch = findTaskByIdOrKey(eligible, urlParam);
    if (urlMatch) return urlMatch.id;

    if (activeTicketId) {
      const current = eligible.find(t => t.id === activeTicketId);
      if (current) return current.id;
    }

    try {
      const saved = activeTicketStorageKey ? sessionStorage.getItem(activeTicketStorageKey) : '';
      const savedMatch = findTaskByIdOrKey(eligible, saved);
      if (savedMatch) return savedMatch.id;
    } catch {
      // Ignore storage errors.
    }

    if (serverActiveTaskId) {
      const serverMatch = eligible.find(t => t.id === serverActiveTaskId);
      if (serverMatch) return serverMatch.id;
    }

    const firstOpen = eligible.find(t => t.status !== 'done');
    return (firstOpen || eligible[0]).id;
  }

  function createStatusIconSvg(status) {
    const ns = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(ns, 'svg');
    const accent = (BOARD_STATUS_META[status] && BOARD_STATUS_META[status].accent) || 'todo';
    svg.setAttribute('class', `dx-ws-status-svg dx-ws-status-svg--${accent}`);
    svg.setAttribute('width', '14');
    svg.setAttribute('height', '14');
    svg.setAttribute('viewBox', '0 0 16 16');
    svg.setAttribute('fill', 'none');
    svg.setAttribute('aria-hidden', 'true');

    if (status === 'done') {
      const circle = document.createElementNS(ns, 'circle');
      circle.setAttribute('cx', '8');
      circle.setAttribute('cy', '8');
      circle.setAttribute('r', '6.5');
      circle.setAttribute('fill', 'currentColor');
      const check = document.createElementNS(ns, 'path');
      check.setAttribute('d', 'M5.2 8.2L7.1 10.1L11 6');
      check.setAttribute('stroke', 'var(--bd-check-fg)');
      check.setAttribute('stroke-width', '1.75');
      check.setAttribute('stroke-linecap', 'round');
      check.setAttribute('stroke-linejoin', 'round');
      svg.append(circle, check);
    } else if (status === 'in_progress') {
      const circle = document.createElementNS(ns, 'circle');
      circle.setAttribute('cx', '8');
      circle.setAttribute('cy', '8');
      circle.setAttribute('r', '5.75');
      circle.setAttribute('stroke', 'currentColor');
      circle.setAttribute('stroke-width', '1.6');
      const half = document.createElementNS(ns, 'path');
      half.setAttribute('d', 'M8 2.25A5.75 5.75 0 0 1 8 13.75Z');
      half.setAttribute('fill', 'currentColor');
      svg.append(circle, half);
    } else if (status === 'in_review') {
      const circle = document.createElementNS(ns, 'circle');
      circle.setAttribute('cx', '8');
      circle.setAttribute('cy', '8');
      circle.setAttribute('r', '5.75');
      circle.setAttribute('stroke', 'currentColor');
      circle.setAttribute('stroke-width', '1.6');
      const dot = document.createElementNS(ns, 'circle');
      dot.setAttribute('cx', '8');
      dot.setAttribute('cy', '8');
      dot.setAttribute('r', '2.6');
      dot.setAttribute('fill', 'currentColor');
      svg.append(circle, dot);
    } else {
      const circle = document.createElementNS(ns, 'circle');
      circle.setAttribute('cx', '8');
      circle.setAttribute('cy', '8');
      circle.setAttribute('r', '5.75');
      circle.setAttribute('stroke', 'currentColor');
      circle.setAttribute('stroke-width', '1.6');
      svg.append(circle);
    }

    return svg;
  }

  function renderActiveTicketBar() {
    const eligible = getLearnerTasks();
    if (eligible.length > 0 && !eligible.some(t => t.id === activeTicketId)) {
      activeTicketId = pickDefaultActiveTicket(boardTasks, null);
    }

    const byReq = new Map();
    eligible.forEach(t => {
      if (t.requirementId) byReq.set(String(t.requirementId).toLowerCase(), t);
    });

    specReqCards.forEach(card => {
      const reqId = (card.dataset.reqId || '').toLowerCase();
      const task = byReq.get(reqId) || null;
      const isSelected = Boolean(task && task.id === activeTicketId);
      card.classList.toggle('is-active-ticket', isSelected);
      card.classList.toggle('is-ticket-selectable', Boolean(task));

      if (task) {
        card.setAttribute('tabindex', '0');
        card.setAttribute('aria-pressed', String(isSelected));
        card.title = isSelected
          ? `Active ticket (${task.taskKey}). Saving code automatically tracks progress here.`
          : `Click to set ${task.taskKey} as your active ticket. Saving code moves it to In Progress.`;
      } else {
        card.removeAttribute('tabindex');
        card.removeAttribute('aria-pressed');
        card.removeAttribute('title');
      }

      const head = card.querySelector('.dx-ws-req-top') || card.querySelector('.dx-ws-req-head');
      if (!head) return;
      let metaWrap = head.querySelector('.dx-ws-req-meta');
      if (!task) {
        if (metaWrap) metaWrap.remove();
        return;
      }
      if (!metaWrap) {
        metaWrap = document.createElement('span');
        metaWrap.className = 'dx-ws-req-meta';
        head.appendChild(metaWrap);
      }

      const meta = BOARD_STATUS_META[task.status] || BOARD_STATUS_META.todo;
      const label = task.subStatus === 'changes_requested'
        ? 'Changes Requested'
        : task.subStatus === 'blocked'
          ? 'Blocked'
          : meta.label;
      const stateCls = task.subStatus === 'changes_requested'
        ? 'is-changes'
        : task.subStatus === 'blocked'
          ? 'is-blocked'
          : `is-${task.status}`;

      metaWrap.innerHTML = '';
      if (isSelected) {
        const activePill = document.createElement('span');
        activePill.className = 'dx-ws-req-active-pill';
        activePill.innerHTML = '<i aria-hidden="true"></i>Active';
        metaWrap.appendChild(activePill);
      } else if (task.status !== 'done') {
        const cue = document.createElement('span');
        cue.className = 'dx-ws-req-set-cue';
        cue.textContent = 'Set active';
        metaWrap.appendChild(cue);
      }

      const statusEl = document.createElement('span');
      statusEl.className = `dx-ws-req-status ${stateCls}`;
      statusEl.textContent = label;
      metaWrap.appendChild(statusEl);
    });
  }

  function setActiveTicket(taskId, announce) {
    const prevId = activeTicketId;
    activeTicketId = taskId || '';
    try {
      if (activeTicketStorageKey && activeTicketId) {
        sessionStorage.setItem(activeTicketStorageKey, activeTicketId);
      }
    } catch {
      // Ignore storage errors.
    }
    renderActiveTicketBar();
    if (boardLoaded) {
      renderBoardKanban();
    }
    if (announce && activeTicketId && activeTicketId !== prevId) {
      const task = findBoardTask(activeTicketId);
      if (task) {
        showToast(`Active ticket set to ${task.taskKey}. Saving code will track progress here.`, true);
      }
    }
  }

  function syncTaskFromServer(updatedTask) {
    if (!updatedTask || !updatedTask.id) return;
    const prev = boardTasks.find(t => t.id === updatedTask.id);
    const statusChanged = !prev || prev.status !== updatedTask.status;

    const idx = boardTasks.findIndex(t => t.id === updatedTask.id);
    if (idx >= 0) boardTasks[idx] = updatedTask;
    else boardTasks.push(updatedTask);

    if (statusChanged) {
      const eligible = getLearnerTasks();
      const todoCount = eligible.filter(t => t.status === 'todo').length;
      const inProgressCount = eligible.filter(t => t.status === 'in_progress').length;
      const inReviewCount = eligible.filter(t => t.status === 'in_review').length;
      const doneCount = eligible.filter(t => t.status === 'done').length;
      const total = eligible.length;
      updateBoardProgressChrome({
        totalTasks: total,
        todoCount,
        inProgressCount,
        inReviewCount,
        doneCount,
        completionPercent: total > 0 ? Math.round((doneCount / total) * 100) : 0
      });
    }

    renderActiveTicketBar();
    if (boardLoaded) {
      renderBoardKanban();
    }
  }

  function focusActiveTicketCriteria() {
    const task = findBoardTask(activeTicketId);
    if (!task || !task.requirementId) return;
    if (workbenchEl && workbenchEl.classList.contains('is-left-collapsed')) {
      setLeftPaneOpen(true);
    }
    switchLeftTab('brief');
    const card = Array.from(document.querySelectorAll('.dx-ws-req-card[data-req-id]'))
      .find(el => (el.dataset.reqId || '').toLowerCase() === String(task.requirementId).toLowerCase());
    if (!card) return;
    card.scrollIntoView({ behavior: 'smooth', block: 'center' });
    card.classList.remove('is-ticket-focus');
    void card.offsetWidth;
    card.classList.add('is-ticket-focus');
    setTimeout(() => card.classList.remove('is-ticket-focus'), 1800);
  }

  function matchesBoardFilters(task) {
    if (!task) return false;
    if (activeBoardFilter === 'open' && task.status === 'done') return false;
    if (activeBoardFilter === 'done' && task.status !== 'done') return false;

    const term = (boardSearchInput ? boardSearchInput.value : '').trim().toLowerCase();
    if (!term) return true;
    const hay = `${task.taskKey || ''} ${task.requirementId || ''} ${task.title || ''} ${task.description || ''}`.toLowerCase();
    return hay.includes(term);
  }

  function buildBoardTaskCard(task) {
    const meta = BOARD_STATUS_META[task.status] || BOARD_STATUS_META.todo;
    const criteria = Array.isArray(task.acceptanceCriteria) ? task.acceptanceCriteria : [];
    const isExpanded = expandedBoardAcIds.has(task.id);
    const isTeammate = task.ownerKind === 'teammate';
    const canMove = !boardReadOnly && !isTeammate;

    const card = document.createElement('article');
    card.className = `dx-ws-task-card${isTeammate ? ' is-teammate' : ''}`;
    card.draggable = canMove;
    card.dataset.taskId = task.id;
    card.dataset.taskStatus = task.status;

    const mainRow = document.createElement('div');
    mainRow.className = 'dx-ws-task-main-row';

    const ringBtn = document.createElement('button');
    ringBtn.type = 'button';
    ringBtn.className = 'dx-ws-task-ring-btn';
    ringBtn.disabled = !canMove;
    if (canMove) {
      ringBtn.dataset.wsStatusMenu = task.id;
      ringBtn.setAttribute('aria-haspopup', 'menu');
      ringBtn.setAttribute('aria-expanded', 'false');
      ringBtn.setAttribute('aria-label', `Change status for ${task.title || task.taskKey}`);
      ringBtn.title = `Status: ${meta.label} (click to change)`;
    } else {
      ringBtn.setAttribute('aria-label', `Status: ${meta.label} (read-only)`);
      ringBtn.title = isTeammate
        ? `Assigned to ${task.assigneeName || 'teammate'} · Updates automatically`
        : `Status: ${meta.label} (read-only)`;
    }
    ringBtn.appendChild(createStatusIconSvg(task.status));

    const content = document.createElement('div');
    content.className = 'dx-ws-task-content';

    const top = document.createElement('div');
    top.className = 'dx-ws-task-card-top';
    const keyEl = document.createElement('span');
    keyEl.className = 'dx-id dx-ws-task-key';
    keyEl.textContent = task.taskKey || '';
    const reqPill = document.createElement('span');
    reqPill.className = 'dx-id dx-ws-task-req';
    reqPill.textContent = task.requirementId || 'TASK';
    top.append(keyEl, reqPill);

    if (isTeammate && task.assigneeName) {
      const mateMeta = document.createElement('span');
      mateMeta.className = 'dx-ws-task-mate-name';
      mateMeta.textContent = task.assigneeName;
      top.appendChild(mateMeta);
    } else if (!isTeammate && task.id === activeTicketId) {
      const activeTag = document.createElement('span');
      activeTag.className = 'dx-ws-task-active-tag';
      activeTag.textContent = 'Active';
      activeTag.title = 'Saving code automatically tracks progress on this ticket';
      top.appendChild(activeTag);
    }

    if (task.subStatus === 'changes_requested') {
      const subPill = document.createElement('span');
      subPill.className = 'dx-ws-task-subpill is-changes';
      subPill.textContent = 'Changes Requested';
      top.appendChild(subPill);
    } else if (task.subStatus === 'blocked') {
      const subPill = document.createElement('span');
      subPill.className = 'dx-ws-task-subpill is-blocked';
      subPill.textContent = 'Blocked';
      top.appendChild(subPill);
    }

    if (task.dueAt) {
      const overdue = isBoardTaskOverdue(task);
      const duePill = document.createElement('span');
      duePill.className = `dx-ws-task-pill${overdue ? ' is-overdue' : ''}`;
      duePill.textContent = formatBoardShortDue(task.dueAt, task);
      duePill.title = formatFullTime(task.dueAt);
      top.appendChild(duePill);
    }

    const titleH = document.createElement('h4');
    titleH.className = 'dx-ws-task-title';
    const titleBtn = document.createElement('button');
    titleBtn.type = 'button';
    titleBtn.className = 'dx-ws-task-title-btn';
    titleBtn.dataset.openBoardTask = task.id;
    titleBtn.textContent = task.title || 'Task';
    titleH.appendChild(titleBtn);

    const subRow = document.createElement('div');
    subRow.className = 'dx-ws-task-sub-row';

    if (criteria.length > 0) {
      const acToggle = document.createElement('button');
      acToggle.type = 'button';
      acToggle.className = 'dx-ws-task-ac-toggle';
      acToggle.dataset.wsAcToggle = task.id;
      acToggle.setAttribute('aria-expanded', String(isExpanded));
      const chev = document.createElement('span');
      chev.className = 'dx-ws-task-ac-chev';
      chev.setAttribute('aria-hidden', 'true');
      chev.innerHTML = '<svg width="11" height="11" viewBox="0 0 16 16" fill="none"><path d="M6 3.5L10.5 8L6 12.5" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"/></svg>';
      const lbl = document.createElement('span');
      lbl.textContent = `${criteria.length} ${criteria.length === 1 ? 'criterion' : 'criteria'}`;
      acToggle.append(chev, lbl);
      subRow.appendChild(acToggle);
    } else {
      subRow.appendChild(document.createElement('span'));
    }

    if (canMove) {
      const quickBtn = document.createElement('button');
      quickBtn.type = 'button';
      quickBtn.className = 'dx-ws-task-quick-btn';
      quickBtn.dataset.wsQuickMove = task.id;
      quickBtn.dataset.wsTargetStatus = meta.nextStatus;
      quickBtn.textContent = meta.nextLabel;
      quickBtn.title = `Move to ${BOARD_STATUS_META[meta.nextStatus].label}`;
      subRow.appendChild(quickBtn);
    }

    content.append(top, titleH, subRow);

    if (criteria.length > 0 && isExpanded) {
      const peek = document.createElement('ul');
      peek.className = 'dx-ws-task-ac-peek';
      criteria.forEach(ac => {
        const li = document.createElement('li');
        appendInlineCodeText(li, ac);
        peek.appendChild(li);
      });
      content.appendChild(peek);
    }

    mainRow.append(ringBtn, content);
    card.appendChild(mainRow);

    return card;
  }

  function renderBoardKanban() {
    if (!boardKanbanEl) return;
    closeBoardPopover();
    boardKanbanEl.innerHTML = '';

    const visibleStatuses = activeBoardFilter === 'open'
      ? ['todo', 'in_progress', 'in_review']
      : activeBoardFilter === 'done'
        ? ['done']
        : BOARD_GROUP_ORDER;

    visibleStatuses.forEach(status => {
      const meta = BOARD_STATUS_META[status];
      const groupTasks = boardTasks.filter(t => t.status === status && matchesBoardFilters(t));

      const group = document.createElement('section');
      group.className = `dx-ws-board-group${groupTasks.length === 0 ? ' is-empty' : ''}`;
      group.dataset.wsCol = status;
      group.setAttribute('aria-label', `${meta.label} tasks`);

      const head = document.createElement('header');
      head.className = 'dx-ws-board-group-head';
      const headLeft = document.createElement('div');
      headLeft.className = 'dx-ws-board-group-left';

      const ring = createStatusIconSvg(status);

      const title = document.createElement('h3');
      title.className = 'dx-ws-board-group-title';
      title.textContent = meta.label;

      const count = document.createElement('span');
      count.className = 'dx-num dx-ws-board-group-count';
      count.textContent = String(groupTasks.length);

      headLeft.append(ring, title, count);
      head.appendChild(headLeft);

      if (groupTasks.length === 0) {
        const emptyLbl = document.createElement('span');
        emptyLbl.className = 'dx-ws-board-group-empty-lbl';
        emptyLbl.textContent = meta.emptyHint;
        head.appendChild(emptyLbl);
      }

      group.appendChild(head);

      if (groupTasks.length > 0) {
        const list = document.createElement('div');
        list.className = 'dx-ws-board-group-list';
        groupTasks.forEach(task => list.appendChild(buildBoardTaskCard(task)));
        group.appendChild(list);
      }

      group.addEventListener('dragover', e => {
        if (!draggedBoardTaskId) return;
        e.preventDefault();
        if (e.dataTransfer) e.dataTransfer.dropEffect = 'move';
        group.classList.add('is-drag-over');
      });

      group.addEventListener('dragleave', e => {
        if (!group.contains(e.relatedTarget)) {
          group.classList.remove('is-drag-over');
        }
      });

      group.addEventListener('drop', e => {
        e.preventDefault();
        group.classList.remove('is-drag-over');
        const taskId = draggedBoardTaskId || (e.dataTransfer && e.dataTransfer.getData('text/plain'));
        if (taskId) {
          void moveBoardTaskToStatus(taskId, status);
        }
      });

      boardKanbanEl.appendChild(group);
    });
  }

  function showBoardGridView() {
    closeBoardPopover();
    activeBoardTaskId = null;
    if (boardDetailNoteInput) {
      boardDetailNoteInput.value = '';
      boardDetailNoteInput.hidden = true;
    }
    if (boardDetailNoteToggleBtn) {
      boardDetailNoteToggleBtn.setAttribute('aria-expanded', 'false');
      boardDetailNoteToggleBtn.textContent = '+ Add note';
    }
    if (boardDetailViewEl) boardDetailViewEl.hidden = true;
    if (boardGridViewEl) boardGridViewEl.hidden = false;
  }

  function openBoardTaskDetail(taskId) {
    const task = findBoardTask(taskId);
    if (!task) return;
    closeBoardPopover();
    if (activeBoardTaskId !== task.id && boardDetailNoteInput) {
      boardDetailNoteInput.value = '';
      boardDetailNoteInput.hidden = true;
      if (boardDetailNoteToggleBtn) {
        boardDetailNoteToggleBtn.setAttribute('aria-expanded', 'false');
        boardDetailNoteToggleBtn.textContent = '+ Add note';
      }
    }
    activeBoardTaskId = task.id;

    if (boardDetailKeyEl) boardDetailKeyEl.textContent = task.taskKey || '';
    if (boardDetailReqEl) {
      boardDetailReqEl.textContent = task.requirementId || '';
      boardDetailReqEl.hidden = !task.requirementId;
    }
    if (boardDetailTitleEl) boardDetailTitleEl.textContent = task.title || 'Task Details';

    if (boardDetailSubStatusEl) {
      if (task.subStatus === 'changes_requested') {
        boardDetailSubStatusEl.textContent = 'Changes Requested';
        boardDetailSubStatusEl.className = 'dx-ws-task-subpill is-changes';
        boardDetailSubStatusEl.hidden = false;
      } else if (task.subStatus === 'blocked') {
        boardDetailSubStatusEl.textContent = 'Blocked';
        boardDetailSubStatusEl.className = 'dx-ws-task-subpill is-blocked';
        boardDetailSubStatusEl.hidden = false;
      } else {
        boardDetailSubStatusEl.hidden = true;
      }
    }

    const isTeammate = task.ownerKind === 'teammate';
    const canMove = !boardReadOnly && !isTeammate;

    if (boardDetailStatusControlsEl) boardDetailStatusControlsEl.hidden = !canMove;
    if (boardDetailNoteToggleBtn) boardDetailNoteToggleBtn.hidden = !canMove;
    if (boardDetailReadonlyStatusEl) {
      boardDetailReadonlyStatusEl.hidden = canMove;
      if (!canMove) {
        const meta = BOARD_STATUS_META[task.status] || BOARD_STATUS_META.todo;
        boardDetailReadonlyStatusEl.innerHTML = '';
        const pill = document.createElement('span');
        pill.className = 'dx-ws-board-readonly-pill';
        pill.appendChild(createStatusIconSvg(task.status));
        const lbl = document.createElement('span');
        lbl.textContent = meta.label;
        pill.appendChild(lbl);
        const caption = document.createElement('span');
        caption.className = 'dx-ws-board-readonly-caption';
        caption.textContent = isTeammate
          ? 'Updates automatically with sprint events'
          : 'Completed simulation · Read-only';
        boardDetailReadonlyStatusEl.append(pill, caption);
      }
    }

    boardDetailStatusBtns.forEach(btn => {
      const isActive = btn.dataset.wsDetailStatus === task.status;
      btn.classList.toggle('is-active', isActive);
      btn.setAttribute('aria-checked', String(isActive));
      btn.disabled = !canMove;
    });
    if (boardDetailNoteInput) {
      boardDetailNoteInput.disabled = !canMove;
    }

    if (boardDetailMetaEl) {
      boardDetailMetaEl.innerHTML = '';
      const assigneeLabel = isTeammate && task.assigneeName
        ? task.assigneeName
        : task.ownerKind === 'unassigned'
          ? 'Unassigned'
          : (bootstrap.playerName || 'You');

      const entries = [
        { label: 'Assignee', value: assigneeLabel, title: assigneeLabel, overdue: false },
        {
          label: 'Due',
          value: task.dueAt ? formatBoardShortDue(task.dueAt, task) : '—',
          title: task.dueAt ? formatFullTime(task.dueAt) : '',
          overdue: Boolean(task.dueAt && isBoardTaskOverdue(task))
        },
        {
          label: 'Updated',
          value: task.statusChangedAt ? formatRelativeTime(task.statusChangedAt) : '—',
          title: task.statusChangedAt ? formatFullTime(task.statusChangedAt) : '',
          overdue: false
        }
      ];

      entries.forEach(entry => {
        const cell = document.createElement('div');
        cell.className = 'dx-ws-board-meta-item';
        const dt = document.createElement('dt');
        dt.textContent = entry.label;
        const dd = document.createElement('dd');
        dd.textContent = entry.value;
        if (entry.title) dd.title = entry.title;
        if (entry.overdue) dd.classList.add('is-overdue');
        cell.append(dt, dd);
        boardDetailMetaEl.appendChild(cell);
      });
    }

    if (boardDetailDescEl) {
      boardDetailDescEl.textContent = '';
      appendInlineCodeText(boardDetailDescEl, task.description || '');
    }

    if (boardDetailCriteriaEl) {
      boardDetailCriteriaEl.innerHTML = '';
      const criteria = Array.isArray(task.acceptanceCriteria) ? task.acceptanceCriteria : [];
      if (boardDetailCriteriaSecEl) {
        boardDetailCriteriaSecEl.hidden = criteria.length === 0;
      }
      criteria.forEach(ac => {
        const li = document.createElement('li');
        appendInlineCodeText(li, ac);
        boardDetailCriteriaEl.appendChild(li);
      });
    }

    if (boardDetailHistoryEl) {
      boardDetailHistoryEl.innerHTML = '';
      const history = Array.isArray(task.history) ? task.history : [];
      if (history.length === 0) {
        const li = document.createElement('li');
        li.className = 'dx-ws-board-history-item';
        li.textContent = 'No status transitions recorded yet.';
        boardDetailHistoryEl.appendChild(li);
      } else {
        history.forEach(item => {
          const li = document.createElement('li');
          li.className = 'dx-ws-board-history-item';
          const top = document.createElement('div');
          top.className = 'dx-ws-board-history-top';
          const trans = document.createElement('span');
          trans.className = 'dx-ws-board-history-trans';
          const toLbl = (BOARD_STATUS_META[item.toStatus] && BOARD_STATUS_META[item.toStatus].label) || item.toStatus;
          if (item.fromStatus) {
            const fromLbl = (BOARD_STATUS_META[item.fromStatus] && BOARD_STATUS_META[item.fromStatus].label) || item.fromStatus;
            trans.textContent = `${fromLbl} → ${toLbl}`;
          } else {
            trans.textContent = `Assigned to ${toLbl}`;
          }
          const time = document.createElement('time');
          time.className = 'dx-num dx-ws-board-history-time';
          time.dateTime = item.changedAt || '';
          time.textContent = formatRelativeTime(item.changedAt);
          time.title = formatFullTime(item.changedAt);
          top.append(trans, time);
          li.appendChild(top);
          if (item.note) {
            const note = document.createElement('span');
            note.className = 'dx-ws-board-history-note';
            note.textContent = item.note;
            li.appendChild(note);
          }
          boardDetailHistoryEl.appendChild(li);
        });
      }
    }

    if (boardGridViewEl) boardGridViewEl.hidden = true;
    if (boardDetailViewEl) boardDetailViewEl.hidden = false;
  }

  async function moveBoardTaskToStatus(taskId, targetStatus, note) {
    const task = findBoardTask(taskId);
    if (!task || task.status === targetStatus) return;

    setBoardError('');
    closeBoardPopover();
    const card = boardKanbanEl && boardKanbanEl.querySelector(`.dx-ws-task-card[data-task-id="${taskId}"]`);
    if (card) card.classList.add('is-saving');

    const trimmedNote = typeof note === 'string' && note.trim() ? note.trim() : null;

    try {
      const url = `${boardEndpoint}/${encodeURIComponent(taskId)}/status`;
      const payload = trimmedNote ? { status: targetStatus, note: trimmedNote } : { status: targetStatus };
      const res = await window.dx.api('PATCH', url, payload);
      if (!res.ok || !res.data || !res.data.task) {
        const msg = (res.data && res.data.error) || 'Could not update task status.';
        setBoardError(msg);
        showToast(msg, false);
        return;
      }

      const updated = res.data.task;
      const idx = boardTasks.findIndex(t => t.id === updated.id);
      if (idx >= 0) boardTasks[idx] = updated;
      else boardTasks.push(updated);

      if (trimmedNote && boardDetailNoteInput) {
        boardDetailNoteInput.value = '';
      }

      updateBoardProgressChrome(res.data.progress);
      renderBoardKanban();
      renderActiveTicketBar();

      if (activeBoardTaskId === taskId && boardDetailViewEl && !boardDetailViewEl.hidden) {
        openBoardTaskDetail(taskId);
      }

      const lbl = (BOARD_STATUS_META[updated.status] && BOARD_STATUS_META[updated.status].label) || updated.status;
      showToast(res.data.message || `${updated.taskKey} moved to ${lbl}.`, true);
    } catch {
      setBoardError('Network error while updating task status.');
      showToast('Network error while updating task status.', false);
    } finally {
      if (card) card.classList.remove('is-saving');
    }
  }

  async function loadBoardDrawerData(silent) {
    if (isPreviewMode || !boardDrawerEl) return;
    if (!silent) {
      setBoardError('');
      if (!boardLoaded && boardLoadingEl) {
        boardLoadingEl.hidden = false;
        if (boardGridViewEl) boardGridViewEl.hidden = true;
        if (boardDetailViewEl) boardDetailViewEl.hidden = true;
      }
    }

    try {
      const res = await window.dx.api('GET', boardEndpoint);
      if (!res.ok || !res.data) {
        if (!silent) {
          setBoardError((res.data && res.data.error) || 'Unable to load Kanban task board.');
          if (boardGridViewEl) boardGridViewEl.hidden = false;
        }
        return;
      }

      boardLoaded = true;
      boardReadOnly = Boolean(res.data.isReadOnlyArchive || (res.data.enrollment && res.data.enrollment.status === 'completed'));
      boardTasks = Array.isArray(res.data.tasks) ? res.data.tasks : [];
      activeTicketId = pickDefaultActiveTicket(boardTasks, res.data.activeTaskId || null);
      if (res.data.progress) {
        updateBoardProgressChrome(res.data.progress);
      }
      renderActiveTicketBar();
      renderBoardKanban();
      if (!initialUrlTaskFocused && new URLSearchParams(window.location.search).get('task')) {
        initialUrlTaskFocused = true;
        focusActiveTicketCriteria();
      }
      if (activeBoardTaskId && boardDetailViewEl && !boardDetailViewEl.hidden) {
        if (findBoardTask(activeBoardTaskId)) {
          openBoardTaskDetail(activeBoardTaskId);
        } else {
          showBoardGridView();
        }
      } else if (!silent && boardGridViewEl) {
        boardGridViewEl.hidden = false;
      }
    } catch {
      if (!silent) {
        setBoardError('Network error while loading Kanban task board.');
        if (boardGridViewEl) boardGridViewEl.hidden = false;
      }
    } finally {
      if (!silent && boardLoadingEl) {
        boardLoadingEl.hidden = true;
      }
    }
  }

  function setBoardDrawerOpen(open) {
    boardDrawerOpen = Boolean(open);
    closeBoardPopover();
    if (boardDrawerOpen) {
      if (teamDrawerOpen) setTeamDrawerOpen(false);
      if (prDrawerOpen) setPrDrawerOpen(false);
      if (window.dxHints) window.dxHints.close(false);
    }
    if (boardDrawerEl) {
      boardDrawerEl.classList.toggle('is-open', boardDrawerOpen);
      boardDrawerEl.setAttribute('aria-hidden', String(!boardDrawerOpen));
    }
    if (boardBackdropEl) {
      boardBackdropEl.hidden = !boardDrawerOpen;
    }
    if (boardToggleBtn) {
      boardToggleBtn.setAttribute('aria-expanded', String(boardDrawerOpen));
    }
    if (boardDrawerOpen) {
      if (!boardLoaded) {
        void loadBoardDrawerData(false);
      } else if (boardDetailViewEl && !boardDetailViewEl.hidden && activeBoardTaskId) {
        openBoardTaskDetail(activeBoardTaskId);
      }
    }
  }

  if (boardToggleBtn) {
    boardToggleBtn.addEventListener('click', () => setBoardDrawerOpen(!boardDrawerOpen));
  }

  specReqCards.forEach(card => {
    const activateCard = () => {
      const reqId = (card.dataset.reqId || '').toLowerCase();
      if (!reqId) return;
      const match = getLearnerTasks().find(t => String(t.requirementId || '').toLowerCase() === reqId);
      if (match) setActiveTicket(match.id, true);
    };
    card.addEventListener('click', activateCard);
    card.addEventListener('keydown', e => {
      if (e.key === 'Enter' || e.key === ' ') {
        e.preventDefault();
        activateCard();
      }
    });
  });

  if (boardDetailNoteToggleBtn && boardDetailNoteInput) {
    boardDetailNoteToggleBtn.addEventListener('click', () => {
      const willOpen = boardDetailNoteInput.hidden;
      boardDetailNoteInput.hidden = !willOpen;
      boardDetailNoteToggleBtn.setAttribute('aria-expanded', String(willOpen));
      boardDetailNoteToggleBtn.textContent = willOpen ? 'Hide note' : '+ Add note';
      if (willOpen) boardDetailNoteInput.focus();
    });
  }

  if (boardCloseBtn) {
    boardCloseBtn.addEventListener('click', () => setBoardDrawerOpen(false));
  }

  if (boardBackdropEl) {
    boardBackdropEl.addEventListener('click', () => setBoardDrawerOpen(false));
  }

  if (boardSearchInput) {
    boardSearchInput.addEventListener('input', () => renderBoardKanban());
  }

  boardFilterBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      activeBoardFilter = btn.dataset.wsBoardFilter || 'all';
      boardFilterBtns.forEach(b => {
        const on = b === btn;
        b.classList.toggle('is-active', on);
        b.setAttribute('aria-pressed', String(on));
      });
      renderBoardKanban();
    });
  });

  if (boardDetailBackBtn) {
    boardDetailBackBtn.addEventListener('click', showBoardGridView);
  }

  boardDetailStatusBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      if (!activeBoardTaskId) return;
      const note = boardDetailNoteInput ? boardDetailNoteInput.value : '';
      void moveBoardTaskToStatus(activeBoardTaskId, btn.dataset.wsDetailStatus, note);
    });
  });

  boardPopoverItems.forEach(item => {
    item.addEventListener('click', () => {
      const targetStatus = item.dataset.wsPopoverStatus;
      const taskId = boardPopoverTaskId;
      closeBoardPopover();
      if (taskId && targetStatus) {
        void moveBoardTaskToStatus(taskId, targetStatus);
      }
    });
  });

  document.addEventListener('click', e => {
    if (boardPopoverEl && !boardPopoverEl.hidden && !boardPopoverEl.contains(e.target) && !e.target.closest('[data-ws-status-menu]')) {
      closeBoardPopover();
    }
  });

  const boardBodyEl = document.getElementById('ws-board-body');
  if (boardBodyEl) {
    boardBodyEl.addEventListener('scroll', closeBoardPopover, { passive: true });
  }
  window.addEventListener('resize', closeBoardPopover);

  if (boardKanbanEl) {
    boardKanbanEl.addEventListener('click', e => {
      const statusBtn = e.target.closest('[data-ws-status-menu]');
      if (statusBtn) {
        e.stopPropagation();
        openBoardPopover(statusBtn.dataset.wsStatusMenu, statusBtn);
        return;
      }

      const acBtn = e.target.closest('[data-ws-ac-toggle]');
      if (acBtn) {
        e.stopPropagation();
        const tid = acBtn.dataset.wsAcToggle;
        if (expandedBoardAcIds.has(tid)) expandedBoardAcIds.delete(tid);
        else expandedBoardAcIds.add(tid);
        renderBoardKanban();
        return;
      }

      const quickBtn = e.target.closest('[data-ws-quick-move]');
      if (quickBtn) {
        e.stopPropagation();
        void moveBoardTaskToStatus(quickBtn.dataset.wsQuickMove, quickBtn.dataset.wsTargetStatus);
        return;
      }

      const btn = e.target.closest('[data-open-board-task]');
      if (btn) {
        openBoardTaskDetail(btn.dataset.openBoardTask);
        return;
      }

      if (e.target.closest('select, option, a, button, input, label')) return;
      const card = e.target.closest('.dx-ws-task-card');
      if (card && card.dataset.taskId) {
        openBoardTaskDetail(card.dataset.taskId);
      }
    });

    boardKanbanEl.addEventListener('dragstart', e => {
      const card = e.target.closest('.dx-ws-task-card');
      if (!card) return;
      closeBoardPopover();
      draggedBoardTaskId = card.dataset.taskId;
      card.classList.add('is-dragging');
      if (e.dataTransfer) {
        e.dataTransfer.effectAllowed = 'move';
        e.dataTransfer.setData('text/plain', draggedBoardTaskId);
      }
    });

    boardKanbanEl.addEventListener('dragend', e => {
      const card = e.target.closest('.dx-ws-task-card');
      if (card) card.classList.remove('is-dragging');
      draggedBoardTaskId = null;
      boardKanbanEl.querySelectorAll('.dx-ws-board-group.is-drag-over').forEach(g => {
        g.classList.remove('is-drag-over');
      });
    });
  }

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && boardDrawerOpen) {
      if (boardPopoverEl && !boardPopoverEl.hidden) {
        closeBoardPopover();
      } else if (boardDetailViewEl && !boardDetailViewEl.hidden) {
        showBoardGridView();
      } else {
        setBoardDrawerOpen(false);
      }
    }
  });

  let tourSavedLayout = null;
  document.addEventListener('dx:close-drawers', e => {
    const except = e.detail && e.detail.except;
    if (except !== 'team' && teamDrawerOpen) setTeamDrawerOpen(false);
    if (except !== 'pr' && prDrawerOpen) setPrDrawerOpen(false);
    if (except !== 'board' && boardDrawerOpen) setBoardDrawerOpen(false);
  });
  document.addEventListener('dx:tour-start', () => {
    if (!workbenchEl || !consolePanelEl) return;
    const leftWasCollapsed = workbenchEl.classList.contains('is-left-collapsed');
    const consoleWasCollapsed = consolePanelEl.classList.contains('is-collapsed');
    tourSavedLayout = { leftWasCollapsed, consoleWasCollapsed };
    if (leftWasCollapsed || consoleWasCollapsed) {
      workbenchEl.classList.add('is-resizing');
      if (leftWasCollapsed) {
        workbenchEl.classList.remove('is-left-collapsed');
        if (briefExpandBtn) briefExpandBtn.hidden = true;
      }
      if (consoleWasCollapsed) {
        consolePanelEl.classList.remove('is-collapsed');
      }
      void workbenchEl.offsetWidth;
      workbenchEl.classList.remove('is-resizing');
      updateZenButtonState();
      if (editor) editor.layout();
    }
  });
  document.addEventListener('dx:tour-end', () => {
    if (!tourSavedLayout || !workbenchEl || !consolePanelEl) return;
    const { leftWasCollapsed, consoleWasCollapsed } = tourSavedLayout;
    tourSavedLayout = null;
    if (leftWasCollapsed) {
      workbenchEl.classList.add('is-left-collapsed');
      if (briefExpandBtn) briefExpandBtn.hidden = false;
    }
    if (consoleWasCollapsed) {
      consolePanelEl.classList.add('is-collapsed');
    }
    if (leftWasCollapsed || consoleWasCollapsed) {
      updateZenButtonState();
      relayoutEditor();
    }
  });

  window.addEventListener('beforeunload', flushOnUnload);
  window.addEventListener('pagehide', flushOnUnload);
  window.addEventListener('pageshow', () => { unloadDispatched = false; });

  initFiles();
  applySavedPrefs();
  initSplitters();
  renderFileTabs();
  const hydrationPromise = hydrateInitialDrafts();
  void loadSubmissionHistory();
  if (!isPreviewMode && boardDrawerEl) {
    void loadBoardDrawerData(true);
  }
  initMonaco(hydrationPromise);
})();

document.addEventListener('click', e => {
  const chip = e.target.closest('[data-ws-quick-badge]');
  if (!chip) return;
  const input = document.getElementById('ws-team-summary');
  const badge = chip.dataset.wsQuickBadge || 'on_track';
  const text = chip.dataset.wsQuickText || '';
  if (input) input.value = text;
  const radio = document.querySelector(`input[name="wsTeamStatus"][value="${badge}"]`);
  if (radio) radio.checked = true;
  const form = document.getElementById('ws-team-form');
  if (form && typeof form.requestSubmit === 'function') form.requestSubmit();
});
