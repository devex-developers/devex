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