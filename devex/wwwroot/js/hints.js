// Tips drawer and inline hints (DEVEX-121 · FR-31, UC-09 step 3): version control, code review etiquette, workflow.
(function () {
  const TABS = [
    { id: 'vcs', label: 'Version control',
      tips: [
        ['Commit small and often.', 'One change per commit, so it is easy to review and to undo.'],
        ['Write messages in the imperative.', '"Fix overtime rounding", not "fixed stuff".'],
        ['Name branches after the ticket.', 'For example feat/DEVEX-104-fix-payroll.'],
        ['Pull before you push.', 'Resolve conflicts carefully and never commit secrets or passwords.'],
        ['Explain your pull request.', 'Say what changed, why, and how you tested it.']
      ],
      refs: [['Conventional Commits', 'https://www.conventionalcommits.org/'], ['GitHub flow', 'https://docs.github.com/en/get-started/using-github/github-flow']] },
    { id: 'review', label: 'Code review',
      tips: [
        ['Comment on the code, not the person.', 'Ask questions: "What do you think about extracting this?"'],
        ['Be specific.', 'Point at the line, say why it matters, and suggest an alternative.'],
        ['Keep pull requests small.', 'They get reviewed faster and more carefully.'],
        ['Answer every comment.', 'Say what you changed, or why you did not.'],
        ['Approve changes that improve the code.', 'Even if you would have written them differently.']
      ],
      refs: [['Google: how to do a code review', 'https://google.github.io/eng-practices/review/reviewer/'], ['Google: writing small changes', 'https://google.github.io/eng-practices/review/developer/']] },
    { id: 'flow', label: 'Workflow',
      tips: [
        ['Read the requirements first.', 'List what "done" means before you start.'],
        ['Get it working, then clean it up.', 'Rename things and remove duplication once the tests pass.'],
        ['Debug in small steps.', 'Reproduce the problem, read the error, fix one thing, run the tests again.'],
        ['Run all the tests before you submit.', '']
      ],
      refs: [] }
  ];

  let panel = null, btn = null, active = 'vcs';

  function isDark() { const w = document.getElementById('workspace-root'); return !!w && !w.classList.contains('is-editor-light'); }
  function h(tag, cls, text) { const n = document.createElement(tag); if (cls) n.className = cls; if (text != null) n.textContent = text; return n; }

  function fill() {
    const tab = TABS.find(t => t.id === active);
    panel.querySelectorAll('[role="tab"]').forEach(b => {
      const on = b.dataset.tab === active;
      b.setAttribute('aria-selected', String(on)); b.classList.toggle('is-active', on); b.tabIndex = on ? 0 : -1;
    });
    const body = panel.querySelector('.gd-tips-body');
    body.textContent = '';
    body.setAttribute('aria-labelledby', 'gd-tab-' + active);
    const ul = h('ul', 'gd-tip-list');
    tab.tips.forEach(([lead, rest]) => {
      const li = h('li');
      li.appendChild(h('strong', '', lead));
      if (rest) li.appendChild(document.createTextNode(' ' + rest));
      ul.appendChild(li);
    });
    body.appendChild(ul);
    if (tab.refs.length) {
      const p = h('p', 'gd-refs', 'Further reading: ');
      tab.refs.forEach(([label, url], k) => {
        if (k) p.appendChild(document.createTextNode(' · '));
        const a = h('a', '', label); a.href = url; a.target = '_blank'; a.rel = 'noopener noreferrer';
        p.appendChild(a);
      });
      body.appendChild(p);
    }
  }

  function ensurePanel() {
    if (panel) return panel;
    panel = h('aside', 'gd-tips'); panel.hidden = true;
    panel.setAttribute('role', 'dialog'); panel.setAttribute('aria-label', 'Tips');
    const head = h('div', 'gd-tips-head');
    head.appendChild(h('h2', 'gd-tips-title', 'Tips'));
    const x = h('button', 'gd-tips-x', '×'); x.type = 'button'; x.setAttribute('aria-label', 'Close tips');
    x.addEventListener('click', close); head.appendChild(x);
    const tabs = h('div', 'gd-tabs'); tabs.setAttribute('role', 'tablist');
    TABS.forEach(t => {
      const b = h('button', 'gd-tab', t.label); b.type = 'button'; b.id = 'gd-tab-' + t.id;
      b.setAttribute('role', 'tab'); b.dataset.tab = t.id;
      b.addEventListener('click', () => { active = t.id; fill(); });
      tabs.appendChild(b);
    });
    tabs.addEventListener('keydown', e => {
      if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft') return;
      const k = TABS.findIndex(t => t.id === active);
      active = TABS[(k + (e.key === 'ArrowRight' ? 1 : TABS.length - 1)) % TABS.length].id;
      fill(); panel.querySelector('[aria-selected="true"]').focus();
    });
    const body = h('div', 'gd-tips-body'); body.setAttribute('role', 'tabpanel');
    panel.append(head, tabs, body);
    document.body.appendChild(panel);
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && !panel.hidden) close(); });
    document.addEventListener('click', e => { if (!panel.hidden && !panel.contains(e.target) && !(btn && btn.contains(e.target))) close(); });
    return panel;
  }

  function open(tabId, opener) {
    ensurePanel();
    if (tabId) active = tabId;
    fill();
    panel.classList.toggle('gd-dark', isDark());
    panel.classList.toggle('gd-tips--board', !document.getElementById('workspace-root'));
    panel.hidden = false;
    if (btn) btn.setAttribute('aria-expanded', 'true');
    panel.querySelector('[aria-selected="true"]').focus({ preventScroll: true });
    panel._opener = opener || btn;
  }
  function close() {
    if (!panel || panel.hidden) return;
    panel.hidden = true;
    if (btn) btn.setAttribute('aria-expanded', 'false');
    const o = panel._opener; if (o && o.focus) o.focus({ preventScroll: true });
  }

  const BULB = '<svg width="15" height="15" viewBox="0 0 20 20" fill="none" aria-hidden="true"><path d="M7 15.5h6M8 18h4M10 2.5a5 5 0 0 0-3 9c.6.5 1 1.2 1 2h4c0-.8.4-1.5 1-2a5 5 0 0 0-3-9z" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"/></svg>';

  function addLauncher() {
    const ws = document.querySelector('.dx-ws-top-right');
    const hero = document.querySelector('.dx-hero-actions');
    if (ws) {
      btn = h('button', 'dx-ws-icon-btn');
      btn.innerHTML = BULB; btn.title = 'Tips';
      ws.insertBefore(btn, ws.querySelector('#ws-zen-toggle') || ws.firstChild);
    } else if (hero) {
      btn = h('button', 'dx-hero-btn dx-hero-btn--ghost', 'Tips'); hero.appendChild(btn);
    } else { return; }
    btn.type = 'button'; btn.id = 'gd-tips-btn';
    btn.setAttribute('aria-label', 'Tips'); btn.setAttribute('aria-expanded', 'false');
    btn.addEventListener('click', () => { (panel && !panel.hidden) ? close() : open(null, btn); });
  }

  // Plain hint text under the fields where the habit matters. Skipped when a field is not on the page.
  const INLINE = [
    ['ws-revision-note-input', 'Write it like a commit message: start with a verb, for example "Fix overtime rounding".'],
    ['ws-pr-title-input', 'Keep it short, like a commit message.'],
    ['ws-pr-desc-input', 'What changed, why, and how you tested it.'],
    ['ws-pr-comment-input', 'Answer every comment. Say what you changed, or why you did not.']
  ];
  function addInlineHints() {
    INLINE.forEach(([id, text]) => {
      const field = document.getElementById(id);
      const hid = 'gd-hint-' + id;
      if (!field || document.getElementById(hid)) return;
      const p = h('p', 'dx-hint gd-hint', text); p.id = hid;
      field.insertAdjacentElement('afterend', p);
      field.setAttribute('aria-describedby', ((field.getAttribute('aria-describedby') || '') + ' ' + hid).trim());
    });
  }

  document.addEventListener('DOMContentLoaded', () => { addLauncher(); addInlineHints(); });
  window.dxHints = { open, close };
})();
