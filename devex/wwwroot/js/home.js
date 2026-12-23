// Swap the homepage calls to action when the visitor is already signed in.
(async function () {
  try {
    const res = await fetch('/api/auth/session', { credentials: 'same-origin' });
    if (!res.ok) return;
    let role = 'learner';
    try {
      const data = await res.json();
      if (data && data.profile && data.profile.role) role = data.profile.role;
    } catch { /* ignore */ }
    document.querySelectorAll('[data-cta-guest]').forEach(e => { e.hidden = true; });
    document.querySelectorAll('[data-cta-user]').forEach(e => {
      e.hidden = false;
      if (role === 'admin' || role === 'content_creator') {
        const primary = e.querySelector('a[href="/simulations"]');
        if (primary) {
          primary.href = role === 'admin' ? '/admin' : '/content';
          primary.textContent = role === 'admin' ? 'Open Admin Console' : 'Open Content Studio';
        }
      }
    });
  } catch { /* stay on the guest view */ }
})();

// Smooth-scroll in-page anchor links on the homepage.
(function () {
  const prefersReduced = () =>
    window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  document.addEventListener('click', (event) => {
    const link = event.target.closest('a[href]');
    if (!link) return;

    const href = link.getAttribute('href') || '';
    const isSamePageHash = href.startsWith('#') ||
      (href.startsWith('/#') && (window.location.pathname === '/' || window.location.pathname === ''));
    if (!isSamePageHash) return;

    const hash = href.slice(href.indexOf('#'));
    if (hash.length <= 1) return;

    const target = document.getElementById(hash.slice(1));
    if (!target) return;

    event.preventDefault();
    target.scrollIntoView({
      behavior: prefersReduced() ? 'auto' : 'smooth',
      block: 'start'
    });
    if (window.location.hash !== hash) {
      history.pushState(null, '', hash);
    }
  });
})();