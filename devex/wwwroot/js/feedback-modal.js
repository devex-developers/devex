// Evaluation feedback modal (DEVEX-117 · FR-27, UC-08 step 3-4).
// Usage: window.dxFeedbackModal.open(submission, history, { onRevise, onHistory, opener })
// `submission` is TaskSubmissionDetailDto, `history` is TaskSubmissionHistoryResponse (optional).
(function () {
  const STATUS = {
    passed: { label: 'Passed', tone: 'pass', headline: 'Nice work, all checks passed' },
    needs_revision: { label: 'Needs revision', tone: 'warn', headline: 'Almost there, a few things to fix' },
    compile_error: { label: 'Build error', tone: 'fail', headline: 'Your code did not compile' },
    runtime_error: { label: 'Runtime error', tone: 'fail', headline: 'Your code could not finish running' }
  };
  const CRIT = { pass: 'Pass', partial: 'Partial', fail: 'Fail' };
  const SEV = { error: 'Error', warning: 'Warning', info: 'Note' };
  const RING = 2 * Math.PI * 52;

  let dialog = null;
  let current = { opts: {} };
  let restoreFocus = true;

  function h(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text !== undefined && text !== null) n.textContent = text;
    return n;
  }

  function section(title, count) {
    const s = h('section', 'fbm-sec');
    const head = h('h3', 'fbm-sec-title', title);
    if (count !== undefined) head.appendChild(h('span', 'fbm-count', String(count)));
    s.appendChild(head);
    return s;
  }

  function ensureDialog() {
    if (dialog) return dialog;
    dialog = document.createElement('dialog');
    dialog.className = 'fbm';
    dialog.setAttribute('aria-labelledby', 'fbm-title');
    dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });
    dialog.addEventListener('close', () => {
      const shouldRestore = restoreFocus;
      restoreFocus = true;
      const onClose = current.opts && current.opts.onClose;
      if (shouldRestore) {
        const back = current.opts && current.opts.opener;
        if (back && typeof back.focus === 'function') back.focus();
      }
      if (typeof onClose === 'function') onClose();
    });
    (document.getElementById('workspace-root') || document.body).appendChild(dialog);
    return dialog;
  }

  function header(sub, tone, info) {
    const head = h('header', 'fbm-head');
    const left = h('div', 'fbm-head-text');
    left.appendChild(h('span', 'fbm-pill fbm-pill--' + tone, info.label));
    const title = h('h2', 'fbm-title', info.headline);
    title.id = 'fbm-title';
    left.appendChild(title);
    left.appendChild(h('p', 'fbm-attempt', 'Attempt #' + sub.attemptNumber +
      (sub.revisionNote ? ' · ' + sub.revisionNote : '')));
    head.appendChild(left);
    head.appendChild(scoreBlock(sub, tone));
    const x = h('button', 'fbm-x', '×');
    x.type = 'button'; x.setAttribute('aria-label', 'Close feedback');
    x.addEventListener('click', () => dialog.close());
    head.appendChild(x);
    return head;
  }

  function scoreBlock(sub, tone) {
    const wrap = h('div', 'fbm-score');
    const ringBox = h('div', 'fbm-ring fbm-ring--' + tone);
    ringBox.innerHTML = '<svg viewBox="0 0 120 120" aria-hidden="true"><circle class="fbm-ring-track" cx="60" cy="60" r="52"/><circle class="fbm-ring-fill" cx="60" cy="60" r="52"/></svg>';
    const fill = ringBox.querySelector('.fbm-ring-fill');
    fill.style.strokeDasharray = String(RING);
    fill.style.strokeDashoffset = String(RING);
    const num = h('div', 'fbm-ring-num');
    num.appendChild(h('b', '', String(sub.score)));
    num.appendChild(h('span', '', '/ 100'));
    ringBox.appendChild(num);
    requestAnimationFrame(() => requestAnimationFrame(() => {
      fill.style.strokeDashoffset = String(RING * (1 - Math.max(0, Math.min(100, sub.score)) / 100));
    }));
    wrap.appendChild(ringBox);

    const meta = h('div', 'fbm-score-meta');
    meta.appendChild(h('p', 'fbm-rating', sub.rating));
    const tests = h('p', 'fbm-line', sub.passedTests + ' of ' + sub.totalTests + ' tests passed');
    meta.appendChild(tests);
    if (typeof sub.scoreDelta === 'number') {
      const d = sub.scoreDelta;
      const txt = d > 0 ? '▲ +' + d + ' points since last attempt'
        : d < 0 ? '▼ ' + d + ' points since last attempt' : 'No change since last attempt';
      meta.appendChild(h('p', 'fbm-delta fbm-delta--' + (d > 0 ? 'up' : d < 0 ? 'down' : 'same'), txt));
    }
    wrap.appendChild(meta);
    return wrap;
  }

  function criteriaBlock(list) {
    if (!list.length) return null;
    const s = section('Score breakdown');
    const ul = h('ul', 'fbm-crit');
    list.forEach(c => {
      const li = h('li', 'fbm-crit-card');
      const top = h('div', 'fbm-crit-top');
      top.appendChild(h('span', 'fbm-crit-label', c.label));
      top.appendChild(h('span', 'fbm-chip fbm-chip--' + c.status, CRIT[c.status] || c.status));
      li.appendChild(top);
      const pts = h('p', 'fbm-crit-pts');
      pts.appendChild(h('b', '', String(c.earnedPoints)));
      pts.appendChild(h('span', '', ' / ' + c.maxPoints + ' pts'));
      li.appendChild(pts);
      const bar = h('div', 'fbm-bar');
      const fillBar = h('i', 'fbm-bar-' + c.status);
      fillBar.style.width = (c.maxPoints > 0 ? Math.round(100 * c.earnedPoints / c.maxPoints) : 0) + '%';
      bar.appendChild(fillBar);
      li.appendChild(bar);
      if (c.detail) li.appendChild(h('p', 'fbm-detail', c.detail));
      ul.appendChild(li);
    });
    s.appendChild(ul);
    return s;
  }

  function testItem(t) {
    const li = h('li', 'fbm-test');
    const row = h('div', 'fbm-test-row');
    row.appendChild(h('span', 'fbm-chip fbm-chip--' + (t.passed ? 'pass' : 'fail'), t.passed ? 'Passed' : 'Failed'));
    row.appendChild(h('span', 'fbm-test-name', t.name));
    if (t.category) row.appendChild(h('span', 'fbm-cat', t.category));
    li.appendChild(row);
    if (!t.passed && t.message) li.appendChild(h('pre', 'fbm-code', t.message));
    return li;
  }

  function testsBlock(tests) {
    if (!tests.length) return null;
    const failed = tests.filter(t => !t.passed);
    const passed = tests.filter(t => t.passed);
    const s = section('Test results', passed.length + ' / ' + tests.length + ' passed');
    if (failed.length) {
      const ul = h('ul', 'fbm-list');
      failed.forEach(t => ul.appendChild(testItem(t)));
      s.appendChild(ul);
    }
    if (passed.length) {
      const det = h('details', 'fbm-more');
      det.open = failed.length === 0;
      const suffix = passed.length + ' passed test' + (passed.length === 1 ? '' : 's');
      const sum = h('summary', '', (det.open ? 'Hide ' : 'Show ') + suffix);
      det.addEventListener('toggle', () => {
        sum.textContent = (det.open ? 'Hide ' : 'Show ') + suffix;
      });
      det.appendChild(sum);
      const ul = h('ul', 'fbm-list');
      passed.forEach(t => ul.appendChild(testItem(t)));
      det.appendChild(ul);
      s.appendChild(det);
    }
    return s;
  }

  function diagBlock(list) {
    if (!list.length) return null;
    const s = section('Compiler output', list.length);
    const ul = h('ul', 'fbm-list');
    list.forEach(d => {
      const li = h('li', 'fbm-diag');
      const sev = String(d.severity || 'error').toLowerCase();
      li.appendChild(h('span', 'fbm-chip fbm-chip--' + (sev === 'warning' ? 'partial' : 'fail'), SEV[sev] || 'Error'));
      li.appendChild(h('code', 'fbm-loc', d.file + ':' + d.line + ':' + d.column + (d.code ? ' ' + d.code : '')));
      li.appendChild(h('p', 'fbm-detail', d.message));
      ul.appendChild(li);
    });
    s.appendChild(ul);
    return s;
  }

  function qualityBlock(list) {
    if (!list.length) return null;
    const s = section('Code quality', list.length);
    const ul = h('ul', 'fbm-list');
    list.forEach(q => {
      const li = h('li', 'fbm-diag');
      const sev = String(q.severity || 'info').toLowerCase();
      li.appendChild(h('span', 'fbm-chip fbm-chip--' + (sev === 'error' ? 'fail' : sev === 'warning' ? 'partial' : 'info'), SEV[sev] || 'Note'));
      li.appendChild(h('span', 'fbm-rule', q.rule));
      if (q.filePath) li.appendChild(h('code', 'fbm-loc', q.filePath + (q.line ? ':' + q.line : '')));
      li.appendChild(h('p', 'fbm-detail', q.message));
      ul.appendChild(li);
    });
    s.appendChild(ul);
    return s;
  }

  function improveBlock(list) {
    if (!list.length) return null;
    const s = section('Areas for improvement');
    const ul = h('ul', 'fbm-bullets');
    list.forEach(t => ul.appendChild(h('li', '', t)));
    s.appendChild(ul);
    return s;
  }

  function footer(sub, info) {
    const f = h('footer', 'fbm-foot');
    const history = h('button', 'fbm-btn fbm-btn--ghost', 'View history');
    history.type = 'button';
    history.addEventListener('click', () => { dialog.close(); if (current.opts.onHistory) current.opts.onHistory(); });
    const close = h('button', 'fbm-btn fbm-btn--ghost', 'Close');
    close.type = 'button';
    close.addEventListener('click', () => dialog.close());
    const passed = sub.status === 'passed';
    const primary = h('button', 'fbm-btn fbm-btn--primary', passed ? 'Done' : 'Revise & resubmit');
    primary.type = 'button'; primary.autofocus = true;
    primary.addEventListener('click', () => {
      if (!passed) restoreFocus = false;
      dialog.close();
      if (!passed && current.opts.onRevise) current.opts.onRevise();
    });
    f.appendChild(history); f.appendChild(close); f.appendChild(primary);
    return f;
  }

  function open(sub, history, opts) {
    if (!sub) return;
    current = { sub, history, opts: opts || {} };
    restoreFocus = true;
    const d = ensureDialog();
    const info = STATUS[sub.status] || { label: 'Evaluated', tone: 'warn', headline: 'Evaluation complete' };
    const fb = sub.feedback || {};
    d.textContent = '';
    d.appendChild(header(sub, info.tone, info));

    const body = h('div', 'fbm-body');
    if (fb.summary) body.appendChild(h('p', 'fbm-summary', fb.summary));
    [criteriaBlock(fb.criteria || []), testsBlock(fb.tests || []), diagBlock(fb.diagnostics || []),
     qualityBlock(fb.qualityChecks || []), improveBlock(fb.improvements || [])]
      .forEach(b => { if (b) body.appendChild(b); });
    d.appendChild(body);
    d.appendChild(footer(sub, info));

    if (typeof d.showModal === 'function') { if (!d.open) d.showModal(); } else { d.setAttribute('open', ''); }
    body.scrollTop = 0;
  }

  window.dxFeedbackModal = { open, close: () => { if (dialog && dialog.open) dialog.close(); } };
})();
