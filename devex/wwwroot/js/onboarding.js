// Guided tour (DEVEX-120 · FR-30, UC-09 steps 1-2). Runs once per page on first visit; the Tour button reopens it.
(function () {
  const TOURS = {
    board: {
      key: 'devex:tour:board:v1',
      legacyKey: 'dx.tour.board.v1',
      present: () => document.getElementById('catalog-grid'),
      steps: [
        { sel: '.dx-toolbar-form', alt: '#catalog-search', title: 'Search and filter', body: 'Find a quest by title, company, or skill. Filter by difficulty or skills to match your level.', place: 'bottom' },
        { sel: '#catalog-grid', check: el => Boolean(el.querySelector('.dx-scenario-card:not([hidden])')), title: 'Quest cards', body: 'Each card is a simulated project with a difficulty, XP reward and estimated time. Open one to read the brief, then start it.', place: 'top' },
        { sel: '#hero-active-toggle, #hero-paused-toggle', alt: '#hero-random-quest', title: 'Active and paused quests', body: 'These show the quests you have started and the ones you paused. Pick one to continue where you stopped.', place: 'bottom' }
      ]
    },
    workspace: {
      key: 'devex:tour:workspace:v1',
      legacyKey: 'dx.tour.workspace.v1',
      present: () => document.getElementById('workspace-root'),
      steps: [
        { stage: 'Requirement analysis', sel: '#ws-left-pane', title: 'Spec and active ticket', body: 'Read the overview, requirements, and constraints in Spec. Click any requirement card to set your active ticket so saving code moves it to In Progress. Use Tests and History to verify your work.', place: 'right' },
        { stage: 'Task execution', sel: '#ws-editor-stage', title: 'Editor', body: 'Edit the starter files here. Locked files are read-only, and your drafts save automatically.', place: 'left' },
        { stage: 'Task execution', sel: '#ws-run-btn', title: 'Run', body: 'Compile and run the sample harness. Shortcut: Ctrl/Cmd + Enter.', place: 'bottom' },
        { stage: 'Debugging', sel: '#ws-test-btn', title: 'Test', body: 'Run the unit tests. Failed tests show what was expected and what you got. Shortcut: Ctrl/Cmd + Shift + Enter.', place: 'bottom' },
        { stage: 'Debugging', sel: '#ws-console-panel', title: 'Console', body: 'Compiler errors and test output show up here. Start with the first error.', place: 'top' },
        { stage: 'Review', sel: '#ws-pr-top-btn', title: 'Pull request', body: 'Open a pull request for automated code review. Reviews update your tickets automatically, and merging an approved PR moves your sprint tasks to Done.', place: 'bottom' },
        { stage: 'Progress monitoring', sel: '#ws-board-toggle', title: 'Task board', body: 'Open your Kanban task board slideover to inspect acceptance criteria, check teammate tickets, and track task history without leaving the editor.', place: 'bottom' },
        { stage: 'Progress monitoring', sel: '#ws-team-toggle', title: 'Team', body: 'Check sprint updates from your squad or send a quick status update. Flagging a blocker asks your Tech Lead for a hint.', place: 'bottom' }
      ]
    },
    taskBoard: {
      key: 'devex:tour:task-board:v1',
      present: () => document.getElementById('task-board-root'),
      steps: [
        { stage: 'Task tracking', sel: '#kanban-board .dx-task-card', first: true, alt: '#kanban-board', title: 'Sprint and teammate tickets', body: 'Your tickets come from the scenario requirements, while teammate tickets update automatically with sprint events. Click any card to view details, claim unassigned work, or inspect activity.', place: 'right' },
        { stage: 'Workflow', sel: '#kanban-board', title: 'Track task progress', body: 'Drag your tickets between To Do, In Progress, and In Review once you have saved work in the Workspace. Tickets move to Done automatically when tests pass and your PR is merged.', place: 'top' },
        { stage: 'Progress', sel: '.dx-board-hud', title: 'Track completion', body: 'Your completion bar tracks your learner tickets and updates live as you progress toward merging your PR.', place: 'left' },
        { stage: 'Multiple projects', sel: '#dx-side-switch-btn', title: 'Switch simulations', body: 'Enrolled in more than one simulation? Click Scenarios in the sidebar to jump between your ongoing and completed simulations.', place: 'right' },
        { stage: 'Next step', sel: '#board-open-workspace', alt: '.dx-board-toolbar', title: 'Code in the workspace', body: 'Open the Workspace to write and test your C# code. You can also open this Kanban board as a slideover right inside the editor.', place: 'bottom' }
      ]
    }
  };

  const HELP_ICON = '<svg width="15" height="15" viewBox="0 0 16 16" fill="none" aria-hidden="true"><circle cx="8" cy="8" r="6.2" stroke="currentColor" stroke-width="1.4"/><path d="M6.3 6.3a1.8 1.8 0 1 1 2.6 1.6c-.6.3-.9.7-.9 1.3M8 11.5v.1" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/></svg>';

  const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  let ui = null, run = null, rafId = 0;

  function isDark() { const w = document.getElementById('workspace-root'); return !!w && !w.classList.contains('is-editor-light'); }
  function userScopedKey(base) {
    const uid = document.body && document.body.dataset ? document.body.dataset.userId : '';
    return uid ? base + ':' + uid : base;
  }
  function store(key, val) {
    const k = userScopedKey(key);
    try { if (val === undefined) return localStorage.getItem(k); localStorage.setItem(k, val); } catch (e) { return null; }
  }
  function h(tag, cls, text) { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; }
  function clamp(v, lo, hi) { return Math.max(lo, Math.min(hi, v)); }

  function isVisible(el) {
    if (!el) return false;
    const cs = window.getComputedStyle(el);
    if (cs.display === 'none' || cs.visibility === 'hidden') return false;
    const r = el.getBoundingClientRect();
    return r.width > 0 && r.height > 0;
  }

  function matchSelector(sel, check, first) {
    if (!sel) return null;
    const all = Array.from(document.querySelectorAll(sel)).filter(el => isVisible(el) && (!check || check(el)));
    const els = first ? all.slice(0, 1) : all;
    if (!els.length) return null;
    return {
      els,
      getRect() {
        let top = Infinity, left = Infinity, right = -Infinity, bottom = -Infinity;
        els.forEach(el => {
          const r = el.getBoundingClientRect();
          if (r.top < top) top = r.top;
          if (r.left < left) left = r.left;
          if (r.right > right) right = r.right;
          if (r.bottom > bottom) bottom = r.bottom;
        });
        return { top, left, right, bottom, width: right - left, height: bottom - top };
      },
      scrollIntoView(opts) { els[0].scrollIntoView(opts); }
    };
  }

  function target(step) {
    return matchSelector(step.sel, step.check, step.first) || matchSelector(step.alt, step.check, step.first);
  }

  function hasBlockingOverlay() {
    return Boolean(
      document.querySelector('dialog[open]') ||
      document.querySelector('.dx-ws-team-drawer.is-open, .dx-ws-pr-drawer.is-open, .dx-ws-board-drawer.is-open, .dx-task-drawer.is-open') ||
      document.querySelector('#dx-side-switch-menu:not([hidden])') ||
      document.querySelector('.gd-tips.is-open')
    );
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

  function position(tgt) {
    const { root, spot, pop } = ui;
    const vw = window.innerWidth, vh = window.innerHeight, gap = 12;
    const pw = pop.offsetWidth, ph = pop.offsetHeight;
    if (!tgt) {
      root.classList.add('is-no-spot');
      spot.style.display = 'none';
      pop.style.top = Math.max(12, (vh - ph) / 2) + 'px';
      pop.style.left = Math.max(12, (vw - pw) / 2) + 'px';
      return;
    }
    root.classList.remove('is-no-spot');
    const pad = 6, r = tgt.getRect();
    spot.style.display = 'block';
    spot.style.top = (r.top - pad) + 'px'; spot.style.left = (r.left - pad) + 'px';
    spot.style.width = (r.width + pad * 2) + 'px'; spot.style.height = (r.height + pad * 2) + 'px';
    const maxL = Math.max(12, vw - pw - 12);
    const maxT = Math.max(12, vh - ph - 12);
    const cand = {
      bottom: { top: r.bottom + pad + gap, left: clamp(r.left + r.width / 2 - pw / 2, 12, maxL) },
      top: { top: r.top - pad - ph - gap, left: clamp(r.left + r.width / 2 - pw / 2, 12, maxL) },
      right: { top: clamp(r.top + r.height / 2 - ph / 2, 12, maxT), left: r.right + pad + gap },
      left: { top: clamp(r.top + r.height / 2 - ph / 2, 12, maxT), left: r.left - pad - pw - gap }
    };
    const fits = p => p.top >= 12 && p.left >= 12 && p.top + ph <= vh - 12 && p.left + pw <= vw - 12;
    let pos = null;
    [run.steps[run.i].place, 'bottom', 'top', 'right', 'left'].filter(Boolean).some(k => (fits(cand[k]) ? (pos = cand[k]) : null));
    if (!pos) pos = { top: r.top + 20, left: r.left + 20 };      // large target: sit inside it
    pop.style.top = clamp(pos.top, 12, maxT) + 'px';
    pop.style.left = clamp(pos.left, 12, maxL) + 'px';
  }

  function schedulePosition() {
    if (rafId || !run) return;
    rafId = requestAnimationFrame(() => {
      rafId = 0;
      if (run) position(target(run.steps[run.i]));
    });
  }

  function render() {
    const { steps, i } = run, step = steps[i], tgt = target(step), u = ui;
    u.meta.textContent = 'Step ' + (i + 1) + ' of ' + steps.length + (step.stage ? ' · ' + step.stage : '');
    u.title.textContent = step.title;
    u.body.textContent = step.body;
    u.back.hidden = i === 0;
    u.next.textContent = i === steps.length - 1 ? 'Done' : 'Next';
    if (tgt) tgt.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: reduced ? 'auto' : 'smooth' });
    position(tgt);
    schedulePosition();
    u.next.focus({ preventScroll: true });
  }

  function go(dir) {
    const j = run.i + dir;
    if (j < 0) return;
    if (j >= run.steps.length) { end(false); return; }
    run.i = j; render();
  }

  function end(skipped) {
    if (!run) return;
    const { key, opener, ws } = run;
    store(key, skipped ? 'skipped' : 'done');
    ui.root.hidden = true;
    ui.root.classList.remove('is-no-spot');
    document.removeEventListener('keydown', onKey, true);
    window.removeEventListener('resize', schedulePosition);
    window.removeEventListener('scroll', schedulePosition, true);
    if (rafId) { cancelAnimationFrame(rafId); rafId = 0; }
    run = null;
    if (ws) document.dispatchEvent(new CustomEvent('dx:tour-end'));
    if (opener && opener.focus) opener.focus({ preventScroll: true });
  }

  const BLOCKED_KEYS = new Set(['PageUp', 'PageDown', 'Home', 'End', 'ArrowUp', 'ArrowDown']);

  function onKey(e) {
    if (!run) return;
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); end(true); }
    else if (e.key === 'ArrowRight') { e.preventDefault(); e.stopPropagation(); ui.next.click(); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); e.stopPropagation(); if (!ui.back.hidden) ui.back.click(); }
    else if (e.key === 'Tab') {
      const f = [ui.skip, ui.back, ui.next].filter(b => !b.hidden);
      const k = f.indexOf(document.activeElement);
      const idx = k === -1 ? (e.shiftKey ? f.length - 1 : 0) : (k + (e.shiftKey ? f.length - 1 : 1)) % f.length;
      e.preventDefault(); e.stopPropagation();
      f[idx].focus();
    } else if (BLOCKED_KEYS.has(e.key)) {
      e.preventDefault(); e.stopPropagation();
    } else if (e.ctrlKey || e.metaKey) {
      const k = e.key.toLowerCase();
      if (k === 'enter' || k === '\\' || k === 'j' || k === 'b' || k === 's') {
        e.preventDefault(); e.stopPropagation();
      }
    }
  }

  function start(name, opener) {
    const t = TOURS[name];
    if (!t || !t.present() || run) return;
    build();
    const ws = name === 'workspace';
    document.dispatchEvent(new CustomEvent('dx:close-drawers', { detail: { except: 'tour' } }));
    if (ws) document.dispatchEvent(new CustomEvent('dx:tour-start'));
    const steps = t.steps.filter(s => target(s));
    if (!steps.length) {
      if (ws) document.dispatchEvent(new CustomEvent('dx:tour-end'));
      return;
    }
    run = { key: t.key, steps, i: 0, opener: opener || document.activeElement, ws };
    // reuse each page's own button classes
    ui.next.className = ws ? 'dx-ws-modal-btn dx-ws-modal-btn--primary' : 'dx-btn dx-btn--sm dx-btn-mission';
    ui.back.className = ws ? 'dx-ws-modal-btn dx-ws-modal-btn--cancel' : 'dx-btn-outline gd-board-back';
    ui.root.classList.toggle('gd-dark', isDark());
    ui.root.hidden = false;
    document.addEventListener('keydown', onKey, true);
    window.addEventListener('resize', schedulePosition);
    window.addEventListener('scroll', schedulePosition, { capture: true, passive: true });
    render();
  }

  function pageName() { return Object.keys(TOURS).find(k => TOURS[k].present()); }

  function ensureWsHelpSeparator(host) {
    if (!host.querySelector('[data-gd-help-sep]')) {
      const sep = h('div', 'dx-ws-divider');
      sep.setAttribute('aria-hidden', 'true');
      sep.dataset.gdHelpSep = '1';
      host.appendChild(sep);
    }
  }

  function ensureHeroUtils(host) {
    let utils = host.querySelector('[data-gd-hero-utils]');
    if (!utils) {
      utils = h('div', 'dx-hero-utils');
      utils.dataset.gdHeroUtils = '1';
      host.appendChild(utils);
    }
    return utils;
  }

  function addLauncher() {
    const name = pageName(); if (!name) return;
    let btn;
    if (name === 'workspace') {
      const host = document.querySelector('.dx-ws-top-right'); if (!host) return;
      btn = h('button', 'dx-ws-icon-btn');
      btn.innerHTML = HELP_ICON;
      btn.setAttribute('aria-label', 'Guided tour'); btn.title = 'Guided tour';
      host.appendChild(btn);
    } else {
      const host = document.querySelector('.dx-hero-actions'); if (!host) return;
      const utils = ensureHeroUtils(host);
      btn = h('button', 'dx-hero-btn dx-hero-btn--util');
      btn.innerHTML = HELP_ICON + '<span>Tour</span>';
      btn.setAttribute('aria-label', 'Take the guided tour');
      utils.appendChild(btn);
    }
    btn.type = 'button'; btn.id = 'gd-tour-btn';
    btn.addEventListener('click', () => start(name, btn));
  }

  document.addEventListener('DOMContentLoaded', () => {
    addLauncher();
    const name = pageName();
    if (!name || /[?&]tour=0\b/.test(location.search)) return;
    if (!store(TOURS[name].key)) setTimeout(() => { if (!hasBlockingOverlay()) start(name); }, 900);
  });

  window.dxTour = {
    start,
    reset: () => Object.values(TOURS).forEach(t => {
      try {
        localStorage.removeItem(userScopedKey(t.key));
        localStorage.removeItem(t.key);
        if (t.legacyKey) localStorage.removeItem(t.legacyKey);
      } catch (e) { /* ignore */ }
    })
  };
})();
