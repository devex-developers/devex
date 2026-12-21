// Content Management Studio (DEVEX-77). Strictly XSS-safe DOM rendering (textContent only).
(function () {
  const root = document.getElementById('content-studio-root');
  const bootstrapEl = document.getElementById('content-studio-bootstrap');
  if (!root || !bootstrapEl || !window.dx) return;

  let bootstrap;
  try { bootstrap = JSON.parse(bootstrapEl.textContent || '{}'); } catch { return; }

  const templates = Array.isArray(bootstrap.templates) ? bootstrap.templates : [];
  const envRunnerSpec = bootstrap.runnerSpec || {
    targetFramework: 'net11.0', maxTimeoutSeconds: 5, maxMemoryLimitMb: 256,
    maxCpuLimit: '0.5', maxFileCount: 12, maxTotalCodeBytes: 131072
  };

  const pageHead = document.getElementById('cm-page-head');
  const catalogView = document.getElementById('cm-catalog-view');
  const editorView = document.getElementById('cm-editor-view');
  const globalErr = document.getElementById('cm-global-err');
  const globalOk = document.getElementById('cm-global-ok');
  const editorErr = document.getElementById('cm-editor-err');
  const editorOk = document.getElementById('cm-editor-ok');

  const statTotal = document.getElementById('cm-stat-total');
  const statPublished = document.getElementById('cm-stat-published');
  const statDrafts = document.getElementById('cm-stat-drafts');
  const statArchived = document.getElementById('cm-stat-archived');

  const newDialog = document.getElementById('cm-new-dialog');
  const newDlgClose = document.getElementById('cm-new-dlg-close');
  const newDlgCancel = document.getElementById('cm-new-dlg-cancel');
  const newBlankBtn = document.getElementById('cm-new-blank-btn');
  const templateGrid = document.getElementById('cm-template-grid');

  const scenariosTbody = document.getElementById('cm-scenarios-tbody');
  const searchInput = document.getElementById('cm-search');
  const statusButtons = Array.from(document.querySelectorAll('[data-status-filter]'));
  const diffSelect = document.getElementById('cm-diff-filter');

  const newScenarioBtn = document.getElementById('cm-new-scenario-btn');
  const backBtn = document.getElementById('cm-back-btn');
  const editorTitleEl = document.getElementById('cm-editor-title');
  const editorStatusTag = document.getElementById('cm-editor-status-tag');
  const previewLink = document.getElementById('cm-preview-link');
  const saveBtn = document.getElementById('cm-save-btn');
  const publishBtn = document.getElementById('cm-publish-btn');
  const restoreBtn = document.getElementById('cm-restore-btn');
  const archiveBtn = document.getElementById('cm-archive-btn');
  const deleteBtn = document.getElementById('cm-delete-btn');
  const enrollNote = document.getElementById('cm-editor-enroll-note');
  const editorForm = document.getElementById('cm-editor-form');

  const tabBtns = Array.from(document.querySelectorAll('[data-cm-tab]'));
  const tabPanels = Array.from(document.querySelectorAll('[data-cm-panel]'));
  const tabBriefCount = document.getElementById('cm-tab-brief-count');
  const tabFilesCount = document.getElementById('cm-tab-files-count');
  const tabTestsCount = document.getElementById('cm-tab-tests-count');
  const tabTeamCount = document.getElementById('cm-tab-team-count');

  const fCode = document.getElementById('cm-code');
  const fDiff = document.getElementById('cm-difficulty');
  const fSource = document.getElementById('cm-source');
  const fTitle = document.getElementById('cm-title');
  const fTrack = document.getElementById('cm-track');
  const fXp = document.getElementById('cm-xp');
  const fMinutes = document.getElementById('cm-minutes');
  const fSkills = document.getElementById('cm-skills');
  const fCoName = document.getElementById('cm-co-name');
  const fCoLoc = document.getElementById('cm-co-location');
  const fCoInd = document.getElementById('cm-co-industry');
  const fCoSum = document.getElementById('cm-co-summary');
  const fTeamSquad = document.getElementById('cm-team-squad');
  const fTeamLead = document.getElementById('cm-team-lead');
  const fTeamTicket = document.getElementById('cm-team-ticket');
  const fTeamGoal = document.getElementById('cm-team-goal');

  const avPm = document.getElementById('cm-av-pm');
  const avLead = document.getElementById('cm-av-lead');
  const avQa = document.getElementById('cm-av-qa');
  const fTsPmName = document.getElementById('cm-ts-pm-name');
  const fTsPmTitle = document.getElementById('cm-ts-pm-title');
  const fTsLeadName = document.getElementById('cm-ts-lead-name');
  const fTsLeadRoleMirror = document.getElementById('cm-ts-lead-role-mirror');
  const fTsQaName = document.getElementById('cm-ts-qa-name');
  const fTsQaTitle = document.getElementById('cm-ts-qa-title');
  const fTsKickoffPm = document.getElementById('cm-ts-kickoff-pm');
  const fTsKickoffLead = document.getElementById('cm-ts-kickoff-lead');
  const fTsFirstSave = document.getElementById('cm-ts-first-save');
  const fTsAllPassed = document.getElementById('cm-ts-all-passed');
  const addPersonaBtn = document.getElementById('cm-add-persona-btn');
  const customPersonasKicker = document.getElementById('cm-custom-personas-kicker');
  const customPersonasListEl = document.getElementById('cm-custom-personas-list');
  const hintsListEl = document.getElementById('cm-hints-list');
  const addHintBtn = document.getElementById('cm-add-hint-btn');

  const fOverview = document.getElementById('cm-overview');
  const reqListEl = document.getElementById('cm-req-list');
  const addReqBtn = document.getElementById('cm-add-req-btn');
  const fConstraints = document.getElementById('cm-constraints');
  const taskListEl = document.getElementById('cm-task-list');
  const addTaskBtn = document.getElementById('cm-add-task-btn');

  const starterDropzone = document.getElementById('cm-starter-dropzone');
  const starterUploadInput = document.getElementById('cm-starter-upload-input');
  const starterUploadBtn = document.getElementById('cm-starter-upload-btn');
  const filesUsageEl = document.getElementById('cm-files-usage');
  const toggleAllFilesBtn = document.getElementById('cm-toggle-all-files-btn');
  const filesListEl = document.getElementById('cm-files-list');
  const addFileBtn = document.getElementById('cm-add-file-btn');

  const fRsTimeout = document.getElementById('cm-rs-timeout');
  const fRsMem = document.getElementById('cm-rs-mem');
  const testsCard = document.getElementById('cm-tests-card');
  const sampleCard = document.getElementById('cm-sample-card');
  const fTestsSource = document.getElementById('cm-tests-source');
  const parsedTestsCount = document.getElementById('cm-parsed-tests-count');
  const parsedTestChips = document.getElementById('cm-parsed-test-chips');
  const testsMetaEl = document.getElementById('cm-tests-meta');
  const testsUploadInput = document.getElementById('cm-tests-upload-input');
  const testsUploadBtn = document.getElementById('cm-tests-upload-btn');
  const testsDownloadBtn = document.getElementById('cm-tests-download-btn');
  const testsExpandBtn = document.getElementById('cm-tests-expand-btn');

  const fSampleSource = document.getElementById('cm-sample-source');
  const sampleMetaEl = document.getElementById('cm-sample-meta');
  const sampleUploadInput = document.getElementById('cm-sample-upload-input');
  const sampleUploadBtn = document.getElementById('cm-sample-upload-btn');
  const sampleDownloadBtn = document.getElementById('cm-sample-download-btn');
  const sampleExpandBtn = document.getElementById('cm-sample-expand-btn');

  const runSampleChk = document.getElementById('cm-run-sample-chk');
  const runDryBtn = document.getElementById('cm-run-dry-btn');
  const validationOutput = document.getElementById('cm-validation-output');

  const fWCorr = document.getElementById('cm-w-correctness');
  const fWBuild = document.getElementById('cm-w-build');
  const fWQual = document.getElementById('cm-w-quality');
  const weightSumEl = document.getElementById('cm-weight-sum');
  const barC = document.getElementById('cm-bar-c');
  const barB = document.getElementById('cm-bar-b');
  const barQ = document.getElementById('cm-bar-q');
  const fPassThreshold = document.getElementById('cm-pass-threshold');
  const fReqAllTests = document.getElementById('cm-require-all-tests');
  const fCustomChecks = document.getElementById('cm-custom-checks');

  const CHEVRON_SVG = '<svg class="dx-cm-chevron" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M6 3.5L10.5 8 6 12.5" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>';

  const state = {
    query: '',
    status: '',
    difficulty: '',
    editingId: null,
    editingStatus: 'draft',
    editingEnrollments: 0,
    templateId: null,
    requirements: [],
    tasks: [],
    starterFiles: [],
    customPersonas: [],
    blockedHints: [],
    debounce: null,
    reqId: 0
  };

  function el(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text != null) n.textContent = text;
    return n;
  }

  function showBanner(box, msg, scrollTo) {
    if (!box) return;
    box.textContent = msg || '';
    box.hidden = !msg;
    if (msg && scrollTo) box.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  }

  function extractError(res, fallback) {
    if (!res || !res.data) return fallback;
    if (res.data.error) return res.data.error;
    if (res.data.errors && typeof res.data.errors === 'object') {
      const msgs = Object.values(res.data.errors).flat().filter(Boolean);
      if (msgs.length) return msgs.join(' ');
    }
    return res.data.title || fallback;
  }

  function countLines(str) {
    if (!str) return 0;
    return str.split(/\r?\n/).length;
  }

  function byteLen(str) {
    return new Blob([str || '']).size;
  }

  function formatKb(bytes) {
    return bytes < 1024 ? `${bytes} B` : `${(bytes / 1024).toFixed(1)} KB`;
  }

  function downloadCsFile(filename, content) {
    const name = (filename || 'File.cs').split('/').pop() || 'File.cs';
    const blob = new Blob([content || ''], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = name.endsWith('.cs') ? name : name + '.cs';
    document.body.appendChild(a);
    a.click();
    a.remove();
    URL.revokeObjectURL(url);
  }

  function readUploadedCsFile(file) {
    return new Promise((resolve, reject) => {
      if (!file.name.toLowerCase().endsWith('.cs')) {
        reject(new Error(`"${file.name}" is not a .cs file.`));
        return;
      }
      const maxBytes = envRunnerSpec.maxTotalCodeBytes || 131072;
      if (file.size > maxBytes) {
        reject(new Error(`"${file.name}" exceeds the ${Math.round(maxBytes / 1024)} KB runner cap.`));
        return;
      }
      const reader = new FileReader();
      reader.onload = () => resolve({ name: file.name, content: String(reader.result || '') });
      reader.onerror = () => reject(new Error(`Failed to read "${file.name}".`));
      reader.readAsText(file);
    });
  }

  function wireAccordionToggle(cardEl, onToggle) {
    const head = cardEl.querySelector('.dx-cm-acc-head');
    if (!head) return;
    const toggle = () => {
      const open = cardEl.classList.toggle('is-open');
      head.setAttribute('aria-expanded', String(open));
      if (onToggle) onToggle(open);
    };
    head.addEventListener('click', e => {
      if (e.target.closest('[data-stop-toggle], button, input, a, label')) return;
      toggle();
    });
    head.addEventListener('keydown', e => {
      if (e.target !== head) return;
      if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggle(); }
    });
  }

  function wireDropTarget(targetEl, onFiles) {
    if (!targetEl) return;
    targetEl.addEventListener('dragover', e => {
      e.preventDefault();
      targetEl.classList.add('is-dragover');
    });
    targetEl.addEventListener('dragleave', e => {
      if (!targetEl.contains(e.relatedTarget)) targetEl.classList.remove('is-dragover');
    });
    targetEl.addEventListener('drop', e => {
      e.preventDefault();
      targetEl.classList.remove('is-dragover');
      if (e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files.length) {
        void onFiles(Array.from(e.dataTransfer.files));
      }
    });
  }

  function switchTab(name) {
    tabBtns.forEach(b => {
      const on = b.dataset.cmTab === name;
      b.classList.toggle('is-active', on);
      b.setAttribute('aria-selected', String(on));
    });
    tabPanels.forEach(p => { p.hidden = p.dataset.cmPanel !== name; });
  }

  function updateTabCounts() {
    if (tabBriefCount) tabBriefCount.textContent = String(state.requirements.length + state.tasks.length);
    if (tabFilesCount) tabFilesCount.textContent = String(state.starterFiles.length);
    const totalBytes = state.starterFiles.reduce((sum, f) => sum + byteLen(f.content), 0);
    const maxFiles = envRunnerSpec.maxFileCount || 12;
    const maxKb = Math.round((envRunnerSpec.maxTotalCodeBytes || 131072) / 1024);
    if (filesUsageEl) {
      filesUsageEl.textContent = `${state.starterFiles.length} / ${maxFiles} files · ${formatKb(totalBytes)} / ${maxKb} KB`;
    }
  }

  function updateWeightSum() {
    const c = Math.max(0, Number(fWCorr.value) || 0);
    const b = Math.max(0, Number(fWBuild.value) || 0);
    const q = Math.max(0, Number(fWQual.value) || 0);
    const sum = c + b + q;
    weightSumEl.textContent = `${sum} / 100`;
    weightSumEl.style.color = sum === 100 ? 'var(--ok)' : 'var(--err)';
    const denom = Math.max(100, sum);
    if (barC) barC.style.width = `${(c / denom) * 100}%`;
    if (barB) barB.style.width = `${(b / denom) * 100}%`;
    if (barQ) barQ.style.width = `${(q / denom) * 100}%`;
  }

  function updateCodeMeta() {
    const tSrc = fTestsSource.value || '';
    const sSrc = fSampleSource.value || '';

    const testRe = /new(?:\s+DevExTestCase)?\s*\(\s*"(T\d+)"\s*,\s*"([^"]+)"\s*,\s*"([^"]+)"/g;
    const found = [];
    let m;
    while ((m = testRe.exec(tSrc)) !== null) {
      found.push({ id: m[1], name: m[2], cat: m[3] });
    }

    parsedTestsCount.textContent = `${found.length} test${found.length === 1 ? '' : 's'}`;
    if (tabTestsCount) tabTestsCount.textContent = String(found.length);
    testsMetaEl.textContent = `${countLines(tSrc)} lines · ${formatKb(byteLen(tSrc))}`;
    sampleMetaEl.textContent = `${countLines(sSrc)} lines · ${formatKb(byteLen(sSrc))}`;

    parsedTestChips.textContent = '';
    found.forEach(t => {
      const chip = el('span', 'dx-cm-test-chip');
      chip.appendChild(el('b', '', t.id));
      chip.appendChild(document.createTextNode(t.name));
      parsedTestChips.appendChild(chip);
    });
  }

  function formatStatusLabel(st) {
    if (st === 'published') return 'Published';
    if (st === 'archived') return 'Archived';
    return 'Draft';
  }

  function formatDiffLabel(d) {
    if (d === 'intermediate') return 'Intermediate';
    if (d === 'advanced') return 'Advanced';
    return 'Beginner';
  }

  function renderTemplatePicker() {
    templateGrid.textContent = '';
    templates.forEach(tpl => {
      const btn = el('button', 'dx-cm-tpl-card');
      btn.type = 'button';
      const top = el('div', 'dx-cm-card-head');
      top.appendChild(el('span', `dx-badge dx-badge--${tpl.difficultyLevel}`, formatDiffLabel(tpl.difficultyLevel)));
      top.appendChild(el('span', 'dx-mono dx-cm-acc-meta', `${tpl.starterFiles.length} files`));
      btn.appendChild(top);
      btn.appendChild(el('strong', '', tpl.name));
      btn.appendChild(el('span', '', tpl.summary));
      btn.addEventListener('click', () => {
        newDialog.close();
        openNewFromTemplate(tpl);
      });
      templateGrid.appendChild(btn);
    });
  }

  function renderCatalog(data) {
    if (!data) return;
    if (data.stats) {
      statTotal.textContent = String(data.stats.totalScenarios);
      statPublished.textContent = String(data.stats.publishedCount);
      statDrafts.textContent = String(data.stats.draftCount);
      statArchived.textContent = String(data.stats.archivedCount);
    }

    scenariosTbody.textContent = '';
    const list = Array.isArray(data.scenarios) ? data.scenarios : [];

    if (list.length === 0) {
      const tr = el('tr');
      const td = el('td', 'dx-adm-empty', 'No scenarios match the current filters.');
      td.colSpan = 5;
      tr.appendChild(td);
      scenariosTbody.appendChild(tr);
      return;
    }

    list.forEach(s => {
      const tr = el('tr');

      const tdMain = el('td');
      const cell = el('div', 'dx-adm-user-cell');
      cell.appendChild(el('span', 'dx-adm-user-name', s.title));
      cell.appendChild(el('span', 'dx-adm-user-sub dx-mono', `${s.code} · +${s.xpReward} XP`));
      tdMain.appendChild(cell);

      const tdDiff = el('td');
      tdDiff.appendChild(el('span', `dx-badge dx-badge--${s.difficultyLevel}`, formatDiffLabel(s.difficultyLevel)));

      const tdStatus = el('td');
      tdStatus.appendChild(el('span', `dx-adm-tag dx-adm-tag--${s.contentStatus}`, formatStatusLabel(s.contentStatus)));

      const tdTests = el('td', 'dx-mono', `${s.testCaseCount}`);

      const tdAct = el('td');
      const actions = el('div', 'dx-adm-row-actions');

      const editBtn = el('button', 'dx-adm-btn-sm', 'Edit');
      editBtn.type = 'button';
      editBtn.addEventListener('click', () => openExistingScenario(s.id));
      actions.appendChild(editBtn);

      const prevLink = el('a', 'dx-adm-btn-sm', 'Preview');
      prevLink.href = `/simulations/${encodeURIComponent(s.code)}/workspace`;
      actions.appendChild(prevLink);

      if (s.contentStatus === 'draft') {
        const pubBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-sm--ok', 'Publish');
        pubBtn.type = 'button';
        pubBtn.addEventListener('click', () => runLifecycleAction(s, 'publish', pubBtn));
        actions.appendChild(pubBtn);
      } else if (s.contentStatus === 'published') {
        const archBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-sm--danger', 'Archive');
        archBtn.type = 'button';
        archBtn.addEventListener('click', () => runLifecycleAction(s, 'archive', archBtn));
        actions.appendChild(archBtn);
      } else {
        const resBtn = el('button', 'dx-adm-btn-sm', 'Restore');
        resBtn.type = 'button';
        resBtn.addEventListener('click', () => runLifecycleAction(s, 'unarchive', resBtn));
        actions.appendChild(resBtn);
      }

      tdAct.appendChild(actions);
      tr.append(tdMain, tdDiff, tdStatus, tdTests, tdAct);
      scenariosTbody.appendChild(tr);
    });
  }

  async function loadCatalog() {
    const reqId = ++state.reqId;
    showBanner(globalErr, '');
    const params = new URLSearchParams();
    if (state.query) params.set('q', state.query);
    if (state.status) params.set('status', state.status);
    if (state.difficulty) params.set('difficulty', state.difficulty);

    const res = await window.dx.api('GET', `/api/content/scenarios?${params.toString()}`);
    if (reqId !== state.reqId) return;
    if (!res.ok || !res.data) {
      showBanner(globalErr, extractError(res, 'Failed to load scenarios.'));
      return;
    }
    renderCatalog(res.data);
  }

  async function runLifecycleAction(scenario, action, btn) {
    const label = action === 'publish' ? 'Publish' : (action === 'archive' ? 'Archive' : 'Restore');
    if (!window.confirm(`${label} "${scenario.title}" (${scenario.code})?`)) return;

    showBanner(globalErr, '');
    showBanner(globalOk, '');
    btn.disabled = true;
    const res = await window.dx.api('POST', `/api/content/scenarios/${encodeURIComponent(scenario.id)}/${action}`);
    btn.disabled = false;

    if (!res.ok) {
      showBanner(globalErr, extractError(res, `Unable to ${label.toLowerCase()} scenario.`));
      return;
    }
    showBanner(globalOk, (res.data && res.data.message) || 'Scenario updated.');
    await loadCatalog();
  }

  const MAX_CUSTOM_PERSONAS = 6;
  const PERSONA_PRESETS = [
    { title: 'Security Engineer', placeholderName: 'Marco Reyes' },
    { title: 'Database Admin', placeholderName: 'Camille Soriano' },
    { title: 'Client Stakeholder', placeholderName: 'Elena Bautista' }
  ];

  function initialsFor(name, fallback) {
    const cleaned = (name || '').replace(/dr\./ig, '').trim();
    if (!cleaned) return fallback;
    const parts = cleaned.split(/\s+/).filter(Boolean).slice(0, 2);
    return parts.map(p => p[0].toUpperCase()).join('') || fallback;
  }

  function nextCustomPersonaId() {
    const used = new Set(state.customPersonas.map(p => p.id));
    let n = state.customPersonas.length + 1;
    while (used.has(`custom-${n}`)) n++;
    return `custom-${n}`;
  }

  function getSpeakerOptions() {
    const core = [
      { id: 'tech_lead', label: `${fTsLeadName.value.trim() || 'Tech Lead'} · ${fTeamLead.value.trim() || 'Tech Lead'}`, shortLabel: 'Tech Lead', isCustom: false },
      { id: 'project_manager', label: `${fTsPmName.value.trim() || 'Project Manager'} · ${fTsPmTitle.value.trim() || 'Project Manager'}`, shortLabel: 'PM', isCustom: false },
      { id: 'qa_tester', label: `${fTsQaName.value.trim() || 'QA Tester'} · ${fTsQaTitle.value.trim() || 'QA Tester'}`, shortLabel: 'QA', isCustom: false }
    ];
    const custom = state.customPersonas.map((p, idx) => {
      const name = (p.name || '').trim() || `Custom #${idx + 1}`;
      const title = (p.title || '').trim() || 'Teammate';
      return { id: p.id, label: `${name} · ${title}`, shortLabel: title, isCustom: true };
    });
    return { core, custom };
  }

  function resolveSpeakerBadge(speakerId) {
    const { core, custom } = getSpeakerOptions();
    const all = [...core, ...custom];
    return all.find(o => o.id === speakerId) || core[0];
  }

  function populateSpeakerSelect(selectEl, selectedId) {
    selectEl.textContent = '';
    const { core, custom } = getSpeakerOptions();

    const coreGroup = document.createElement('optgroup');
    coreGroup.label = 'Core squad';
    core.forEach(o => {
      const opt = document.createElement('option');
      opt.value = o.id;
      opt.textContent = o.label;
      coreGroup.appendChild(opt);
    });
    selectEl.appendChild(coreGroup);

    if (custom.length > 0) {
      const customGroup = document.createElement('optgroup');
      customGroup.label = 'Custom teammates';
      custom.forEach(o => {
        const opt = document.createElement('option');
        opt.value = o.id;
        opt.textContent = o.label;
        customGroup.appendChild(opt);
      });
      selectEl.appendChild(customGroup);
    }

    const validIds = new Set([...core, ...custom].map(o => o.id));
    selectEl.value = validIds.has(selectedId) ? selectedId : 'tech_lead';
  }

  function syncHintSpeakerControls() {
    if (!hintsListEl) return;
    hintsListEl.querySelectorAll('[data-hint-idx]').forEach(card => {
      const idx = Number(card.dataset.hintIdx);
      const hint = state.blockedHints[idx];
      if (!hint) return;
      const sel = card.querySelector('[data-hint-speaker-select]');
      const pill = card.querySelector('[data-hint-speaker-pill]');
      if (sel) {
        populateSpeakerSelect(sel, hint.speakerId || 'tech_lead');
        hint.speakerId = sel.value === 'tech_lead' ? null : sel.value;
      }
      if (pill) {
        const info = resolveSpeakerBadge(hint.speakerId || 'tech_lead');
        pill.textContent = info.shortLabel;
        pill.className = `dx-cm-pill-mini ${info.isCustom ? 'dx-cm-pill-mini--custom' : 'dx-cm-pill-mini--entry'}`;
      }
    });
  }

  function updateTeamMeta() {
    if (avPm) avPm.textContent = initialsFor(fTsPmName.value, 'PM');
    if (avLead) avLead.textContent = initialsFor(fTsLeadName.value, 'TL');
    if (avQa) avQa.textContent = initialsFor(fTsQaName.value, 'QA');
    if (fTsLeadRoleMirror && document.activeElement !== fTsLeadRoleMirror) {
      fTsLeadRoleMirror.value = fTeamLead.value || '';
    }
    const count = state.customPersonas.length;
    if (customPersonasKicker) customPersonasKicker.textContent = `Custom teammates · ${count} / ${MAX_CUSTOM_PERSONAS}`;
    if (addPersonaBtn) {
      addPersonaBtn.disabled = count >= MAX_CUSTOM_PERSONAS;
      addPersonaBtn.textContent = count >= MAX_CUSTOM_PERSONAS ? 'Max 6 custom' : '+ Add persona';
    }
    if (tabTeamCount) tabTeamCount.textContent = String(3 + count);
    syncHintSpeakerControls();
  }

  function addCustomPersona(preset) {
    if (state.customPersonas.length >= MAX_CUSTOM_PERSONAS) return;
    state.customPersonas.push({
      id: nextCustomPersonaId(),
      name: '',
      title: preset ? preset.title : '',
      kickoffMessage: '',
      _placeholderName: preset ? preset.placeholderName : 'Alex Rivera',
      _focus: true
    });
    renderCustomPersonas();
  }

  function renderCustomPersonas() {
    if (!customPersonasListEl) return;
    customPersonasListEl.textContent = '';

    if (state.customPersonas.length === 0) {
      const empty = el('div', 'dx-cm-persona-empty');
      empty.appendChild(el('span', 'dx-muted', 'No custom teammates yet. Add specialists who chime in on kickoff or specific blockers:'));
      const presetRow = el('div', 'dx-cm-preset-row');
      PERSONA_PRESETS.forEach(p => {
        const btn = el('button', 'dx-adm-btn-sm dx-adm-btn-xs', `+ ${p.title}`);
        btn.type = 'button';
        btn.addEventListener('click', () => addCustomPersona(p));
        presetRow.appendChild(btn);
      });
      empty.appendChild(presetRow);
      customPersonasListEl.appendChild(empty);
      updateTeamMeta();
      return;
    }

    const grid = el('div', 'dx-cm-grid2');
    let focusInput = null;

    state.customPersonas.forEach((p, idx) => {
      const card = el('div', 'dx-cm-persona-card dx-cm-persona-card--custom');

      const head = el('div', 'dx-cm-persona-head dx-cm-persona-head--spread');
      const left = el('div', 'dx-cm-persona-head');
      const av = el('span', 'dx-cm-avatar dx-cm-avatar--custom', initialsFor(p.name, 'TM'));
      av.setAttribute('aria-hidden', 'true');
      const pill = el('span', 'dx-cm-pill-mini dx-cm-pill-mini--custom', (p.title || '').trim() || 'Custom teammate');
      left.append(av, pill);

      const rmBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-xs dx-adm-btn-sm--danger', 'Remove');
      rmBtn.type = 'button';
      rmBtn.addEventListener('click', () => {
        const removedId = p.id;
        state.customPersonas.splice(idx, 1);
        state.blockedHints.forEach(h => {
          if (h.speakerId === removedId) h.speakerId = null;
        });
        renderCustomPersonas();
      });
      head.append(left, rmBtn);

      const row = el('div', 'dx-cm-grid2');
      const nameWrap = el('div');
      nameWrap.appendChild(el('label', 'dx-lbl', 'Name'));
      const nameIn = el('input', 'dx-in');
      nameIn.maxLength = 80;
      nameIn.value = p.name || '';
      nameIn.placeholder = p._placeholderName || 'Marco Reyes';
      nameIn.addEventListener('input', () => {
        p.name = nameIn.value;
        av.textContent = initialsFor(p.name, 'TM');
        syncHintSpeakerControls();
      });
      nameWrap.appendChild(nameIn);
      if (p._focus) {
        focusInput = nameIn;
        delete p._focus;
      }

      const titleWrap = el('div');
      titleWrap.appendChild(el('label', 'dx-lbl', 'Role / Title'));
      const titleIn = el('input', 'dx-in');
      titleIn.maxLength = 80;
      titleIn.value = p.title || '';
      titleIn.placeholder = 'Security Engineer';
      titleIn.addEventListener('input', () => {
        p.title = titleIn.value;
        pill.textContent = titleIn.value.trim() || 'Custom teammate';
        syncHintSpeakerControls();
      });
      titleWrap.appendChild(titleIn);
      row.append(nameWrap, titleWrap);

      const kickWrap = el('div');
      kickWrap.appendChild(el('label', 'dx-lbl', 'Kickoff message (optional)'));
      const kickIn = el('textarea', 'dx-in dx-textarea');
      kickIn.rows = 2;
      kickIn.maxLength = 600;
      kickIn.value = p.kickoffMessage || '';
      kickIn.placeholder = 'Posted on enrollment — leave blank if this persona only replies to keyword hints.';
      kickIn.addEventListener('input', () => { p.kickoffMessage = kickIn.value; });
      kickWrap.appendChild(kickIn);

      card.append(head, row, kickWrap);
      grid.appendChild(card);
    });

    customPersonasListEl.appendChild(grid);
    updateTeamMeta();
    if (focusInput) focusInput.focus();
  }

  function renderBlockedHints(openIndex) {
    hintsListEl.textContent = '';
    if (state.blockedHints.length === 0) {
      hintsListEl.appendChild(el('p', 'dx-muted', 'No keyword hints configured yet. Learners will receive generic fallback tips.'));
      updateTeamMeta();
      return;
    }

    state.blockedHints.forEach((h, idx) => {
      const isOpen = openIndex === idx || h._open;
      const card = el('div', `dx-cm-acc${isOpen ? ' is-open' : ''}`);
      card.dataset.hintIdx = String(idx);

      const head = el('div', 'dx-cm-acc-head');
      head.setAttribute('role', 'button');
      head.tabIndex = 0;
      head.setAttribute('aria-expanded', String(Boolean(isOpen)));

      const left = el('div', 'dx-cm-acc-left');
      left.innerHTML = CHEVRON_SVG;
      const speakerInfo = resolveSpeakerBadge(h.speakerId || 'tech_lead');
      const speakerPill = el('span', `dx-cm-pill-mini ${speakerInfo.isCustom ? 'dx-cm-pill-mini--custom' : 'dx-cm-pill-mini--entry'}`, speakerInfo.shortLabel);
      speakerPill.dataset.hintSpeakerPill = '1';
      const kwPreview = el('span', 'dx-cm-acc-title', (h.keywords || []).length ? (h.keywords || []).join(', ') : 'No keywords yet');
      left.append(speakerPill, kwPreview);

      const right = el('div', 'dx-adm-row-actions');
      right.dataset.stopToggle = '1';
      const rm = el('button', 'dx-adm-btn-sm dx-adm-btn-xs dx-adm-btn-sm--danger', 'Remove');
      rm.type = 'button';
      rm.addEventListener('click', () => { state.blockedHints.splice(idx, 1); renderBlockedHints(); });
      right.appendChild(rm);
      head.append(left, right);

      const body = el('div', 'dx-cm-acc-body');
      const topRow = el('div', 'dx-cm-grid2');

      const spWrap = el('div');
      spWrap.appendChild(el('label', 'dx-lbl', 'Responding persona'));
      const spSel = el('select', 'dx-in');
      spSel.dataset.hintSpeakerSelect = '1';
      populateSpeakerSelect(spSel, h.speakerId || 'tech_lead');
      spSel.addEventListener('change', () => {
        h.speakerId = spSel.value === 'tech_lead' ? null : spSel.value;
        const info = resolveSpeakerBadge(h.speakerId || 'tech_lead');
        speakerPill.textContent = info.shortLabel;
        speakerPill.className = `dx-cm-pill-mini ${info.isCustom ? 'dx-cm-pill-mini--custom' : 'dx-cm-pill-mini--entry'}`;
      });
      spWrap.appendChild(spSel);

      const kwWrap = el('div');
      kwWrap.appendChild(el('label', 'dx-lbl', 'Trigger keywords (comma-separated)'));
      const kwIn = el('input', 'dx-in');
      kwIn.value = (h.keywords || []).join(', ');
      kwIn.placeholder = 'e.g., round, decimal, midpoint';
      kwIn.addEventListener('input', () => {
        h.keywords = kwIn.value.split(',').map(s => s.trim()).filter(Boolean);
        kwPreview.textContent = h.keywords.length ? h.keywords.join(', ') : 'No keywords yet';
      });
      kwWrap.appendChild(kwIn);
      topRow.append(spWrap, kwWrap);

      const repWrap = el('div');
      repWrap.appendChild(el('label', 'dx-lbl', 'Reply message'));
      const repIn = el('textarea', 'dx-in dx-textarea');
      repIn.rows = 2;
      repIn.maxLength = 500;
      repIn.value = h.reply || '';
      repIn.placeholder = 'Helpful nudge when a learner mentions those keywords...';
      repIn.addEventListener('input', () => { h.reply = repIn.value; });
      repWrap.appendChild(repIn);

      body.append(topRow, repWrap);
      card.append(head, body);
      wireAccordionToggle(card);
      hintsListEl.appendChild(card);
      delete h._open;
    });
    updateTeamMeta();
  }

  // ----- Collapsible Requirements -----
  function renderRequirements(openIndex) {
    reqListEl.textContent = '';
    if (state.requirements.length === 0) {
      reqListEl.appendChild(el('p', 'dx-muted', 'No requirements added yet.'));
      updateTabCounts();
      return;
    }
    state.requirements.forEach((req, idx) => {
      const isOpen = openIndex === idx || req._open;
      const card = el('div', `dx-cm-acc${isOpen ? ' is-open' : ''}`);
      const head = el('div', 'dx-cm-acc-head');
      head.setAttribute('role', 'button');
      head.tabIndex = 0;
      head.setAttribute('aria-expanded', String(Boolean(isOpen)));

      const left = el('div', 'dx-cm-acc-left');
      left.innerHTML = CHEVRON_SVG;
      const idTag = el('span', 'dx-cm-pill-mini dx-cm-pill-mini--entry dx-mono', req.id || `FR-${String(idx + 1).padStart(2, '0')}`);
      const titleSpan = el('span', 'dx-cm-acc-title', req.title || 'Untitled requirement');
      const acMeta = el('span', 'dx-cm-acc-meta', `${(req.acceptanceCriteria || []).length} criteria`);
      left.append(idTag, titleSpan, acMeta);

      const right = el('div', 'dx-adm-row-actions');
      right.dataset.stopToggle = '1';
      const rm = el('button', 'dx-adm-btn-sm dx-adm-btn-xs dx-adm-btn-sm--danger', 'Remove');
      rm.type = 'button';
      rm.addEventListener('click', () => { state.requirements.splice(idx, 1); renderRequirements(); });
      right.appendChild(rm);
      head.append(left, right);

      const body = el('div', 'dx-cm-acc-body');
      const grid = el('div', 'dx-cm-grid2');

      const idWrap = el('div');
      idWrap.appendChild(el('label', 'dx-lbl', 'Requirement ID'));
      const idIn = el('input', 'dx-in dx-mono');
      idIn.value = req.id || `FR-${String(idx + 1).padStart(2, '0')}`;
      idIn.addEventListener('input', () => { req.id = idIn.value; idTag.textContent = idIn.value || 'FR'; });
      idWrap.appendChild(idIn);

      const titleWrap = el('div');
      titleWrap.appendChild(el('label', 'dx-lbl', 'Title'));
      const titleIn = el('input', 'dx-in');
      titleIn.value = req.title || '';
      titleIn.placeholder = 'e.g., Regular & Overtime Pay';
      titleIn.addEventListener('input', () => { req.title = titleIn.value; titleSpan.textContent = titleIn.value || 'Untitled requirement'; });
      titleWrap.appendChild(titleIn);
      grid.append(idWrap, titleWrap);

      const descWrap = el('div');
      descWrap.appendChild(el('label', 'dx-lbl', 'Description'));
      const descIn = el('textarea', 'dx-in dx-textarea');
      descIn.rows = 2;
      descIn.value = req.description || '';
      descIn.addEventListener('input', () => { req.description = descIn.value; });
      descWrap.appendChild(descIn);

      const acWrap = el('div');
      acWrap.appendChild(el('label', 'dx-lbl', 'Acceptance criteria (one per line)'));
      const acIn = el('textarea', 'dx-in dx-textarea');
      acIn.rows = 2;
      acIn.value = (req.acceptanceCriteria || []).join('\n');
      acIn.addEventListener('input', () => {
        req.acceptanceCriteria = acIn.value.split('\n').map(s => s.trim()).filter(Boolean);
        acMeta.textContent = `${req.acceptanceCriteria.length} criteria`;
      });
      acWrap.appendChild(acIn);

      body.append(grid, descWrap, acWrap);
      card.append(head, body);
      wireAccordionToggle(card);
      reqListEl.appendChild(card);
      delete req._open;
    });
    updateTabCounts();
  }

  // ----- Collapsible Tasks -----
  function renderTasks(openIndex) {
    taskListEl.textContent = '';
    if (state.tasks.length === 0) {
      taskListEl.appendChild(el('p', 'dx-muted', 'No tasks added yet.'));
      updateTabCounts();
      return;
    }
    state.tasks.forEach((t, idx) => {
      const isOpen = openIndex === idx || t._open;
      const card = el('div', `dx-cm-acc${isOpen ? ' is-open' : ''}`);
      const head = el('div', 'dx-cm-acc-head');
      head.setAttribute('role', 'button');
      head.tabIndex = 0;
      head.setAttribute('aria-expanded', String(Boolean(isOpen)));

      const left = el('div', 'dx-cm-acc-left');
      left.innerHTML = CHEVRON_SVG;
      const idTag = el('span', 'dx-cm-pill-mini dx-cm-pill-mini--ro dx-mono', t.id || `TASK-${idx + 1}`);
      const titleSpan = el('span', 'dx-cm-acc-title', t.title || 'Untitled task');
      const hrsMeta = el('span', 'dx-cm-acc-meta dx-mono', `${t.deadlineOffsetHours || 4}h`);
      left.append(idTag, titleSpan, hrsMeta);

      const right = el('div', 'dx-adm-row-actions');
      right.dataset.stopToggle = '1';
      const rm = el('button', 'dx-adm-btn-sm dx-adm-btn-xs dx-adm-btn-sm--danger', 'Remove');
      rm.type = 'button';
      rm.addEventListener('click', () => { state.tasks.splice(idx, 1); renderTasks(); });
      right.appendChild(rm);
      head.append(left, right);

      const body = el('div', 'dx-cm-acc-body');
      const grid = el('div', 'dx-cm-grid3');

      const idWrap = el('div');
      idWrap.appendChild(el('label', 'dx-lbl', 'Task ID'));
      const idIn = el('input', 'dx-in dx-mono');
      idIn.value = t.id || `TASK-${idx + 1}`;
      idIn.addEventListener('input', () => { t.id = idIn.value; idTag.textContent = idIn.value || 'TASK'; });
      idWrap.appendChild(idIn);

      const titleWrap = el('div');
      titleWrap.appendChild(el('label', 'dx-lbl', 'Title'));
      const titleIn = el('input', 'dx-in');
      titleIn.value = t.title || '';
      titleIn.placeholder = 'e.g., Fix overtime calculation';
      titleIn.addEventListener('input', () => { t.title = titleIn.value; titleSpan.textContent = titleIn.value || 'Untitled task'; });
      titleWrap.appendChild(titleIn);

      const hrsWrap = el('div');
      hrsWrap.appendChild(el('label', 'dx-lbl', 'Deadline offset (hours)'));
      const hrsIn = el('input', 'dx-in dx-mono');
      hrsIn.type = 'number'; hrsIn.min = '1'; hrsIn.max = '168';
      hrsIn.value = String(t.deadlineOffsetHours || 4);
      hrsIn.addEventListener('input', () => { t.deadlineOffsetHours = Number(hrsIn.value) || 4; hrsMeta.textContent = `${t.deadlineOffsetHours}h`; });
      hrsWrap.appendChild(hrsIn);
      grid.append(idWrap, titleWrap, hrsWrap);

      const descWrap = el('div');
      descWrap.appendChild(el('label', 'dx-lbl', 'Instructions'));
      const descIn = el('textarea', 'dx-in dx-textarea');
      descIn.rows = 2;
      descIn.value = t.description || '';
      descIn.addEventListener('input', () => { t.description = descIn.value; });
      descWrap.appendChild(descIn);

      const acWrap = el('div');
      acWrap.appendChild(el('label', 'dx-lbl', 'Acceptance criteria (one per line)'));
      const acIn = el('textarea', 'dx-in dx-textarea');
      acIn.rows = 2;
      acIn.value = (t.acceptanceCriteria || []).join('\n');
      acIn.addEventListener('input', () => {
        t.acceptanceCriteria = acIn.value.split('\n').map(s => s.trim()).filter(Boolean);
      });
      acWrap.appendChild(acIn);

      body.append(grid, descWrap, acWrap);
      card.append(head, body);
      wireAccordionToggle(card);
      taskListEl.appendChild(card);
      delete t._open;
    });
    updateTabCounts();
  }

  // ----- Collapsible Starter Code Cards with Upload / Download / Expand -----
  function renderStarterFiles(openIndex) {
    filesListEl.textContent = '';
    if (state.starterFiles.length === 0) {
      filesListEl.appendChild(el('p', 'dx-muted', 'No C# starter files yet. Upload .cs files above or click "+ Blank .cs".'));
      updateTabCounts();
      updateToggleAllLabel();
      return;
    }

    state.starterFiles.forEach((f, idx) => {
      const isOpen = openIndex === idx || (openIndex === undefined && f._open !== false && idx === 0);
      const card = el('div', `dx-cm-acc${isOpen ? ' is-open' : ''}`);
      card.dataset.fileCard = String(idx);

      const head = el('div', 'dx-cm-acc-head');
      head.setAttribute('role', 'button');
      head.tabIndex = 0;
      head.setAttribute('aria-expanded', String(Boolean(isOpen)));

      const left = el('div', 'dx-cm-acc-left');
      left.innerHTML = CHEVRON_SVG;
      const pathSpan = el('span', 'dx-cm-acc-title dx-mono', f.virtualPath || 'Untitled.cs');
      const modePill = el('span', `dx-cm-pill-mini ${f.isReadOnly ? 'dx-cm-pill-mini--ro' : 'dx-cm-pill-mini--edit'}`, f.isReadOnly ? 'Read-only' : 'Editable');
      const entryPill = el('span', 'dx-cm-pill-mini dx-cm-pill-mini--entry', 'Entry');
      entryPill.hidden = !f.isEntryPoint;
      const metaSpan = el('span', 'dx-cm-acc-meta dx-mono', `${countLines(f.content)} lines · ${formatKb(byteLen(f.content))}`);
      left.append(pathSpan, modePill, entryPill, metaSpan);

      const right = el('div', 'dx-adm-row-actions');
      right.dataset.stopToggle = '1';

      const replaceInput = el('input');
      replaceInput.type = 'file';
      replaceInput.accept = '.cs,text/plain';
      replaceInput.hidden = true;
      replaceInput.addEventListener('change', async () => {
        if (!replaceInput.files || !replaceInput.files[0]) return;
        try {
          const uploaded = await readUploadedCsFile(replaceInput.files[0]);
          f.content = uploaded.content;
          codeIn.value = uploaded.content;
          metaSpan.textContent = `${countLines(f.content)} lines · ${formatKb(byteLen(f.content))}`;
          updateTabCounts();
          showBanner(editorOk, `Replaced "${f.virtualPath}" from ${uploaded.name}.`);
        } catch (err) {
          showBanner(editorErr, err.message, true);
        } finally {
          replaceInput.value = '';
        }
      });

      const replaceBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-xs', 'Upload .cs');
      replaceBtn.type = 'button';
      replaceBtn.addEventListener('click', () => replaceInput.click());

      const dlBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-xs', 'Download');
      dlBtn.type = 'button';
      dlBtn.addEventListener('click', () => downloadCsFile(f.virtualPath, f.content));

      const expandBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-xs', 'Expand');
      expandBtn.type = 'button';

      const rmBtn = el('button', 'dx-adm-btn-sm dx-adm-btn-xs dx-adm-btn-sm--danger', 'Remove');
      rmBtn.type = 'button';
      rmBtn.addEventListener('click', () => { state.starterFiles.splice(idx, 1); renderStarterFiles(); });

      right.append(replaceInput, replaceBtn, dlBtn, expandBtn, rmBtn);
      head.append(left, right);

      const body = el('div', 'dx-cm-acc-body');
      const bar = el('div', 'dx-cm-code-bar');

      const pathIn = el('input', 'dx-in dx-mono');
      pathIn.style.maxWidth = '340px';
      pathIn.style.height = '34px';
      pathIn.value = f.virtualPath || '';
      pathIn.placeholder = 'Services/Calculator.cs';
      pathIn.setAttribute('aria-label', 'Virtual file path');
      pathIn.addEventListener('input', () => {
        f.virtualPath = pathIn.value;
        pathSpan.textContent = pathIn.value || 'Untitled.cs';
      });

      const flags = el('div', 'dx-adm-row-actions');
      const roLbl = el('label');
      roLbl.style.cssText = 'display:inline-flex;align-items:center;gap:6px;font-size:12.5px;font-weight:600;color:#34405A';
      const roChk = el('input'); roChk.type = 'checkbox'; roChk.checked = Boolean(f.isReadOnly);
      roChk.addEventListener('change', () => {
        f.isReadOnly = roChk.checked;
        modePill.textContent = f.isReadOnly ? 'Read-only' : 'Editable';
        modePill.className = `dx-cm-pill-mini ${f.isReadOnly ? 'dx-cm-pill-mini--ro' : 'dx-cm-pill-mini--edit'}`;
      });
      roLbl.append(roChk, document.createTextNode('Read-only'));

      const epLbl = el('label');
      epLbl.style.cssText = 'display:inline-flex;align-items:center;gap:6px;font-size:12.5px;font-weight:600;color:#34405A';
      const epChk = el('input'); epChk.type = 'checkbox'; epChk.checked = Boolean(f.isEntryPoint);
      epChk.addEventListener('change', () => {
        f.isEntryPoint = epChk.checked;
        entryPill.hidden = !f.isEntryPoint;
      });
      epLbl.append(epChk, document.createTextNode('Entry point'));

      flags.append(roLbl, epLbl);
      bar.append(pathIn, flags);

      const codeIn = el('textarea', 'dx-cm-code-area');
      codeIn.spellcheck = false;
      codeIn.value = f.content || '';
      codeIn.placeholder = '// Paste or upload C# code...';
      codeIn.addEventListener('input', () => {
        f.content = codeIn.value;
        metaSpan.textContent = `${countLines(f.content)} lines · ${formatKb(byteLen(f.content))}`;
        updateTabCounts();
      });

      expandBtn.addEventListener('click', () => {
        if (!card.classList.contains('is-open')) {
          card.classList.add('is-open');
          head.setAttribute('aria-expanded', 'true');
        }
        const expanded = codeIn.classList.toggle('is-expanded');
        expandBtn.textContent = expanded ? 'Shrink' : 'Expand';
      });

      body.append(bar, codeIn);
      card.append(head, body);
      wireAccordionToggle(card, updateToggleAllLabel);
      wireDropTarget(card, async files => {
        try {
          const uploaded = await readUploadedCsFile(files[0]);
          f.content = uploaded.content;
          codeIn.value = uploaded.content;
          metaSpan.textContent = `${countLines(f.content)} lines · ${formatKb(byteLen(f.content))}`;
          updateTabCounts();
          showBanner(editorOk, `Replaced "${f.virtualPath}" from ${uploaded.name}.`);
        } catch (err) {
          showBanner(editorErr, err.message, true);
        }
      });

      filesListEl.appendChild(card);
      delete f._open;
    });

    updateTabCounts();
    updateToggleAllLabel();
  }

  function updateToggleAllLabel() {
    if (!toggleAllFilesBtn) return;
    const cards = Array.from(filesListEl.querySelectorAll('.dx-cm-acc'));
    const anyOpen = cards.some(c => c.classList.contains('is-open'));
    toggleAllFilesBtn.textContent = anyOpen ? 'Collapse all' : 'Expand all';
    toggleAllFilesBtn.hidden = cards.length === 0;
  }

  async function importStarterFiles(fileList) {
    showBanner(editorErr, '');
    showBanner(editorOk, '');
    const imported = [];
    for (const file of fileList) {
      try {
        const { name, content } = await readUploadedCsFile(file);
        const existingIdx = state.starterFiles.findIndex(f =>
          (f.virtualPath || '').split('/').pop().toLowerCase() === name.toLowerCase());
        if (existingIdx >= 0) {
          state.starterFiles[existingIdx].content = content;
          state.starterFiles[existingIdx]._open = true;
        } else {
          const defaultFolder = name.toLowerCase().includes('model') || name.toLowerCase().includes('contract')
            ? 'Models/'
            : 'Services/';
          state.starterFiles.push({
            virtualPath: defaultFolder + name,
            content,
            isReadOnly: false,
            isEntryPoint: state.starterFiles.length === 0,
            sortOrder: state.starterFiles.length + 1,
            _open: true
          });
        }
        imported.push(name);
      } catch (err) {
        showBanner(editorErr, err.message, true);
      }
    }
    if (imported.length) {
      renderStarterFiles(state.starterFiles.length - 1);
      showBanner(editorOk, `Imported ${imported.join(', ')}.`);
    }
  }

  function hydrateEditor(data, isNew) {
    state.editingId = isNew ? null : data.id;
    state.editingStatus = isNew ? 'draft' : (data.contentStatus || 'draft');
    state.editingEnrollments = isNew ? 0 : (data.enrollmentCount || 0);
    state.templateId = data.templateId || null;

    editorTitleEl.textContent = isNew ? 'New Scenario' : `${data.code} · ${data.title}`;
    editorStatusTag.textContent = formatStatusLabel(state.editingStatus);
    editorStatusTag.className = `dx-adm-tag dx-adm-tag--${state.editingStatus}`;
    saveBtn.textContent = isNew ? 'Save Draft' : 'Save';
    publishBtn.hidden = state.editingStatus === 'published';
    restoreBtn.hidden = isNew || state.editingStatus !== 'archived';
    archiveBtn.hidden = isNew || state.editingStatus === 'archived';
    deleteBtn.hidden = isNew || state.editingStatus === 'published' || state.editingEnrollments > 0;
    enrollNote.textContent = !isNew && state.editingEnrollments > 0
      ? `${state.editingEnrollments} learner enrollment${state.editingEnrollments === 1 ? '' : 's'} — archive instead of delete`
      : '';

    previewLink.hidden = isNew || !data.code;
    if (!isNew && data.code) {
      previewLink.href = `/simulations/${encodeURIComponent(data.code)}/workspace`;
    }

    fCode.value = data.code || '';
    fDiff.value = data.difficultyLevel || 'beginner';
    fSource.value = data.sourceType || 'built_in';
    fTitle.value = data.title || '';
    fTrack.value = data.roleTrack || 'Backend C# Developer';
    fXp.value = String(data.xpReward || 100);
    fMinutes.value = String(data.estimatedMinutes || 45);
    fSkills.value = (data.requiredSkills || []).join(', ');

    const co = data.companyContext || {};
    fCoName.value = co.name || '';
    fCoLoc.value = co.location || '';
    fCoInd.value = co.industry || '';
    fCoSum.value = co.summary || '';

    const tm = data.teamContext || {};
    fTeamSquad.value = tm.squadName || '';
    fTeamLead.value = tm.leadRole || '';
    fTeamTicket.value = tm.ticketId || '';
    fTeamGoal.value = tm.sprintGoal || '';

    const ts = data.teamScripts || {};
    fTsPmName.value = ts.pmName || '';
    fTsPmTitle.value = ts.pmTitle || '';
    fTsLeadName.value = ts.leadName || '';
    fTsQaName.value = ts.qaName || '';
    fTsQaTitle.value = ts.qaTitle || '';
    fTsKickoffPm.value = ts.kickoffPm || '';
    fTsKickoffLead.value = ts.kickoffLead || '';
    fTsFirstSave.value = ts.firstDraftSaved || '';
    fTsAllPassed.value = ts.allTestsPassedLead || '';
    state.customPersonas = (ts.customPersonas || []).map((p, idx) => ({
      id: p.id || `custom-${idx + 1}`,
      name: p.name || '',
      title: p.title || '',
      kickoffMessage: p.kickoffMessage || ''
    }));
    state.blockedHints = (ts.blockedHints || []).map(h => ({
      keywords: [...(h.keywords || [])],
      reply: h.reply || '',
      speakerId: h.speakerId || null
    }));
    renderCustomPersonas();
    renderBlockedHints(isNew ? 0 : -1);

    fOverview.value = data.overview || '';
    state.requirements = (data.functionalRequirements || []).map(r => ({
      id: r.id, title: r.title, description: r.description,
      acceptanceCriteria: [...(r.acceptanceCriteria || [])]
    }));
    fConstraints.value = (data.constraints || []).join('\n');
    state.tasks = (data.tasks || []).map(t => ({
      id: t.id, title: t.title, description: t.description,
      acceptanceCriteria: [...(t.acceptanceCriteria || [])],
      deadlineOffsetHours: t.deadlineOffsetHours || 4,
      sortOrder: t.sortOrder || 1
    }));
    state.starterFiles = (data.starterFiles || []).map((f, i) => ({
      virtualPath: f.virtualPath,
      content: f.content || '',
      isReadOnly: Boolean(f.isReadOnly),
      isEntryPoint: Boolean(f.isEntryPoint),
      sortOrder: f.sortOrder || (i + 1)
    }));

    const rs = data.runnerSpec || {};
    fRsTimeout.value = String(rs.timeoutSeconds || envRunnerSpec.maxTimeoutSeconds || 5);
    fRsMem.value = String(rs.memoryLimitMb || envRunnerSpec.maxMemoryLimitMb || 256);

    fTestsSource.value = data.testSuiteSource || '';
    fSampleSource.value = data.sampleRunnerSource || '';

    // Collapse SampleRunner by default when editing; keep Tests.cs open only when empty
    fTestsSource.classList.remove('is-expanded');
    testsExpandBtn.textContent = 'Expand';
    fSampleSource.classList.remove('is-expanded');
    sampleExpandBtn.textContent = 'Expand';
    testsCard.classList.toggle('is-open', !fTestsSource.value.trim());
    testsCard.querySelector('.dx-cm-acc-head')?.setAttribute('aria-expanded', String(!fTestsSource.value.trim()));
    sampleCard.classList.remove('is-open');
    sampleCard.querySelector('.dx-cm-acc-head')?.setAttribute('aria-expanded', 'false');

    const ec = data.evaluationCriteria || {};
    fWCorr.value = String(ec.correctnessWeight ?? 75);
    fWBuild.value = String(ec.buildWeight ?? 15);
    fWQual.value = String(ec.qualityWeight ?? 10);
    fPassThreshold.value = String(ec.passThreshold ?? 75);
    fReqAllTests.checked = ec.requireAllTestsPass !== false;
    fCustomChecks.value = (ec.customChecks || []).join('\n');

    renderRequirements(isNew ? 0 : -1);
    renderTasks(isNew ? 0 : -1);
    renderStarterFiles(isNew ? 0 : -1);
    updateWeightSum();
    updateCodeMeta();
    validationOutput.textContent = '';
    validationOutput.appendChild(el('p', 'dx-muted', 'Click Validate in Runner to check alignment and run tests.'));

    showBanner(editorErr, '');
    showBanner(editorOk, '');
    if (pageHead) pageHead.hidden = true;
    catalogView.hidden = true;
    editorView.hidden = false;
    switchTab('general');
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  function closeEditor() {
    editorView.hidden = true;
    catalogView.hidden = false;
    if (pageHead) pageHead.hidden = false;
    void loadCatalog();
  }

  function openNewBlank() {
    hydrateEditor({
      code: '',
      title: '',
      roleTrack: 'Backend C# Developer',
      difficultyLevel: 'beginner',
      sourceType: 'built_in',
      xpReward: 100,
      estimatedMinutes: 45,
      requiredSkills: ['C#', '.NET'],
      companyContext: {},
      teamContext: {},
      overview: '',
      functionalRequirements: [{ id: 'FR-01', title: '', description: '', acceptanceCriteria: [] }],
      constraints: [],
      tasks: [{ id: 'TASK-1', title: '', description: '', acceptanceCriteria: [], deadlineOffsetHours: 4, sortOrder: 1 }],
      starterFiles: [],
      testSuiteSource: '',
      sampleRunnerSource: '',
      evaluationCriteria: { correctnessWeight: 75, buildWeight: 15, qualityWeight: 10, passThreshold: 75, requireAllTestsPass: true, customChecks: [] },
      runnerSpec: { targetFramework: envRunnerSpec.targetFramework, timeoutSeconds: envRunnerSpec.maxTimeoutSeconds, memoryLimitMb: envRunnerSpec.maxMemoryLimitMb, cpuLimit: envRunnerSpec.maxCpuLimit, networkDisabled: true }
    }, true);
  }

  function openNewFromTemplate(tpl) {
    const suffix = String(Math.floor(100 + Math.random() * 900));
    hydrateEditor({
      ...tpl,
      code: `SCEN-CS-${suffix}`,
      title: tpl.name,
      templateId: tpl.id,
      sourceType: 'built_in'
    }, true);
    showBanner(editorOk, `Loaded "${tpl.name}" template.`);
  }

  async function openExistingScenario(id) {
    showBanner(globalErr, '');
    const res = await window.dx.api('GET', `/api/content/scenarios/${encodeURIComponent(id)}`);
    if (!res.ok || !res.data || !res.data.scenario) {
      showBanner(globalErr, extractError(res, 'Failed to load scenario.'));
      return;
    }
    hydrateEditor(res.data.scenario, false);
  }

  function collectPayload(publishNow) {
    return {
      code: fCode.value.trim().toUpperCase(),
      title: fTitle.value.trim(),
      roleTrack: fTrack.value.trim(),
      difficultyLevel: fDiff.value,
      sourceType: fSource.value,
      xpReward: Number(fXp.value) || 100,
      estimatedMinutes: Number(fMinutes.value) || 45,
      requiredSkills: fSkills.value.split(',').map(s => s.trim()).filter(Boolean),
      companyContext: {
        name: fCoName.value.trim(),
        location: fCoLoc.value.trim(),
        industry: fCoInd.value.trim(),
        summary: fCoSum.value.trim()
      },
      teamContext: {
        squadName: fTeamSquad.value.trim(),
        leadRole: fTeamLead.value.trim(),
        ticketId: fTeamTicket.value.trim(),
        sprintGoal: fTeamGoal.value.trim()
      },
      teamScripts: {
        pmName: fTsPmName.value.trim() || null,
        pmTitle: fTsPmTitle.value.trim() || null,
        leadName: fTsLeadName.value.trim() || null,
        qaName: fTsQaName.value.trim() || null,
        qaTitle: fTsQaTitle.value.trim() || null,
        kickoffPm: fTsKickoffPm.value.trim() || null,
        kickoffLead: fTsKickoffLead.value.trim() || null,
        firstDraftSaved: fTsFirstSave.value.trim() || null,
        allTestsPassedLead: fTsAllPassed.value.trim() || null,
        blockedHints: state.blockedHints.map(h => ({
          keywords: h.keywords || [],
          reply: h.reply || '',
          speakerId: h.speakerId || null
        })),
        customPersonas: state.customPersonas.map(p => ({
          id: p.id,
          name: (p.name || '').trim(),
          title: (p.title || '').trim(),
          kickoffMessage: (p.kickoffMessage || '').trim() || null
        }))
      },
      overview: fOverview.value.trim(),
      functionalRequirements: state.requirements,
      constraints: fConstraints.value.split('\n').map(s => s.trim()).filter(Boolean),
      tasks: state.tasks.map((t, i) => ({ ...t, sortOrder: i + 1 })),
      starterFiles: state.starterFiles.map((f, i) => ({ ...f, sortOrder: i + 1 })),
      testSuiteSource: fTestsSource.value,
      sampleRunnerSource: fSampleSource.value,
      evaluationCriteria: {
        correctnessWeight: Number(fWCorr.value) || 0,
        buildWeight: Number(fWBuild.value) || 0,
        qualityWeight: Number(fWQual.value) || 0,
        passThreshold: Number(fPassThreshold.value) || 75,
        requireAllTestsPass: fReqAllTests.checked,
        customChecks: fCustomChecks.value.split('\n').map(s => s.trim()).filter(Boolean)
      },
      runnerSpec: {
        targetFramework: envRunnerSpec.targetFramework || 'net11.0',
        timeoutSeconds: Number(fRsTimeout.value) || 5,
        memoryLimitMb: Number(fRsMem.value) || 256,
        cpuLimit: envRunnerSpec.maxCpuLimit || '0.5',
        networkDisabled: true
      },
      templateId: state.templateId,
      publishNow: Boolean(publishNow)
    };
  }

  async function saveScenario(publishNow) {
    showBanner(editorErr, '');
    showBanner(editorOk, '');
    const payload = collectPayload(publishNow);

    saveBtn.disabled = true;
    publishBtn.disabled = true;
    const isCreate = !state.editingId;
    const url = isCreate ? '/api/content/scenarios' : `/api/content/scenarios/${encodeURIComponent(state.editingId)}`;
    const method = isCreate ? 'POST' : 'PUT';

    const res = await window.dx.api(method, url, payload);
    saveBtn.disabled = false;
    publishBtn.disabled = false;

    if (!res.ok || !res.data || !res.data.scenario) {
      showBanner(editorErr, extractError(res, 'Failed to save scenario.'), true);
      return;
    }

    hydrateEditor(res.data.scenario, false);
    showBanner(editorOk, res.data.message || 'Scenario saved.');
    await loadCatalog();
  }

  async function runRunnerValidation() {
    switchTab('tests');
    showBanner(editorErr, '');
    validationOutput.textContent = '';
    validationOutput.appendChild(el('p', 'dx-muted', 'Running isolated .NET 11 sandbox...'));
    runDryBtn.disabled = true;

    const payload = collectPayload(false);
    const res = await window.dx.api('POST', '/api/content/scenarios/validate-runner', {
      scenarioCode: payload.code || 'DRAFT',
      starterFiles: payload.starterFiles,
      testSuiteSource: payload.testSuiteSource,
      sampleRunnerSource: payload.sampleRunnerSource,
      runnerSpec: payload.runnerSpec,
      runSampleHarness: runSampleChk.checked
    });

    runDryBtn.disabled = false;
    validationOutput.textContent = '';

    if (!res.ok || !res.data) {
      validationOutput.appendChild(el('div', 'dx-cm-issue dx-cm-issue--error', extractError(res, 'Runner validation failed.')));
      return;
    }

    const r = res.data;
    const list = el('ul', 'dx-cm-issue-list');
    if (r.aligned) {
      list.appendChild(el('li', 'dx-cm-issue dx-cm-issue--pass', `✓ Static runner checks passed (${(r.parsedTests || []).length} tests bound).`));
    }
    (r.issues || []).forEach(issue => {
      const cls = issue.severity === 'error' ? 'dx-cm-issue--error' : 'dx-cm-issue--warning';
      const li = el('li', `dx-cm-issue ${cls}`);
      li.appendChild(el('strong', 'dx-mono', `[${issue.code}]`));
      li.appendChild(document.createTextNode(issue.message));
      list.appendChild(li);
    });
    validationOutput.appendChild(list);

    if (r.testRun) {
      const tr = r.testRun;
      const cls = !tr.compiled ? 'dx-cm-issue--error' : (tr.failedCount === 0 ? 'dx-cm-issue--pass' : 'dx-cm-issue--warning');
      const text = !tr.compiled
        ? `Build failed (${(tr.diagnostics || []).length} diagnostic(s)).`
        : `Compiled in ${tr.compileMs}ms · Ran in ${tr.executionMs}ms · ${tr.passedCount}/${tr.totalCount} tests passed.`;
      validationOutput.appendChild(el('div', `dx-cm-issue ${cls}`, text));

      if (tr.tests && tr.tests.length) {
        const resultsWrap = el('div', 'dx-cm-test-results');
        tr.tests.forEach(t => {
          const row = el('div', 'dx-cm-test-row');
          row.appendChild(el('span', `dx-adm-tag ${t.passed ? 'dx-adm-tag--active' : 'dx-adm-tag--deactivated'}`, t.passed ? 'PASS' : 'FAIL'));
          row.appendChild(el('strong', 'dx-mono', t.id));
          const txt = el('span', '', t.name + (t.message ? ` — ${t.message}` : ''));
          row.appendChild(txt);
          resultsWrap.appendChild(row);
        });
        validationOutput.appendChild(resultsWrap);
      }

      const diagLines = [];
      (tr.diagnostics || []).forEach(d => diagLines.push(`[${d.severity}] ${d.file}:${d.line} ${d.code}: ${d.message}`));
      if (tr.stderr) diagLines.push(tr.stderr);
      if (diagLines.length) {
        const det = el('details');
        det.open = !tr.compiled;
        det.appendChild(el('summary', 'dx-link', 'Compiler & runtime output'));
        det.appendChild(el('pre', 'dx-cm-pre', diagLines.join('\n')));
        validationOutput.appendChild(det);
      }
    }

    if (r.sampleRun) {
      const sr = r.sampleRun;
      const det = el('details');
      det.open = !sr.compiled;
      det.appendChild(el('summary', 'dx-link', `SampleRunner output (${sr.executionMs}ms)`));
      const out = sr.compiled
        ? (sr.stdout || '(no stdout)') + (sr.stderr ? '\nSTDERR:\n' + sr.stderr : '')
        : (sr.stderr || (sr.diagnostics || []).map(d => d.message).join('\n') || 'Compilation failed.');
      det.appendChild(el('pre', 'dx-cm-pre', out));
      validationOutput.appendChild(det);
    }
  }

  // ----- Wire Events -----
  wireAccordionToggle(testsCard);
  wireAccordionToggle(sampleCard);

  [fTsPmName, fTsPmTitle, fTsLeadName, fTsQaName, fTsQaTitle, fTeamLead].forEach(inp => inp.addEventListener('input', updateTeamMeta));
  if (fTsLeadRoleMirror) {
    fTsLeadRoleMirror.addEventListener('input', () => {
      fTeamLead.value = fTsLeadRoleMirror.value;
      syncHintSpeakerControls();
    });
  }
  if (addPersonaBtn) {
    addPersonaBtn.addEventListener('click', () => addCustomPersona(null));
  }
  addHintBtn.addEventListener('click', () => {
    state.blockedHints.push({ keywords: [], reply: '', speakerId: null, _open: true });
    renderBlockedHints(state.blockedHints.length - 1);
  });

  wireDropTarget(starterDropzone, importStarterFiles);
  starterUploadBtn.addEventListener('click', () => starterUploadInput.click());
  starterUploadInput.addEventListener('change', async () => {
    if (starterUploadInput.files && starterUploadInput.files.length) {
      await importStarterFiles(Array.from(starterUploadInput.files));
      starterUploadInput.value = '';
    }
  });

  toggleAllFilesBtn.addEventListener('click', () => {
    const cards = Array.from(filesListEl.querySelectorAll('.dx-cm-acc'));
    const shouldOpen = !cards.some(c => c.classList.contains('is-open'));
    cards.forEach(c => {
      c.classList.toggle('is-open', shouldOpen);
      c.querySelector('.dx-cm-acc-head')?.setAttribute('aria-expanded', String(shouldOpen));
    });
    updateToggleAllLabel();
  });

  async function handleSingleCodeUpload(file, targetTextarea, card, label) {
    try {
      const uploaded = await readUploadedCsFile(file);
      targetTextarea.value = uploaded.content;
      updateCodeMeta();
      card.classList.add('is-open');
      card.querySelector('.dx-cm-acc-head')?.setAttribute('aria-expanded', 'true');
      showBanner(editorOk, `Loaded ${uploaded.name} into ${label}.`);
    } catch (err) {
      showBanner(editorErr, err.message, true);
    }
  }

  testsUploadBtn.addEventListener('click', () => testsUploadInput.click());
  testsUploadInput.addEventListener('change', async () => {
    if (testsUploadInput.files && testsUploadInput.files[0]) {
      await handleSingleCodeUpload(testsUploadInput.files[0], fTestsSource, testsCard, 'Tests.cs');
      testsUploadInput.value = '';
    }
  });
  wireDropTarget(testsCard, files => handleSingleCodeUpload(files[0], fTestsSource, testsCard, 'Tests.cs'));
  testsDownloadBtn.addEventListener('click', () => downloadCsFile('Tests.cs', fTestsSource.value));
  testsExpandBtn.addEventListener('click', () => {
    testsCard.classList.add('is-open');
    testsCard.querySelector('.dx-cm-acc-head')?.setAttribute('aria-expanded', 'true');
    const exp = fTestsSource.classList.toggle('is-expanded');
    testsExpandBtn.textContent = exp ? 'Shrink' : 'Expand';
  });

  sampleUploadBtn.addEventListener('click', () => sampleUploadInput.click());
  sampleUploadInput.addEventListener('change', async () => {
    if (sampleUploadInput.files && sampleUploadInput.files[0]) {
      await handleSingleCodeUpload(sampleUploadInput.files[0], fSampleSource, sampleCard, 'SampleRunner.cs');
      sampleUploadInput.value = '';
    }
  });
  wireDropTarget(sampleCard, files => handleSingleCodeUpload(files[0], fSampleSource, sampleCard, 'SampleRunner.cs'));
  sampleDownloadBtn.addEventListener('click', () => downloadCsFile('SampleRunner.cs', fSampleSource.value));
  sampleExpandBtn.addEventListener('click', () => {
    sampleCard.classList.add('is-open');
    sampleCard.querySelector('.dx-cm-acc-head')?.setAttribute('aria-expanded', 'true');
    const exp = fSampleSource.classList.toggle('is-expanded');
    sampleExpandBtn.textContent = exp ? 'Shrink' : 'Expand';
  });

  if (editorForm) {
    editorForm.addEventListener('submit', e => { e.preventDefault(); void saveScenario(false); });
  }
  tabBtns.forEach(b => b.addEventListener('click', () => switchTab(b.dataset.cmTab)));

  newScenarioBtn.addEventListener('click', () => { if (!newDialog.open) newDialog.showModal(); });
  [newDlgClose, newDlgCancel].forEach(b => b.addEventListener('click', () => newDialog.close()));
  newDialog.addEventListener('click', e => { if (e.target === newDialog) newDialog.close(); });
  newBlankBtn.addEventListener('click', () => { newDialog.close(); openNewBlank(); });

  backBtn.addEventListener('click', closeEditor);

  addReqBtn.addEventListener('click', () => {
    state.requirements.push({
      id: `FR-${String(state.requirements.length + 1).padStart(2, '0')}`,
      title: '', description: '', acceptanceCriteria: [], _open: true
    });
    renderRequirements(state.requirements.length - 1);
  });

  addTaskBtn.addEventListener('click', () => {
    state.tasks.push({
      id: `TASK-${state.tasks.length + 1}`,
      title: '', description: '', acceptanceCriteria: [], deadlineOffsetHours: 4, sortOrder: state.tasks.length + 1, _open: true
    });
    renderTasks(state.tasks.length - 1);
  });

  addFileBtn.addEventListener('click', () => {
    state.starterFiles.push({
      virtualPath: `Services/NewFile${state.starterFiles.length + 1}.cs`,
      content: 'namespace DevEx.Scenario;\n\npublic sealed class Solution\n{\n}\n',
      isReadOnly: false,
      isEntryPoint: state.starterFiles.length === 0,
      sortOrder: state.starterFiles.length + 1,
      _open: true
    });
    renderStarterFiles(state.starterFiles.length - 1);
  });

  [fWCorr, fWBuild, fWQual].forEach(inp => inp.addEventListener('input', updateWeightSum));
  [fTestsSource, fSampleSource].forEach(inp => inp.addEventListener('input', updateCodeMeta));

  saveBtn.addEventListener('click', () => void saveScenario(false));
  publishBtn.addEventListener('click', () => void saveScenario(true));
  restoreBtn.addEventListener('click', async () => {
    if (!state.editingId) return;
    const res = await window.dx.api('POST', `/api/content/scenarios/${encodeURIComponent(state.editingId)}/unarchive`);
    if (!res.ok || !res.data) { showBanner(editorErr, extractError(res, 'Failed to restore scenario.'), true); return; }
    hydrateEditor(res.data.scenario, false);
    showBanner(editorOk, 'Restored to draft.');
    await loadCatalog();
  });
  archiveBtn.addEventListener('click', async () => {
    if (!state.editingId) return;
    if (!window.confirm('Archive this scenario? It will be hidden from learners while keeping past history.')) return;
    const res = await window.dx.api('POST', `/api/content/scenarios/${encodeURIComponent(state.editingId)}/archive`);
    if (!res.ok || !res.data) { showBanner(editorErr, extractError(res, 'Failed to archive scenario.'), true); return; }
    hydrateEditor(res.data.scenario, false);
    showBanner(editorOk, 'Scenario archived.');
    await loadCatalog();
  });
  deleteBtn.addEventListener('click', async () => {
    if (!state.editingId) return;
    if (!window.confirm('Permanently delete this draft scenario? This cannot be undone.')) return;
    const res = await window.dx.api('DELETE', `/api/content/scenarios/${encodeURIComponent(state.editingId)}`);
    if (!res.ok) { showBanner(editorErr, extractError(res, 'Failed to delete draft.'), true); return; }
    showBanner(globalOk, 'Draft scenario deleted.');
    closeEditor();
  });

  runDryBtn.addEventListener('click', () => void runRunnerValidation());

  searchInput.addEventListener('input', () => {
    clearTimeout(state.debounce);
    state.debounce = setTimeout(() => { state.query = searchInput.value.trim(); void loadCatalog(); }, 200);
  });

  statusButtons.forEach(btn => {
    btn.addEventListener('click', () => {
      state.status = btn.dataset.statusFilter || '';
      statusButtons.forEach(b => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
      void loadCatalog();
    });
  });

  diffSelect.addEventListener('change', () => { state.difficulty = diffSelect.value; void loadCatalog(); });

  renderTemplatePicker();
  renderCatalog(bootstrap.catalog);
})();
