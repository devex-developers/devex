// Completed Simulation Result Drill-Down Controller (DEVEX-89 · FR-33)
(function () {
  const bootstrapEl = document.getElementById('result-drilldown-bootstrap');
  if (!bootstrapEl || !window.dx) return;

  let state;
  try {
    state = JSON.parse(bootstrapEl.textContent || '{}');
  } catch {
    return;
  }

  const RING_CIRCUMFERENCE = 2 * Math.PI * 50;

  const ringWrap = document.getElementById('dr-score-ring');
  const ringFill = document.getElementById('dr-score-ring-fill');
  const scoreValEl = document.getElementById('dr-score-val');
  const scoreAttemptEl = document.getElementById('dr-score-attempt');
  const scoreRatingEl = document.getElementById('dr-score-rating');
  const scoreTestsEl = document.getElementById('dr-score-tests');
  const scoreDeltaEl = document.getElementById('dr-score-delta');

  const attemptListEl = document.getElementById('dr-attempt-list');
  const evalPanel = document.getElementById('dr-eval-panel');
  const evalBody = document.getElementById('dr-eval-body');

  const codePanel = document.getElementById('dr-code-panel');
  const codeDetailsEl = document.getElementById('dr-code-details');
  const codeToggleLblEl = document.getElementById('dr-code-toggle-lbl');
  const codeFileCountEl = document.getElementById('dr-code-file-count');
  const codeTabsEl = document.getElementById('dr-code-tabs');
  const codeSurfaceEl = document.getElementById('dr-code-surface');
  const copyCodeBtn = document.getElementById('dr-copy-code-btn');

  const detailCache = new Map();
  if (state.selectedAttempt && state.selectedAttempt.id) {
    detailCache.set(state.selectedAttempt.id, state.selectedAttempt);
  }

  let currentAttempt = state.selectedAttempt || null;
  let activeFileIdx = 0;
  let activeAttemptRequestId = 0;

  function h(tag, cls, text) {
    const el = document.createElement(tag);
    if (cls) el.className = cls;
    if (text !== undefined && text !== null) el.textContent = text;
    return el;
  }

  function statusTone(status) {
    if (status === 'passed') return 'pass';
    if (status === 'compile_error' || status === 'runtime_error') return 'fail';
    return 'warn';
  }

  function updateScoreRing(score, tone) {
    if (!ringFill) return;
    const clamped = Math.max(0, Math.min(100, Number(score) || 0));
    ringFill.style.strokeDasharray = String(RING_CIRCUMFERENCE);
    const targetOffset = RING_CIRCUMFERENCE * (1 - clamped / 100);
    if (ringWrap) {
      ringWrap.className = `dx-dr-ring dx-dr-ring--${tone}`;
    }
    requestAnimationFrame(() => {
      ringFill.style.strokeDashoffset = String(targetOffset);
    });
  }

  function renderScoreCard(attempt) {
    if (!attempt) return;
    const tone = statusTone(attempt.status);
    updateScoreRing(attempt.score, tone);

    if (scoreValEl) scoreValEl.textContent = `${attempt.score}%`;
    if (scoreAttemptEl) {
      const totalAttempts = Array.isArray(state.attempts) && state.attempts.length > 0
        ? state.attempts.length
        : attempt.attemptNumber;
      const isFinal = attempt.attemptNumber === state.latestAttemptNumber;
      scoreAttemptEl.textContent = isFinal
        ? (totalAttempts === 1 ? '1 attempt' : `${totalAttempts} attempts`)
        : `Attempt #${attempt.attemptNumber} of ${totalAttempts}`;
    }
    if (scoreRatingEl) scoreRatingEl.textContent = attempt.rating || 'Evaluated';
    if (scoreTestsEl) {
      scoreTestsEl.textContent = `${attempt.passedTests} of ${attempt.totalTests} tests passed`;
    }
    if (scoreDeltaEl) {
      scoreDeltaEl.className = 'dx-dr-score-delta';
      if (typeof attempt.scoreDelta === 'number') {
        const d = attempt.scoreDelta;
        if (d > 0) {
          scoreDeltaEl.textContent = `▲ +${d} pts vs previous`;
          scoreDeltaEl.classList.add('is-up');
        } else if (d < 0) {
          scoreDeltaEl.textContent = `▼ ${d} pts vs previous`;
          scoreDeltaEl.classList.add('is-down');
        } else {
          scoreDeltaEl.textContent = 'Same as previous';
        }
      } else {
        const totalAttempts = Array.isArray(state.attempts) ? state.attempts.length : 0;
        scoreDeltaEl.textContent = totalAttempts > 1 ? 'First attempt' : '';
      }
    }
  }

  function renderTestItem(t) {
    const li = h('li', 'dx-dr-test-item');
    const row = h('div', 'dx-dr-test-row');
    const mark = h('span', `dx-dr-test-mark dx-dr-test-mark--${t.passed ? 'pass' : 'fail'}`, t.passed ? '✓' : '✕');
    mark.setAttribute('aria-label', t.passed ? 'Passed' : 'Failed');
    row.appendChild(mark);
    row.appendChild(h('span', 'dx-dr-test-name', t.name));
    if (t.category) row.appendChild(h('span', 'dx-dr-test-cat', t.category));
    li.appendChild(row);
    if (!t.passed && t.message) {
      li.appendChild(h('pre', 'dx-dr-pre', t.message));
    }
    return li;
  }

  function renderEvaluation(attempt) {
    if (!evalBody || !attempt) return;
    const fb = attempt.feedback || {};

    evalBody.textContent = '';

    // Header
    const head = h('div', 'dx-dr-eval-head');
    const left = h('div', 'dx-dr-eval-head-left');
    left.appendChild(h('h2', 'dx-h2', 'Evaluation'));
    head.appendChild(left);

    const timings = h('div', 'dx-dr-timings dx-num');
    timings.appendChild(h('span', '', `${attempt.compileMs || 0} ms build`));
    timings.appendChild(h('span', '', '·'));
    timings.appendChild(h('span', '', `${attempt.executionMs || 0} ms run`));
    head.appendChild(timings);
    evalBody.appendChild(head);

    if (attempt.revisionNote) {
      const rn = h('div', 'dx-dr-revnote');
      rn.appendChild(h('span', 'dx-dr-revnote-lbl', 'Revision note'));
      rn.appendChild(h('p', '', attempt.revisionNote));
      evalBody.appendChild(rn);
    }

    if (fb.summary) {
      evalBody.appendChild(h('p', 'dx-dr-summary', fb.summary));
    }

    // Score Breakdown Criteria
    const criteria = Array.isArray(fb.criteria) ? fb.criteria : [];
    if (criteria.length > 0) {
      const sec = h('div', 'dx-dr-subsec');
      sec.appendChild(h('h3', 'dx-dr-subsec-title', 'Score Breakdown'));
      const grid = h('ul', 'dx-dr-crit-grid');
      criteria.forEach(c => {
        const li = h('li', 'dx-dr-crit-card');
        const cTone = c.status === 'partial' ? 'warn' : (c.status || 'fail');
        const cLbl = c.status === 'pass' ? 'Pass' : c.status === 'partial' ? 'Partial' : 'Fail';

        const top = h('div', 'dx-dr-crit-top');
        top.appendChild(h('span', 'dx-dr-crit-label', c.label));
        top.appendChild(h('span', `dx-dr-chip dx-dr-chip--${cTone}`, cLbl));
        li.appendChild(top);

        const pts = h('p', 'dx-dr-crit-pts');
        pts.appendChild(h('b', 'dx-num', String(c.earnedPoints)));
        pts.appendChild(h('span', '', `/ ${c.maxPoints} pts`));
        li.appendChild(pts);

        const bar = h('div', 'dx-dr-bar');
        const fill = h('i', `dx-dr-bar--${cTone}`);
        const pct = c.maxPoints > 0 ? Math.round((100 * c.earnedPoints) / c.maxPoints) : 0;
        fill.style.width = `${pct}%`;
        bar.appendChild(fill);
        li.appendChild(bar);

        if (c.detail) li.appendChild(h('p', 'dx-dr-crit-detail', c.detail));
        grid.appendChild(li);
      });
      sec.appendChild(grid);
      evalBody.appendChild(sec);
    }

    // Tests
    const tests = Array.isArray(fb.tests) ? fb.tests : [];
    if (tests.length > 0) {
      const failed = tests.filter(t => !t.passed);
      const passed = tests.filter(t => t.passed);
      const sec = h('div', 'dx-dr-subsec');

      if (failed.length > 0) {
        const ul = h('ul', 'dx-dr-test-list');
        failed.forEach(t => ul.appendChild(renderTestItem(t)));
        sec.appendChild(ul);
      }

      if (passed.length > 0) {
        const det = h('details', 'dx-dr-details');
        det.open = failed.length === 0;
        const suffix = `${passed.length} passed ${passed.length === 1 ? 'test' : 'tests'}`;
        const sum = h('summary', '');
        sum.innerHTML = '<svg class="dx-dr-chevron" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>';
        const labelNode = document.createTextNode(`${det.open ? 'Hide' : 'Show'} ${suffix}`);
        sum.appendChild(labelNode);
        det.addEventListener('toggle', () => {
          labelNode.textContent = `${det.open ? 'Hide' : 'Show'} ${suffix}`;
        });
        det.appendChild(sum);
        const ul = h('ul', 'dx-dr-test-list');
        passed.forEach(t => ul.appendChild(renderTestItem(t)));
        det.appendChild(ul);
        sec.appendChild(det);
      }
      evalBody.appendChild(sec);
    }

    // Compiler Diagnostics
    const diagnostics = Array.isArray(fb.diagnostics) ? fb.diagnostics : [];
    if (diagnostics.length > 0) {
      const sec = h('div', 'dx-dr-subsec');
      const shead = h('div', 'dx-dr-subsec-head');
      shead.appendChild(h('h3', 'dx-dr-subsec-title', 'Compiler Diagnostics'));
      shead.appendChild(h('span', 'dx-num dx-dash-pill-count', String(diagnostics.length)));
      sec.appendChild(shead);

      const ul = h('ul', 'dx-dr-test-list');
      diagnostics.forEach(d => {
        const isWarn = String(d.severity || '').toLowerCase() === 'warning';
        const li = h('li', 'dx-dr-test-item');
        const row = h('div', 'dx-dr-test-row');
        row.appendChild(h('span', `dx-dr-chip dx-dr-chip--${isWarn ? 'warn' : 'fail'}`, isWarn ? 'Warning' : 'Error'));
        row.appendChild(h('code', 'dx-dr-loc', `${d.file}:${d.line}:${d.column}${d.code ? ' ' + d.code : ''}`));
        li.appendChild(row);
        li.appendChild(h('p', 'dx-dr-diag-msg', d.message));
        ul.appendChild(li);
      });
      sec.appendChild(ul);
      evalBody.appendChild(sec);
    }

    // Code Quality Checks
    const quality = Array.isArray(fb.qualityChecks) ? fb.qualityChecks : [];
    if (quality.length > 0) {
      const sec = h('div', 'dx-dr-subsec');
      const shead = h('div', 'dx-dr-subsec-head');
      shead.appendChild(h('h3', 'dx-dr-subsec-title', 'Code Quality & Linting'));
      shead.appendChild(h('span', 'dx-num dx-dash-pill-count', String(quality.length)));
      sec.appendChild(shead);

      const ul = h('ul', 'dx-dr-test-list');
      quality.forEach(q => {
        const sev = String(q.severity || 'info').toLowerCase();
        const qTone = sev === 'error' ? 'fail' : sev === 'warning' ? 'warn' : 'info';
        const qLbl = sev === 'error' ? 'Error' : sev === 'warning' ? 'Warning' : 'Note';
        const li = h('li', 'dx-dr-test-item');
        const row = h('div', 'dx-dr-test-row');
        row.appendChild(h('span', `dx-dr-chip dx-dr-chip--${qTone}`, qLbl));
        row.appendChild(h('span', 'dx-mono dx-dr-rule', q.rule));
        if (q.filePath) {
          row.appendChild(h('code', 'dx-dr-loc', `${q.filePath}${q.line ? ':' + q.line : ''}`));
        }
        li.appendChild(row);
        li.appendChild(h('p', 'dx-dr-diag-msg', q.message));
        ul.appendChild(li);
      });
      sec.appendChild(ul);
      evalBody.appendChild(sec);
    }

    // Improvements
    const improvements = Array.isArray(fb.improvements) ? fb.improvements : [];
    if (improvements.length > 0) {
      const sec = h('div', 'dx-dr-subsec');
      sec.appendChild(h('h3', 'dx-dr-subsec-title', 'Areas for Improvement'));
      const ul = h('ul', 'dx-dr-bullets');
      improvements.forEach(text => ul.appendChild(h('li', '', text)));
      sec.appendChild(ul);
      evalBody.appendChild(sec);
    }
  }

  function renderCodeFile(files, index) {
    if (!codeSurfaceEl) return;
    codeSurfaceEl.textContent = '';

    if (!Array.isArray(files) || files.length === 0) {
      codeSurfaceEl.appendChild(h('p', 'dx-dr-code-empty', 'No editable code files were recorded for this attempt.'));
      return;
    }

    const safeIdx = Math.max(0, Math.min(files.length - 1, index));
    activeFileIdx = safeIdx;
    const file = files[safeIdx];
    const lines = String(file.content || '').replace(/\r\n/g, '\n').split('\n');

    const pre = h('pre', 'dx-dr-code-pre dx-mono');
    const code = document.createElement('code');
    lines.forEach((line, i) => {
      const row = h('span', 'dx-dr-code-line');
      row.appendChild(h('span', 'dx-dr-ln', String(i + 1)));
      row.appendChild(h('span', 'dx-dr-lc', line));
      code.appendChild(row);
    });
    pre.appendChild(code);
    codeSurfaceEl.appendChild(pre);
  }

  function renderCodeSnapshot(attempt) {
    if (!codeTabsEl || !codeSurfaceEl || !attempt) return;
    const files = Array.isArray(attempt.codeSnapshot) ? attempt.codeSnapshot : [];

    if (codeFileCountEl) {
      codeFileCountEl.textContent = `${files.length} ${files.length === 1 ? 'file' : 'files'}`;
    }

    codeTabsEl.textContent = '';
    files.forEach((file, idx) => {
      const btn = h('button', `dx-dr-code-tab dx-mono${idx === 0 ? ' is-active' : ''}`, file.path);
      btn.type = 'button';
      btn.setAttribute('role', 'tab');
      btn.setAttribute('aria-selected', String(idx === 0));
      btn.dataset.fileIdx = String(idx);
      codeTabsEl.appendChild(btn);
    });

    activeFileIdx = 0;
    renderCodeFile(files, 0);
  }

  function syncAttemptSelection(submissionId) {
    if (!attemptListEl) return;
    Array.from(attemptListEl.querySelectorAll('[data-attempt-id]')).forEach(btn => {
      const selected = btn.dataset.attemptId === submissionId;
      btn.classList.toggle('is-active', selected);
      btn.setAttribute('aria-selected', String(selected));
    });
  }

  function showAttemptError(message) {
    if (!evalBody) return;
    let errEl = evalBody.querySelector('.dx-dr-attempt-error');
    if (!errEl) {
      errEl = h('p', 'dx-form-error dx-dr-attempt-error');
      errEl.setAttribute('role', 'alert');
      evalBody.prepend(errEl);
    }
    errEl.textContent = message;
  }

  function clearAttemptError() {
    const errEl = evalBody && evalBody.querySelector('.dx-dr-attempt-error');
    if (errEl) errEl.remove();
  }

  async function selectAttempt(submissionId) {
    if (!submissionId || (currentAttempt && currentAttempt.id === submissionId)) return;
    const requestId = ++activeAttemptRequestId;
    const previousId = currentAttempt && currentAttempt.id;
    clearAttemptError();
    syncAttemptSelection(submissionId);

    const applyAttempt = detail => {
      currentAttempt = detail;
      renderScoreCard(detail);
      renderEvaluation(detail);
      renderCodeSnapshot(detail);

      const url = new URL(window.location.href);
      url.searchParams.set('attempt', submissionId);
      window.history.replaceState({}, '', url.toString());
    };

    if (detailCache.has(submissionId)) {
      applyAttempt(detailCache.get(submissionId));
      return;
    }

    if (evalPanel) evalPanel.classList.add('is-loading');
    if (codePanel) codePanel.classList.add('is-loading');

    try {
      const res = await window.dx.api(
        'GET',
        `/api/dashboard/results/${encodeURIComponent(state.scenarioCode)}/attempts/${encodeURIComponent(submissionId)}`);
      if (requestId !== activeAttemptRequestId) return;

      if (res.ok && res.data) {
        detailCache.set(submissionId, res.data);
        applyAttempt(res.data);
      } else {
        if (previousId) syncAttemptSelection(previousId);
        showAttemptError((res.data && res.data.error) || 'Could not load attempt details. Please try again.');
      }
    } catch {
      if (requestId !== activeAttemptRequestId) return;
      if (previousId) syncAttemptSelection(previousId);
      showAttemptError('Network error while loading attempt details. Please try again.');
    } finally {
      if (requestId === activeAttemptRequestId) {
        if (evalPanel) evalPanel.classList.remove('is-loading');
        if (codePanel) codePanel.classList.remove('is-loading');
      }
    }
  }

  // Bind attempt switching
  if (attemptListEl) {
    attemptListEl.addEventListener('click', e => {
      const btn = e.target.closest('[data-attempt-id]');
      if (btn) void selectAttempt(btn.dataset.attemptId);
    });
  }

  // Bind code snapshot file tabs
  if (codeTabsEl) {
    codeTabsEl.addEventListener('click', e => {
      const btn = e.target.closest('[data-file-idx]');
      if (!btn || !currentAttempt) return;
      const idx = Number(btn.dataset.fileIdx) || 0;
      Array.from(codeTabsEl.querySelectorAll('[data-file-idx]')).forEach(b => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-selected', String(active));
      });
      renderCodeFile(currentAttempt.codeSnapshot || [], idx);
    });
  }

  // Bind copy code button
  if (copyCodeBtn) {
    copyCodeBtn.addEventListener('click', async () => {
      const files = (currentAttempt && currentAttempt.codeSnapshot) || [];
      const file = files[activeFileIdx];
      if (!file || typeof file.content !== 'string') return;
      try {
        await navigator.clipboard.writeText(file.content);
        const prev = copyCodeBtn.textContent;
        copyCodeBtn.textContent = 'Copied!';
        setTimeout(() => { copyCodeBtn.textContent = prev || 'Copy code'; }, 1400);
      } catch { /* ignore clipboard failure */ }
    });
  }

  // Animate initial ring on load
  if (ringFill && currentAttempt) {
    ringFill.style.strokeDasharray = String(RING_CIRCUMFERENCE);
    ringFill.style.strokeDashoffset = String(RING_CIRCUMFERENCE);
    requestAnimationFrame(() => requestAnimationFrame(() => {
      updateScoreRing(currentAttempt.score, statusTone(currentAttempt.status));
    }));
  } else if (ringFill) {
    const initialScore = Number.parseInt(scoreValEl?.textContent || '0', 10) || 0;
    ringFill.style.strokeDasharray = String(RING_CIRCUMFERENCE);
    ringFill.style.strokeDashoffset = String(RING_CIRCUMFERENCE);
    requestAnimationFrame(() => requestAnimationFrame(() => {
      updateScoreRing(initialScore, 'pass');
    }));
  }

  // Localize server-rendered UTC timestamps into the browser timezone
  function localizeTimestamps() {
    document.querySelectorAll('#result-drilldown-root time[datetime]').forEach(el => {
      const iso = el.getAttribute('datetime');
      if (!iso) return;
      const d = new Date(iso);
      if (Number.isNaN(d.getTime())) return;
      const fmt = el.dataset.timeFormat || 'short';
      if (fmt === 'date') {
        el.textContent = d.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' });
      } else if (fmt === 'full') {
        el.textContent = d.toLocaleString(undefined, { month: 'short', day: 'numeric', year: 'numeric', hour: 'numeric', minute: '2-digit' });
      } else {
        el.textContent = d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
      }
    });
  }

  localizeTimestamps();

  // Wire collapsible Submitted Code summary label toggle
  if (codeDetailsEl && codeToggleLblEl) {
    codeDetailsEl.addEventListener('toggle', () => {
      codeToggleLblEl.textContent = codeDetailsEl.open ? 'Hide code' : 'Show code';
    });
  }

  // Wire initial details toggle text updates for server-rendered details without removing chevron SVG
  document.querySelectorAll('#dr-eval-body .dx-dr-details').forEach(det => {
    const sum = det.querySelector('summary');
    if (!sum) return;
    const textNode = Array.from(sum.childNodes).find(n => n.nodeType === Node.TEXT_NODE && n.textContent.trim().length > 0);
    if (!textNode) return;
    const base = textNode.textContent.trim().replace(/^(Hide|Show)\s+/i, '');
    det.addEventListener('toggle', () => {
      textNode.textContent = `${det.open ? 'Hide' : 'Show'} ${base}`;
    });
  });
})();
