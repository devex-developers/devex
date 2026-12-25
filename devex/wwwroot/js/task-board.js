(function () {
  const root = document.getElementById('task-board-root');
  if (!root) return;

  const scenarioCode = root.dataset.scenarioCode || '';
  const bootstrapNode = document.getElementById('task-board-bootstrap');
  const kanbanEl = document.getElementById('kanban-board');
  const ownerFilterEl = document.getElementById('board-owner-filter');
  const searchInput = document.getElementById('board-search');
  const errorEl = document.getElementById('board-error');
  const enrollmentPillEl = document.getElementById('board-enrollment-pill');

  const progressSummaryEl = document.getElementById('board-progress-summary');
  const progressPctEl = document.getElementById('board-progress-pct');
  const progressBarEl = document.getElementById('board-progressbar');
  const progressFillEl = document.getElementById('board-progress-fill');

  const drawer = document.getElementById('task-detail-drawer');
  const backdrop = document.getElementById('task-drawer-backdrop');
  const modalKey = document.getElementById('task-modal-key');
  const modalReq = document.getElementById('task-modal-req');
  const modalTitle = document.getElementById('task-modal-title');
  const modalWorkspaceLink = document.getElementById('task-modal-workspace-link');
  const modalStatus = document.getElementById('task-modal-status');
  const modalStatusBtns = modalStatus ? Array.from(modalStatus.querySelectorAll('[data-drawer-status]')) : [];
  const modalReadonlyStatus = document.getElementById('task-modal-readonly-status');
  const modalActionsRow = document.getElementById('task-modal-actions-row');
  const modalSubStatus = document.getElementById('task-modal-substatus');
  const modalBlockBtn = document.getElementById('task-modal-block-btn');
  const modalClaimBtn = document.getElementById('task-modal-claim-btn');
  const modalUnassignBtn = document.getElementById('task-modal-unassign-btn');
  const modalAssignee = document.getElementById('task-modal-assignee');
  const modalAssigneeAvatar = document.getElementById('task-modal-assignee-avatar');
  const modalDue = document.getElementById('task-modal-due');
  const modalUpdated = document.getElementById('task-modal-updated');
  const modalDesc = document.getElementById('task-modal-desc');
  const modalCriteriaSec = document.getElementById('task-modal-criteria-sec');
  const modalCriteria = document.getElementById('task-modal-criteria');
  const modalTimelineStatus = document.getElementById('task-modal-timeline-status');
  const modalHistory = document.getElementById('task-modal-history');
  const modalClose = document.getElementById('task-modal-close');

  const toastEl = document.getElementById('board-toast');
  const toastTitle = document.getElementById('board-toast-title');
  const toastMsg = document.getElementById('board-toast-msg');

  const playerName = (drawer && drawer.dataset.playerName) || 'You';
  const playerInitials = (drawer && drawer.dataset.playerInitials) || 'DX';

  const STATUS_ORDER = ['todo', 'in_progress', 'in_review', 'done'];
  const STATUS_LABELS = {
    todo: 'To Do',
    in_progress: 'In Progress',
    in_review: 'In Review',
    done: 'Done'
  };
  const EMPTY_HINTS = {
    todo: 'No issues in To Do.',
    in_progress: 'Drag an issue here when you start working.',
    in_review: 'Move issues here when ready for review.',
    done: 'Completed issues will appear here.'
  };
  const KIND_LABELS = {
    status_change: 'Status',
    submission: 'Submission',
    pr_review: 'PR Review',
    team_message: 'Team'
  };
  const ROLE_LABELS = {
    learner: 'Learner',
    tech_lead: 'Tech Lead',
    qa_tester: 'QA Tester',
    project_manager: 'Project Manager',
    teammate: 'Teammate'
  };

  function formatActorRole(role) {
    if (!role) return '';
    const key = String(role).trim().toLowerCase();
    return ROLE_LABELS[key] || role;
  }

  let tasks = [];
  let progress = {
    totalTasks: 0,
    todoCount: 0,
    inProgressCount: 0,
    inReviewCount: 0,
    doneCount: 0,
    completionPercent: 0
  };
  let isReadOnly = false;
  let activeOwnerFilter = 'all';
  let openTaskId = null;
  let draggedTaskId = null;
  let toastTimer = null;
  let timelineSeq = 0;
  const inFlightIds = new Set();

  try {
    if (bootstrapNode && bootstrapNode.textContent) {
      const parsed = JSON.parse(bootstrapNode.textContent);
      if (Array.isArray(parsed.tasks)) tasks = parsed.tasks;
      if (parsed.progress) progress = parsed.progress;
      isReadOnly = Boolean(parsed.isReadOnlyArchive || (parsed.enrollment && parsed.enrollment.status === 'completed'));
    }
  } catch {
    // Fallback to server-rendered DOM if JSON parsing fails.
  }

  sortTasks();

  function sortTasks() {
    tasks.sort((a, b) => {
      const orderDiff = (a.sortOrder || 0) - (b.sortOrder || 0);
      if (orderDiff !== 0) return orderDiff;
      return String(a.taskKey || '').localeCompare(String(b.taskKey || ''));
    });
  }

  function escapeHtml(value) {
    return String(value ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function formatDateTime(iso) {
    if (!iso) return '-';
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return iso;
    return d.toLocaleString(undefined, {
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit'
    });
  }

  function formatFullDateTime(iso) {
    if (!iso) return '-';
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return iso;
    return d.toLocaleString(undefined, {
      year: 'numeric',
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit'
    });
  }

  function isOverdue(task) {
    if (!task || task.status === 'done' || !task.dueAt) return false;
    const due = new Date(task.dueAt);
    return !Number.isNaN(due.getTime()) && due.getTime() < Date.now();
  }

  function canMoveTask(task) {
    if (!task || isReadOnly) return false;
    if (task.ownerKind === 'teammate') return false;
    return !inFlightIds.has(task.id);
  }

  function subStatusInfo(subStatus) {
    if (subStatus === 'changes_requested') {
      return { text: 'Changes Requested', cls: 'dx-task-subbadge--changes' };
    }
    if (subStatus === 'blocked') {
      return { text: 'Blocked', cls: 'dx-task-subbadge--blocked' };
    }
    return null;
  }

  function subStatusHtml(subStatus) {
    const info = subStatusInfo(subStatus);
    if (!info) return '';
    return `<span class="dx-task-subbadge ${info.cls}">${info.text}</span>`;
  }

  function findTask(idOrKey) {
    if (!idOrKey) return null;
    const target = String(idOrKey).trim().toLowerCase();
    return tasks.find(t =>
      String(t.id || '').toLowerCase() === target ||
      String(t.taskKey || '').toLowerCase() === target
    ) || null;
  }

  function upsertTask(updatedTask) {
    const idx = tasks.findIndex(t => t.id === updatedTask.id);
    if (idx >= 0) {
      tasks[idx] = updatedTask;
    } else {
      tasks.push(updatedTask);
    }
    sortTasks();
  }

  function getFilteredTasks() {
    const term = (searchInput ? searchInput.value : '').trim().toLowerCase();
    return tasks.filter(t => {
      if (activeOwnerFilter === 'learner' && t.ownerKind !== 'learner') return false;
      if (activeOwnerFilter === 'unassigned' && t.ownerKind !== 'unassigned') return false;
      if (activeOwnerFilter.startsWith('mate:')) {
        const personaId = activeOwnerFilter.slice(5);
        if (t.ownerKind !== 'teammate' || t.assigneePersonaId !== personaId) return false;
      }
      if (!term) return true;
      const hay = `${t.taskKey || ''} ${t.requirementId || ''} ${t.title || ''} ${t.description || ''}`.toLowerCase();
      return hay.includes(term);
    });
  }

  function renderOwnerStrip() {
    if (!ownerFilterEl) return;
    const seenMates = new Map();
    tasks.forEach(t => {
      if (t.ownerKind === 'teammate' && t.assigneePersonaId && !seenMates.has(t.assigneePersonaId)) {
        seenMates.set(t.assigneePersonaId, {
          id: t.assigneePersonaId,
          name: t.assigneeName || 'Teammate',
          initials: t.assigneeInitials || 'TM'
        });
      }
    });

    const buttons = [
      { key: 'all', label: 'All', title: 'All squad tickets' },
      { key: 'learner', label: 'You', title: `Assigned to ${playerName}` },
      { key: 'unassigned', label: 'Unassigned', title: 'Unassigned backlog tickets' }
    ];
    seenMates.forEach(mate => {
      buttons.push({
        key: `mate:${mate.id}`,
        label: mate.initials,
        title: `Assigned to ${mate.name} (read-only)`,
        isAvatar: true,
        isMate: true
      });
    });

    ownerFilterEl.innerHTML = buttons.map(b => {
      const activeCls = activeOwnerFilter === b.key ? ' is-active' : '';
      const avatarCls = b.isAvatar ? ' dx-owner-chip--avatar' : '';
      const mateCls = b.isMate ? ' is-mate' : '';
      return `<button type="button" class="dx-owner-chip${avatarCls}${mateCls}${activeCls}" data-owner-filter="${escapeHtml(b.key)}" title="${escapeHtml(b.title)}" aria-pressed="${activeOwnerFilter === b.key}">${escapeHtml(b.label)}</button>`;
    }).join('');
  }

  function hideToast() {
    if (!toastEl) return;
    clearTimeout(toastTimer);
    toastEl.classList.remove('is-show');
    toastEl.hidden = true;
  }

  function showToast(title, message, isError) {
    if (!toastEl) return;
    if (toastTitle) toastTitle.textContent = title;
    if (toastMsg) toastMsg.textContent = message;
    toastEl.classList.toggle('is-error', Boolean(isError));
    toastEl.hidden = false;
    toastEl.classList.remove('is-show');
    void toastEl.offsetWidth;
    toastEl.classList.add('is-show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(hideToast, isError ? 4200 : 3000);
  }

  if (toastEl) {
    const closeBtn = toastEl.querySelector('[data-toast-close]');
    if (closeBtn) closeBtn.addEventListener('click', hideToast);
  }

  function computeLocalCounts() {
    const counts = { todo: 0, in_progress: 0, in_review: 0, done: 0 };
    tasks.forEach(t => {
      if (t.isLearnerEligible === false) return;
      if (counts[t.status] !== undefined) counts[t.status] += 1;
    });
    const total = counts.todo + counts.in_progress + counts.in_review + counts.done;
    const pct = total > 0 ? Math.round((counts.done / total) * 100) : 0;
    return {
      totalTasks: total,
      todoCount: counts.todo,
      inProgressCount: counts.in_progress,
      inReviewCount: counts.in_review,
      doneCount: counts.done,
      completionPercent: pct
    };
  }

  function updateProgressUi(nextProgress) {
    if (!nextProgress) return;
    progress = nextProgress;

    if (progressSummaryEl) {
      progressSummaryEl.textContent = `${progress.doneCount} of ${progress.totalTasks} tasks done`;
    }
    if (progressPctEl) {
      progressPctEl.textContent = `${progress.completionPercent}%`;
    }
    if (progressBarEl) {
      progressBarEl.setAttribute('aria-valuenow', String(progress.completionPercent));
    }
    if (progressFillEl) {
      progressFillEl.style.width = `${progress.completionPercent}%`;
    }

    const counts = {
      todo: progress.todoCount,
      in_progress: progress.inProgressCount,
      in_review: progress.inReviewCount,
      done: progress.doneCount
    };

    Object.entries(counts).forEach(([status, count]) => {
      const statEl = document.getElementById(`stat-count-${status}`);
      if (statEl) statEl.textContent = String(count);
    });
  }

  function buildStatusOptions(currentStatus) {
    return STATUS_ORDER.map(st => {
      const selected = st === currentStatus ? ' selected' : '';
      return `<option value="${st}"${selected}>${STATUS_LABELS[st]}</option>`;
    }).join('');
  }

  function assigneeLabel(task) {
    if (task.ownerKind === 'teammate' && task.assigneeName) return task.assigneeName;
    if (task.ownerKind === 'unassigned') return 'Unassigned';
    return playerName;
  }

  function assigneeAvatar(task) {
    if (task.ownerKind === 'teammate' && task.assigneeInitials) return task.assigneeInitials;
    if (task.ownerKind === 'unassigned') return '--';
    return playerInitials;
  }

  function assigneeAvatarMod(task) {
    if (task.ownerKind === 'teammate') return ' dx-jira-card-avatar--mate';
    if (task.ownerKind === 'unassigned') return ' dx-jira-card-avatar--unassigned';
    return '';
  }

  function renderBoard() {
    if (!kanbanEl) return;
    const visible = getFilteredTasks();

    STATUS_ORDER.forEach(status => {
      const zone = kanbanEl.querySelector(`[data-dropzone-status="${status}"]`);
      if (!zone) return;

      const colTasks = visible.filter(t => t.status === status);
      const colCountEl = kanbanEl.querySelector(`[data-col-count="${status}"]`);
      if (colCountEl) colCountEl.textContent = String(colTasks.length);

      const cardsHtml = colTasks.map(task => {
        const movable = canMoveTask(task);
        const isMate = task.ownerKind === 'teammate';
        const savingCls = inFlightIds.has(task.id) ? ' is-saving' : '';
        const mateCls = isMate ? ' is-teammate' : '';
        const overdueCls = isOverdue(task) ? ' is-overdue' : '';
        const criteriaCount = Array.isArray(task.acceptanceCriteria) ? task.acceptanceCriteria.length : 0;
        const criteriaPill = criteriaCount > 0
          ? `<span class="dx-task-ac-pill">${criteriaCount === 1 ? '1 criterion' : `${criteriaCount} criteria`}</span>`
          : '';
        const firstName = isMate && task.assigneeName
          ? String(task.assigneeName).trim().split(/\s+/)[0]
          : 'Teammate';
        const footRight = isMate
          ? `<span class="dx-task-mate-assignee" title="Assigned to ${escapeHtml(assigneeLabel(task))} · Updates automatically with sprint events">
               <span class="dx-jira-card-avatar dx-jira-card-avatar--mate" aria-hidden="true">${escapeHtml(assigneeAvatar(task))}</span>
               <span class="dx-task-mate-name">${escapeHtml(firstName)}</span>
             </span>`
          : `<label class="dx-sr-only" for="status-select-${escapeHtml(task.id)}">Move ${escapeHtml(task.taskKey)} to status</label>
             <select class="dx-task-select" id="status-select-${escapeHtml(task.id)}" data-status-select="${escapeHtml(task.id)}" aria-label="Update status for ${escapeHtml(task.title)}"${movable ? '' : ' disabled'}>
               ${buildStatusOptions(task.status)}
             </select>
             <span class="dx-jira-card-avatar${assigneeAvatarMod(task)}" title="Assigned to ${escapeHtml(assigneeLabel(task))}" aria-hidden="true">${escapeHtml(assigneeAvatar(task))}</span>`;

        return `
          <article class="dx-task-card${savingCls}${mateCls}" draggable="${movable ? 'true' : 'false'}" data-task-id="${escapeHtml(task.id)}" data-task-status="${escapeHtml(task.status)}">
            <h3 class="dx-task-title">
              <button type="button" class="dx-task-title-btn" data-open-task="${escapeHtml(task.id)}">${escapeHtml(task.title)}</button>
            </h3>
            <div class="dx-task-tags">
              ${subStatusHtml(task.subStatus)}
              <span class="dx-id dx-task-req-pill">${escapeHtml(task.requirementId)}</span>
              ${criteriaPill}
              <span class="dx-task-due${overdueCls}" title="Deadline">Due ${escapeHtml(formatDateTime(task.dueAt))}</span>
            </div>
            <div class="dx-task-card-foot">
              <div class="dx-task-foot-left">
                <button type="button" class="dx-id dx-task-key-btn" data-open-task="${escapeHtml(task.id)}">${escapeHtml(task.taskKey)}</button>
              </div>
              <div class="dx-task-foot-right">
                ${footRight}
              </div>
            </div>
          </article>`;
      }).join('');

      const emptyHtml = `<p class="dx-kanban-empty"${colTasks.length > 0 ? ' hidden' : ''}>${EMPTY_HINTS[status]}</p>`;
      zone.innerHTML = cardsHtml + emptyHtml;
    });
  }

  function renderAll() {
    renderOwnerStrip();
    renderBoard();
  }

  function syncDrawerHeader(task) {
    if (!task) return;
    const isTeammate = task.ownerKind === 'teammate';
    const editable = !isReadOnly && !isTeammate;
    const movable = canMoveTask(task);

    if (modalStatus) modalStatus.hidden = !editable;
    if (modalReadonlyStatus) {
      modalReadonlyStatus.hidden = editable;
      if (!editable) {
        const label = STATUS_LABELS[task.status] || task.status;
        const caption = isTeammate
          ? 'Updates automatically with sprint events'
          : 'Completed simulation · Read-only';
        modalReadonlyStatus.innerHTML = `
          <span class="dx-drawer-readonly-pill">
            <i class="dx-drawer-status-dot dx-drawer-status-dot--${escapeHtml(task.status)}" aria-hidden="true"></i>
            <span>${escapeHtml(label)}</span>
          </span>
          <span class="dx-drawer-readonly-caption">${escapeHtml(caption)}</span>`;
      }
    }

    modalStatusBtns.forEach(btn => {
      const isActive = btn.dataset.drawerStatus === task.status;
      btn.classList.toggle('is-active', isActive);
      btn.setAttribute('aria-checked', String(isActive));
      btn.disabled = !movable;
    });

    if (modalSubStatus) {
      const info = subStatusInfo(task.subStatus);
      if (info) {
        modalSubStatus.textContent = info.text;
        modalSubStatus.className = `dx-task-subbadge ${info.cls}`;
        modalSubStatus.hidden = false;
      } else {
        modalSubStatus.hidden = true;
      }
    }

    if (modalBlockBtn) {
      const showBlocker = task.status === 'in_progress' && editable;
      modalBlockBtn.hidden = !showBlocker;
      if (showBlocker) {
        const isChangesRequested = task.subStatus === 'changes_requested';
        const isBlocked = task.subStatus === 'blocked';
        modalBlockBtn.disabled = inFlightIds.has(task.id) || isChangesRequested;
        modalBlockBtn.textContent = isBlocked ? 'Clear blocker' : 'Flag as blocked';
        modalBlockBtn.classList.toggle('is-active', isBlocked);
      }
    }

    if (modalClaimBtn) {
      modalClaimBtn.hidden = isReadOnly || task.ownerKind !== 'unassigned';
      modalClaimBtn.disabled = inFlightIds.has(task.id);
    }

    if (modalUnassignBtn) {
      modalUnassignBtn.hidden = isReadOnly || task.ownerKind !== 'learner' || task.status !== 'todo';
      modalUnassignBtn.disabled = inFlightIds.has(task.id);
    }

    if (modalActionsRow) {
      const hasVisibleChild = Array.from(modalActionsRow.children).some(el => !el.hidden);
      modalActionsRow.hidden = !hasVisibleChild;
    }

    if (modalAssignee) {
      modalAssignee.textContent = assigneeLabel(task);
    }

    if (modalAssigneeAvatar) {
      modalAssigneeAvatar.textContent = assigneeAvatar(task);
      modalAssigneeAvatar.className = `dx-jira-card-avatar dx-task-meta-avatar${assigneeAvatarMod(task)}`;
    }

    if (modalUpdated) {
      modalUpdated.textContent = formatDateTime(task.statusChangedAt);
    }
  }

  function renderTimelineItems(items) {
    if (!modalHistory) return;
    modalHistory.innerHTML = '';

    if (!Array.isArray(items) || items.length === 0) {
      const li = document.createElement('li');
      li.className = 'dx-muted';
      li.textContent = 'No activity recorded yet.';
      modalHistory.appendChild(li);
      return;
    }

    items.forEach(item => {
      const li = document.createElement('li');
      li.className = 'dx-history-item';

      const left = document.createElement('div');
      left.className = 'dx-history-main';

      const topRow = document.createElement('div');
      topRow.className = 'dx-history-top';

      const kindBadge = document.createElement('span');
      const kind = item.kind || 'status_change';
      kindBadge.className = `dx-timeline-kind dx-timeline-kind--${kind}`;
      kindBadge.textContent = KIND_LABELS[kind] || 'Update';
      topRow.appendChild(kindBadge);

      const title = document.createElement('span');
      title.className = 'dx-history-transition';
      title.textContent = item.title || 'Updated';
      topRow.appendChild(title);
      left.appendChild(topRow);

      if (item.summary) {
        const note = document.createElement('span');
        note.className = 'dx-history-note';
        note.textContent = item.summary;
        left.appendChild(note);
      }

      if (item.actorName) {
        const actor = document.createElement('span');
        actor.className = 'dx-history-actor';
        const roleLabel = formatActorRole(item.actorRole);
        actor.textContent = roleLabel ? `${item.actorName} (${roleLabel})` : item.actorName;
        left.appendChild(actor);
      }

      const time = document.createElement('time');
      time.className = 'dx-num dx-history-time';
      time.dateTime = item.occurredAt || '';
      time.textContent = formatFullDateTime(item.occurredAt);

      li.appendChild(left);
      li.appendChild(time);
      modalHistory.appendChild(li);
    });
  }

  function mapHistoryFallback(history) {
    if (!Array.isArray(history)) return [];
    return history.map(item => {
      const toLabel = STATUS_LABELS[item.toStatus] || item.toStatus;
      const fromLabel = item.fromStatus ? (STATUS_LABELS[item.fromStatus] || item.fromStatus) : '';
      return {
        kind: 'status_change',
        title: fromLabel ? `${fromLabel} to ${toLabel}` : `Assigned to ${toLabel}`,
        summary: item.note || null,
        actorName: item.actorName || null,
        actorRole: item.actorRole || null,
        occurredAt: item.changedAt
      };
    });
  }

  async function loadTaskTimeline(taskId) {
    const seq = ++timelineSeq;
    if (modalTimelineStatus) modalTimelineStatus.hidden = false;

    try {
      const url = `/api/simulations/${encodeURIComponent(scenarioCode)}/tasks/${encodeURIComponent(taskId)}/timeline`;
      const res = await window.dx.api('GET', url);
      if (seq !== timelineSeq || openTaskId !== taskId) return;
      if (res.ok && res.data && Array.isArray(res.data.timeline)) {
        renderTimelineItems(res.data.timeline);
      }
    } catch {
      // Keep fallback history already rendered.
    } finally {
      if (seq === timelineSeq && modalTimelineStatus) {
        modalTimelineStatus.hidden = true;
      }
    }
  }

  function syncTaskQueryParam(taskKeyOrNull) {
    try {
      const url = new URL(window.location.href);
      if (taskKeyOrNull) {
        url.searchParams.set('task', taskKeyOrNull);
      } else {
        url.searchParams.delete('task');
      }
      window.history.replaceState(null, '', url.pathname + url.search + url.hash);
    } catch {
      // ignore
    }
  }

  function openDrawer(idOrKey) {
    const task = findTask(idOrKey);
    if (!task || !drawer) return;

    openTaskId = task.id;
    if (modalKey) modalKey.textContent = task.taskKey || '';
    if (modalReq) modalReq.textContent = task.requirementId || '';
    if (modalTitle) modalTitle.textContent = task.title || 'Ticket Details';
    if (modalWorkspaceLink) {
      modalWorkspaceLink.href = `/simulations/${encodeURIComponent(scenarioCode)}/workspace?task=${encodeURIComponent(task.taskKey)}`;
    }
    if (modalAssignee) modalAssignee.textContent = assigneeLabel(task);
    if (modalDue) {
      const overdue = isOverdue(task);
      modalDue.textContent = `${formatDateTime(task.dueAt)}${overdue ? ' (Overdue)' : ''}`;
      modalDue.classList.toggle('is-overdue', overdue);
    }
    if (modalDesc) modalDesc.textContent = task.description || '';

    if (modalCriteria) {
      modalCriteria.innerHTML = '';
      const criteria = Array.isArray(task.acceptanceCriteria) ? task.acceptanceCriteria : [];
      if (modalCriteriaSec) {
        modalCriteriaSec.hidden = criteria.length === 0;
      }
      criteria.forEach(ac => {
        const li = document.createElement('li');
        li.textContent = ac;
        modalCriteria.appendChild(li);
      });
    }

    syncDrawerHeader(task);
    renderTimelineItems(mapHistoryFallback(task.history));

    drawer.hidden = false;
    drawer.setAttribute('aria-hidden', 'false');
    if (backdrop) {
      backdrop.hidden = false;
      requestAnimationFrame(() => backdrop.classList.add('is-open'));
    }
    requestAnimationFrame(() => drawer.classList.add('is-open'));
    document.body.classList.add('is-drawer-open');
    syncTaskQueryParam(task.taskKey);

    void loadTaskTimeline(task.id);
  }

  function closeDrawer() {
    if (!drawer) return;
    openTaskId = null;
    timelineSeq += 1;
    drawer.classList.remove('is-open');
    drawer.setAttribute('aria-hidden', 'true');
    if (backdrop) backdrop.classList.remove('is-open');
    if (modalTimelineStatus) modalTimelineStatus.hidden = true;
    document.body.classList.remove('is-drawer-open');
    syncTaskQueryParam(null);
    setTimeout(() => {
      if (!openTaskId) {
        drawer.hidden = true;
        if (backdrop) backdrop.hidden = true;
      }
    }, 220);
  }

  async function updateTaskStatus(taskId, nextStatus, extra) {
    const task = findTask(taskId);
    if (!task || isReadOnly || inFlightIds.has(taskId)) return;

    const opts = extra || {};
    const statusChanged = task.status !== nextStatus;
    const subChanged = Boolean(opts.clearSubStatus && task.subStatus) ||
      Boolean(opts.subStatus && task.subStatus !== opts.subStatus);
    if (!statusChanged && !subChanged) return;

    if (errorEl) errorEl.textContent = '';

    const prevStatus = task.status;
    const prevSubStatus = task.subStatus || null;

    task.status = nextStatus;
    if (opts.clearSubStatus || nextStatus !== 'in_progress') {
      task.subStatus = null;
    } else if (opts.subStatus) {
      task.subStatus = opts.subStatus;
    }

    inFlightIds.add(taskId);
    updateProgressUi(computeLocalCounts());
    renderAll();
    if (openTaskId === taskId) syncDrawerHeader(task);

    try {
      const url = `/api/simulations/${encodeURIComponent(scenarioCode)}/tasks/${encodeURIComponent(taskId)}/status`;
      const payload = {
        status: nextStatus,
        note: opts.note || null,
        subStatus: opts.subStatus || null,
        clearSubStatus: Boolean(opts.clearSubStatus)
      };
      const res = await window.dx.api('PATCH', url, payload);

      if (!res.ok || !res.data || !res.data.task) {
        task.status = prevStatus;
        task.subStatus = prevSubStatus;
        inFlightIds.delete(taskId);
        updateProgressUi(computeLocalCounts());
        renderAll();
        if (openTaskId === taskId) syncDrawerHeader(task);
        const msg = (res.data && res.data.error) || 'Could not update ticket status.';
        if (errorEl) errorEl.textContent = msg;
        showToast('Cannot move ticket', msg, true);
        return;
      }

      inFlightIds.delete(taskId);
      const updated = res.data.task;
      upsertTask(updated);
      updateProgressUi(res.data.progress || computeLocalCounts());

      if (res.data.autoResumed) {
        if (enrollmentPillEl) {
          enrollmentPillEl.textContent = 'Active';
          enrollmentPillEl.className = 'dx-board-status-pill dx-board-status-pill--active';
        }
        if (res.data.teamUpdate && window.dx && typeof window.dx.incrementNavUnreadCount === 'function') {
          window.dx.incrementNavUnreadCount(res.data.teamUpdate.count || 1);
        }
      }

      renderAll();
      if (openTaskId === taskId) {
        syncDrawerHeader(updated);
        void loadTaskTimeline(updated.id);
      }

      const fallbackMsg = `Moved to ${STATUS_LABELS[updated.status] || updated.status}.`;
      showToast(`${updated.taskKey} updated`, res.data.message || fallbackMsg, false);
    } catch {
      task.status = prevStatus;
      task.subStatus = prevSubStatus;
      inFlightIds.delete(taskId);
      updateProgressUi(computeLocalCounts());
      renderAll();
      if (openTaskId === taskId) syncDrawerHeader(task);
      const msg = 'Network error while updating ticket.';
      if (errorEl) errorEl.textContent = msg;
      showToast('Cannot move ticket', msg, true);
    }
  }

  async function callOwnershipAction(taskId, action) {
    const task = findTask(taskId);
    if (!task || isReadOnly || inFlightIds.has(taskId)) return;
    inFlightIds.add(taskId);
    renderAll();
    if (openTaskId === taskId) syncDrawerHeader(task);

    try {
      const url = `/api/simulations/${encodeURIComponent(scenarioCode)}/tasks/${encodeURIComponent(taskId)}/${action}`;
      const res = await window.dx.api('POST', url);
      inFlightIds.delete(taskId);
      if (!res.ok || !res.data || !res.data.task) {
        const msg = (res.data && res.data.error) || `Could not ${action} ticket.`;
        renderAll();
        if (openTaskId === taskId) syncDrawerHeader(task);
        showToast('Action blocked', msg, true);
        return;
      }
      upsertTask(res.data.task);
      updateProgressUi(res.data.progress || computeLocalCounts());

      if (res.data.autoResumed) {
        if (enrollmentPillEl) {
          enrollmentPillEl.textContent = 'Active';
          enrollmentPillEl.className = 'dx-board-status-pill dx-board-status-pill--active';
        }
        if (res.data.teamUpdate && window.dx && typeof window.dx.incrementNavUnreadCount === 'function') {
          window.dx.incrementNavUnreadCount(res.data.teamUpdate.count || 1);
        }
      }

      renderAll();
      if (openTaskId === taskId) {
        syncDrawerHeader(res.data.task);
        void loadTaskTimeline(res.data.task.id);
      }
      showToast(`${res.data.task.taskKey} updated`, res.data.message || 'Ownership updated.', false);
    } catch {
      inFlightIds.delete(taskId);
      renderAll();
      if (openTaskId === taskId) syncDrawerHeader(task);
      showToast('Network error', `Could not ${action} ticket.`, true);
    }
  }

  function handleContainerClick(e) {
    const openBtn = e.target.closest('[data-open-task]');
    if (openBtn) {
      openDrawer(openBtn.dataset.openTask);
      return;
    }

    if (e.target.closest('select, option, button, a, input, label')) return;

    const item = e.target.closest('[data-task-id]');
    if (item && item.dataset.taskId) {
      openDrawer(item.dataset.taskId);
    }
  }

  function handleStatusChange(e) {
    const select = e.target.closest('[data-status-select]');
    if (!select) return;
    e.stopPropagation();
    void updateTaskStatus(select.dataset.statusSelect, select.value);
  }

  if (kanbanEl) {
    kanbanEl.addEventListener('click', handleContainerClick);
    kanbanEl.addEventListener('change', handleStatusChange);

    kanbanEl.addEventListener('dragstart', e => {
      const card = e.target.closest('.dx-task-card');
      if (!card || card.getAttribute('draggable') !== 'true') return;
      draggedTaskId = card.dataset.taskId;
      card.classList.add('is-dragging');
      if (e.dataTransfer) {
        e.dataTransfer.effectAllowed = 'move';
        e.dataTransfer.setData('text/plain', draggedTaskId);
      }
    });

    kanbanEl.addEventListener('dragend', e => {
      const card = e.target.closest('.dx-task-card');
      if (card) card.classList.remove('is-dragging');
      draggedTaskId = null;
      kanbanEl.querySelectorAll('.dx-kanban-col.is-drag-over').forEach(col => {
        col.classList.remove('is-drag-over');
      });
    });

    kanbanEl.querySelectorAll('.dx-kanban-col').forEach(col => {
      const targetStatus = col.dataset.columnStatus;

      col.addEventListener('dragover', e => {
        if (!draggedTaskId) return;
        e.preventDefault();
        if (e.dataTransfer) e.dataTransfer.dropEffect = 'move';
        col.classList.add('is-drag-over');
      });

      col.addEventListener('dragleave', e => {
        if (!col.contains(e.relatedTarget)) {
          col.classList.remove('is-drag-over');
        }
      });

      col.addEventListener('drop', e => {
        e.preventDefault();
        col.classList.remove('is-drag-over');
        const taskId = draggedTaskId || (e.dataTransfer && e.dataTransfer.getData('text/plain'));
        if (taskId && targetStatus) {
          void updateTaskStatus(taskId, targetStatus);
        }
      });
    });
  }

  if (ownerFilterEl) {
    ownerFilterEl.addEventListener('click', e => {
      const btn = e.target.closest('[data-owner-filter]');
      if (!btn) return;
      activeOwnerFilter = btn.dataset.ownerFilter || 'all';
      renderAll();
    });
  }

  if (modalClaimBtn) {
    modalClaimBtn.addEventListener('click', () => {
      if (openTaskId) void callOwnershipAction(openTaskId, 'claim');
    });
  }

  if (modalUnassignBtn) {
    modalUnassignBtn.addEventListener('click', () => {
      if (openTaskId) void callOwnershipAction(openTaskId, 'unassign');
    });
  }

  if (searchInput) {
    searchInput.addEventListener('input', renderAll);
  }

  if (modalStatus) {
    modalStatus.addEventListener('click', e => {
      const btn = e.target.closest('[data-drawer-status]');
      if (!btn || btn.disabled || !openTaskId) return;
      void updateTaskStatus(openTaskId, btn.dataset.drawerStatus);
    });
  }

  if (modalBlockBtn) {
    modalBlockBtn.addEventListener('click', () => {
      const task = findTask(openTaskId);
      if (!task || task.status !== 'in_progress') return;
      if (task.subStatus === 'blocked') {
        void updateTaskStatus(task.id, 'in_progress', { clearSubStatus: true });
      } else {
        void updateTaskStatus(task.id, 'in_progress', { subStatus: 'blocked' });
      }
    });
  }

  if (modalClose) modalClose.addEventListener('click', closeDrawer);
  if (backdrop) backdrop.addEventListener('click', closeDrawer);

  document.addEventListener('keydown', e => {
    if (e.key === 'Escape' && openTaskId) {
      closeDrawer();
    }
  });

  renderAll();

  const initialTaskParam = new URLSearchParams(window.location.search).get('task');
  if (initialTaskParam) {
    const matched = findTask(initialTaskParam);
    if (matched) openDrawer(matched.id);
  }
})();
