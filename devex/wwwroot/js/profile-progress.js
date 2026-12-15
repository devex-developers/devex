// Fills the "Learning progress" card from GET /api/enrollments.
(async function () {
  const box = document.querySelector('[data-progress]');
  if (!box || !window.dx) return;
  const body = box.querySelector('[data-progress-body]');

  function el(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text !== undefined) n.textContent = text;
    return n;
  }

  let res;
  try {
    res = await dx.api('GET', '/api/enrollments');
  } catch {
    body.textContent = '';
    body.appendChild(el('p', 'dx-muted', 'We could not load your progress right now.'));
    return;
  }
  body.textContent = '';
  if (res.status === 404) {
    const p = el('p', 'dx-muted', 'Your simulation progress will show up here once you start a simulation. ');
    const a = el('a', 'dx-link', 'Browse simulations'); a.href = '/simulations';
    p.appendChild(a); body.appendChild(p); return;
  }
  if (!res.ok) { body.appendChild(el('p', 'dx-muted', 'We could not load your progress right now.')); return; }

  const d = res.data || {};
  if (!d.totalCount) {
    const p = el('p', 'dx-muted', 'You have not started a simulation yet. ');
    const a = el('a', 'dx-link', 'Browse simulations'); a.href = '/simulations';
    p.appendChild(a); body.appendChild(p); return;
  }

  const stats = el('div', 'dx-stats');
  [['Active', d.activeCount], ['Paused', d.pausedCount], ['Completed', d.completedCount]].forEach(([label, n]) => {
    const s = el('div', 'dx-stat'); s.appendChild(el('b', '', String(n || 0))); s.appendChild(el('span', '', label)); stats.appendChild(s);
  });
  body.appendChild(stats);

  const list = el('ul', 'dx-enr');
  (d.enrollments || []).slice().sort((a, b) => new Date(b.updatedAt) - new Date(a.updatedAt)).slice(0, 4).forEach(e => {
    const status = String(e.status || '').toLowerCase();
    const li = el('li');
    const a = el('a', '', e.scenarioTitle); a.href = '/simulations/' + encodeURIComponent(e.scenarioCode) + '/workspace';
    li.appendChild(a);
    li.appendChild(el('span', 'dx-st dx-st--' + status, status.charAt(0).toUpperCase() + status.slice(1)));
    list.appendChild(li);
  });
  body.appendChild(list);
})();