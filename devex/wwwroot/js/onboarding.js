// Guided tour (DEVEX-120 · FR-30, UC-09 steps 1-2). Runs once per page on first visit; the Tour button reopens it.
(function () {
  const TOURS = {
    board: {
      key: 'dx.tour.board.v1',
      present: () => document.getElementById('catalog-grid'),
      steps: [
        { sel: '#catalog-search', alt: '.dx-catalog-toolbar', title: 'Search and filter', body: 'Find a quest by title or skill. Filter by difficulty or XP to match your level.', place: 'bottom' },
        { sel: '#catalog-grid', title: 'Quest cards', body: 'Each card is a simulated project with a difficulty, XP reward and estimated time. Open one to read the brief, then start it.', place: 'top' },
        { sel: '#hero-active-toggle', alt: '#hero-random-quest', title: 'Active and paused quests', body: 'These show the quests you have started and the ones you paused. Pick one to continue where you stopped.', place: 'bottom' }
      ]
    },
    workspace: {
      key: 'dx.tour.workspace.v1',
      present: () => document.getElementById('workspace-root'),
      steps: [
        { stage: 'Requirement analysis', sel: '#ws-left-pane', title: 'Brief and tests', body: 'Read the brief and the objectives before you write code. The Tests tab lists what has to pass.', place: 'right' },
        { stage: 'Task execution', sel: '#ws-editor-stage', title: 'Editor', body: 'Edit the starter files here. Locked files are read-only.', place: 'left' },
        { stage: 'Task execution', sel: '#ws-run-btn', title: 'Run', body: 'Compile and run the sample harness. Shortcut: Ctrl/Cmd + Enter.', place: 'bottom' },
        { stage: 'Debugging', sel: '#ws-test-btn', title: 'Test', body: 'Run the unit tests. Failed tests show what was expected and what you got. Shortcut: Ctrl/Cmd + Shift + Enter.', place: 'bottom' },
        { stage: 'Debugging', sel: '#ws-console-panel', title: 'Console', body: 'Compiler errors and test output show up here. Start with the first error.', place: 'top' },
        { stage: 'Review', sel: '#ws-pr-top-btn', alt: '#ws-submit-btn', title: 'Pull request', body: 'When your tests pass, open a pull request to get a code review. Read the comments, reply, and push your fixes.', place: 'bottom' },
        { stage: 'Progress monitoring', sel: '#ws-team-toggle', title: 'Team', body: 'Team chat and status reports. Post a status report as you work.', place: 'bottom' }
      ]
    }
  };

  const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  let ui = null, run = null;

  function isDark() { const w = document.getElementById('workspace-root'); return !!w && !w.classList.contains('is-editor-light'); }
  function store(key, val) {
    try { if (val === undefined) return localStorage.getItem(key); localStorage.setItem(key, val); } catch (e) { return null; }
  }
  function h(tag, cls, text) { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; }

  function target(step) {
    const el = document.querySelector(step.sel) || (step.alt && document.querySelector(step.alt));
    if (!el) return null;
    const r = el.getBoundingClientRect();
    return r.width > 0 && r.height > 0 ? el : null;
  }

  function build() {
    if (ui) return ui;
    const root = h('div', 'gd-tour'); root.hidden = true;
    const shield = h('div', 'gd-shield');
    const spot = h('div', 'gd-spot');
    const pop = h('div', 'gd-pop');
    pop.setAttribute('role', 'dialog'); pop.setAttribute('aria-modal', 'true');
    pop.setAttribute('aria-labelledby', 'gd-title'); pop.setAttribute('aria-describedby', 'gd-body');
    const meta = h('p', 'gd-meta');
    const title = h('h2', 'gd-title'); title.id = 'gd-title';
    const body = h('p', 'gd-body'); body.id = 'gd-body';
    const foot = h('div', 'gd-foot');
    const skip = h('button', 'gd-skip', 'Skip tour'); skip.type = 'button';
    const back = h('button', '', 'Back'); back.type = 'button';
    const next = h('button', '', 'Next'); next.type = 'button';
    foot.append(skip, back, next);
    pop.append(meta, title, body, foot);
    root.append(shield, spot, pop);
    document.body.appendChild(root);
    skip.addEventListener('click', () => end(true));
    back.addEventListener('click', () => go(-1));
    next.addEventListener('click', () => go(1));
    ui = { root, spot, pop, meta, title, body, skip, back, next };
    return ui;
  }

  function position(el) {
    const { spot, pop } = ui;
    const vw = window.innerWidth, vh = window.innerHeight, gap = 12;
    const pw = pop.offsetWidth, ph = pop.offsetHeight;
    if (!el) { spot.style.display = 'none'; pop.style.top = Math.max(12, (vh - ph) / 2) + 'px'; pop.style.left = Math.max(12, (vw - pw) / 2) + 'px'; return; }
    const pad = 6, r = el.getBoundingClientRect();
    spot.style.display = 'block';
    spot.style.top = (r.top - pad) + 'px'; spot.style.left = (r.left - pad) + 'px';
    spot.style.width = (r.width + pad * 2) + 'px'; spot.style.height = (r.height + pad * 2) + 'px';
    const cand = {
      bottom: { top: r.bottom + pad + gap, left: r.left + r.width / 2 - pw / 2 },
      top: { top: r.top - pad - ph - gap, left: r.left + r.width / 2 - pw / 2 },
      right: { top: r.top + r.height / 2 - ph / 2, left: r.right + pad + gap },
      left: { top: r.top + r.height / 2 - ph / 2, left: r.left - pad - pw - gap }
    };
    const fits = p => p.top >= 12 && p.left >= 12 && p.top + ph <= vh - 12 && p.left + pw <= vw - 12;
    let pos = null;
    [run.steps[run.i].place, 'bottom', 'top', 'right', 'left'].filter(Boolean).some(k => (fits(cand[k]) ? (pos = cand[k]) : null));
    if (!pos) pos = { top: r.top + 20, left: r.left + 20 };      // large target: sit inside it
    pop.style.top = Math.max(12, Math.min(vh - ph - 12, pos.top)) + 'px';
    pop.style.left = Math.max(12, Math.min(vw - pw - 12, pos.left)) + 'px';
  }

  function render() {
    const { steps, i } = run, step = steps[i], el = target(step), u = ui;
    u.meta.textContent = 'Step ' + (i + 1) + ' of ' + steps.length + (step.stage ? ' · ' + step.stage : '');
    u.title.textContent = step.title;
    u.body.textContent = step.body;
    u.back.hidden = i === 0;
    u.next.textContent = i === steps.length - 1 ? 'Done' : 'Next';
    if (el) el.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: reduced ? 'auto' : 'smooth' });
    position(el);
    setTimeout(() => { if (run && run.steps[run.i] === step) position(target(step)); }, reduced ? 0 : 300);
    u.next.focus({ preventScroll: true });
  }

  function go(dir) {
    let j = run.i + dir;
    while (j >= 0 && j < run.steps.length && !target(run.steps[j])) j += dir;   // skip steps whose element is not on the page
    if (j < 0) return;
    if (j >= run.steps.length) { end(false); return; }
    run.i = j; render();
  }

  function end(skipped) {
    if (!run) return;
    store(run.key, skipped ? 'skipped' : 'done');
    ui.root.hidden = true;
    document.removeEventListener('keydown', onKey, true);
    window.removeEventListener('resize', onResize);
    const back = run.opener; run = null;
    if (back && back.focus) back.focus({ preventScroll: true });
  }

  function onKey(e) {
    if (!run) return;
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); end(true); }
    else if (e.key === 'ArrowRight') { e.preventDefault(); ui.next.click(); }
    else if (e.key === 'ArrowLeft' && !ui.back.hidden) { e.preventDefault(); ui.back.click(); }
    else if (e.key === 'Tab') {
      const f = [ui.skip, ui.back, ui.next].filter(b => !b.hidden);
      const k = f.indexOf(document.activeElement);
      e.preventDefault();
      f[(k + (e.shiftKey ? f.length - 1 : 1)) % f.length].focus();
    }
  }
  function onResize() { if (run) position(target(run.steps[run.i])); }

  function start(name, opener) {
    const t = TOURS[name];
    if (!t || !t.present() || run) return;
    build();
    const first = t.steps.findIndex(s => target(s));
    if (first < 0) return;
    const ws = name === 'workspace';
    run = { key: t.key, steps: t.steps, i: first, opener: opener || document.activeElement };
    // reuse each page's own button classes
    ui.next.className = ws ? 'dx-ws-modal-btn dx-ws-modal-btn--primary' : 'dx-btn dx-btn--sm dx-btn-mission';
    ui.back.className = ws ? 'dx-ws-modal-btn dx-ws-modal-btn--cancel' : 'dx-btn-outline gd-board-back';
    ui.root.classList.toggle('gd-dark', isDark());
    ui.root.hidden = false;
    document.addEventListener('keydown', onKey, true);
    window.addEventListener('resize', onResize);
    render();
  }

  function pageName() { return Object.keys(TOURS).find(k => TOURS[k].present()); }

  function addLauncher() {
    const name = pageName(); if (!name) return;
    let btn;
    if (name === 'workspace') {
      const host = document.querySelector('.dx-ws-top-right'); if (!host) return;
      btn = h('button', 'dx-ws-icon-btn');
      btn.innerHTML = '<svg width="15" height="15" viewBox="0 0 16 16" fill="none" aria-hidden="true"><circle cx="8" cy="8" r="6.2" stroke="currentColor" stroke-width="1.4"/><path d="M6.3 6.3a1.8 1.8 0 1 1 2.6 1.6c-.6.3-.9.7-.9 1.3M8 11.5v.1" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg>';
      btn.setAttribute('aria-label', 'Guided tour'); btn.title = 'Guided tour';
      host.insertBefore(btn, host.querySelector('#ws-zen-toggle') || host.firstChild);
    } else {
      const host = document.querySelector('.dx-hero-actions'); if (!host) return;
      btn = h('button', 'dx-hero-btn dx-hero-btn--ghost', 'Tour');
      btn.setAttribute('aria-label', 'Take the guided tour');
      host.appendChild(btn);
    }
    btn.type = 'button'; btn.id = 'gd-tour-btn';
    btn.addEventListener('click', () => start(name, btn));
  }

  document.addEventListener('DOMContentLoaded', () => {
    addLauncher();
    const name = pageName();
    if (!name || /[?&]tour=0\b/.test(location.search)) return;
    if (!store(TOURS[name].key)) setTimeout(() => { if (!document.querySelector('dialog[open]')) start(name); }, 900);
  });
  window.dxTour = { start, reset: () => Object.values(TOURS).forEach(t => { try { localStorage.removeItem(t.key); } catch (e) { /* ignore */ } }) };
})();