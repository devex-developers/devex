// Swap the homepage calls to action when the visitor is already signed in.
(async function () {
  try {
    const res = await fetch('/api/auth/session', { credentials: 'same-origin' });
    if (!res.ok) return;
    document.querySelectorAll('[data-cta-guest]').forEach(e => { e.hidden = true; });
    document.querySelectorAll('[data-cta-user]').forEach(e => { e.hidden = false; });
  } catch { /* stay on the guest view */ }
})();