// Profile page: PATCH /api/profile, skills chips, reset link.
(function () {
  const { api, clearErrors, showErrors, setBusy } = window.dx;
  const form = document.getElementById('profile-form');
  const chips = document.querySelector('[data-skills]');
  const skillInput = document.getElementById('skill-input');

  function currentSkills() {
    return [...chips.querySelectorAll('[data-skill]')].map(c => c.dataset.skill);
  }

  function addSkill(raw) {
    const name = raw.trim();
    if (!name) return;
    if (currentSkills().some(s => s.toLowerCase() === name.toLowerCase())) return;
    const chip = document.createElement('span');
    chip.className = 'dx-chip';
    chip.dataset.skill = name;
    chip.textContent = name;
    const x = document.createElement('button');
    x.type = 'button'; x.setAttribute('aria-label', 'Remove ' + name); x.innerHTML = '&times;';
    chip.appendChild(x);
    chips.appendChild(chip);
  }

  chips.addEventListener('click', e => {
    const btn = e.target.closest('button');
    if (btn) btn.parentElement.remove();
  });
  document.querySelector('[data-add-skill]').addEventListener('click', () => { addSkill(skillInput.value); skillInput.value = ''; skillInput.focus(); });
  skillInput.addEventListener('keydown', e => {
    if (e.key === 'Enter') { e.preventDefault(); addSkill(skillInput.value); skillInput.value = ''; }
  });

  const orNull = v => { const t = (v || '').trim(); return t === '' ? null : t; };

  form.addEventListener('submit', async e => {
    e.preventDefault();
    clearErrors(form);
    if (skillInput.value.trim()) { addSkill(skillInput.value); skillInput.value = ''; }
    const btn = form.querySelector('button[type="submit"]');
    setBusy(btn, true, 'Saving…');
    const displayNameInput = document.getElementById('p-name');
    const usernameInput = document.getElementById('p-user');
    const bioInput = document.getElementById('p-bio');
    const levelInput = document.getElementById('p-level');
    const schoolInput = document.getElementById('p-school');
    const githubInput = document.getElementById('p-gh');
    const portfolioInput = document.getElementById('p-pf');

    const res = await api('PATCH', '/api/profile', {
      displayName: displayNameInput.value.trim(),
      username: orNull(usernameInput.value),
      bio: orNull(bioInput.value),
      experienceLevel: levelInput.value,
      schoolOrOrganization: orNull(schoolInput.value),
      githubUrl: orNull(githubInput.value),
      portfolioUrl: orNull(portfolioInput.value),
      skills: currentSkills()
    });
    setBusy(btn, false);
    if (res.ok) {
      form.querySelector('[data-form-ok]').textContent = 'Profile saved.';
      const name = document.querySelector('.dx-who-text h2');
      if (name) name.textContent = displayNameInput.value.trim();
    } else showErrors(form, res);
  });

  document.querySelector('[data-reset-form]').addEventListener('click', () => location.reload());

  const resetBtn = document.querySelector('[data-send-reset]');
  if (resetBtn) resetBtn.addEventListener('click', async () => {
    const out = document.querySelector('[data-security-ok]');
    out.textContent = '';
    setBusy(resetBtn, true, 'Sending…');
    const res = await api('POST', '/api/auth/password-reset/request', { email: resetBtn.dataset.sendReset });
    setBusy(resetBtn, false);
    out.textContent = res.ok ? 'Reset link sent. Check your email.' : ((res.data && res.data.error) || 'Could not send the link.');
  });

  const openDeleteBtn = document.querySelector('[data-open-delete]');
  const deleteForm = document.getElementById('delete-account-form');
  const cancelDeleteBtn = document.querySelector('[data-cancel-delete]');
  if (openDeleteBtn && deleteForm) {
    const passwordInput = document.getElementById('delete-password');
    const deleteError = deleteForm.querySelector('[data-delete-error]');
    const confirmDeleteBtn = deleteForm.querySelector('[data-confirm-delete]');

    openDeleteBtn.addEventListener('click', () => {
      openDeleteBtn.hidden = true;
      deleteForm.hidden = false;
      deleteError.textContent = '';
      passwordInput.focus();
    });

    cancelDeleteBtn.addEventListener('click', () => {
      deleteForm.reset();
      deleteError.textContent = '';
      deleteForm.hidden = true;
      openDeleteBtn.hidden = false;
    });

    deleteForm.addEventListener('submit', async e => {
      e.preventDefault();
      deleteError.textContent = '';

      const password = passwordInput.value;
      if (!password) {
        deleteError.textContent = 'Please enter your current password.';
        passwordInput.focus();
        return;
      }

      setBusy(confirmDeleteBtn, true, 'Deleting…');
      const res = await api('DELETE', '/api/profile', { password });
      setBusy(confirmDeleteBtn, false);

      if (res.ok) {
        location.href = '/auth/sign-in';
      } else {
        deleteError.textContent = (res.data && res.data.error) || 'Unable to delete account.';
      }
    });
  }
})();
