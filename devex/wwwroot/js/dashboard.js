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
  const heroWorkspaceCtaEl = document.getElementById('dash-hero-workspace-cta');

  // Top-level tabs
  const tabBtns = Array.from(document.querySelectorAll('[data-dash-tab]'));
  const overviewPanel = document.getElementById('dash-panel-overview');
  const feedPanel = document.getElementById('dash-panel-feed');
  const tabUnreadBadge = document.getElementById('dash-tab-unread');

  // Overview controls
  const inProgressFilterBtns = Array.from(document.querySelectorAll('[data-inprogress-filter]'));
  const inProgressGridEl = document.getElementById('ov-inprogress-grid');
  const completedSortBtns = Array.from(document.querySelectorAll('[data-completed-sort]'));
  const completedListEl = document.getElementById('ov-completed-list');

  // Team Feed elements
  const teamShellEl = document.getElementById('dash-team-shell');
  const channelSearchEl = document.getElementById('dash-channel-search');
  const infoToggleBtn = document.getElementById('dash-info-toggle');
  const infoRailEl = document.getElementById('dash-team-info-rail');
  const activeGoalBlockEl = document.getElementById('dash-active-goal-block');
  const activeGoalEl = document.getElementById('dash-active-goal');
  const channelListEl = document.getElementById('dash-channel-list');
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
  const blockersWrapEl = document.getElementById('dash-blockers-wrap');
  const blockersEl = document.getElementById('dash-report-blockers');
  const toggleBlockersBtn = document.getElementById('dash-toggle-blockers');
  const submitBtn = document.getElementById('dash-submit-btn');

  let activeTab = state.activeTab === 'feed' ? 'feed' : 'overview';
  let activeInProgressFilter = 'all';
  let activeFilter = 'all';
  let autoReadTimer = null;
  let typingTimer = null;
  let cooldownTimer = null;
  let cooldownRemaining = 0;
  let blockersOverride = null;

  const placeholders = {
    on_track: "Share what you completed, what you're testing next, or any findings...",
    blocked: 'Describe where you are stuck and what you have tried so far...',
    ready_for_review: 'Summarize your implementation and confirm your unit test results...'
  };

  function formatDuration(totalSeconds) {
    const secs = Math.max(0, Number(totalSeconds) || 0);
    if (secs < 60) return '< 1m';
    const totalMinutes = Math.floor(secs / 60);
    if (totalMinutes < 60) return `${totalMinutes}m`;
    const hours = Math.floor(totalMinutes / 60);
    const mins = totalMinutes % 60;
    return mins > 0 ? `${hours}h ${mins}m` : `${hours}h`;
  }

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
      if (!isKpiMetric) {
        tabUnreadBadge.hidden = unread <= 0;
      } else {
        tabUnreadBadge.hidden = false;
      }
    }
    const recentUnreadPill = document.getElementById('ov-recent-unread-pill');
    if (recentUnreadPill) {
      recentUnreadPill.textContent = `${unread} unread`;
      recentUnreadPill.hidden = unread <= 0;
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
    const statCompletionBarEl = document.getElementById('dash-stat-completion-bar');
    if (statCompletionBarEl) {
      statCompletionBarEl.style.width = `${Math.max(0, Math.min(100, prog.completionRatePercent || 0))}%`;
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
    const xpPct = Math.round(((xp % 500) * 100) / 500);
    if (statXpEl) statXpEl.textContent = String(xp);
    if (statXpSubEl) {
      statXpSubEl.textContent = `Level ${lvl}`;
      statXpSubEl.title = `${xp % 500} / 500 XP to Level ${lvl + 1}`;
    }
    const statXpBarEl = document.getElementById('dash-stat-xp-bar');
    if (statXpBarEl) {
      statXpBarEl.style.width = `${Math.max(0, Math.min(100, xpPct))}%`;
    }

    const primaryActive = Array.isArray(state.progress.inProgressSimulations)
      ? state.progress.inProgressSimulations[0]
      : null;
    if (heroWorkspaceCtaEl && primaryActive) {
      heroWorkspaceCtaEl.href = `/simulations/${encodeURIComponent(primaryActive.scenarioCode)}/workspace`;
      heroWorkspaceCtaEl.textContent = primaryActive.enrollmentStatus === 'paused'
        ? `Resume ${primaryActive.ticketId}`
        : `Continue ${primaryActive.ticketId}`;
    }
  }

  function setActiveTab(nextTab, syncUrl) {
    const resolved = nextTab === 'feed' ? 'feed' : 'overview';
    activeTab = resolved;

    tabBtns.forEach(btn => {
      const isSelected = btn.dataset.dashTab === resolved;
      btn.classList.toggle('is-active', isSelected);
      btn.setAttribute('aria-selected', String(isSelected));
    });

    if (overviewPanel) overviewPanel.hidden = resolved !== 'overview';
    if (feedPanel) feedPanel.hidden = resolved !== 'feed';

    if (syncUrl) {
      const url = new URL(window.location.href);
      if (resolved === 'feed') {
        url.searchParams.set('tab', 'feed');
      } else {
        url.searchParams.delete('tab');
        url.searchParams.delete('scenario');
      }
      window.history.replaceState({}, '', url.toString());
    }

    if (resolved === 'feed' && state.selectedScenarioCode) {
      scheduleHybridAutoRead(state.selectedScenarioCode);
    } else {
      cancelHybridAutoRead();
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

  function showCardToggleError(card, message) {
    if (!card) return;
    let errEl = card.querySelector('.dx-prog-error');
    if (!errEl) {
      errEl = document.createElement('p');
      errEl.className = 'dx-form-error dx-prog-error';
      errEl.setAttribute('role', 'alert');
      errEl.style.marginTop = '8px';
      errEl.style.marginBottom = '0';
      card.appendChild(errEl);
    }
    errEl.textContent = message;
  }

  function clearCardToggleError(card) {
    const errEl = card && card.querySelector('.dx-prog-error');
    if (errEl) errEl.remove();
  }

  async function toggleEnrollmentPauseResume(btn) {
    const code = btn.dataset.enrollmentToggle;
    const action = btn.dataset.nextAction;
    if (!code || (action !== 'pause' && action !== 'resume')) return;

    const card = btn.closest('.dx-prog-card');
    clearCardToggleError(card);
    window.dx.setBusy(btn, true, action === 'pause' ? 'Pausing...' : 'Resuming...');
    try {
      const res = await window.dx.api('POST', `/api/enrollments/${encodeURIComponent(code)}/${action}`);
      if (!res.ok) {
        window.dx.setBusy(btn, false);
        showCardToggleError(card, (res.data && res.data.error) || `Unable to ${action} simulation. Please try again.`);
        return;
      }

      const nextStatus = action === 'pause' ? 'paused' : 'active';
      if (card) {
        card.dataset.simStatus = nextStatus;
        card.classList.toggle('dx-prog-card--active', nextStatus === 'active');
        card.classList.toggle('dx-prog-card--paused', nextStatus === 'paused');
        const statusPill = card.querySelector('.dx-st');
        if (statusPill) {
          statusPill.className = `dx-st dx-st--${nextStatus}`;
          statusPill.textContent = nextStatus === 'paused' ? 'Paused' : 'Active';
        }
      }

      btn.dataset.nextAction = nextStatus === 'paused' ? 'resume' : 'pause';
      btn.disabled = false;
      btn.textContent = nextStatus === 'paused' ? 'Resume' : 'Pause';

      // Refresh aggregated metrics & unread team feed notifications from server
      const [progRes, unreadRes] = await Promise.all([
        window.dx.api('GET', '/api/dashboard/progress'),
        window.dx.api('GET', '/api/team-feed/unread-count')
      ]);

      if (progRes.ok && progRes.data) {
        state.progress = progRes.data;
        renderProgressMetrics();
        const updatedSim = (progRes.data.inProgressSimulations || []).find(s => s.scenarioCode === code);
        if (updatedSim && card) {
          const stageEl = card.querySelector('.dx-prog-stage');
          const pctEl = card.querySelector('.dx-prog-pct');
          const barFill = card.querySelector('.dx-prog-track i');
          const barWrap = card.querySelector('.dx-prog-track');
          if (stageEl) stageEl.textContent = updatedSim.currentStageLabel;
          if (pctEl) pctEl.textContent = `${updatedSim.progressPercent}%`;
          if (barFill) barFill.style.width = `${updatedSim.progressPercent}%`;
          if (barWrap) barWrap.setAttribute('aria-valuenow', String(updatedSim.progressPercent));
          const stats = card.querySelectorAll('.dx-prog-stats dd');
          if (stats.length >= 4) {
            stats[3].textContent = formatDuration(updatedSim.elapsedSeconds);
          }
        }
      }
      if (Array.isArray(state.channels)) {
        const ch = state.channels.find(c => c.scenarioCode === code);
        if (ch) {
          ch.enrollmentStatus = nextStatus;
          if (channelListEl) {
            const chBtn = channelListEl.querySelector(`[data-channel-code="${CSS.escape(code)}"]`);
            const chSt = chBtn && chBtn.querySelector('.dx-st');
            if (chSt) {
              chSt.className = `dx-st dx-st--${nextStatus}`;
              chSt.textContent = nextStatus === 'paused' ? 'Paused' : 'Active';
            }
          }
        }
      }
      if (unreadRes.ok && unreadRes.data && typeof unreadRes.data.unreadCount === 'number') {
        if (!state.overview) state.overview = {};
        state.overview.totalUnreadCount = unreadRes.data.unreadCount;
        syncNavBadge();
      }
      applyInProgressFilter();
    } catch {
      window.dx.setBusy(btn, false);
      showCardToggleError(card, `Network error while trying to ${action} simulation.`);
    }
  }

  // Team Feed rendering
  function renderOverview() {
    syncNavBadge();
  }

  function renderChannels() {
    if (!channelListEl || !Array.isArray(state.channels)) return;
    Array.from(channelListEl.querySelectorAll('[data-channel-code]')).forEach(btn => {
      const code = btn.dataset.channelCode;
      const ch = state.channels.find(c => c.scenarioCode === code);
      const isSelected = code === state.selectedScenarioCode;
      btn.classList.toggle('is-active', isSelected);
      btn.setAttribute('aria-selected', String(isSelected));
      if (ch) {
        const unreadBadge = btn.querySelector('[data-channel-unread]');
        if (unreadBadge) {
          unreadBadge.textContent = String(ch.unreadCount || 0);
          unreadBadge.hidden = !(ch.unreadCount > 0);
        }
      }
    });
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
    if (activeGoalEl && activeGoalBlockEl) {
      const goal = (ch.sprintGoal || '').trim();
      activeGoalEl.textContent = goal;
      activeGoalBlockEl.hidden = !goal;
    }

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

      renderChannels();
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

  async function selectChannel(scenarioCode) {
    if (!scenarioCode || scenarioCode === state.selectedScenarioCode) return;
    cancelHybridAutoRead();
    cancelTypingIndicator();

    try {
      const res = await window.dx.api('GET', `/api/team-feed/${encodeURIComponent(scenarioCode)}`);
      if (!res.ok || !res.data) return;

      state.selectedScenarioCode = res.data.channel.scenarioCode;
      state.messages = res.data.messages || [];
      if (res.data.overview) state.overview = res.data.overview;
      const idx = (state.channels || []).findIndex(c => c.scenarioCode === state.selectedScenarioCode);
      if (idx >= 0) state.channels[idx] = res.data.channel;

      const url = new URL(window.location.href);
      url.searchParams.delete('tab');
      url.searchParams.set('scenario', state.selectedScenarioCode);
      window.history.replaceState({}, '', url.toString());

      renderOverview();
      renderChannels();
      renderRoster(res.data.channel);
      renderChannelHeader(res.data.channel);
      renderMessages(true);
      scheduleHybridAutoRead(state.selectedScenarioCode);
    } catch { /* ignore */ }
  }

  function updateComposerStatusUI() {
    if (!reportForm) return;
    const checked = reportForm.querySelector('input[name="statusBadge"]:checked');
    const badge = checked ? checked.value : 'on_track';
    if (summaryEl) {
      summaryEl.placeholder = placeholders[badge] || placeholders.on_track;
    }
    const isBlocked = badge === 'blocked';
    const shouldShowBlockers = blockersOverride !== null ? blockersOverride : isBlocked;
    if (blockersWrapEl) {
      blockersWrapEl.hidden = !shouldShowBlockers;
    }
    if (toggleBlockersBtn) {
      toggleBlockersBtn.textContent = shouldShowBlockers
        ? 'Hide blockers'
        : '+ Blockers';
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

  // Bind top-level tabs
  tabBtns.forEach(btn => {
    btn.addEventListener('click', () => {
      setActiveTab(btn.dataset.dashTab || 'overview', true);
    });
  });

  // Quick-jump triggers from Overview's Recent Team Updates card
  document.querySelectorAll('[data-open-team-feed]').forEach(trigger => {
    trigger.addEventListener('click', () => {
      setActiveTab('feed', true);
    });
  });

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

  // Bind quick Pause/Resume on in-progress cards
  if (inProgressGridEl) {
    inProgressGridEl.addEventListener('click', e => {
      const btn = e.target.closest('[data-enrollment-toggle]');
      if (btn) void toggleEnrollmentPauseResume(btn);
    });
  }

  // Bind Team Feed events
  if (channelSearchEl && channelListEl) {
    channelSearchEl.addEventListener('input', () => {
      const q = channelSearchEl.value.trim().toLowerCase();
      Array.from(channelListEl.querySelectorAll('[data-channel-code]')).forEach(btn => {
        const hay = (btn.dataset.channelSearch || btn.textContent || '').toLowerCase();
        btn.hidden = Boolean(q) && !hay.includes(q);
      });
    });
  }

  if (infoToggleBtn && teamShellEl && infoRailEl) {
    infoToggleBtn.addEventListener('click', () => {
      const collapsed = teamShellEl.classList.toggle('is-info-collapsed');
      infoToggleBtn.setAttribute('aria-expanded', String(!collapsed));
      infoRailEl.hidden = collapsed;
    });
  }

  if (channelListEl) {
    channelListEl.addEventListener('click', e => {
      const btn = e.target.closest('[data-channel-code]');
      if (btn) void selectChannel(btn.dataset.channelCode);
    });
  }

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
      radio.addEventListener('change', () => {
        blockersOverride = null;
        updateComposerStatusUI();
      });
    });

    if (toggleBlockersBtn) {
      toggleBlockersBtn.addEventListener('click', () => {
        const isCurrentlyVisible = blockersWrapEl && !blockersWrapEl.hidden;
        blockersOverride = !isCurrentlyVisible;
        updateComposerStatusUI();
      });
    }

    reportForm.addEventListener('submit', async e => {
      e.preventDefault();
      if (!state.selectedScenarioCode || cooldownRemaining > 0) return;

      window.dx.clearErrors(reportForm);
      const checked = reportForm.querySelector('input[name="statusBadge"]:checked');
      const statusBadge = checked ? checked.value : 'on_track';
      const summary = summaryEl ? summaryEl.value : '';
      const blockers = blockersWrapEl && !blockersWrapEl.hidden && blockersEl ? blockersEl.value : '';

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
      if (blockersEl) blockersEl.value = '';
      blockersOverride = null;
      updateComposerStatusUI();
      startCooldown(10);

      if (state.selectedScenarioCode !== postedScenarioCode) {
        renderOverview();
        renderChannels();
        return;
      }

      if (data.statusReport) {
        state.messages = [...(state.messages || []), data.statusReport];
      }

      renderOverview();
      renderChannels();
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
          renderChannels();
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
  renderChannels();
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
