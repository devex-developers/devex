(function () {
  const bootstrapEl = document.getElementById('dashboard-bootstrap');
  if (!bootstrapEl || !window.dx) return;

  let state;
  try {
    state = JSON.parse(bootstrapEl.textContent || '{}');
  } catch {
    return;
  }

  const statActiveEl = document.getElementById('dash-stat-active');
  const statPausedEl = document.getElementById('dash-stat-paused');
  const statUnreadEl = document.getElementById('dash-stat-unread');
  const statReportsEl = document.getElementById('dash-stat-reports');
  const statXpEl = document.getElementById('dash-stat-xp');
  const statCompletedEl = document.getElementById('dash-stat-completed');
  const heroWorkspaceCtaEl = document.getElementById('dash-hero-workspace-cta');

  const channelListEl = document.getElementById('dash-channel-list');
  const rosterTicketEl = document.getElementById('dash-roster-ticket');
  const sprintGoalEl = document.getElementById('dash-sprint-goal');
  const rosterListEl = document.getElementById('dash-roster-list');
  const workspaceLinkEl = document.getElementById('dash-workspace-link');

  const activeTicketEl = document.getElementById('dash-active-ticket');
  const activeCompanyEl = document.getElementById('dash-active-company');
  const activeTitleEl = document.getElementById('dash-active-title');
  const markReadBtn = document.getElementById('dash-mark-read-btn');
  const filterUnreadNumEl = document.getElementById('dash-filter-unread-num');
  const filterBtns = Array.from(document.querySelectorAll('[data-feed-filter]'));

  const streamEl = document.getElementById('dash-feed-stream');
  const typingEl = document.getElementById('dash-typing-indicator');
  const typingTextEl = document.getElementById('dash-typing-text');

  const readonlyNoteEl = document.getElementById('dash-readonly-note');
  const reportForm = document.getElementById('dash-report-form');
  const summaryEl = document.getElementById('dash-report-summary');
  const summaryCountEl = document.getElementById('dash-summary-count');
  const blockersWrapEl = document.getElementById('dash-blockers-wrap');
  const blockersEl = document.getElementById('dash-report-blockers');
  const toggleBlockersBtn = document.getElementById('dash-toggle-blockers');
  const submitBtn = document.getElementById('dash-submit-btn');

  let activeFilter = 'all';
  let autoReadTimer = null;
  let cooldownTimer = null;
  let cooldownRemaining = 0;
  let blockersOverride = null;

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
  }

  function renderOverview() {
    const ov = state.overview || {};
    if (statActiveEl) statActiveEl.textContent = String(ov.activeCount || 0);
    if (statPausedEl) statPausedEl.textContent = `${ov.pausedCount || 0} paused`;
    if (statUnreadEl) statUnreadEl.textContent = String(ov.totalUnreadCount || 0);
    if (statReportsEl) statReportsEl.textContent = String(ov.totalStatusReportsCount || 0);
    if (statXpEl) statXpEl.textContent = String(ov.earnedXp || 0);
    if (statCompletedEl) statCompletedEl.textContent = `${ov.completedCount || 0} completed`;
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
    if (rosterTicketEl) rosterTicketEl.textContent = ch.ticketId;
    if (sprintGoalEl) sprintGoalEl.textContent = ch.sprintGoal;
    const wsUrl = `/simulations/${encodeURIComponent(ch.scenarioCode)}/workspace`;
    if (workspaceLinkEl) workspaceLinkEl.href = wsUrl;
    if (heroWorkspaceCtaEl) {
      heroWorkspaceCtaEl.href = wsUrl;
      heroWorkspaceCtaEl.textContent = `Open ${ch.ticketId} Workspace →`;
    }

    if (!rosterListEl) return;
    rosterListEl.innerHTML = '';
    (ch.roster || []).forEach(member => {
      const li = document.createElement('li');
      li.className = 'dx-dash-roster-item';

      const avatar = document.createElement('span');
      avatar.className = `dx-dash-avatar dx-dash-avatar--${member.role}`;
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
    youAvatar.className = 'dx-dash-avatar dx-dash-avatar--learner';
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

    const rolePill = document.createElement('span');
    rolePill.className = `dx-dash-role-pill dx-dash-role-pill--${msg.personaRole}`;
    rolePill.textContent = msg.authorTitle;
    authorWrap.appendChild(rolePill);

    if (isReport && msg.statusBadge) {
      const statusLabels = { on_track: 'On Track', blocked: 'Blocked', ready_for_review: 'Ready for Review' };
      const statusPill = document.createElement('span');
      statusPill.className = `dx-dash-status-pill dx-dash-status-pill--${msg.statusBadge}`;
      statusPill.textContent = statusLabels[msg.statusBadge] || msg.statusBadge;
      authorWrap.appendChild(statusPill);
    } else if (msg.triggerLabel) {
      const triggerPill = document.createElement('span');
      triggerPill.className = 'dx-dash-trigger-pill';
      triggerPill.textContent = msg.triggerLabel;
      authorWrap.appendChild(triggerPill);
    }

    if (!msg.isRead) {
      const newPill = document.createElement('span');
      newPill.className = 'dx-dash-new-pill';
      newPill.textContent = 'NEW';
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
    if (activeTicketEl) activeTicketEl.textContent = ch.ticketId;
    if (activeCompanyEl) activeCompanyEl.textContent = `${ch.companyName} · ${ch.squadName}`;
    if (activeTitleEl) activeTitleEl.textContent = ch.scenarioTitle;

    const unread = ch.unreadCount || 0;
    if (markReadBtn) markReadBtn.hidden = unread <= 0;
    if (filterUnreadNumEl) {
      filterUnreadNumEl.textContent = String(unread);
      filterUnreadNumEl.hidden = unread <= 0;
    }

    const canCompose = Boolean(state.canPostReports) && ch.enrollmentStatus !== 'completed';
    if (readonlyNoteEl) readonlyNoteEl.hidden = canCompose;
    if (reportForm) reportForm.hidden = !canCompose;
  }

  function cancelHybridAutoRead() {
    if (autoReadTimer) {
      clearTimeout(autoReadTimer);
      autoReadTimer = null;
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

  // Hybrid auto-read: keep NEW pills visible for 3.5s so learners notice fresh updates, then auto-mark read
  function scheduleHybridAutoRead(scenarioCode) {
    cancelHybridAutoRead();
    const ch = (state.channels || []).find(c => c.scenarioCode === scenarioCode);
    if (!ch || !(ch.unreadCount > 0) || document.hidden) return;
    autoReadTimer = setTimeout(() => {
      if (state.selectedScenarioCode === scenarioCode && !document.hidden) {
        void markChannelAsRead(scenarioCode);
      }
    }, 3500);
  }

  async function selectChannel(scenarioCode) {
    if (!scenarioCode || scenarioCode === state.selectedScenarioCode) return;
    cancelHybridAutoRead();

    try {
      const res = await window.dx.api('GET', `/api/team-feed/${encodeURIComponent(scenarioCode)}`);
      if (!res.ok || !res.data) return;

      state.selectedScenarioCode = res.data.channel.scenarioCode;
      state.messages = res.data.messages || [];
      if (res.data.overview) state.overview = res.data.overview;
      const idx = (state.channels || []).findIndex(c => c.scenarioCode === state.selectedScenarioCode);
      if (idx >= 0) state.channels[idx] = res.data.channel;

      const url = new URL(window.location.href);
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
        ? 'Hide blockers note'
        : '+ Add blockers note';
    }
  }

  function startCooldown(seconds) {
    if (!submitBtn) return;
    clearInterval(cooldownTimer);
    cooldownRemaining = Math.max(1, seconds);
    const defaultLabel = 'Post Status Report';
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

  // Bind events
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

      window.dx.setBusy(submitBtn, true, 'Posting...');
      let res;
      try {
        res = await window.dx.api(
          'POST',
          `/api/team-feed/${encodeURIComponent(state.selectedScenarioCode)}/status-reports`,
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

      if (data.statusReport) {
        state.messages = [...(state.messages || []), data.statusReport];
      }

      if (summaryEl) summaryEl.value = '';
      if (summaryCountEl) summaryCountEl.textContent = '0 / 1000';
      if (blockersEl) blockersEl.value = '';
      blockersOverride = null;
      updateComposerStatusUI();

      renderOverview();
      renderChannels();
      renderChannelHeader(getSelectedChannel());
      renderMessages(true);
      startCooldown(10);

      if (data.teamReply && typingEl && typingTextEl) {
        typingTextEl.textContent = `${data.teamReply.authorName} (${data.teamReply.authorTitle}) is typing...`;
        typingEl.hidden = false;
        setTimeout(() => {
          typingEl.hidden = true;
          state.messages = [...(state.messages || []), data.teamReply];
          renderOverview();
          renderChannels();
          renderChannelHeader(getSelectedChannel());
          renderMessages(true);
          scheduleHybridAutoRead(state.selectedScenarioCode);
        }, 1200);
      }
    });
  }

  document.addEventListener('visibilitychange', () => {
    if (!document.hidden && state.selectedScenarioCode) {
      scheduleHybridAutoRead(state.selectedScenarioCode);
    } else {
      cancelHybridAutoRead();
    }
  });

  renderOverview();
  renderChannels();
  updateComposerStatusUI();
  if (state.selectedScenarioCode) {
    scheduleHybridAutoRead(state.selectedScenarioCode);
  }
})();
