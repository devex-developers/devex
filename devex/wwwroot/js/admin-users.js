// Admin User Directory (DEVEX-76). Strictly XSS-safe DOM rendering (textContent only).
(function () {
  const root = document.getElementById('admin-users-root');
  const bootstrapEl = document.getElementById('admin-users-bootstrap');
  if (!root || !bootstrapEl || !window.dx) return;

  let bootstrap;
  try { bootstrap = JSON.parse(bootstrapEl.textContent || '{}'); } catch { return; }

  const adminUserId = String(bootstrap.adminUserId || '').toLowerCase();
  const tbody = document.getElementById('adm-users-tbody');
  const searchInput = document.getElementById('adm-search');
  const roleButtons = Array.from(document.querySelectorAll('[data-role-filter]'));
  const statusSelect = document.getElementById('adm-status-filter');
  const pagerEl = document.getElementById('adm-pager');
  const pagerInfoEl = document.getElementById('adm-pager-info');
  const prevBtn = document.getElementById('adm-prev-page');
  const nextBtn = document.getElementById('adm-next-page');
  const globalErr = document.getElementById('adm-global-err');
  const globalOk = document.getElementById('adm-global-ok');

  const statTotal = document.getElementById('adm-stat-total');
  const statLearners = document.getElementById('adm-stat-learners');
  const statStaff = document.getElementById('adm-stat-staff');
  const statDeactivated = document.getElementById('adm-stat-deactivated');

  const dialog = document.getElementById('adm-user-dialog');
  const dlgClose = document.getElementById('adm-dlg-close');
  const dlgDone = document.getElementById('adm-dlg-done');
  const dlgTitle = document.getElementById('adm-dlg-title');
  const dlgErr = document.getElementById('adm-dlg-err');
  const dlgOk = document.getElementById('adm-dlg-ok');
  const dlgSummary = document.getElementById('adm-dlg-summary');
  const editForm = document.getElementById('adm-edit-account-form');
  const editName = document.getElementById('adm-edit-name');
  const editLevel = document.getElementById('adm-edit-level');
  const editSchool = document.getElementById('adm-edit-school');
  const roleSelect = document.getElementById('adm-role-select');
  const saveBtn = document.getElementById('adm-save-btn');
  const toggleStatusBtn = document.getElementById('adm-toggle-status-btn');
  const selfNote = document.getElementById('adm-self-note');

  const state = {
    query: '',
    role: '',
    status: '',
    page: 1,
    pageSize: 25,
    activeUser: null,
    debounce: null,
    reqId: 0
  };

  function el(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text != null) n.textContent = text;
    return n;
  }

  let globalBannerTimer = null;

  function hideBanner(box) {
    if (!box) return;
    if (box === globalOk || box === globalErr) clearTimeout(globalBannerTimer);
    box.hidden = true;
    box.innerHTML = '';
  }

  function showBanner(box, msg) {
    if (!box) return;
    if (!msg) {
      hideBanner(box);
      return;
    }
    if (box === globalOk || box === globalErr) {
      box.innerHTML = '';
      const span = document.createElement('span');
      span.textContent = msg;
      const closeBtn = document.createElement('button');
      closeBtn.type = 'button';
      closeBtn.className = 'dx-adm-toast-close';
      closeBtn.setAttribute('aria-label', 'Dismiss notification');
      closeBtn.textContent = '×';
      closeBtn.addEventListener('click', () => hideBanner(box));
      box.append(span, closeBtn);
      box.hidden = false;
      clearTimeout(globalBannerTimer);
      if (box === globalOk) {
        globalBannerTimer = setTimeout(() => hideBanner(box), 4000);
      }
      return;
    }
    box.textContent = msg;
    box.hidden = false;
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

  function formatRole(role) {
    if (role === 'admin') return 'Admin';
    if (role === 'content_creator') return 'Creator';
    return 'Learner';
  }

  function formatDate(iso) {
    if (!iso) return '—';
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return '—';
    return d.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' });
  }

  function renderStats(stats) {
    if (!stats) return;
    statTotal.textContent = String(stats.totalUsers);
    statLearners.textContent = String(stats.learnerCount);
    statStaff.textContent = String((stats.adminCount || 0) + (stats.contentCreatorCount || 0));
    statDeactivated.textContent = String(stats.deactivatedCount);
  }

  function renderDirectory(data) {
    if (!data) return;
    state.page = data.page || 1;
    renderStats(data.stats);
    tbody.textContent = '';

    const users = Array.isArray(data.users) ? data.users : [];
    if (users.length === 0) {
      const tr = el('tr');
      const td = el('td', 'dx-adm-empty', 'No user accounts match the current filters.');
      td.colSpan = 5;
      tr.appendChild(td);
      tbody.appendChild(tr);
    } else {
      users.forEach(u => {
        const isSelf = String(u.userId).toLowerCase() === adminUserId;
        const tr = el('tr');

        const tdUser = el('td');
        const cell = el('div', 'dx-adm-user-cell');
        cell.appendChild(el('span', 'dx-adm-user-name', u.displayName + (isSelf ? ' (You)' : '')));
        const sub = [u.email, u.username ? '@' + u.username : ''].filter(Boolean).join(' · ');
        cell.appendChild(el('span', 'dx-adm-user-sub', sub || '—'));
        tdUser.appendChild(cell);

        const tdRole = el('td');
        tdRole.appendChild(el('span', `dx-adm-tag dx-adm-tag--${u.role}`, formatRole(u.role)));

        const tdStatus = el('td');
        tdStatus.appendChild(el('span', `dx-adm-tag ${u.isActive ? 'dx-adm-tag--active' : 'dx-adm-tag--deactivated'}`, u.isActive ? 'Active' : 'Deactivated'));

        const tdDate = el('td', 'dx-num dx-adm-date', formatDate(u.createdAt));

        const tdActions = el('td');
        const actions = el('div', 'dx-adm-row-actions');
        const manageBtn = el('button', 'dx-adm-btn-sm', 'Manage');
        manageBtn.type = 'button';
        manageBtn.addEventListener('click', () => openUserModal(u.userId));
        actions.appendChild(manageBtn);

        if (!isSelf) {
          const quickBtn = el(
            'button',
            `dx-adm-btn-sm ${u.isActive ? 'dx-adm-btn-sm--danger' : 'dx-adm-btn-sm--ok'}`,
            u.isActive ? 'Deactivate' : 'Reactivate');
          quickBtn.type = 'button';
          quickBtn.addEventListener('click', () => quickToggleStatus(u, quickBtn));
          actions.appendChild(quickBtn);
        }
        tdActions.appendChild(actions);

        tr.append(tdUser, tdRole, tdStatus, tdDate, tdActions);
        tbody.appendChild(tr);
      });
    }

    const totalPages = Math.max(1, Math.ceil((data.totalMatching || 0) / (data.pageSize || 25)));
    pagerEl.hidden = (data.totalMatching || 0) <= (data.pageSize || 25);
    pagerInfoEl.textContent = `Page ${data.page} of ${totalPages} (${data.totalMatching} users)`;
    prevBtn.disabled = data.page <= 1;
    nextBtn.disabled = data.page >= totalPages;
  }

  async function loadDirectory() {
    const reqId = ++state.reqId;
    showBanner(globalErr, '');
    const params = new URLSearchParams();
    if (state.query) params.set('q', state.query);
    if (state.role) params.set('role', state.role);
    if (state.status) params.set('status', state.status);
    params.set('page', String(state.page));
    params.set('pageSize', String(state.pageSize));

    const res = await window.dx.api('GET', `/api/admin/users?${params.toString()}`);
    if (reqId !== state.reqId) return;
    if (!res.ok || !res.data) {
      showBanner(globalErr, extractError(res, 'Failed to load user directory.'));
      return;
    }
    renderDirectory(res.data);
  }

  async function quickToggleStatus(user, btn) {
    const nextActive = !user.isActive;
    const verb = nextActive ? 'reactivate' : 'deactivate';
    if (!window.confirm(`${nextActive ? 'Reactivate' : 'Deactivate'} ${user.displayName}?`)) return;

    showBanner(globalErr, '');
    showBanner(globalOk, '');
    btn.disabled = true;
    const res = await window.dx.api('PATCH', `/api/admin/users/${encodeURIComponent(user.userId)}/status`, {
      isActive: nextActive,
      reason: null
    });
    btn.disabled = false;

    if (!res.ok) {
      showBanner(globalErr, extractError(res, `Unable to ${verb} account.`));
      return;
    }
    showBanner(globalOk, (res.data && res.data.message) || 'Account status updated.');
    await loadDirectory();
  }

  function renderModalUser(u) {
    state.activeUser = u;
    dlgTitle.textContent = u.displayName + (u.isSelf ? ' (You)' : '');
    dlgSummary.textContent = '';

    const top = el('div', 'dx-adm-user-summary-top');
    top.appendChild(el('span', `dx-adm-tag dx-adm-tag--${u.role}`, formatRole(u.role)));
    top.appendChild(el('span', `dx-adm-tag ${u.isActive ? 'dx-adm-tag--active' : 'dx-adm-tag--deactivated'}`, u.isActive ? 'Active' : 'Deactivated'));
    top.appendChild(el('span', 'dx-adm-user-sub', `Joined ${formatDate(u.createdAt)}`));
    dlgSummary.appendChild(top);

    const contact = [u.email, u.username ? '@' + u.username : ''].filter(Boolean).join(' · ');
    if (contact) dlgSummary.appendChild(el('div', 'dx-adm-user-sub', contact));

    if (u.role === 'learner') {
      const progress = `${u.completedEnrollments} completed · ${u.activeEnrollments} active · ${u.totalSubmissions} submissions · ${u.earnedXp} XP`;
      dlgSummary.appendChild(el('div', 'dx-adm-user-sub', progress));
    }

    editName.value = u.displayName || '';
    editLevel.value = u.experienceLevel || 'student';
    editSchool.value = u.schoolOrOrganization || '';

    roleSelect.value = u.role || 'learner';
    roleSelect.disabled = u.isSelf;
    toggleStatusBtn.disabled = u.isSelf;
    selfNote.hidden = !u.isSelf;

    toggleStatusBtn.className = u.isActive ? 'dx-adm-btn-sm dx-adm-btn-sm--danger' : 'dx-adm-btn-sm dx-adm-btn-sm--ok';
    toggleStatusBtn.textContent = u.isActive ? 'Deactivate' : 'Reactivate';
  }

  async function openUserModal(userId) {
    showBanner(dlgErr, '');
    showBanner(dlgOk, '');
    const res = await window.dx.api('GET', `/api/admin/users/${encodeURIComponent(userId)}`);
    if (!res.ok || !res.data || !res.data.user) {
      showBanner(globalErr, extractError(res, 'Failed to load account details.'));
      return;
    }
    renderModalUser(res.data.user);
    if (!dialog.open) dialog.showModal();
  }

  editForm.addEventListener('submit', async e => {
    e.preventDefault();
    if (!state.activeUser) return;
    showBanner(dlgErr, '');
    showBanner(dlgOk, '');

    const u = state.activeUser;
    const roleChanged = !u.isSelf && roleSelect.value !== u.role;
    if (roleChanged && !window.confirm(`Change ${u.displayName}'s role to ${formatRole(roleSelect.value)}?`)) {
      return;
    }

    saveBtn.disabled = true;

    const accRes = await window.dx.api('PATCH', `/api/admin/users/${encodeURIComponent(u.userId)}`, {
      displayName: editName.value,
      experienceLevel: editLevel.value,
      schoolOrOrganization: editSchool.value || null
    });

    if (!accRes.ok || !accRes.data) {
      saveBtn.disabled = false;
      showBanner(dlgErr, extractError(accRes, 'Failed to update account details.'));
      return;
    }

    let latestUser = accRes.data.user;

    if (roleChanged) {
      const roleRes = await window.dx.api('PATCH', `/api/admin/users/${encodeURIComponent(u.userId)}/role`, {
        role: roleSelect.value
      });
      if (!roleRes.ok || !roleRes.data) {
        saveBtn.disabled = false;
        renderModalUser(latestUser);
        showBanner(dlgErr, extractError(roleRes, 'Account details saved, but role update failed.'));
        await loadDirectory();
        return;
      }
      latestUser = roleRes.data.user;
    }

    saveBtn.disabled = false;
    renderModalUser(latestUser);
    showBanner(dlgOk, 'Changes saved.');
    await loadDirectory();
  });

  toggleStatusBtn.addEventListener('click', async () => {
    if (!state.activeUser || state.activeUser.isSelf) return;
    const nextActive = !state.activeUser.isActive;
    if (!window.confirm(`${nextActive ? 'Reactivate' : 'Deactivate'} ${state.activeUser.displayName}?`)) return;

    showBanner(dlgErr, '');
    showBanner(dlgOk, '');
    toggleStatusBtn.disabled = true;

    const res = await window.dx.api('PATCH', `/api/admin/users/${encodeURIComponent(state.activeUser.userId)}/status`, {
      isActive: nextActive,
      reason: null
    });
    toggleStatusBtn.disabled = false;

    if (!res.ok || !res.data) {
      showBanner(dlgErr, extractError(res, 'Failed to update account status.'));
      return;
    }
    renderModalUser(res.data.user);
    showBanner(dlgOk, res.data.message || 'Status updated.');
    await loadDirectory();
  });

  searchInput.addEventListener('input', () => {
    clearTimeout(state.debounce);
    state.debounce = setTimeout(() => {
      state.query = searchInput.value.trim();
      state.page = 1;
      void loadDirectory();
    }, 200);
  });

  roleButtons.forEach(btn => {
    btn.addEventListener('click', () => {
      state.role = btn.dataset.roleFilter || '';
      state.page = 1;
      roleButtons.forEach(b => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
      void loadDirectory();
    });
  });

  statusSelect.addEventListener('change', () => {
    state.status = statusSelect.value;
    state.page = 1;
    void loadDirectory();
  });

  prevBtn.addEventListener('click', () => {
    if (state.page > 1) { state.page--; void loadDirectory(); }
  });
  nextBtn.addEventListener('click', () => {
    state.page++; void loadDirectory();
  });

  [dlgClose, dlgDone].forEach(b => b.addEventListener('click', () => dialog.close()));
  dialog.addEventListener('click', e => { if (e.target === dialog) dialog.close(); });

  renderDirectory(bootstrap.directory);
})();
