(function () {
  const bootstrapEl = document.getElementById('dashboard-bootstrap');
  if (!bootstrapEl || !window.dx) return;

  let state;
  try {
    state = JSON.parse(bootstrapEl.textContent || '{}');
  } catch {
    return;
  }

  // Hero progress KPI elements
  const statInProgressEl = document.getElementById('dash-stat-inprogress');
  const statActivePausedEl = document.getElementById('dash-stat-active-paused');
  const statCompletedEl = document.getElementById('dash-stat-completed');
  const statCompletionRateEl = document.getElementById('dash-stat-completion-rate');
  const statAvgScoreEl = document.getElementById('dash-stat-avgscore');
  const statAvgScoreSubEl = document.getElementById('dash-stat-avgscore-sub');
  const statXpEl = document.getElementById('dash-stat-xp');
  const statXpSubEl = document.getElementById('dash-stat-xp-sub');

  const tabUnreadBadge = document.getElementById('dash-tab-unread');

  // Overview controls
  const inProgressFilterBtns = Array.from(document.querySelectorAll('[data-inprogress-filter]'));
  const inProgressGridEl = document.getElementById('ov-inprogress-grid');
  const completedSortBtns = Array.from(document.querySelectorAll('[data-completed-sort]'));
  const completedListEl = document.getElementById('ov-completed-list');

  // Team Feed elements
  const rosterListEl = document.getElementById('dash-roster-list');
  const feedWsLinkEl = document.getElementById('dash-feed-ws-link');

  const activeTicketEl = document.getElementById('dash-active-ticket');
  const activeSquadEl = document.getElementById('dash-active-squad');
  const activeCompanyEl = document.getElementById('dash-active-company');
  const markReadBtn = document.getElementById('dash-mark-read-btn');
  const filterUnreadNumEl = document.getElementById('dash-filter-unread-num');
  const filterTeammateBtn = document.getElementById('dash-filter-teammate');
  const filterBtns = Array.from(document.querySelectorAll('[data-feed-filter]'));

  const streamEl = document.getElementById('dash-feed-stream');
  const typingEl = document.getElementById('dash-typing-indicator');
  const typingTextEl = document.getElementById('dash-typing-text');

  const readonlyNoteEl = document.getElementById('dash-readonly-note');
  const quickChipsEl = document.getElementById('dash-quick-chips');
  const reportForm = document.getElementById('dash-report-form');
  const summaryEl = document.getElementById('dash-report-summary');
  const summaryCountEl = document.getElementById('dash-summary-count');
  const submitBtn = document.getElementById('dash-submit-btn');

  const activeTab = state.activeTab === 'feed' ? 'feed' : 'overview';
  let activeInProgressFilter = 'all';
  let activeFilter = 'all';
  let autoReadTimer = null;
  let typingTimer = null;
  let cooldownTimer = null;
  let cooldownRemaining = 0;

  const placeholders = {
    on_track: "Share what you completed, what you're testing next, or any findings...",
    blocked: 'Describe where you are stuck and what you have tried so far...',
    ready_for_review: 'Summarize your implementation and confirm your unit test results...'
  };

  function getSelectedChannel() {
    if (!Array.isArray(state.channels)) return null;
    return state.channels.find(c => c.scenarioCode === state.selectedScenarioCode) || state.channels[0] || null;
  }

  function syncNavBadge() {
    const unread = (state.overview && state.overview.totalUnreadCount) || 0;
    if (typeof window.dx.setNavUnreadCount === 'function') {
      window.dx.setNavUnreadCount(unread);
    }
    if (tabUnreadBadge) {
      const label = unread > 99 ? '99+' : String(unread);
      const isKpiMetric = tabUnreadBadge.classList.contains('dx-dash-metric-val');
      tabUnreadBadge.textContent = tabUnreadBadge.classList.contains('dx-team-unread-summary')
        ? `${label} unread`
        : label;
      tabUnreadBadge.hidden = !isKpiMetric && unread <= 0;
    }
  }

  function renderProgressMetrics() {
    const prog = state.progress && state.progress.overview;
    if (!prog) return;

    if (statInProgressEl) statInProgressEl.textContent = String(prog.inProgressCount || 0);
    if (statActivePausedEl) {
      const a = prog.activeCount || 0;
      const p = prog.pausedCount || 0;
      statActivePausedEl.textContent = a === 0 && p === 0
        ? 'None started'
        : p === 0
          ? 'All active'
          : a === 0
            ? 'All paused'
            : `${a} active · ${p} paused`;
    }
    if (statCompletedEl) statCompletedEl.textContent = String(prog.completedCount || 0);
    if (statCompletionRateEl) {
      statCompletionRateEl.textContent = `${prog.completionRatePercent || 0}% completion`;
    }

    const useCompletedAvg = (prog.completedCount || 0) > 0 && typeof prog.completedAverageScore === 'number';
    const avgVal = useCompletedAvg ? prog.completedAverageScore : prog.overallAverageScore;
    if (statAvgScoreEl) {
      statAvgScoreEl.textContent = typeof avgVal === 'number' ? `${Math.round(avgVal)}%` : '—';
    }
    if (statAvgScoreSubEl) {
      statAvgScoreSubEl.textContent = useCompletedAvg
        ? 'Completed avg'
        : typeof prog.overallAverageScore === 'number'
          ? 'Active attempts'
          : 'No submissions yet';
    }

    const xp = prog.earnedXp || 0;
    const lvl = 1 + Math.floor(xp / 500);
    if (statXpEl) statXpEl.textContent = String(xp);
    if (statXpSubEl) {
      statXpSubEl.textContent = `Level ${lvl}`;
      statXpSubEl.title = `${xp % 500} / 500 XP to Level ${lvl + 1}`;
    }
  }

  function applyInProgressFilter() {
    if (!inProgressGridEl) return;
    Array.from(inProgressGridEl.querySelectorAll('[data-sim-status]')).forEach(card => {
      const status = card.dataset.simStatus;
      card.hidden = activeInProgressFilter !== 'all' && status !== activeInProgressFilter;
    });
  }

  function sortCompletedRows(mode) {
    if (!completedListEl) return;
    const rows = Array.from(completedListEl.querySelectorAll('.dx-res-row'));
    rows.sort((a, b) => {
      if (mode === 'score') {
        const diff = Number(b.dataset.bestScore || -1) - Number(a.dataset.bestScore || -1);
        if (diff !== 0) return diff;
      }
      return Number(b.dataset.completedAt || 0) - Number(a.dataset.completedAt || 0);
    });
    rows.forEach(row => completedListEl.appendChild(row));
  }

  // Team Feed rendering
  function renderOverview() {
    syncNavBadge();
  }

  function renderRoster(ch) {
    if (!ch) return;
    const wsUrl = `/simulations/${encodeURIComponent(ch.scenarioCode)}/workspace`;
    if (feedWsLinkEl) {
      feedWsLinkEl.href = wsUrl;
      feedWsLinkEl.textContent = 'Open Workspace';
    }

    if (!rosterListEl) return;
    const squadTotal = String((ch.roster || []).length + 1);
    const rosterCountEl = document.getElementById('dash-roster-count');
    if (rosterCountEl) rosterCountEl.textContent = squadTotal;
    const heroSquadCountEl = document.getElementById('dash-hero-squad-count');
    if (heroSquadCountEl) heroSquadCountEl.textContent = squadTotal;
    const commCountEl = document.getElementById('dash-comm-count');
    if (commCountEl) commCountEl.textContent = squadTotal;
    rosterListEl.innerHTML = '';
    (ch.roster || []).forEach(member => {
      const li = document.createElement('li');
      li.className = 'dx-dash-roster-item';

      const avatar = document.createElement('span');
      avatar.className = `dx-dash-avatar dx-dash-avatar--sm dx-dash-avatar--${member.role}`;
      avatar.setAttribute('aria-hidden', 'true');
      avatar.textContent = member.avatarInitials || 'TM';

      const info = document.createElement('div');
      info.className = 'dx-dash-roster-info';
      const nameEl = document.createElement('strong');
      nameEl.textContent = member.name;
      const titleEl = document.createElement('span');
      titleEl.textContent = member.title;
      info.appendChild(nameEl);
      info.appendChild(titleEl);

      li.appendChild(avatar);
      li.appendChild(info);
      rosterListEl.appendChild(li);
    });

    const youLi = document.createElement('li');
    youLi.className = 'dx-dash-roster-item is-you';
    const youAvatar = document.createElement('span');
    youAvatar.className = 'dx-dash-avatar dx-dash-avatar--sm dx-dash-avatar--learner';
    youAvatar.setAttribute('aria-hidden', 'true');
    youAvatar.textContent = state.playerInitials || 'DX';
    const youInfo = document.createElement('div');
    youInfo.className = 'dx-dash-roster-info';
    const youName = document.createElement('strong');
    youName.textContent = (state.playerName || 'Developer') + ' ';
    const youTag = document.createElement('span');
    youTag.className = 'dx-dash-you-tag';
    youTag.textContent = 'You';
    youName.appendChild(youTag);
    const youTitle = document.createElement('span');
    youTitle.textContent = state.playerRole || 'Junior C# Developer';
    youInfo.appendChild(youName);
    youInfo.appendChild(youTitle);
    youLi.appendChild(youAvatar);
    youLi.appendChild(youInfo);
    rosterListEl.appendChild(youLi);
  }

  function formatInitials(name) {
    const cleaned = String(name || '').replace(/Dr\./gi, '').trim();
    const parts = cleaned.split(/\s+/).filter(Boolean).slice(0, 2);
    const res = parts.map(p => p.charAt(0).toUpperCase()).join('');
    return res || 'TM';
  }

  function formatTimestamp(iso) {
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return '';
    return d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
  }

  function buildMessageElement(msg) {
    const isReport = msg.messageKind === 'status_report';
    const article = document.createElement('article');
    article.className = `dx-dash-msg ${isReport ? 'is-report' : 'is-team'}${!msg.isRead ? ' is-unread' : ''}`;
    article.dataset.msgId = msg.id;
    article.dataset.persona = msg.personaRole;
    article.dataset.read = String(Boolean(msg.isRead));

    const avatar = document.createElement('span');
    avatar.className = `dx-dash-avatar dx-dash-avatar--${msg.personaRole}`;
    avatar.setAttribute('aria-hidden', 'true');
    avatar.textContent = formatInitials(msg.authorName);

    const bodyWrap = document.createElement('div');
    bodyWrap.className = 'dx-dash-msg-body';

    const head = document.createElement('div');
    head.className = 'dx-dash-msg-head';

    const authorWrap = document.createElement('div');
    authorWrap.className = 'dx-dash-msg-author';

    const authorStrong = document.createElement('strong');
    authorStrong.textContent = msg.authorName;
    authorWrap.appendChild(authorStrong);

    const roleText = document.createElement('span');
    roleText.className = 'dx-dash-role-text';
    roleText.textContent = msg.authorTitle;
    authorWrap.appendChild(roleText);

    if (isReport && msg.statusBadge) {
      const statusLabels = { on_track: 'On Track', blocked: 'Blocked', ready_for_review: 'Ready for Review' };
      const statusPill = document.createElement('span');
      statusPill.className = `dx-dash-status-pill dx-dash-status-pill--${msg.statusBadge}`;
      statusPill.textContent = statusLabels[msg.statusBadge] || msg.statusBadge;
      authorWrap.appendChild(statusPill);
    }

    if (!msg.isRead) {
      const newPill = document.createElement('span');
      newPill.className = 'dx-dash-new-pill';
      newPill.textContent = 'Unread';
      authorWrap.appendChild(newPill);
    }

    const timeEl = document.createElement('time');
    timeEl.className = 'dx-dash-time';
    timeEl.dateTime = msg.createdAt;
    timeEl.textContent = formatTimestamp(msg.createdAt);

    head.appendChild(authorWrap);
    head.appendChild(timeEl);

    const textEl = document.createElement('p');
    textEl.className = 'dx-dash-msg-text';
    textEl.textContent = msg.body;

    bodyWrap.appendChild(head);
    bodyWrap.appendChild(textEl);

    if (msg.blockers) {
      const blockerBox = document.createElement('div');
      blockerBox.className = 'dx-dash-blocker-box';
      const lbl = document.createElement('span');
      lbl.className = 'dx-dash-blocker-lbl';
      lbl.textContent = 'Blockers / Help Needed';
      const blockerP = document.createElement('p');
      blockerP.textContent = msg.blockers;
      blockerBox.appendChild(lbl);
      blockerBox.appendChild(blockerP);
      bodyWrap.appendChild(blockerBox);
    }

    article.appendChild(avatar);
    article.appendChild(bodyWrap);
    return article;
  }

  function getFilteredMessages() {
    const msgs = Array.isArray(state.messages) ? state.messages : [];
    if (activeFilter === 'all') return msgs;
    if (activeFilter === 'unread') return msgs.filter(m => !m.isRead);
    return msgs.filter(m => m.personaRole === activeFilter);
  }

  function renderMessages(scrollToBottom) {
    if (!streamEl) return;
    const list = getFilteredMessages();
    streamEl.innerHTML = '';

    if (list.length === 0) {
      const empty = document.createElement('div');
      empty.className = 'dx-dash-stream-empty';
      empty.textContent = activeFilter === 'unread'
        ? 'All caught up - no unread updates in this channel.'
        : 'No messages match this filter yet.';
      streamEl.appendChild(empty);
      return;
    }

    list.forEach(msg => streamEl.appendChild(buildMessageElement(msg)));
    if (scrollToBottom) {
      streamEl.scrollTop = streamEl.scrollHeight;
    }
  }

  function renderChannelHeader(ch) {
    if (!ch) return;
    if (activeTicketEl) activeTicketEl.textContent = ch.ticketId || '';
    if (activeSquadEl) activeSquadEl.textContent = ch.squadName || '';
    if (activeCompanyEl) activeCompanyEl.textContent = ch.companyName || '';

    const unread = ch.unreadCount || 0;
    if (markReadBtn) markReadBtn.hidden = unread <= 0;
    if (filterUnreadNumEl) {
      filterUnreadNumEl.textContent = String(unread);
      filterUnreadNumEl.hidden = unread <= 0;
    }

    if (filterTeammateBtn) {
      const hasTeammates = Array.isArray(ch.roster) && ch.roster.some(p => p.role === 'teammate');
      filterTeammateBtn.hidden = !hasTeammates;
      if (!hasTeammates && activeFilter === 'teammate') {
        activeFilter = 'all';
        filterBtns.forEach(b => {
          const on = b.dataset.feedFilter === 'all';
          b.classList.toggle('is-active', on);
          b.setAttribute('aria-pressed', String(on));
        });
      }
    }

    const canCompose = Boolean(state.canPostReports) && ch.enrollmentStatus !== 'completed';
    if (readonlyNoteEl) readonlyNoteEl.hidden = canCompose;
    if (quickChipsEl) quickChipsEl.hidden = !canCompose;
    if (reportForm) reportForm.hidden = !canCompose;
  }

  function cancelHybridAutoRead() {
    if (autoReadTimer) {
      clearTimeout(autoReadTimer);
      autoReadTimer = null;
    }
  }

  function cancelTypingIndicator() {
    if (typingTimer) {
      clearTimeout(typingTimer);
      typingTimer = null;
    }
    if (typingEl) {
      typingEl.hidden = true;
    }
  }

  async function markChannelAsRead(scenarioCode) {
    if (!scenarioCode) return;
    cancelHybridAutoRead();
    try {
      const res = await window.dx.api('POST', `/api/team-feed/${encodeURIComponent(scenarioCode)}/read`);
      if (!res.ok || !res.data) return;

      const ch = (state.channels || []).find(c => c.scenarioCode === scenarioCode);
      if (ch) ch.unreadCount = res.data.channelUnreadCount || 0;
      if (state.overview) state.overview.totalUnreadCount = res.data.totalUnreadCount || 0;

      if (state.selectedScenarioCode === scenarioCode && Array.isArray(state.messages)) {
        state.messages.forEach(m => { m.isRead = true; });
        if (streamEl) {
          streamEl.querySelectorAll('.dx-dash-msg.is-unread').forEach(card => {
            card.classList.remove('is-unread');
            card.dataset.read = 'true';
            const pill = card.querySelector('.dx-dash-new-pill');
            if (pill) {
              pill.classList.add('is-fading');
              setTimeout(() => pill.remove(), 450);
            }
          });
        }
        renderChannelHeader(ch);
      }

      renderOverview();
    } catch { /* ignore */ }
  }

  // Hybrid auto-read: only runs while the Team Feed tab is active and visible
  function scheduleHybridAutoRead(scenarioCode) {
    cancelHybridAutoRead();
    if (activeTab !== 'feed') return;
    const ch = (state.channels || []).find(c => c.scenarioCode === scenarioCode);
    if (!ch || !(ch.unreadCount > 0) || document.hidden) return;
    autoReadTimer = setTimeout(() => {
      if (activeTab === 'feed' && state.selectedScenarioCode === scenarioCode && !document.hidden) {
        void markChannelAsRead(scenarioCode);
      }
    }, 3500);
  }

  function updateComposerStatusUI() {
    if (!reportForm) return;
    const checked = reportForm.querySelector('input[name="statusBadge"]:checked');
    const badge = checked ? checked.value : 'on_track';
    if (summaryEl) {
      summaryEl.placeholder = placeholders[badge] || placeholders.on_track;
    }
  }

  function startCooldown(seconds) {
    if (!submitBtn) return;
    clearInterval(cooldownTimer);
    cooldownRemaining = Math.max(1, seconds);
    const defaultLabel = 'Post Report';
    submitBtn.disabled = true;
    submitBtn.textContent = `Posted (${cooldownRemaining}s)`;
    cooldownTimer = setInterval(() => {
      cooldownRemaining -= 1;
      if (cooldownRemaining <= 0) {
        clearInterval(cooldownTimer);
        submitBtn.disabled = false;
        submitBtn.textContent = defaultLabel;
      } else {
        submitBtn.textContent = `Posted (${cooldownRemaining}s)`;
      }
    }, 1000);
  }

  // Bind Overview in-progress filters
  inProgressFilterBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      activeInProgressFilter = btn.dataset.inprogressFilter || 'all';
      inProgressFilterBtns.forEach(b => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
      applyInProgressFilter();
    });
  });

  // Bind Overview completed sort
  completedSortBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      const mode = btn.dataset.completedSort || 'recent';
      completedSortBtns.forEach(b => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
      sortCompletedRows(mode);
    });
  });

  filterBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      activeFilter = btn.dataset.feedFilter || 'all';
      filterBtns.forEach(b => {
        const active = b === btn;
        b.classList.toggle('is-active', active);
        b.setAttribute('aria-pressed', String(active));
      });
      renderMessages(false);
    });
  });

  if (markReadBtn) {
    markReadBtn.addEventListener('click', () => {
      if (state.selectedScenarioCode) {
        void markChannelAsRead(state.selectedScenarioCode);
      }
    });
  }

  if (summaryEl && summaryCountEl) {
    summaryEl.addEventListener('input', () => {
      summaryCountEl.textContent = `${summaryEl.value.length} / 1000`;
    });
  }

  if (reportForm) {
    reportForm.querySelectorAll('input[name="statusBadge"]').forEach(radio => {
      radio.addEventListener('change', updateComposerStatusUI);
    });

    reportForm.addEventListener('submit', async e => {
      e.preventDefault();
      if (!state.selectedScenarioCode || cooldownRemaining > 0) return;

      window.dx.clearErrors(reportForm);
      const checked = reportForm.querySelector('input[name="statusBadge"]:checked');
      const statusBadge = checked ? checked.value : 'on_track';
      const summary = summaryEl ? summaryEl.value : '';
      const blockers = '';

      const postedScenarioCode = state.selectedScenarioCode;
      window.dx.setBusy(submitBtn, true, 'Posting...');
      let res;
      try {
        res = await window.dx.api(
          'POST',
          `/api/team-feed/${encodeURIComponent(postedScenarioCode)}/status-reports`,
          { statusBadge, summary, blockers });
      } catch {
        window.dx.setBusy(submitBtn, false);
        const errBox = reportForm.querySelector('[data-form-error]');
        if (errBox) errBox.textContent = 'Network error. Please try again.';
        return;
      }

      window.dx.setBusy(submitBtn, false);

      if (!res.ok || !res.data) {
        window.dx.showErrors(reportForm, res);
        return;
      }

      const data = res.data;
      if (data.overview) state.overview = data.overview;
      if (data.channel) {
        const idx = (state.channels || []).findIndex(c => c.scenarioCode === data.channel.scenarioCode);
        if (idx >= 0) state.channels[idx] = data.channel;
      }

      if (summaryEl) summaryEl.value = '';
      if (summaryCountEl) summaryCountEl.textContent = '0 / 1000';
      updateComposerStatusUI();
      startCooldown(10);

      if (state.selectedScenarioCode !== postedScenarioCode) {
        renderOverview();
        return;
      }

      if (data.statusReport) {
        state.messages = [...(state.messages || []), data.statusReport];
      }

      renderOverview();
      renderChannelHeader(getSelectedChannel());
      renderMessages(true);

      if (data.teamReply && typingEl && typingTextEl) {
        cancelTypingIndicator();
        typingTextEl.textContent = `${data.teamReply.authorName} (${data.teamReply.authorTitle}) is typing...`;
        typingEl.hidden = false;
        const stream = typingEl.previousElementSibling;
        if (stream) {
          stream.scrollTop = stream.scrollHeight;
        }
        typingTimer = setTimeout(() => {
          typingTimer = null;
          typingEl.hidden = true;
          if (state.selectedScenarioCode !== postedScenarioCode) return;
          state.messages = [...(state.messages || []), data.teamReply];
          renderOverview();
          renderChannelHeader(getSelectedChannel());
          renderMessages(true);
          scheduleHybridAutoRead(postedScenarioCode);
        }, 1200);
      }
    });
  }

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden && activeTab === 'feed' && state.selectedScenarioCode) {
      scheduleHybridAutoRead(state.selectedScenarioCode);
    } else {
      cancelHybridAutoRead();
    }
  });

  // Localize server-rendered UTC timestamps into the browser timezone
  function localizeTimestamps() {
    document.querySelectorAll('time[datetime]').forEach(el => {
      const iso = el.getAttribute('datetime');
      if (!iso) return;
      const d = new Date(iso);
      if (Number.isNaN(d.getTime())) return;
      const prefix = el.dataset.timePrefix || '';
      const fmt = el.dataset.timeFormat || 'short';
      const formatted = fmt === 'date'
        ? d.toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' })
        : d.toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' });
      el.textContent = `${prefix}${formatted}`;
    });
  }

  localizeTimestamps();
  renderOverview();
  renderProgressMetrics();
  updateComposerStatusUI();
  if (activeTab === 'feed' && state.selectedScenarioCode) {
    scheduleHybridAutoRead(state.selectedScenarioCode);
  }
})();

(function () {
  const personaRail = document.getElementById('dash-persona-rail');
  if (personaRail) {
    personaRail.addEventListener('click', e => {
      const btn = e.target.closest('[data-persona-channel]');
      if (!btn) return;
      const role = btn.dataset.personaChannel || 'all';
      personaRail.querySelectorAll('[data-persona-channel]').forEach(el => {
        const active = el === btn;
        el.classList.toggle('is-active', active);
        el.setAttribute('aria-selected', String(active));
      });
      const filterBtn = document.querySelector(`[data-feed-filter="${role}"]`);
      if (filterBtn) filterBtn.click();
    });
  }

  document.addEventListener('click', e => {
    const chip = e.target.closest('[data-quick-badge]');
    if (!chip) return;
    const summary = document.getElementById('dash-report-summary');
    const badge = chip.dataset.quickBadge || 'on_track';
    const text = chip.dataset.quickText || '';
    if (summary) {
      summary.value = text;
      summary.dispatchEvent(new Event('input', { bubbles: true }));
    }
    const radio = document.querySelector(`input[name="statusBadge"][value="${badge}"]`);
    if (radio) {
      radio.checked = true;
      radio.dispatchEvent(new Event('change', { bubbles: true }));
    }
    const form = document.getElementById('dash-report-form') || chip.closest('form');
    if (form && !form.hidden && typeof form.requestSubmit === 'function') form.requestSubmit();
  });
})();
