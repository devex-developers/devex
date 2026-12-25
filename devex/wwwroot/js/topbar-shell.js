(function () {
  const root = document.getElementById('dx-scenario-topbar');
  if (!root) return;

  const triggerBtn = document.getElementById('dx-side-switch-btn');
  const menuEl = document.getElementById('dx-side-switch-menu');
  const countEl = document.getElementById('dx-side-switch-count');
  const listEl = document.getElementById('dx-side-switch-list');

  let state = {
    selectedScenarioCode: null,
    isReadOnlyArchive: false,
    ongoing: [],
    completed: []
  };
  let activeFilter = 'ongoing';

  function detectUrlScenarioCode() {
    const params = new URLSearchParams(window.location.search);
    const q = params.get('scenario');
    if (q) return q;

    const match = window.location.pathname.match(/^\/simulations\/([^/]+)\/(board|workspace)/i);
    if (match && match[1]) return decodeURIComponent(match[1]);

    return null;
  }

  function targetUrlForSwitch(newCode) {
    const path = window.location.pathname;
    if (/^\/simulations\/(board\/?$|[^/]+\/board)/i.test(path)) {
      return `/simulations/${encodeURIComponent(newCode)}/board`;
    }
    if (/^\/simulations\/[^/]+\/workspace/i.test(path)) {
      return `/simulations/${encodeURIComponent(newCode)}/workspace`;
    }
    if (/^\/dashboard\/team/i.test(path)) {
      return `/dashboard/team?scenario=${encodeURIComponent(newCode)}`;
    }
    return `/simulations/${encodeURIComponent(newCode)}/board`;
  }

  function setMenuOpen(open) {
    if (!menuEl || !triggerBtn) return;
    menuEl.hidden = !open;
    triggerBtn.setAttribute('aria-expanded', String(open));
  }

  function renderMenu() {
    const totalCount = (state.ongoing ? state.ongoing.length : 0) + (state.completed ? state.completed.length : 0);
    if (countEl) countEl.textContent = String(totalCount);

    root.querySelectorAll('[data-topbar-filter]').forEach(btn => {
      const isCurrent = btn.dataset.topbarFilter === activeFilter;
      btn.classList.toggle('is-active', isCurrent);
      btn.setAttribute('aria-pressed', String(isCurrent));
    });

    if (!listEl) return;
    const items = activeFilter === 'completed' ? state.completed : state.ongoing;
    listEl.innerHTML = '';

    if (!Array.isArray(items) || items.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'dx-side-switch-empty';
      empty.textContent = activeFilter === 'completed' ? 'No completed scenarios' : 'No ongoing scenarios';
      listEl.appendChild(empty);
      return;
    }

    items.forEach(item => {
      const isSelected = String(item.scenarioCode || '').toLowerCase() === String(state.selectedScenarioCode || '').toLowerCase();
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.role = 'menuitem';
      btn.className = `dx-side-switch-opt${isSelected ? ' is-active' : ''}`;
      btn.dataset.scenarioCode = item.scenarioCode;

      const body = document.createElement('span');
      body.className = 'dx-side-switch-opt-body';

      const top = document.createElement('span');
      top.className = 'dx-side-switch-opt-top';
      const ticket = document.createElement('span');
      ticket.className = 'dx-id dx-side-switch-opt-ticket';
      ticket.textContent = item.ticketId || item.scenarioCode;
      top.appendChild(ticket);

      if (item.isCompleted) {
        const badge = document.createElement('span');
        badge.className = 'dx-side-switch-opt-badge';
        badge.textContent = 'Archive';
        top.appendChild(badge);
      }

      const title = document.createElement('span');
      title.className = 'dx-side-switch-opt-title';
      title.textContent = item.title || item.scenarioCode;

      body.append(top, title);
      btn.appendChild(body);
      listEl.appendChild(btn);
    });
  }

  async function switchScenario(newCode) {
    if (!newCode) return;
    setMenuOpen(false);

    if (typeof window.dxFlushWorkspaceDraft === 'function') {
      try {
        await window.dxFlushWorkspaceDraft();
      } catch {
        // Proceed with navigation even if draft flush fails.
      }
    }

    try {
      await window.dx.api('POST', '/api/scenario-context', { scenarioCode: newCode });
    } catch {
      // Navigation still carries the scenario code in the URL.
    }

    window.location.href = targetUrlForSwitch(newCode);
  }

  async function loadContext() {
    const urlCode = detectUrlScenarioCode();
    const qs = urlCode ? `?scenario=${encodeURIComponent(urlCode)}` : '';

    try {
      const res = await window.dx.api('GET', `/api/scenario-context${qs}`);
      if (!res.ok || !res.data) return;

      state = res.data;
      if (state.isReadOnlyArchive || (state.ongoing.length === 0 && state.completed.length > 0)) {
        activeFilter = 'completed';
      } else {
        activeFilter = 'ongoing';
      }

      window.dxScenarioContext = state;
      renderMenu();
      document.dispatchEvent(new CustomEvent('dx:scenario-context-loaded', { detail: state }));
    } catch {
      if (listEl) listEl.innerHTML = '<div class="dx-side-switch-empty">Unavailable</div>';
    }
  }

  if (triggerBtn) {
    triggerBtn.addEventListener('click', e => {
      e.stopPropagation();
      setMenuOpen(menuEl ? menuEl.hidden : false);
    });
  }

  root.addEventListener('click', e => {
    const filterBtn = e.target.closest('[data-topbar-filter]');
    if (filterBtn) {
      e.stopPropagation();
      activeFilter = filterBtn.dataset.topbarFilter === 'completed' ? 'completed' : 'ongoing';
      renderMenu();
      return;
    }

    const optBtn = e.target.closest('[data-scenario-code]');
    if (optBtn) {
      void switchScenario(optBtn.dataset.scenarioCode);
    }
  });

  document.addEventListener('click', e => {
    if (menuEl && !menuEl.hidden && !root.contains(e.target)) {
      setMenuOpen(false);
    }
  });

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && menuEl && !menuEl.hidden) {
      setMenuOpen(false);
    }
  });

  void loadContext();
})();
