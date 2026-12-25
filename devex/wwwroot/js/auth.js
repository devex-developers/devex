// Sign-in / sign-up (sliding card) and password recovery.
(function () {
  const { api, clearErrors, showErrors, setBusy, safeReturnUrl } = window.dx;

  // ----- sliding card -----
  const card = document.querySelector('[data-auth-card]');
  if (card) {
    const paths = { login: '/auth/sign-in', register: '/auth/sign-up' };
    function setMode(mode, push) {
      card.dataset.mode = mode;
      document.title = (mode === 'login' ? 'Log in' : 'Create account') + ' - DevEx';
      if (push) history.replaceState(null, '', paths[mode] + location.search);
      const pane = card.querySelector(mode === 'login' ? '.dx-pane--login input' : '.dx-pane--reg input');
      if (pane) setTimeout(() => pane.focus({ preventScroll: true }), 700);
    }
    document.querySelectorAll('[data-switch]').forEach(b =>
      b.addEventListener('click', () => setMode(b.dataset.switch, true)));
  }

  // ----- password strength (mirrors the server rules: 8+, lower, upper, number) -----
  const pw = document.getElementById('reg-pw');
  if (pw) {
    const bars = document.querySelectorAll('[data-strength] i');
    const hint = document.querySelector('[data-strength-hint]');
    pw.addEventListener('input', () => {
      const v = pw.value;
      const checks = [v.length >= 8, /[a-z]/.test(v), /[A-Z]/.test(v), /[0-9]/.test(v)];
      const score = checks.filter(Boolean).length;
      bars.forEach((b, i) => b.classList.toggle('on', i < score));
      const missing = [];
      if (!checks[0]) missing.push('8+ characters');
      if (!checks[1]) missing.push('a lowercase letter');
      if (!checks[2]) missing.push('an uppercase letter');
      if (!checks[3]) missing.push('a number');
      hint.textContent = v.length === 0
        ? 'Use 8+ characters with upper and lower case letters and a number.'
        : (missing.length ? 'Still needs ' + missing.join(', ') + '.' : 'Strong password.');
    });
  }

  function onSubmit(id, handler) {
    const form = document.getElementById(id);
    if (!form) return;
    form.addEventListener('submit', async e => {
      e.preventDefault();
      clearErrors(form);
      const btn = form.querySelector('button[type="submit"]');
      await handler(form, btn);
    });
  }

  function postLoginUrl(role) {
    const explicit = new URLSearchParams(location.search).get('returnUrl');
    if (explicit && explicit.startsWith('/') && !explicit.startsWith('//')) return explicit;
    if (role === 'admin') return '/admin';
    if (role === 'content_creator') return '/content';
    return '/dashboard';
  }

  if (new URLSearchParams(location.search).get('deactivated') === '1') {
    const loginErr = document.querySelector('#login-form [data-form-error]');
    if (loginErr) loginErr.textContent = 'This account has been deactivated by an administrator.';
  }

  onSubmit('login-form', async (form, btn) => {
    setBusy(btn, true, 'Logging in…');
    const f = new FormData(form);
    const res = await api('POST', '/api/auth/login', {
      email: f.get('email'), password: f.get('password'), rememberMe: form.rememberMe.checked
    });
    if (res.ok) {
      const role = res.data && res.data.profile ? res.data.profile.role : 'learner';
      location.assign(postLoginUrl(role));
      return;
    }
    setBusy(btn, false);
    showErrors(form, res);
  });

  onSubmit('register-form', async (form, btn) => {
    setBusy(btn, true, 'Creating account…');
    const f = new FormData(form);
    const res = await api('POST', '/api/auth/register', {
      firstName: f.get('firstName'), lastName: f.get('lastName'),
      email: f.get('email'), password: f.get('password'),
      experienceLevel: f.get('experienceLevel')
    });
    if (res.ok) {
      const role = res.data && res.data.profile ? res.data.profile.role : 'learner';
      location.assign(postLoginUrl(role));
      return;
    }
    setBusy(btn, false);
    showErrors(form, res);
  });

  onSubmit('reset-request-form', async (form, btn) => {
    setBusy(btn, true, 'Sending…');
    const res = await api('POST', '/api/auth/password-reset/request', { email: form.email.value });
    setBusy(btn, false);
    if (res.ok) form.querySelector('[data-form-ok]').textContent = (res.data && res.data.message) || 'Check your email for a reset link.';
    else showErrors(form, res);
  });

  onSubmit('reset-confirm-form', async (form, btn) => {
    setBusy(btn, true, 'Updating…');
    const res = await api('POST', '/api/auth/password-reset/confirm',
      { token: form.dataset.token, newPassword: form.newPassword.value });
    setBusy(btn, false);
    if (res.ok) {
      form.querySelector('[data-form-ok]').textContent = 'Password updated. Redirecting to log in…';
      setTimeout(() => location.assign('/auth/sign-in'), 1500);
    } else showErrors(form, res);
  });
})();
