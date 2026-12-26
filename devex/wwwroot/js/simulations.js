(function () {
  const form = document.getElementById('catalog-filters');
  if (!form) return;

  const heroEl = document.querySelector('.dx-quest-hero');
  const canEnroll = heroEl ? heroEl.dataset.canEnroll === 'true' : true;

  const previewBanner = document.getElementById('sim-preview-banner');
  const previewCloseBtn = document.getElementById('sim-preview-close');
  if (previewBanner) {
    try {
      if (sessionStorage.getItem('devex:previewBannerDismissed') === '1') {
        previewBanner.hidden = true;
      }
    } catch { /* ignore */ }
    if (previewCloseBtn) {
      previewCloseBtn.addEventListener('click', () => {
        previewBanner.hidden = true;
        try { sessionStorage.setItem('devex:previewBannerDismissed', '1'); } catch { /* ignore */ }
      });
    }
  }

  const searchInput = document.getElementById('catalog-search');
  const difficultyInput = document.getElementById('catalog-difficulty');
  const statusInput = document.getElementById('catalog-status');
  const difficultyTabs = Array.from(document.querySelectorAll('[data-difficulty-tab]'));
  const statusToggleBtns = Array.from(document.querySelectorAll('[data-status-toggle]'));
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
  const pausedCountEl = document.getElementById('catalog-paused-count');
  const heroRandomBtn = document.getElementById('hero-random-quest');
  const heroActiveNum = document.getElementById('hero-active-num');
  const heroPausedNum = document.getElementById('hero-paused-num');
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
  const briefStateBanner = document.getElementById('brief-state-banner');
  const briefBody = document.getElementById('brief-body');
  const briefReward = document.getElementById('brief-reward');
  const briefDropBtn = document.getElementById('brief-drop-btn');
  const briefPauseBtn = document.getElementById('brief-pause-btn');
  const briefBoardBtn = document.getElementById('brief-board-btn');
  const briefWorkspaceBtn = document.getElementById('brief-workspace-btn');
  const briefPrimaryBtn = document.getElementById('brief-primary-btn');
  const briefClose = document.getElementById('brief-close');
  const dropConfirmDialog = document.getElementById('drop-confirm-dialog');
  const dropConfirmName = document.getElementById('drop-confirm-name');
  const dropConfirmCancel = document.getElementById('drop-confirm-cancel');
  const dropConfirmSubmit = document.getElementById('drop-confirm-submit');
  const toastEl = document.getElementById('quest-toast');
  const toastIcon = document.getElementById('quest-toast-icon');
  const toastTitle = document.getElementById('quest-toast-title');
  const toastMsg = document.getElementById('quest-toast-msg');
  const carouselNav = document.getElementById('carousel-nav');
  const carouselPrev = document.getElementById('carousel-prev');
  const carouselNext = document.getElementById('carousel-next');
  const carouselDots = document.getElementById('carousel-dots');

  let debounceTimer = null;
  let toastTimer = null;
  let activeTimerInterval = null;
  let activeRequestId = 0;
  let currentModalScenario = null;
  let mutationInFlight = false;

  function stopActiveTimer() {
    if (activeTimerInterval !== null) {
      clearInterval(activeTimerInterval);
      activeTimerInterval = null;
    }
  }

  function getLiveElapsedSeconds(enrollment) {
    if (!enrollment) return 0;
    const base = Math.max(0, Number(enrollment.elapsedSeconds) || 0);
    if (enrollment.status !== 'active') return base;
    const anchor = Date.parse(enrollment.resumedAt || enrollment.startedAt || '');
    if (Number.isNaN(anchor)) return base;
    const delta = Math.max(0, Math.floor((Date.now() - anchor) / 1000));
    return base + delta;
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

  function formatDuration(seconds) {
    const total = Math.max(0, Math.floor(seconds || 0));
    if (total < 60) return `${total}s`;
    const mins = Math.floor(total / 60);
    const remSec = total % 60;
    if (mins < 60) return remSec > 0 ? `${mins}m ${remSec}s` : `${mins}m`;
    const hrs = Math.floor(mins / 60);
    const remMin = mins % 60;
    return remMin > 0 ? `${hrs}h ${remMin}m` : `${hrs}h`;
  }

  function formatTimestamp(iso) {
    if (!iso) return '';
    const dt = new Date(iso);
    if (Number.isNaN(dt.getTime())) return '';
    return dt.toLocaleString(undefined, {
      month: 'short',
      day: 'numeric',
      hour: 'numeric',
      minute: '2-digit'
    });
  }

  function getEnrollmentBadgeMeta(enrollment) {
    if (!enrollment || !enrollment.status) return null;
    if (enrollment.status === 'active') {
      const isResumed = Boolean(enrollment.resumedAt);
      return {
        label: isResumed ? '★ Active · Resumed' : '★ Active',
        className: 'dx-enrollment-badge dx-enrollment-badge--active'
      };
    }
    if (enrollment.status === 'paused') {
      return {
        label: '⏸ Paused',
        className: 'dx-enrollment-badge dx-enrollment-badge--paused'
      };
    }
    if (enrollment.status === 'completed') {
      return {
        label: '✓ Completed',
        className: 'dx-enrollment-badge dx-enrollment-badge--completed'
      };
    }
    return null;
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

  function hideQuestToast() {
    if (!toastEl) return;
    clearTimeout(toastTimer);
    toastEl.classList.remove('is-show');
    toastEl.hidden = true;
  }

  function showQuestToast(title, msg, icon) {
    if (!toastEl) return;
    if (toastIcon && icon) toastIcon.textContent = icon;
    if (toastTitle) toastTitle.textContent = title;
    if (toastMsg) toastMsg.textContent = msg;
    toastEl.hidden = false;
    toastEl.classList.remove('is-show');
    void toastEl.offsetWidth;
    toastEl.classList.add('is-show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(hideQuestToast, 3400);
  }

  if (toastEl) {
    const closeBtn = toastEl.querySelector('[data-toast-close]');
    if (closeBtn) closeBtn.addEventListener('click', hideQuestToast);
  }

  function setDifficulty(value) {
    difficultyInput.value = value;
    difficultyTabs.forEach(tab => {
      const active = tab.dataset.difficultyTab === value;
      tab.classList.toggle('is-active', active);
      tab.setAttribute('aria-pressed', String(active));
    });
  }

  function setEnrollmentStatusFilter(value) {
    if (statusInput) statusInput.value = value;
    statusToggleBtns.forEach(btn => {
      const pressed = btn.dataset.statusToggle === value;
      btn.setAttribute('aria-pressed', String(pressed));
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
    const hasFilter = Boolean(
      (statusInput && statusInput.value) ||
      searchInput.value.trim() ||
      difficultyInput.value ||
      getSelectedSkills().length > 0
    );
    if (clearBtn) clearBtn.hidden = !hasFilter;
  }

  function syncUrlParams() {
    const params = new URLSearchParams();
    if (searchInput.value.trim()) params.set('q', searchInput.value.trim());
    if (difficultyInput.value) params.set('difficulty', difficultyInput.value);
    if (statusInput && statusInput.value) params.set('status', statusInput.value);
    getSelectedSkills().forEach(sk => params.append('skill', sk));
    const qs = params.toString();
    history.replaceState(null, '', qs ? `/simulations?${qs}` : '/simulations');
  }

  function updateEnrollmentHud(activeCount, pausedCount, earnedXp) {
    if (heroActiveNum) heroActiveNum.textContent = `(${activeCount})`;
    if (heroPausedNum) heroPausedNum.textContent = `(${pausedCount})`;
    if (activeCountEl) activeCountEl.textContent = `★ ${activeCount} Active`;
    if (pausedCountEl) pausedCountEl.textContent = `⏸ ${pausedCount} Paused`;

    const xp = Math.max(0, Number(earnedXp) || 0);
    const level = 1 + Math.floor(xp / 500);
    const xpToNext = 500 - (xp % 500);
    const levelProgress = Math.round(((xp % 500) / 500) * 100);
    if (hudXpFill) hudXpFill.style.width = `${levelProgress}%`;
    if (hudXpLabel) hudXpLabel.textContent = `${xp} XP`;
    if (hudPlayerLvl) hudPlayerLvl.textContent = `LVL ${level}`;
    if (hudAvatarLvl) hudAvatarLvl.textContent = String(level);
    if (xpEl) xpEl.textContent = `${xpToNext} XP to LVL ${level + 1}`;
  }

  function buildScenarioCard(s, index) {
    const enrollment = s.enrollment || null;
    const status = enrollment ? enrollment.status : '';
    const isResumed = status === 'active' && Boolean(enrollment.resumedAt);
    const stateClass = status ? ` is-enrolled-${status}` : '';

    const article = el('article', `dx-scenario-card dx-scenario-card--${s.difficultyLevel}${stateClass}`);
    article.dataset.code = s.code;
    article.dataset.xp = String(s.xpReward || 0);
    article.dataset.enrollmentStatus = status;
    article.dataset.resumed = String(isResumed);
    article.style.setProperty('--card-i', String(index));

    const content = el('div', 'dx-quest-content');

    const top = el('div', 'dx-card-top');
    const badges = el('div', 'dx-card-badges');
    if (s.teamContext && s.teamContext.ticketId) {
      badges.appendChild(el('span', 'dx-id dx-ticket-id', s.teamContext.ticketId));
      const sep1 = el('span', 'dx-meta-sep', '·');
      sep1.setAttribute('aria-hidden', 'true');
      badges.appendChild(sep1);
    }
    badges.appendChild(el('span', `dx-badge dx-badge--${s.difficultyLevel}`, formatDifficulty(s.difficultyLevel)));
    const sep2 = el('span', 'dx-meta-sep', '·');
    sep2.setAttribute('aria-hidden', 'true');
    badges.appendChild(sep2);
    badges.appendChild(el('span', 'dx-time-pill', `${s.estimatedMinutes} min`));

    top.appendChild(badges);
    top.appendChild(el('span', 'dx-xp-pill', `+${s.xpReward} XP`));
    content.appendChild(top);

    const head = el('div', 'dx-card-head');
    head.appendChild(el('h2', 'dx-card-title', s.title));
    if (s.overview) {
      head.appendChild(el('p', 'dx-scenario-overview', s.overview));
    }
    content.appendChild(head);

    const strip = el('div', 'dx-context-strip');

    const cRow = el('div', 'dx-context-row');
    cRow.appendChild(el('span', 'dx-context-k', 'Company'));
    const cVal = el('span', 'dx-context-v');
    cVal.appendChild(el('strong', null, s.companyContext.name));
    cVal.appendChild(el('span', 'dx-dot', '·'));
    cVal.appendChild(el('span', null, s.companyContext.industry));
    cRow.appendChild(cVal);
    strip.appendChild(cRow);

    const tRow = el('div', 'dx-context-row');
    tRow.appendChild(el('span', 'dx-context-k', 'Team'));
    const tVal = el('span', 'dx-context-v');
    tVal.appendChild(el('strong', null, s.teamContext.squadName));
    tRow.appendChild(tVal);
    strip.appendChild(tRow);

    const rRow = el('div', 'dx-context-row');
    rRow.appendChild(el('span', 'dx-context-k', 'Role'));
    const rVal = el('span', 'dx-context-v');
    rVal.appendChild(el('strong', null, s.roleTrack || ''));
    rRow.appendChild(rVal);
    strip.appendChild(rRow);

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

    if (canEnroll && status === 'active') {
      const sec = el('div', 'dx-card-actions-sec');
      const pauseBtn = el('button', 'dx-btn-state-pause');
      pauseBtn.type = 'button';
      pauseBtn.dataset.enrollmentAction = 'pause';
      pauseBtn.dataset.code = s.code;
      pauseBtn.innerHTML = '<svg width="11" height="11" viewBox="0 0 12 12" fill="currentColor" aria-hidden="true"><rect x="2" y="1.5" width="3" height="9" rx="1"/><rect x="7" y="1.5" width="3" height="9" rx="1"/></svg>Pause';
      sec.appendChild(pauseBtn);

      const pri = el('div', 'dx-card-actions-pri');
      const briefBtn = el('button', 'dx-btn-brief-ghost', 'Details');
      briefBtn.type = 'button';
      briefBtn.dataset.viewBrief = s.code;
      pri.appendChild(briefBtn);

      const ideLink = el('a', 'dx-btn-workspace', 'Continue Coding');
      ideLink.href = `/simulations/${encodeURIComponent(s.code)}/workspace`;
      pri.appendChild(ideLink);

      foot.appendChild(sec);
      foot.appendChild(pri);
    } else if (canEnroll && status === 'paused') {
      const pri = el('div', 'dx-card-actions-pri dx-card-actions-pri--solo');
      const briefBtn = el('button', 'dx-btn-brief-ghost', 'Details');
      briefBtn.type = 'button';
      briefBtn.dataset.viewBrief = s.code;
      pri.appendChild(briefBtn);

      const resumeBtn = el('button', 'dx-btn dx-btn--sm dx-btn-state-resume');
      resumeBtn.type = 'button';
      resumeBtn.dataset.enrollmentAction = 'resume';
      resumeBtn.dataset.code = s.code;
      resumeBtn.innerHTML = '<svg width="11" height="11" viewBox="0 0 12 12" fill="currentColor" aria-hidden="true"><path d="M2.5 1.7a.75.75 0 0 1 1.13-.65l6.8 4.3a.75.75 0 0 1 0 1.3l-6.8 4.3A.75.75 0 0 1 2.5 10.3V1.7z"/></svg>Resume';
      pri.appendChild(resumeBtn);

      foot.appendChild(pri);
    } else if (canEnroll && status === 'completed') {
      const pri = el('div', 'dx-card-actions-pri dx-card-actions-pri--solo');
      const briefBtn = el('button', 'dx-btn-brief-ghost', 'Details');
      briefBtn.type = 'button';
      briefBtn.dataset.viewBrief = s.code;
      pri.appendChild(briefBtn);

      const resultsLink = el('a', 'dx-btn-workspace', 'View Results');
      resultsLink.href = `/dashboard/results/${encodeURIComponent(s.code)}`;
      pri.appendChild(resultsLink);

      foot.appendChild(pri);
    } else {
      const pri = el('div', 'dx-card-actions-pri dx-card-actions-pri--solo');
      const viewBtn = el('button', 'dx-btn dx-btn--sm dx-btn-mission', !canEnroll ? 'Preview' : 'Start Simulation');
      viewBtn.type = 'button';
      viewBtn.dataset.viewBrief = s.code;
      pri.appendChild(viewBtn);
      foot.appendChild(pri);
    }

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
    if (statusInput && statusInput.value) params.set('status', statusInput.value);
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
    const activeCount = res.data.activeEnrollmentCount ?? 0;
    const pausedCount = res.data.pausedEnrollmentCount ?? 0;
    const earnedXp = res.data.earnedXp ?? 0;

    gridEl.innerHTML = '';
    scenarios.forEach((s, idx) => gridEl.appendChild(buildScenarioCard(s, idx)));
    updateEnrollmentHud(activeCount, pausedCount, earnedXp);
    gridEl.scrollTo({ left: 0, behavior: 'auto' });
    updateCarouselControls();

    countEl.textContent = `${scenarios.length} / ${totalCount}`;
    emptyEl.hidden = scenarios.length > 0;
  }

  function getPerView() {
    if (window.innerWidth <= 1020) return 1;
    const width = (carouselViewport && carouselViewport.clientWidth)
      || (gridEl && gridEl.clientWidth)
      || window.innerWidth;
    if (width < 760) return 1;
    if (width >= 1320) return 3;
    return 2;
  }

  function getCarouselStep() {
    const first = gridEl.querySelector('.dx-scenario-card:not([hidden])');
    if (!first) return gridEl.clientWidth;
    const gap = parseFloat(getComputedStyle(gridEl).gap) || 24;
    const perView = getPerView();
    return (first.offsetWidth + gap) * perView;
  }

  function updateCarouselControls() {
    if (!carouselNav || !carouselDots || !carouselPrev || !carouselNext) return;
    const cards = gridEl.querySelectorAll('.dx-scenario-card:not([hidden])').length;
    const perView = getPerView();
    const pages = Math.max(1, Math.ceil(cards / perView));

    if (carouselHead) carouselHead.hidden = cards === 0;
    if (carouselHint) carouselHint.hidden = cards <= perView;

    const maxScroll = Math.max(0, gridEl.scrollWidth - gridEl.clientWidth);
    const hasPrev = gridEl.scrollLeft > 4;
    const hasNext = gridEl.scrollLeft < maxScroll - 4;
    gridEl.classList.toggle('is-draggable', maxScroll > 4);
    if (carouselViewport) {
      carouselViewport.classList.toggle('has-prev', hasPrev);
      carouselViewport.classList.toggle('has-next', hasNext);
    }

    const step = getCarouselStep();
    const firstCard = gridEl.querySelector('.dx-scenario-card:not([hidden])');
    const gap = parseFloat(getComputedStyle(gridEl).gap) || 24;
    const cardStep = firstCard ? firstCard.offsetWidth + gap : 0;

    let activePage = 0;
    if (pages > 1 && maxScroll > 0) {
      if (!hasPrev) {
        activePage = 0;
      } else if (!hasNext) {
        activePage = pages - 1;
      } else if (pages === 2) {
        activePage = gridEl.scrollLeft >= maxScroll / 2 ? 1 : 0;
      } else if (step > 0) {
        activePage = Math.min(pages - 2, Math.max(1, Math.round(gridEl.scrollLeft / step)));
      }
    }

    if (carouselRange) {
      if (cards === 0) {
        carouselRange.textContent = '';
      } else {
        const firstVisibleIdx = cardStep > 0
          ? Math.min(Math.max(0, cards - perView), Math.round(gridEl.scrollLeft / cardStep))
          : activePage * perView;
        const start = firstVisibleIdx + 1;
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
          const currentMax = Math.max(0, gridEl.scrollWidth - gridEl.clientWidth);
          const targetLeft = i === pages - 1
            ? currentMax
            : Math.min(currentMax, i * getCarouselStep());
          gridEl.scrollTo({ left: targetLeft, behavior: 'smooth' });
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
    searchInput.value = '';
    setDifficulty('');
    setEnrollmentStatusFilter('');
    skillCheckboxes.forEach(cb => { cb.checked = false; });
    fetchCatalog();
  }

  function renderDialogEnrollmentState(scenario) {
    if (!briefPrimaryBtn) return;
    stopActiveTimer();

    const enrollment = scenario ? scenario.enrollment : null;
    const status = enrollment ? enrollment.status : '';

    const existingHeaderBadge = document.querySelector('[data-dialog-enrollment-badge]');
    if (existingHeaderBadge) existingHeaderBadge.remove();

    if (briefBadges && enrollment && status) {
      const pill = el('span', `dx-num dx-spec-status-pill dx-spec-status-pill--${status}`);
      pill.dataset.dialogEnrollmentBadge = 'true';
      pill.appendChild(el('span', `dx-enr-dot dx-enr-dot--${status}`));

      const labelEl = el('span');
      const stateTitle = status === 'active'
        ? 'Active'
        : status === 'paused'
          ? 'Paused'
          : 'Completed';

      const updatePillText = () => {
        const parts = [stateTitle];
        if (status === 'completed' && enrollment.completedAt) {
          parts.push(formatTimestamp(enrollment.completedAt));
        } else {
          const elapsed = getLiveElapsedSeconds(enrollment);
          if (status === 'active' || elapsed > 0) {
            parts.push(formatDuration(elapsed));
          }
        }
        labelEl.textContent = parts.join(' · ');
      };

      updatePillText();
      pill.appendChild(labelEl);
      if (briefBoardBtn && briefBoardBtn.parentNode) {
        briefBoardBtn.parentNode.insertBefore(pill, briefBoardBtn);
      } else {
        briefBadges.appendChild(pill);
      }

      if (status === 'active' && dialog && dialog.open) {
        activeTimerInterval = setInterval(() => {
          if (!dialog.open || !currentModalScenario || currentModalScenario.code !== scenario.code) {
            stopActiveTimer();
            return;
          }
          updatePillText();
        }, 1000);
      }
    } else if (briefBadges && !canEnroll) {
      const pill = el('span', 'dx-spec-status-pill dx-spec-status-pill--info');
      pill.dataset.dialogEnrollmentBadge = 'true';
      pill.appendChild(el('span', 'dx-enr-dot dx-enr-dot--info'));
      pill.appendChild(el('span', null, 'Preview Only'));
      briefBadges.appendChild(pill);
    }

    briefPrimaryBtn.classList.remove('is-enrolled-active', 'is-enrolled-paused');

    const isEnrolledLifecycle = canEnroll && (status === 'active' || status === 'paused');
    if (briefReward) {
      briefReward.hidden = isEnrolledLifecycle;
    }

    if (briefDropBtn) {
      briefDropBtn.hidden = !isEnrolledLifecycle;
      briefDropBtn.disabled = !isEnrolledLifecycle;
    }

    if (briefPauseBtn) {
      const canPause = canEnroll && status === 'active';
      briefPauseBtn.hidden = !canPause;
      briefPauseBtn.disabled = !canPause;
    }

    if (briefBoardBtn) {
      const showBoard = Boolean(canEnroll && scenario && scenario.code && (status === 'active' || status === 'paused' || status === 'completed'));
      briefBoardBtn.hidden = !showBoard;
      if (showBoard) {
        briefBoardBtn.href = `/simulations/${encodeURIComponent(scenario.code)}/board`;
      }
    }

    if (briefWorkspaceBtn) {
      const showWorkspace = Boolean(scenario && scenario.code && (status === 'active' || status === 'completed' || !canEnroll));
      briefWorkspaceBtn.hidden = !showWorkspace;
      if (showWorkspace) {
        briefWorkspaceBtn.href = `/simulations/${encodeURIComponent(scenario.code)}/workspace`;
        briefWorkspaceBtn.textContent = status === 'active' ? 'Open Workspace' : 'Inspect Workspace';
      }
    }

    if (!canEnroll) {
      briefPrimaryBtn.hidden = true;
      briefPrimaryBtn.disabled = true;
      briefPrimaryBtn.dataset.action = '';
      return;
    }

    briefPrimaryBtn.className = 'dx-spec-btn dx-spec-btn--primary';

    if (status === 'active' || status === 'completed') {
      briefPrimaryBtn.hidden = true;
      briefPrimaryBtn.disabled = true;
      briefPrimaryBtn.dataset.action = '';
    } else if (status === 'paused') {
      briefPrimaryBtn.hidden = false;
      briefPrimaryBtn.textContent = 'Resume Simulation';
      briefPrimaryBtn.disabled = false;
      briefPrimaryBtn.dataset.action = 'resume';
      briefPrimaryBtn.classList.add('is-enrolled-active');
    } else {
      briefPrimaryBtn.hidden = false;
      briefPrimaryBtn.textContent = 'Start Simulation →';
      briefPrimaryBtn.disabled = false;
      briefPrimaryBtn.dataset.action = 'enroll';
    }
  }

  async function runEnrollmentTransition(action, code, triggerBtn) {
    if (mutationInFlight || !code) return null;
    mutationInFlight = true;
    errorEl.textContent = '';

    const busyLabel = action === 'pause'
      ? 'Pausing...'
      : action === 'resume'
        ? 'Resuming...'
        : action === 'drop'
          ? 'Dropping...'
          : 'Starting...';

    if (triggerBtn) window.dx.setBusy(triggerBtn, true, busyLabel);

    let res;
    try {
      if (action === 'enroll') {
        res = await window.dx.api('POST', '/api/enrollments', { scenarioCode: code });
      } else if (action === 'pause') {
        res = await window.dx.api('POST', `/api/enrollments/${encodeURIComponent(code)}/pause`);
      } else if (action === 'resume') {
        res = await window.dx.api('POST', `/api/enrollments/${encodeURIComponent(code)}/resume`);
      } else if (action === 'drop') {
        res = await window.dx.api('POST', `/api/enrollments/${encodeURIComponent(code)}/drop`);
      }
    } finally {
      mutationInFlight = false;
      if (triggerBtn) window.dx.setBusy(triggerBtn, false);
    }

    if (!res || !res.ok || !res.data || !res.data.enrollment) {
      const msg = (res && res.data && res.data.error) || 'Unable to update simulation state.';
      errorEl.textContent = msg;
      showQuestToast('State Update Failed', msg, '!');
      if (res && res.data && res.data.enrollment && currentModalScenario && currentModalScenario.code === code) {
        currentModalScenario.enrollment = res.data.enrollment;
        renderDialogEnrollmentState(currentModalScenario);
      }
      await fetchCatalog();
      return null;
    }

    const updated = res.data.enrollment;
    if (currentModalScenario && currentModalScenario.code === code) {
      currentModalScenario.enrollment = action === 'drop' ? null : updated;
      renderDialogEnrollmentState(currentModalScenario);
    }

    if (action === 'enroll') {
      showQuestToast('Simulation Started', `${updated.scenarioTitle} is now active`, '✓');
    } else if (action === 'pause') {
      showQuestToast('Simulation Paused', `${updated.scenarioTitle} paused`, '⏸');
    } else if (action === 'resume') {
      showQuestToast('Simulation Resumed', `${updated.scenarioTitle} is active again`, '▶');
    } else if (action === 'drop') {
      showQuestToast('Simulation Dropped', `Dropped ${updated.scenarioTitle}`, '✕');
    }

    await fetchCatalog();
    return updated;
  }

  function classifyConstraint(raw) {
    if (raw && typeof raw === 'object') {
      const rule = String(raw.rule || raw.description || '').trim();
      const inferred = classifyConstraint(rule);
      return {
        category: String(raw.category || inferred.category).trim().toUpperCase(),
        severity: String(raw.severity || inferred.severity).trim().toLowerCase(),
        rule
      };
    }

    const rule = String(raw || '').trim();
    const lower = rule.toLowerCase();
    const isHard =
      lower.includes('do not') ||
      lower.includes('must not') ||
      lower.includes('never') ||
      lower.includes('preserve') ||
      lower.includes('reject') ||
      lower.includes('prevent') ||
      lower.includes('block') ||
      lower.includes('without');

    let category = 'CONSTRAINT';
    if (lower.includes('decimal') || lower.includes('midpointrounding') || lower.includes('round')) {
      category = 'PRECISION';
    } else if (lower.includes('async') || lower.includes('await') || lower.includes('cancellationtoken') || lower.includes('concurrency')) {
      category = 'CONCURRENCY';
    } else if (lower.includes('signature') || lower.includes('public') || lower.includes('route') || lower.includes('mvc') || lower.includes('idempotency')) {
      category = 'CONTRACT';
    } else if (lower.includes('memory') || lower.includes('sequential') || lower.includes('linq') || lower.includes('performance')) {
      category = 'RUNTIME';
    } else if (lower.includes('security') || lower.includes('auth')) {
      category = 'SECURITY';
    }

    return { category, severity: isHard ? 'hard' : 'standard', rule };
  }

  async function openBrief(code) {
    if (!dialog) return;
    currentModalScenario = null;
    delete dialog.dataset.difficulty;
    briefBadges.innerHTML = '';
    briefTitle.textContent = 'Loading specification...';
    briefSubtitle.textContent = '';
    if (briefReward) briefReward.textContent = '';
    if (briefStateBanner) briefStateBanner.hidden = true;
    if (briefDropBtn) briefDropBtn.hidden = true;
    if (briefPauseBtn) briefPauseBtn.hidden = true;
    if (briefBoardBtn) briefBoardBtn.hidden = true;
    if (briefWorkspaceBtn) briefWorkspaceBtn.hidden = true;
    if (briefPrimaryBtn) {
      briefPrimaryBtn.disabled = true;
      briefPrimaryBtn.textContent = 'Loading...';
    }
    briefBody.innerHTML = '<div class="dx-spec-loading">Fetching specification...</div>';
    dialog.showModal();

    const res = await window.dx.api('GET', `/api/scenarios/${encodeURIComponent(code)}`);
    if (!res.ok || !res.data || !res.data.scenario) {
      briefTitle.textContent = 'Unable to load specification';
      briefBody.innerHTML = '';
      const errWrap = el('div', 'dx-spec-loading');
      errWrap.appendChild(el('p', 'dx-form-error', (res.data && res.data.error) || 'Scenario not found.'));
      briefBody.appendChild(errWrap);
      if (briefPrimaryBtn) briefPrimaryBtn.disabled = true;
      return;
    }

    const s = res.data.scenario;
    currentModalScenario = s;
    dialog.dataset.difficulty = (s.difficultyLevel || '').toLowerCase();

    const oldHeaderTicket = briefTitle && briefTitle.parentNode ? briefTitle.parentNode.querySelector('.dx-spec-ticket') : null;
    if (oldHeaderTicket) oldHeaderTicket.remove();
    if (briefTitle && briefTitle.parentNode && s.teamContext && s.teamContext.ticketId) {
      briefTitle.parentNode.insertBefore(el('span', 'dx-id dx-spec-ticket', s.teamContext.ticketId), briefTitle);
    }

    briefBadges.innerHTML = '';

    briefTitle.textContent = s.title;
    briefSubtitle.textContent = s.roleTrack || '';
    if (briefReward) briefReward.textContent = `${s.estimatedMinutes} min · +${s.xpReward} XP`;
    renderDialogEnrollmentState(s);

    briefBody.innerHTML = '';

    const split = el('div', 'dx-spec-split');

    // Left Rail: Metadata, Business Context, team & Sprint, Starter Files
    const rail = el('aside', 'dx-spec-rail');

    const metaBlock = el('div', 'dx-spec-rail-block');
    metaBlock.appendChild(el('h3', 'dx-spec-label', 'Parameters'));
    const kvList = el('dl', 'dx-spec-kv');
    const kvRows = [
      ['Difficulty', formatDifficulty(s.difficultyLevel), ''],
      ['Est. Time', `${s.estimatedMinutes} min`, ''],
      ['Reward', `+${s.xpReward} XP`, 'dx-spec-kv-xp']
    ];
    kvRows.forEach(([k, v, extraCls]) => {
      const row = el('div', 'dx-spec-kv-row');
      row.appendChild(el('dt', null, k));
      const dd = el('dd', 'dx-num');
      if (extraCls) {
        dd.appendChild(el('span', extraCls, v));
      } else {
        dd.textContent = v;
      }
      row.appendChild(dd);
      kvList.appendChild(row);
    });
    metaBlock.appendChild(kvList);
    rail.appendChild(metaBlock);

    if (s.companyContext) {
      const bizBlock = el('div', 'dx-spec-rail-block');
      bizBlock.appendChild(el('h3', 'dx-spec-label', 'Business Context'));
      bizBlock.appendChild(el('div', 'dx-spec-rail-title', s.companyContext.name || 'Organization'));
      const metaLine = [s.companyContext.industry, s.companyContext.location].filter(Boolean).join(' · ');
      if (metaLine) {
        bizBlock.appendChild(el('div', 'dx-spec-rail-sub', metaLine));
      }
      if (s.companyContext.summary) {
        bizBlock.appendChild(el('p', 'dx-spec-rail-desc', s.companyContext.summary));
      }
      rail.appendChild(bizBlock);
    }

    if (s.teamContext) {
      const teamBlock = el('div', 'dx-spec-rail-block');
      teamBlock.appendChild(el('h3', 'dx-spec-label', 'Team & Sprint'));
      teamBlock.appendChild(el('div', 'dx-spec-rail-title', s.teamContext.squadName || 'Engineering team'));
      if (s.teamContext.sprintGoal) {
        teamBlock.appendChild(el('p', 'dx-spec-rail-desc', s.teamContext.sprintGoal));
      }
      rail.appendChild(teamBlock);
    }

    const filesBlock = el('div', 'dx-spec-rail-block');
    filesBlock.appendChild(el('h3', 'dx-spec-label', 'Starter Files'));
    if (Array.isArray(s.starterFiles) && s.starterFiles.length > 0) {
      const fileList = el('ul', 'dx-spec-file-list');
      s.starterFiles.forEach(f => {
        const row = el('li', 'dx-spec-file-item');
        const lead = el('span', 'dx-spec-file-lead');
        lead.innerHTML = '<svg class="dx-spec-file-ico" width="12" height="12" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M4 2.5h5.2L12.5 5.8v7.7a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1v-10a1 1 0 0 1 1-1Z" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round"/><path d="M9 2.5V6h3.5" stroke="currentColor" stroke-width="1.4" stroke-linejoin="round"/></svg>';
        const pathEl = el('span', 'dx-mono dx-spec-file-path', f.virtualPath || '');
        pathEl.title = f.virtualPath || '';
        lead.appendChild(pathEl);
        row.appendChild(lead);
        if (f.isReadOnly) {
          row.appendChild(el('span', 'dx-id dx-spec-file-tag', 'READ-ONLY'));
        } else if (f.isEntryPoint) {
          row.appendChild(el('span', 'dx-id dx-spec-file-tag dx-spec-file-tag--entry', 'ENTRY'));
        }
        fileList.appendChild(row);
      });
      filesBlock.appendChild(fileList);
    } else {
      filesBlock.appendChild(el('p', 'dx-spec-empty', 'No starter files configured.'));
    }
    rail.appendChild(filesBlock);

    // Right Main Pane: Overview, Functional Requirements, Constraints
    const main = el('div', 'dx-spec-main');
    const brief = s.projectBrief || {};
    const reqs = Array.isArray(brief.functionalRequirements) ? brief.functionalRequirements : [];
    const rawConstraints = Array.isArray(brief.constraints) ? brief.constraints : [];

    function appendFormattedText(container, text) {
      const raw = String(text || '');
      const regex = /`([^`]+)`/g;
      let lastIndex = 0;
      let match;
      while ((match = regex.exec(raw)) !== null) {
        if (match.index > lastIndex) {
          container.appendChild(document.createTextNode(raw.slice(lastIndex, match.index)));
        }
        container.appendChild(el('code', 'dx-spec-inline-code', match[1]));
        lastIndex = regex.lastIndex;
      }
      if (lastIndex < raw.length) {
        container.appendChild(document.createTextNode(raw.slice(lastIndex)));
      }
    }

    const ovSec = el('section', 'dx-spec-section');
    const ovHead = el('div', 'dx-spec-section-head');
    ovHead.appendChild(el('h3', 'dx-spec-label', 'Mission Overview'));
    ovSec.appendChild(ovHead);

    if (brief.overview) {
      const ovP = el('p', 'dx-spec-overview');
      appendFormattedText(ovP, brief.overview);
      ovSec.appendChild(ovP);
    } else {
      ovSec.appendChild(el('p', 'dx-spec-empty', 'No overview provided.'));
    }

    const skills = Array.isArray(s.requiredSkills) ? s.requiredSkills : [];
    if (skills.length > 0) {
      const skillsRow = el('div', 'dx-spec-skills-row');
      skillsRow.appendChild(el('span', 'dx-spec-skills-lbl', 'Focus'));
      skills.forEach(sk => skillsRow.appendChild(el('span', 'dx-spec-skill-chip', sk)));
      ovSec.appendChild(skillsRow);
    }
    if (briefBadges) {
      main.appendChild(briefBadges);
    }
    main.appendChild(ovSec);

    const reqSec = el('section', 'dx-spec-section');
    const reqHead = el('div', 'dx-spec-section-head');
    reqHead.appendChild(el('h3', 'dx-spec-label', 'Functional Requirements'));
    reqHead.appendChild(el('span', 'dx-num dx-spec-count', String(reqs.length)));
    reqSec.appendChild(reqHead);

    if (reqs.length > 0) {
      const list = el('div', 'dx-spec-req-list');
      reqs.forEach((req, idx) => {
        const row = el('div', 'dx-spec-req-row');
        const idGutter = el('div', 'dx-spec-req-gutter');
        idGutter.appendChild(el('span', 'dx-id dx-spec-req-id', req.id || `FR-${String(idx + 1).padStart(2, '0')}`));
        row.appendChild(idGutter);

        const content = el('div', 'dx-spec-req-content');
        content.appendChild(el('h4', 'dx-spec-req-title', req.title || 'Requirement'));
        if (req.description) {
          const descP = el('p', 'dx-spec-req-desc');
          appendFormattedText(descP, req.description);
          content.appendChild(descP);
        }
        if (Array.isArray(req.acceptanceCriteria) && req.acceptanceCriteria.length > 0) {
          const ul = el('ul', 'dx-spec-ac-list');
          req.acceptanceCriteria.forEach(ac => {
            const li = el('li');
            appendFormattedText(li, ac);
            ul.appendChild(li);
          });
          content.appendChild(ul);
        }
        row.appendChild(content);
        list.appendChild(row);
      });
      reqSec.appendChild(list);
    } else {
      reqSec.appendChild(el('p', 'dx-spec-empty', 'No functional requirements specified.'));
    }
    main.appendChild(reqSec);

    const conSec = el('section', 'dx-spec-section');
    const conHead = el('div', 'dx-spec-section-head');
    conHead.appendChild(el('h3', 'dx-spec-label', 'Constraints'));
    conHead.appendChild(el('span', 'dx-num dx-spec-count', String(rawConstraints.length)));
    conSec.appendChild(conHead);

    if (rawConstraints.length > 0) {
      const conList = el('ul', 'dx-spec-constraint-list');
      rawConstraints.forEach(raw => {
        const c = classifyConstraint(raw);
        if (!c.rule) return;
        const item = el('li', `dx-spec-constraint-row${c.severity === 'hard' ? ' is-hard' : ''}`);
        const badges = el('div', 'dx-spec-constraint-badges');
        if (c.severity === 'hard') {
          badges.appendChild(el('span', 'dx-spec-badge dx-spec-badge--hard', 'HARD'));
        }
        badges.appendChild(el('span', 'dx-spec-badge dx-spec-badge--cat', c.category));
        item.appendChild(badges);
        const ruleSpan = el('span', 'dx-spec-constraint-rule');
        appendFormattedText(ruleSpan, c.rule);
        item.appendChild(ruleSpan);
        conList.appendChild(item);
      });
      conSec.appendChild(conList);
    } else {
      conSec.appendChild(el('p', 'dx-spec-empty', 'No explicit runtime constraints.'));
    }
    main.appendChild(conSec);

    function syncScrollMask(scroller) {
      const canScroll = scroller.scrollHeight - scroller.clientHeight > 6;
      const atTop = scroller.scrollTop <= 4;
      const atBottom = scroller.scrollTop + scroller.clientHeight >= scroller.scrollHeight - 4;
      scroller.dataset.scrollTop = String(canScroll && !atTop);
      scroller.dataset.scrollBottom = String(canScroll && !atBottom);
    }

    rail.addEventListener('scroll', () => syncScrollMask(rail), { passive: true });
    main.addEventListener('scroll', () => syncScrollMask(main), { passive: true });

    split.appendChild(rail);
    split.appendChild(main);
    briefBody.appendChild(split);

    requestAnimationFrame(() => {
      syncScrollMask(rail);
      syncScrollMask(main);
    });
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

  statusToggleBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      const targetStatus = btn.dataset.statusToggle;
      const nextStatus = statusInput && statusInput.value === targetStatus ? '' : targetStatus;
      setEnrollmentStatusFilter(nextStatus);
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

  if (hudShowAllBtn) {
    hudShowAllBtn.addEventListener('click', () => {
      if (statusInput && statusInput.value) {
        setEnrollmentStatusFilter('');
        fetchCatalog();
      } else {
        resetFilters();
      }
    });
  }

  if (heroRandomBtn) {
    heroRandomBtn.addEventListener('click', async () => {
      const visibleCards = Array.from(gridEl.querySelectorAll('.dx-scenario-card:not([hidden])'));
      let pool = visibleCards.length > 0 ? visibleCards : Array.from(gridEl.querySelectorAll('.dx-scenario-card'));
      if (pool.length === 0) {
        const res = await window.dx.api('GET', '/api/scenarios');
        const scenarios = res.ok && res.data && Array.isArray(res.data.scenarios) ? res.data.scenarios : [];
        if (scenarios.length === 0) return;
        const pick = scenarios[Math.floor(Math.random() * scenarios.length)];
        if (pick && pick.code) {
          openBrief(pick.code);
        }
        return;
      }
      const pick = pool[Math.floor(Math.random() * pool.length)];
      if (pick && pick.dataset.code) {
        openBrief(pick.dataset.code);
      }
    });
  }

  let dragPointerDown = false;
  let dragActive = false;
  let dragStartX = 0;
  let dragStartScrollLeft = 0;
  let suppressNextGridClick = false;

  gridEl.addEventListener('pointerdown', e => {
    if (e.pointerType !== 'mouse' || e.button !== 0) return;
    if (gridEl.scrollWidth <= gridEl.clientWidth + 4) return;
    if (e.target instanceof Element && e.target.closest('button, a, input, select, textarea')) return;

    dragPointerDown = true;
    dragActive = false;
    dragStartX = e.clientX;
    dragStartScrollLeft = gridEl.scrollLeft;
  });

  window.addEventListener('pointermove', e => {
    if (!dragPointerDown) return;
    const dx = e.clientX - dragStartX;
    if (!dragActive && Math.abs(dx) >= 6) {
      dragActive = true;
      gridEl.classList.add('is-dragging');
      const sel = window.getSelection && window.getSelection();
      if (sel && sel.rangeCount > 0) sel.removeAllRanges();
    }
    if (dragActive) {
      gridEl.scrollLeft = dragStartScrollLeft - dx;
    }
  });

  function finishCarouselDrag() {
    if (!dragPointerDown) return;
    const wasDragging = dragActive;
    dragPointerDown = false;
    dragActive = false;

    if (!wasDragging) return;

    gridEl.classList.remove('is-dragging');
    suppressNextGridClick = true;
    setTimeout(() => { suppressNextGridClick = false; }, 0);

    const firstCard = gridEl.querySelector('.dx-scenario-card:not([hidden])');
    const gap = parseFloat(getComputedStyle(gridEl).gap) || 24;
    const cardStep = firstCard ? firstCard.offsetWidth + gap : 0;
    const maxScroll = Math.max(0, gridEl.scrollWidth - gridEl.clientWidth);

    if (cardStep > 0 && maxScroll > 0) {
      const moved = gridEl.scrollLeft - dragStartScrollLeft;
      let targetIndex;
      if (Math.abs(moved) > 40 && Math.abs(moved) < cardStep * 0.5) {
        targetIndex = moved > 0
          ? Math.ceil(gridEl.scrollLeft / cardStep)
          : Math.floor(gridEl.scrollLeft / cardStep);
      } else {
        targetIndex = Math.round(gridEl.scrollLeft / cardStep);
      }
      const targetLeft = Math.min(maxScroll, Math.max(0, targetIndex * cardStep));
      gridEl.scrollTo({ left: targetLeft, behavior: 'smooth' });
    }
  }

  window.addEventListener('pointerup', finishCarouselDrag);
  window.addEventListener('pointercancel', finishCarouselDrag);

  gridEl.addEventListener('dragstart', e => {
    if (dragPointerDown || dragActive) e.preventDefault();
  });

  gridEl.addEventListener('click', e => {
    if (suppressNextGridClick) {
      suppressNextGridClick = false;
      e.preventDefault();
      e.stopPropagation();
      return;
    }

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

    const stateActionBtn = e.target.closest('[data-enrollment-action]');
    if (stateActionBtn) {
      runEnrollmentTransition(
        stateActionBtn.dataset.enrollmentAction,
        stateActionBtn.dataset.code,
        stateActionBtn
      );
      return;
    }

    const briefBtn = e.target.closest('[data-view-brief]');
    if (briefBtn) {
      openBrief(briefBtn.dataset.viewBrief);
      return;
    }

    if (e.target.closest('a, button')) return;

    const card = e.target.closest('.dx-scenario-card');
    if (card && card.dataset.code) {
      openBrief(card.dataset.code);
    }
  });

  if (briefDropBtn) {
    briefDropBtn.addEventListener('click', () => {
      if (!currentModalScenario) return;
      if (dropConfirmDialog && typeof dropConfirmDialog.showModal === 'function') {
        if (dropConfirmName) {
          dropConfirmName.textContent = currentModalScenario.title || 'this simulation';
        }
        dropConfirmDialog.showModal();
        if (dropConfirmCancel) dropConfirmCancel.focus();
      } else {
        runEnrollmentTransition('drop', currentModalScenario.code, briefDropBtn);
      }
    });
  }

  if (dropConfirmDialog) {
    if (dropConfirmCancel) {
      dropConfirmCancel.addEventListener('click', () => {
        if (!mutationInFlight) dropConfirmDialog.close();
      });
    }

    dropConfirmDialog.addEventListener('click', e => {
      if (e.target === dropConfirmDialog && !mutationInFlight) {
        dropConfirmDialog.close();
      }
    });

    dropConfirmDialog.addEventListener('cancel', e => {
      if (mutationInFlight) e.preventDefault();
    });

    if (dropConfirmSubmit) {
      dropConfirmSubmit.addEventListener('click', async () => {
        if (!currentModalScenario || mutationInFlight) return;
        if (dropConfirmCancel) dropConfirmCancel.disabled = true;
        try {
          await runEnrollmentTransition('drop', currentModalScenario.code, dropConfirmSubmit);
        } finally {
          if (dropConfirmCancel) dropConfirmCancel.disabled = false;
          if (dropConfirmDialog.open) dropConfirmDialog.close();
        }
      });
    }
  }

  if (briefPauseBtn) {
    briefPauseBtn.addEventListener('click', () => {
      if (!currentModalScenario) return;
      runEnrollmentTransition('pause', currentModalScenario.code, briefPauseBtn);
    });
  }

  if (briefPrimaryBtn) {
    briefPrimaryBtn.addEventListener('click', () => {
      if (!currentModalScenario || !briefPrimaryBtn.dataset.action) return;
      runEnrollmentTransition(briefPrimaryBtn.dataset.action, currentModalScenario.code, briefPrimaryBtn);
    });
  }

  if (briefClose && dialog) {
    briefClose.addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', e => {
      if (e.target === dialog) dialog.close();
    });
    dialog.addEventListener('close', stopActiveTimer);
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
    if (dropConfirmDialog && dropConfirmDialog.open) return;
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

  updateSkillsUi();
  updateClearVisibility();
  updateCarouselControls();
})();
