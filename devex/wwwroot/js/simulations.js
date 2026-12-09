(function () {
  const form = document.getElementById('catalog-filters');
  if (!form) return;

  const searchInput = document.getElementById('catalog-search');
  const difficultyInput = document.getElementById('catalog-difficulty');
  const difficultyTabs = Array.from(document.querySelectorAll('[data-difficulty-tab]'));
  const skillsWrap = document.getElementById('catalog-skills');
  const skillsBtn = document.getElementById('catalog-skills-btn');
  const skillsLabel = document.getElementById('catalog-skills-label');
  const skillsMenu = document.getElementById('catalog-skills-menu');
  const skillsResetBtn = document.getElementById('catalog-skills-reset');
  const skillCheckboxes = Array.from(document.querySelectorAll('#catalog-skills-menu input[type="checkbox"]'));
  const clearBtn = document.getElementById('catalog-clear');
  const emptyResetBtn = document.getElementById('catalog-empty-reset');
  const countEl = document.getElementById('catalog-count');
  const activeCountEl = document.getElementById('catalog-active-count');
  const heroRandomBtn = document.getElementById('hero-random-quest');
  const heroActiveToggle = document.getElementById('hero-active-toggle');
  const heroActiveNum = document.getElementById('hero-active-num');
  const hudShowAllBtn = document.getElementById('hud-show-all');
  const hudXpFill = document.getElementById('hud-xp-fill');
  const hudXpLabel = document.getElementById('hud-xp-label');
  const hudPlayerLvl = document.getElementById('hud-player-lvl');
  const hudAvatarLvl = document.getElementById('hud-avatar-lvl');
  const xpEl = document.getElementById('catalog-xp');
  const errorEl = document.getElementById('catalog-error');
  const gridEl = document.getElementById('catalog-grid');
  const emptyEl = document.getElementById('catalog-empty');
  const carouselHead = document.querySelector('.dx-carousel-head');
  const carouselViewport = document.getElementById('carousel-viewport');
  const carouselRange = document.getElementById('carousel-range');
  const carouselHint = document.getElementById('carousel-hint');
  const carouselPage = document.getElementById('carousel-page');

  const dialog = document.getElementById('brief-dialog');
  const briefTitle = document.getElementById('brief-title');
  const briefSubtitle = document.getElementById('brief-subtitle');
  const briefBadges = document.getElementById('brief-badges');
  const briefBody = document.getElementById('brief-body');
  const briefReward = document.getElementById('brief-reward');
  const briefAcceptBtn = document.getElementById('brief-accept-btn');
  const briefClose = document.getElementById('brief-close');
  const toastEl = document.getElementById('quest-toast');
  const toastTitle = document.getElementById('quest-toast-title');
  const toastMsg = document.getElementById('quest-toast-msg');
  const carouselNav = document.getElementById('carousel-nav');
  const carouselPrev = document.getElementById('carousel-prev');
  const carouselNext = document.getElementById('carousel-next');
  const carouselDots = document.getElementById('carousel-dots');

  const PINNED_KEY = 'devex_pinned_quests_v1';
  let debounceTimer = null;
  let toastTimer = null;
  let activeRequestId = 0;
  let currentModalCode = null;
  let activeOnlyFilter = false;

  function getPinnedSet() {
    try {
      const raw = localStorage.getItem(PINNED_KEY);
      return new Set(raw ? JSON.parse(raw) : []);
    } catch {
      return new Set();
    }
  }

  function savePinnedSet(set) {
    try {
      localStorage.setItem(PINNED_KEY, JSON.stringify(Array.from(set)));
    } catch { /* ignore storage errors */ }
  }

  function syncPinnedBadges() {
    const pinned = getPinnedSet();
    let pinnedXp = 0;
    document.querySelectorAll('.dx-scenario-card').forEach(card => {
      const code = card.dataset.code;
      const isPinned = pinned.has(code);
      if (isPinned) {
        pinnedXp += parseInt(card.dataset.xp || '0', 10) || 0;
      }
      card.classList.toggle('is-pinned', isPinned);
      const badge = card.querySelector('[data-pinned-badge]');
      if (badge) badge.hidden = !isPinned;
      const cta = card.querySelector('[data-view-brief]');
      if (cta && cta.firstChild && cta.firstChild.nodeType === Node.TEXT_NODE) {
        cta.firstChild.nodeValue = isPinned ? 'Active · Brief ' : 'Accept quest ';
      }
    });

    if (activeCountEl) activeCountEl.textContent = `★ ${pinned.size} Active`;
    if (heroActiveNum) heroActiveNum.textContent = String(pinned.size);
    const level = 1 + Math.floor(pinnedXp / 500);
    const levelProgress = pinnedXp === 0 ? 12 : Math.max(12, Math.round(((pinnedXp % 500) / 500) * 100) || 100);
    if (hudXpFill) hudXpFill.style.width = `${levelProgress}%`;
    if (hudXpLabel) hudXpLabel.textContent = `${pinnedXp} XP`;
    if (hudPlayerLvl) hudPlayerLvl.textContent = `LVL ${level}`;
    if (hudAvatarLvl) hudAvatarLvl.textContent = String(level);

    applyActiveOnlyFilter();
  }

  function applyActiveOnlyFilter() {
    const pinned = getPinnedSet();
    const cards = Array.from(gridEl.querySelectorAll('.dx-scenario-card'));
    let visibleCount = 0;
    cards.forEach(card => {
      const show = !activeOnlyFilter || pinned.has(card.dataset.code);
      card.hidden = !show;
      if (show) visibleCount++;
    });

    if (heroActiveToggle) heroActiveToggle.setAttribute('aria-pressed', String(activeOnlyFilter));
    if (activeCountEl) activeCountEl.setAttribute('aria-pressed', String(activeOnlyFilter));
    if (emptyEl) emptyEl.hidden = visibleCount > 0;
    gridEl.scrollTo({ left: 0, behavior: 'auto' });
    updateCarouselControls();
    updateClearVisibility();
  }

  function showQuestToast(title, msg) {
    if (!toastEl) return;
    if (toastTitle) toastTitle.textContent = title;
    if (toastMsg) toastMsg.textContent = msg;
    toastEl.hidden = false;
    toastEl.classList.remove('is-show');
    void toastEl.offsetWidth;
    toastEl.classList.add('is-show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => {
      toastEl.classList.remove('is-show');
      toastEl.hidden = true;
    }, 3200);
  }

  function el(tag, className, text) {
    const node = document.createElement(tag);
    if (className) node.className = className;
    if (text !== undefined && text !== null) node.textContent = text;
    return node;
  }

  function formatDifficulty(level) {
    if (level === 'intermediate') return 'Intermediate';
    if (level === 'advanced') return 'Advanced';
    return 'Beginner';
  }

  function difficultyPips(level) {
    if (level === 'intermediate') return 2;
    if (level === 'advanced') return 3;
    return 1;
  }

  function createDifficultyBadge(level) {
    const badge = el('span', `dx-badge dx-badge--${level}`);
    const pips = el('span', 'dx-pips');
    pips.setAttribute('aria-hidden', 'true');
    const filled = difficultyPips(level);
    for (let i = 1; i <= 3; i++) {
      pips.appendChild(el('i', i <= filled ? 'on' : ''));
    }
    badge.appendChild(pips);
    badge.appendChild(document.createTextNode(formatDifficulty(level)));
    return badge;
  }

  function setDifficulty(value) {
    difficultyInput.value = value;
    difficultyTabs.forEach(tab => {
      const active = tab.dataset.difficultyTab === value;
      tab.classList.toggle('is-active', active);
      tab.setAttribute('aria-pressed', String(active));
    });
  }

  function getSelectedSkills() {
    return skillCheckboxes.filter(cb => cb.checked).map(cb => cb.value);
  }

  function updateSkillsUi() {
    const selected = getSelectedSkills();
    if (skillsLabel) {
      if (selected.length === 0) skillsLabel.textContent = 'All skills';
      else if (selected.length === 1) skillsLabel.textContent = selected[0];
      else skillsLabel.textContent = `${selected.length} skills`;
    }
    if (skillsBtn) skillsBtn.classList.toggle('is-filtered', selected.length > 0);
    if (skillsResetBtn) skillsResetBtn.hidden = selected.length === 0;
  }

  function updateClearVisibility() {
    const hasFilter = Boolean(activeOnlyFilter || searchInput.value.trim() || difficultyInput.value || getSelectedSkills().length > 0);
    if (clearBtn) clearBtn.hidden = !hasFilter;
  }

  function syncUrlParams() {
    const params = new URLSearchParams();
    if (searchInput.value.trim()) params.set('q', searchInput.value.trim());
    if (difficultyInput.value) params.set('difficulty', difficultyInput.value);
    getSelectedSkills().forEach(sk => params.append('skill', sk));
    const qs = params.toString();
    history.replaceState(null, '', qs ? `/simulations?${qs}` : '/simulations');
  }

  function buildScenarioCard(s, index) {
    const article = el('article', `dx-scenario-card dx-scenario-card--${s.difficultyLevel}`);
    article.dataset.code = s.code;
    article.dataset.xp = String(s.xpReward || 0);
    article.style.setProperty('--card-i', String(index));

    const pips = difficultyPips(s.difficultyLevel);
    const tier = pips === 2 ? 'II' : (pips === 3 ? 'III' : 'I');
    const rail = el('div', 'dx-quest-rail');
    rail.setAttribute('aria-hidden', 'true');
    rail.appendChild(el('span', 'dx-quest-box', '✦'.repeat(pips)));
    rail.appendChild(el('span', 'dx-rail-tier', `TIER ${tier}`));
    article.appendChild(rail);

    const content = el('div', 'dx-quest-content');

    const top = el('div', 'dx-card-top');
    const badges = el('div', 'dx-card-badges');
    badges.appendChild(createDifficultyBadge(s.difficultyLevel));
    badges.appendChild(el('span', 'dx-time-pill', `⏱ ${s.estimatedMinutes} min`));
    const pinnedBadge = el('span', 'dx-pinned-badge', '★ Active');
    pinnedBadge.dataset.pinnedBadge = s.code;
    pinnedBadge.hidden = !getPinnedSet().has(s.code);
    badges.appendChild(pinnedBadge);
    top.appendChild(badges);
    top.appendChild(el('span', 'dx-xp-pill', `★ +${s.xpReward} XP`));
    content.appendChild(top);

    const head = el('div', 'dx-card-head');
    head.appendChild(el('h2', 'dx-card-title', s.title));
    head.appendChild(el('p', 'dx-role-track', s.roleTrack));
    if (s.overview) {
      head.appendChild(el('p', 'dx-scenario-overview', s.overview));
    }
    content.appendChild(head);

    const strip = el('div', 'dx-context-strip');

    const cRow = el('div', 'dx-context-row');
    cRow.appendChild(el('span', 'dx-context-k', '🏢 Company'));
    const cVal = el('span', 'dx-context-v');
    cVal.appendChild(el('strong', null, s.companyContext.name));
    cVal.appendChild(el('span', 'dx-dot', '·'));
    cVal.appendChild(el('span', null, s.companyContext.industry));
    cRow.appendChild(cVal);
    strip.appendChild(cRow);

    const tRow = el('div', 'dx-context-row');
    tRow.appendChild(el('span', 'dx-context-k', '🛡️ Squad'));
    const tVal = el('span', 'dx-context-v');
    tVal.appendChild(el('strong', null, s.teamContext.squadName));
    tVal.appendChild(el('span', 'dx-dot', '·'));
    tVal.appendChild(el('span', 'dx-mono dx-ticket-pill', s.teamContext.ticketId));
    tRow.appendChild(tVal);
    strip.appendChild(tRow);

    content.appendChild(strip);

    const chips = el('div', 'dx-chips dx-chips--compact');
    const selectedSet = new Set(getSelectedSkills().map(sk => sk.toLowerCase()));
    (s.requiredSkills || []).forEach(skill => {
      const isSelected = selectedSet.has(skill.toLowerCase());
      const chip = el('button', `dx-tag${isSelected ? ' is-active' : ''}`, skill);
      chip.type = 'button';
      chip.dataset.filterSkill = skill;
      chip.title = `Toggle ${skill}`;
      chips.appendChild(chip);
    });
    content.appendChild(chips);

    const foot = el('div', 'dx-card-foot');
    foot.appendChild(el('span', 'dx-source-pill', s.sourceType === 'community' ? 'Community' : 'Built-in'));
    const viewBtn = el('button', 'dx-btn dx-btn--sm dx-btn-mission');
    viewBtn.type = 'button';
    viewBtn.dataset.viewBrief = s.code;
    viewBtn.appendChild(document.createTextNode('Accept quest '));
    const arrow = el('span', 'dx-arrow', '→');
    arrow.setAttribute('aria-hidden', 'true');
    viewBtn.appendChild(arrow);
    foot.appendChild(viewBtn);

    content.appendChild(foot);
    article.appendChild(content);
    return article;
  }

  async function fetchCatalog() {
    const requestId = ++activeRequestId;
    errorEl.textContent = '';
    updateSkillsUi();
    updateClearVisibility();
    syncUrlParams();

    const params = new URLSearchParams();
    if (searchInput.value.trim()) params.set('q', searchInput.value.trim());
    if (difficultyInput.value) params.set('difficulty', difficultyInput.value);
    getSelectedSkills().forEach(sk => params.append('skill', sk));

    const url = params.toString() ? `/api/scenarios?${params.toString()}` : '/api/scenarios';
    gridEl.classList.add('is-loading');
    let res;
    try {
      res = await window.dx.api('GET', url);
    } finally {
      if (requestId === activeRequestId) {
        gridEl.classList.remove('is-loading');
      }
    }
    if (requestId !== activeRequestId) return;

    if (!res.ok || !res.data) {
      errorEl.textContent = (res.data && res.data.error) || 'Failed to load scenarios.';
      return;
    }

    const scenarios = res.data.scenarios || [];
    const totalCount = res.data.totalCount ?? scenarios.length;
    const totalXp = scenarios.reduce((sum, s) => sum + (s.xpReward || 0), 0);

    gridEl.innerHTML = '';
    scenarios.forEach((s, idx) => gridEl.appendChild(buildScenarioCard(s, idx)));
    syncPinnedBadges();
    gridEl.scrollTo({ left: 0, behavior: 'auto' });
    updateCarouselControls();

    countEl.textContent = `${scenarios.length} / ${totalCount}`;
    if (xpEl) xpEl.textContent = `★ +${totalXp} XP Bounty`;
    emptyEl.hidden = scenarios.length > 0;
  }

  function getCarouselStep() {
    const first = gridEl.querySelector('.dx-scenario-card:not([hidden])');
    if (!first) return gridEl.clientWidth;
    const gap = parseFloat(getComputedStyle(gridEl).gap) || 24;
    const perView = window.innerWidth <= 1020 ? 1 : 2;
    return (first.offsetWidth + gap) * perView;
  }

  function updateCarouselControls() {
    if (!carouselNav || !carouselDots || !carouselPrev || !carouselNext) return;
    const cards = gridEl.querySelectorAll('.dx-scenario-card:not([hidden])').length;
    const perView = window.innerWidth <= 1020 ? 1 : 2;
    const pages = Math.max(1, Math.ceil(cards / perView));

    if (carouselHead) carouselHead.hidden = cards === 0;
    if (carouselHint) carouselHint.hidden = cards <= perView;

    const maxScroll = Math.max(0, gridEl.scrollWidth - gridEl.clientWidth);
    const hasPrev = gridEl.scrollLeft > 4;
    const hasNext = gridEl.scrollLeft < maxScroll - 4;
    if (carouselViewport) {
      carouselViewport.classList.toggle('has-prev', hasPrev);
      carouselViewport.classList.toggle('has-next', hasNext);
    }

    const step = getCarouselStep();
    const activePage = step > 0 ? Math.min(pages - 1, Math.round(gridEl.scrollLeft / step)) : 0;

    if (carouselRange) {
      if (cards === 0) {
        carouselRange.textContent = '';
      } else {
        const start = activePage * perView + 1;
        const end = Math.min(cards, start + perView - 1);
        carouselRange.textContent = start === end
          ? `Showing ${start} of ${cards}`
          : `Showing ${start}–${end} of ${cards}`;
      }
    }

    carouselNav.hidden = cards <= perView;
    if (carouselNav.hidden) return;

    carouselPrev.disabled = !hasPrev;
    carouselNext.disabled = !hasNext;
    if (carouselPage) carouselPage.textContent = `${activePage + 1} / ${pages}`;

    if (carouselDots.childElementCount !== pages) {
      carouselDots.innerHTML = '';
      for (let i = 0; i < pages; i++) {
        const dot = el('button', 'dx-carousel-dot');
        dot.type = 'button';
        dot.setAttribute('role', 'tab');
        dot.setAttribute('aria-label', `Page ${i + 1}`);
        dot.addEventListener('click', () => {
          gridEl.scrollTo({ left: i * getCarouselStep(), behavior: 'smooth' });
        });
        carouselDots.appendChild(dot);
      }
    }

    Array.from(carouselDots.children).forEach((dot, i) => {
      const isCurrent = i === activePage;
      dot.classList.toggle('is-active', isCurrent);
      dot.setAttribute('aria-selected', String(isCurrent));
      dot.setAttribute('tabindex', isCurrent ? '0' : '-1');
    });
  }

  function resetFilters() {
    activeOnlyFilter = false;
    searchInput.value = '';
    setDifficulty('');
    skillCheckboxes.forEach(cb => { cb.checked = false; });
    fetchCatalog();
  }

  function updateAcceptButton() {
    if (!briefAcceptBtn || !currentModalCode) return;
    const isPinned = getPinnedSet().has(currentModalCode);
    briefAcceptBtn.textContent = isPinned ? '★ Active Quest (Unpin)' : 'Accept & Pin Quest →';
    briefAcceptBtn.classList.toggle('is-pinned', isPinned);
  }

  async function openBrief(code) {
    if (!dialog) return;
    currentModalCode = code;
    briefBadges.innerHTML = '';
    briefTitle.textContent = 'Loading quest...';
    briefSubtitle.textContent = '';
    if (briefReward) briefReward.textContent = '';
    updateAcceptButton();
    briefBody.innerHTML = '<p class="dx-muted">Fetching quest brief...</p>';
    dialog.showModal();

    const res = await window.dx.api('GET', `/api/scenarios/${encodeURIComponent(code)}`);
    if (!res.ok || !res.data || !res.data.scenario) {
      briefTitle.textContent = 'Unable to load quest';
      briefBody.innerHTML = '';
      briefBody.appendChild(el('p', 'dx-form-error', (res.data && res.data.error) || 'Scenario not found.'));
      return;
    }

    const s = res.data.scenario;
    briefBadges.innerHTML = '';
    briefBadges.appendChild(createDifficultyBadge(s.difficultyLevel));
    briefBadges.appendChild(el('span', 'dx-xp-pill', `★ +${s.xpReward} XP`));
    if (s.teamContext && s.teamContext.ticketId) {
      briefBadges.appendChild(el('span', 'dx-mono dx-ticket-pill', s.teamContext.ticketId));
    }

    briefTitle.textContent = s.title;
    briefSubtitle.textContent = `${s.roleTrack} · ⏱ ${s.estimatedMinutes} min`;
    if (briefReward) briefReward.textContent = `Reward: ★ +${s.xpReward} XP`;
    updateAcceptButton();

    briefBody.innerHTML = '';

    const ctxGrid = el('div', 'dx-dialog-ctx-grid');

    const cBox = el('div', 'dx-dialog-ctx');
    const cHead = el('div', 'dx-dialog-ctx-head');
    cHead.appendChild(el('span', 'dx-context-k', 'Company'));
    cHead.appendChild(el('span', 'dx-dialog-ctx-meta', s.companyContext.location));
    cBox.appendChild(cHead);
    cBox.appendChild(el('strong', 'dx-dialog-ctx-title', s.companyContext.name));
    cBox.appendChild(el('span', 'dx-dialog-ctx-sub', s.companyContext.industry));
    cBox.appendChild(el('p', 'dx-dialog-ctx-desc', s.companyContext.summary));
    ctxGrid.appendChild(cBox);

    const tBox = el('div', 'dx-dialog-ctx');
    const tHead = el('div', 'dx-dialog-ctx-head');
    tHead.appendChild(el('span', 'dx-context-k', 'Squad'));
    tHead.appendChild(el('span', 'dx-mono dx-ticket-pill', s.teamContext.ticketId));
    tBox.appendChild(tHead);
    tBox.appendChild(el('strong', 'dx-dialog-ctx-title', s.teamContext.squadName));
    tBox.appendChild(el('span', 'dx-dialog-ctx-sub', `Lead: ${s.teamContext.leadRole}`));
    tBox.appendChild(el('p', 'dx-dialog-ctx-desc', s.teamContext.sprintGoal));
    ctxGrid.appendChild(tBox);

    briefBody.appendChild(ctxGrid);

    const brief = s.projectBrief || {};
    if (brief.overview) {
      const sec = el('div', 'dx-dialog-section');
      sec.appendChild(el('h3', 'dx-dialog-h3', '📜 Quest overview'));
      sec.appendChild(el('p', 'dx-muted', brief.overview));
      briefBody.appendChild(sec);
    }

    if (Array.isArray(brief.functionalRequirements) && brief.functionalRequirements.length > 0) {
      const sec = el('div', 'dx-dialog-section');
      sec.appendChild(el('h3', 'dx-dialog-h3', '⚔️ Quest objectives'));
      const list = el('div', 'dx-req-list');
      brief.functionalRequirements.forEach(req => {
        const item = el('div', 'dx-req-item');
        const head = el('div', 'dx-req-head');
        if (req.id) head.appendChild(el('span', 'dx-mono dx-req-id', req.id));
        head.appendChild(el('strong', null, req.title || 'Objective'));
        item.appendChild(head);
        if (req.description) item.appendChild(el('p', 'dx-muted', req.description));
        if (Array.isArray(req.acceptanceCriteria) && req.acceptanceCriteria.length > 0) {
          const ul = el('ul', 'dx-req-ac dx-quest-checklist');
          req.acceptanceCriteria.forEach(ac => ul.appendChild(el('li', null, ac)));
          item.appendChild(ul);
        }
        list.appendChild(item);
      });
      sec.appendChild(list);
      briefBody.appendChild(sec);
    }

    if (Array.isArray(brief.constraints) && brief.constraints.length > 0) {
      const sec = el('div', 'dx-dialog-section');
      sec.appendChild(el('h3', 'dx-dialog-h3', '🛡️ Constraints'));
      const ul = el('ul', 'dx-req-ac dx-quest-checklist');
      brief.constraints.forEach(c => ul.appendChild(el('li', null, c)));
      sec.appendChild(ul);
      briefBody.appendChild(sec);
    }

    if (Array.isArray(s.starterFiles) && s.starterFiles.length > 0) {
      const sec = el('div', 'dx-dialog-section');
      sec.appendChild(el('h3', 'dx-dialog-h3', '🧰 Starter loadout'));
      const ul = el('div', 'dx-loadout-list');
      s.starterFiles.forEach(f => {
        const row = el('div', 'dx-loadout-item');
        row.appendChild(el('span', 'dx-mono', f.virtualPath || ''));
        if (f.isReadOnly) row.appendChild(el('span', 'dx-loadout-tag', 'Read-only'));
        else if (f.isEntryPoint) row.appendChild(el('span', 'dx-loadout-tag dx-loadout-tag--entry', 'Entry point'));
        ul.appendChild(row);
      });
      sec.appendChild(ul);
      briefBody.appendChild(sec);
    }
  }

  form.addEventListener('submit', e => {
    e.preventDefault();
    fetchCatalog();
  });

  searchInput.addEventListener('input', () => {
    clearTimeout(debounceTimer);
    debounceTimer = setTimeout(fetchCatalog, 220);
  });

  difficultyTabs.forEach(tab => {
    tab.addEventListener('click', () => {
      setDifficulty(tab.dataset.difficultyTab);
      fetchCatalog();
    });
  });

  function setSkillsMenuOpen(open) {
    if (!skillsMenu || !skillsBtn) return;
    skillsMenu.hidden = !open;
    skillsBtn.setAttribute('aria-expanded', String(open));
  }

  if (skillsBtn && skillsMenu) {
    skillsBtn.addEventListener('click', () => setSkillsMenuOpen(skillsMenu.hidden));
    document.addEventListener('click', e => {
      if (skillsWrap && !skillsWrap.contains(e.target)) setSkillsMenuOpen(false);
    });
    document.addEventListener('keydown', e => {
      if (e.key === 'Escape' && !skillsMenu.hidden) setSkillsMenuOpen(false);
    });
  }

  skillCheckboxes.forEach(cb => cb.addEventListener('change', fetchCatalog));
  if (skillsResetBtn) {
    skillsResetBtn.addEventListener('click', () => {
      skillCheckboxes.forEach(cb => { cb.checked = false; });
      fetchCatalog();
    });
  }

  if (clearBtn) clearBtn.addEventListener('click', resetFilters);
  if (emptyResetBtn) emptyResetBtn.addEventListener('click', resetFilters);

  function toggleActiveFilter() {
    activeOnlyFilter = !activeOnlyFilter;
    applyActiveOnlyFilter();
  }

  if (heroActiveToggle) heroActiveToggle.addEventListener('click', toggleActiveFilter);
  if (activeCountEl) activeCountEl.addEventListener('click', toggleActiveFilter);
  if (hudShowAllBtn) {
    hudShowAllBtn.addEventListener('click', () => {
      if (activeOnlyFilter) {
        activeOnlyFilter = false;
        applyActiveOnlyFilter();
      } else {
        resetFilters();
      }
    });
  }

  if (heroRandomBtn) {
    heroRandomBtn.addEventListener('click', () => {
      const visibleCards = Array.from(gridEl.querySelectorAll('.dx-scenario-card:not([hidden])'));
      const pool = visibleCards.length > 0 ? visibleCards : Array.from(gridEl.querySelectorAll('.dx-scenario-card'));
      if (pool.length === 0) return;
      const pick = pool[Math.floor(Math.random() * pool.length)];
      if (pick && pick.dataset.code) {
        openBrief(pick.dataset.code);
      }
    });
  }

  gridEl.addEventListener('click', e => {
    const skillBtn = e.target.closest('[data-filter-skill]');
    if (skillBtn) {
      const skill = skillBtn.dataset.filterSkill.toLowerCase();
      const match = skillCheckboxes.find(cb => cb.value.toLowerCase() === skill);
      if (match) {
        match.checked = !match.checked;
        fetchCatalog();
      }
      return;
    }

    const briefBtn = e.target.closest('[data-view-brief]');
    if (briefBtn) {
      openBrief(briefBtn.dataset.viewBrief);
    }
  });

  if (briefAcceptBtn) {
    briefAcceptBtn.addEventListener('click', () => {
      if (!currentModalCode) return;
      const pinned = getPinnedSet();
      const willPin = !pinned.has(currentModalCode);
      if (willPin) pinned.add(currentModalCode);
      else pinned.delete(currentModalCode);
      savePinnedSet(pinned);
      syncPinnedBadges();
      updateAcceptButton();
      if (willPin) {
        showQuestToast('Quest Accepted!', `${briefTitle.textContent} pinned to your active quests.`);
      } else {
        showQuestToast('Quest Unpinned', `${briefTitle.textContent} removed from active quests.`);
      }
    });
  }

  if (briefClose && dialog) {
    briefClose.addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', e => {
      if (e.target === dialog) dialog.close();
    });
  }

  if (carouselPrev) {
    carouselPrev.addEventListener('click', () => {
      gridEl.scrollBy({ left: -getCarouselStep(), behavior: 'smooth' });
    });
  }

  if (carouselNext) {
    carouselNext.addEventListener('click', () => {
      gridEl.scrollBy({ left: getCarouselStep(), behavior: 'smooth' });
    });
  }

  document.addEventListener('keydown', e => {
    if (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft') return;
    if (e.metaKey || e.ctrlKey || e.altKey) return;
    if (dialog && dialog.open) return;
    if (skillsMenu && !skillsMenu.hidden) return;
    if (carouselNav && carouselNav.hidden) return;
    const target = e.target;
    if (target instanceof Element) {
      if (target.closest('input, textarea, select, [contenteditable="true"]')) return;
      if (carouselDots && carouselDots.contains(target)) return;
    }
    e.preventDefault();
    gridEl.scrollBy({
      left: e.key === 'ArrowRight' ? getCarouselStep() : -getCarouselStep(),
      behavior: 'smooth'
    });
  });

  if (carouselDots) {
    carouselDots.addEventListener('keydown', e => {
      const dots = Array.from(carouselDots.children);
      const currentIdx = dots.indexOf(document.activeElement);
      if (currentIdx === -1) return;
      if (e.key === 'ArrowRight' || e.key === 'ArrowLeft') {
        e.preventDefault();
        const nextIdx = e.key === 'ArrowRight'
          ? Math.min(dots.length - 1, currentIdx + 1)
          : Math.max(0, currentIdx - 1);
        dots[nextIdx].focus();
        dots[nextIdx].click();
      }
    });
  }

  let scrollRaf = 0;
  gridEl.addEventListener('scroll', () => {
    if (scrollRaf) cancelAnimationFrame(scrollRaf);
    scrollRaf = requestAnimationFrame(updateCarouselControls);
  });
  window.addEventListener('resize', updateCarouselControls);

  syncPinnedBadges();
  updateCarouselControls();
})();
