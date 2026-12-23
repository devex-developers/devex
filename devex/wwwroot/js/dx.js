// Shared helpers for DevEx UI pages. Talks to the existing /api/* controllers.
(function () {
  function getCsrfToken() {
    return document.querySelector('meta[name="csrf-token"]')?.getAttribute('content') || '';
  }

  async function api(method, url, body) {
    const headers = { 'Content-Type': 'application/json' };
    const upperMethod = String(method || 'GET').toUpperCase();
    if (upperMethod !== 'GET' && upperMethod !== 'HEAD') {
      const token = getCsrfToken();
      if (token) headers['RequestVerificationToken'] = token;
    }

    const res = await fetch(url, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      credentials: 'same-origin'
    });
    let data = null;
    try { data = await res.json(); } catch { /* empty body */ }
    return { ok: res.ok, status: res.status, data };
  }

  function clearErrors(form) {
    form.querySelectorAll('[data-error-for]').forEach(e => { e.textContent = ''; });
    form.querySelectorAll('[aria-invalid]').forEach(i => i.removeAttribute('aria-invalid'));
    const err = form.querySelector('[data-form-error]'); if (err) err.textContent = '';
    const ok = form.querySelector('[data-form-ok]'); if (ok) ok.textContent = '';
  }

  // Maps { error, details: { fields: { name: [msgs] } } } onto the form.
  function showErrors(form, res) {
    const fields = (res.data && res.data.details && res.data.details.fields) || {};
    const unmatched = [];
    Object.entries(fields).forEach(([name, msgs]) => {
      const slot = form.querySelector('[data-error-for="' + name + '"]');
      if (slot) {
        slot.textContent = msgs.join(' ');
        const pascalName = name ? name.charAt(0).toUpperCase() + name.slice(1) : '';
        const input = form.querySelector('[name="' + name + '"]')
          || (pascalName ? form.querySelector('[name="Form.' + pascalName + '"]') : null)
          || (slot.parentElement ? slot.parentElement.querySelector('input, select, textarea') : null);
        if (input) input.setAttribute('aria-invalid', 'true');
      } else {
        unmatched.push(...msgs);
      }
    });
    const box = form.querySelector('[data-form-error]');
    if (box) {
      box.textContent = unmatched.length
        ? unmatched.join(' ')
        : (Object.keys(fields).length ? 'Please fix the highlighted fields.'
          : ((res.data && res.data.error) || 'Something went wrong. Please try again.'));
    }
  }

  function setBusy(btn, busy, busyLabel) {
    if (!btn) return;
    if (busy) { btn.dataset.label = btn.textContent; btn.textContent = busyLabel; btn.disabled = true; }
    else { btn.textContent = btn.dataset.label || btn.textContent; btn.disabled = false; }
  }

  // Only allow same-site relative paths after login.
  function safeReturnUrl() {
    const r = new URLSearchParams(location.search).get('returnUrl');
    return r && r.startsWith('/') && !r.startsWith('//') ? r : '/dashboard';
  }

  function bindPasswordToggles(root) {
    (root || document).querySelectorAll('[data-toggle-password]').forEach(btn => {
      btn.addEventListener('click', () => {
        const input = document.getElementById(btn.dataset.togglePassword);
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        btn.textContent = show ? 'Hide' : 'Show';
        btn.setAttribute('aria-pressed', String(show));
      });
    });
  }

  function bindLogout() {
    document.querySelectorAll('[data-logout]').forEach(btn => {
      btn.addEventListener('click', async () => {
        await api('POST', '/api/auth/logout');
        location.assign('/auth/sign-in');
      });
    });
  }

  let setSideCollapsedImpl = () => { };

  function bindSidebar() {
    const shell = document.getElementById('dx-app-shell');
    const toggle = document.getElementById('dx-side-toggle');
    if (!shell || !toggle) return;

    const isWorkspace = shell.classList.contains('dx-app--workspace');
    const key = isWorkspace ? 'devex:ui:wsSideCollapsed' : 'devex:ui:sideCollapsed';
    const apply = collapsed => {
      shell.classList.toggle('is-side-collapsed', collapsed);
      toggle.setAttribute('aria-expanded', String(!collapsed));
      toggle.title = collapsed ? 'Expand sidebar (Ctrl/Cmd + B)' : 'Collapse sidebar (Ctrl/Cmd + B)';
      try { localStorage.setItem(key, collapsed ? '1' : '0'); } catch { /* ignore */ }
      // Let carousels/editors recalculate layout after sidebar width transition
      setTimeout(() => window.dispatchEvent(new Event('resize')), 240);
    };

    setSideCollapsedImpl = apply;

    try {
      const saved = localStorage.getItem(key);
      // Workspace defaults to minimized icon-rail; other pages default to expanded.
      const initialCollapsed = saved !== null ? saved === '1' : isWorkspace;
      shell.classList.toggle('is-side-collapsed', initialCollapsed);
      toggle.setAttribute('aria-expanded', String(!initialCollapsed));
      toggle.title = initialCollapsed ? 'Expand sidebar (Ctrl/Cmd + B)' : 'Collapse sidebar (Ctrl/Cmd + B)';
    } catch { /* ignore */ }

    if (shell.classList.contains('is-side-init')) {
      requestAnimationFrame(() => requestAnimationFrame(() => shell.classList.remove('is-side-init')));
    }

    toggle.addEventListener('click', () => apply(!shell.classList.contains('is-side-collapsed')));

    document.addEventListener('keydown', e => {
      if (!(e.ctrlKey || e.metaKey) || e.key.toLowerCase() !== 'b') return;
      const t = e.target;
      if (t instanceof Element && t.closest('input, textarea, select, [contenteditable="true"]')) return;
      e.preventDefault();
      apply(!shell.classList.contains('is-side-collapsed'));
    });
  }

  function setNavUnreadCount(count) {
    const badge = document.getElementById('dx-nav-unread-badge');
    if (!badge) return;
    const numeric = Math.max(0, Number(count) || 0);
    badge.dataset.hydrated = '1';
    badge.dataset.count = String(numeric);
    badge.textContent = numeric > 99 ? '99+' : String(numeric);
    badge.hidden = numeric <= 0;
  }

  async function refreshNavUnreadCount() {
    const badge = document.getElementById('dx-nav-unread-badge');
    if (!badge) return;
    try {
      const res = await api('GET', '/api/team-feed/unread-count');
      if (res.ok && res.data && typeof res.data.unreadCount === 'number') {
        setNavUnreadCount(res.data.unreadCount);
      }
    } catch { /* none happens */ }
  }

  function incrementNavUnreadCount(delta) {
    const badge = document.getElementById('dx-nav-unread-badge');
    if (!badge) return;
    const step = Number(delta) || 0;
    if (step <= 0) return;
    if (badge.dataset.hydrated === '1') {
      const current = Number(badge.dataset.count) || 0;
      setNavUnreadCount(current + step);
    } else {
      void refreshNavUnreadCount();
    }
  }

  async function hydrateNavUnreadBadge() {
    const badge = document.getElementById('dx-nav-unread-badge');
    if (!badge || badge.dataset.hydrated === '1') return;
    try {
      const res = await api('GET', '/api/team-feed/unread-count');
      if (res.ok && res.data && typeof res.data.unreadCount === 'number') {
        if (badge.dataset.hydrated !== '1') {
          setNavUnreadCount(res.data.unreadCount);
        }
      }
    } catch { /* none happens */ }
  }

  window.dx = {
    api,
    getCsrfToken,
    clearErrors,
    showErrors,
    setBusy,
    safeReturnUrl,
    bindPasswordToggles,
    bindLogout,
    setNavUnreadCount,
    incrementNavUnreadCount,
    refreshNavUnreadCount,
    setSideCollapsed: collapsed => setSideCollapsedImpl(collapsed)
  };
  document.addEventListener('DOMContentLoaded', () => { bindPasswordToggles(); bindLogout(); bindSidebar(); void hydrateNavUnreadBadge(); });
})();
