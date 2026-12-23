(function () {
  const root = document.getElementById('task-board-root');
  if (!root) return;

  const scenarioCode = root.dataset.scenarioCode || '';
  const bootstrapNode = document.getElementById('task-board-bootstrap');
  const kanbanEl = document.getElementById('kanban-board');
  const searchInput = document.getElementById('board-search');
  const errorEl = document.getElementById('board-error');

  const progressSummaryEl = document.getElementById('board-progress-summary');
  const progressPctEl = document.getElementById('board-progress-pct');
  const progressBarEl = document.getElementById('board-progressbar');
  const progressFillEl = document.getElementById('board-progress-fill');

  const dialog = document.getElementById('task-detail-dialog');
  const modalKey = document.getElementById('task-modal-key');
  const modalReq = document.getElementById('task-modal-req');
  const modalTitle = document.getElementById('task-modal-title');
  const modalStatus = document.getElementById('task-modal-status');
  const modalDue = document.getElementById('task-modal-due');
  const modalDesc = document.getElementById('task-modal-desc');
  const modalCriteria = document.getElementById('task-modal-criteria');
  const modalHistory = document.getElementById('task-modal-history');
  const modalAssigned = document.getElementById('task-modal-assigned');
  const modalUpdated = document.getElementById('task-modal-updated');
  const modalClose = document.getElementById('task-modal-close');

  const toastEl = document.getElementById('board-toast');
  const toastTitle = document.getElementById('board-toast-title');
  const toastMsg = document.getElementById('board-toast-msg');

  const STATUS_LABELS = {
    todo: 'To Do',
    in_progress: 'In Progress',
    in_review: 'In Review',
    done: 'Done'
  };

  let state = {
    tasks: [],
    progress: {
      totalTasks: 0,
      todoCount: 0,
      inProgressCount: 0,
      inReviewCount: 0,
      doneCount: 0,
      completionPercent: 0
    }
  };

  let activeTaskId = null;
  let draggedTaskId = null;
  let toastTimer = null;

  try {
    if (bootstrapNode && bootstrapNode.textContent) {
      const parsed = JSON.parse(bootstrapNode.textContent);
      if (parsed && Array.isArray(parsed.tasks)) {
        state.tasks = parsed.tasks;
      }
      if (parsed && parsed.progress) {
        state.progress = parsed.progress;
      }
    }
  } catch {
    // Fallback to server-rendered DOM if JSON parsing fails.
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
      minute: '2-digit',
      second: '2-digit'
    });
  }

  function isOverdue(task) {
    if (!task || task.status === 'done' || !task.dueAt) return false;
    const due = new Date(task.dueAt);
    return !Number.isNaN(due.getTime()) && due.getTime() < Date.now();
  }

  function showToast(title, message) {
    if (!toastEl) return;
    if (toastTitle) toastTitle.textContent = title;
    if (toastMsg) toastMsg.textContent = message;
    toastEl.hidden = false;
    toastEl.classList.remove('is-show');
    void toastEl.offsetWidth;
    toastEl.classList.add('is-show');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => {
      toastEl.classList.remove('is-show');
      toastEl.hidden = true;
    }, 3000);
  }

  function localizeRenderedDates() {
    document.querySelectorAll('[data-due-iso]').forEach(node => {
      const iso = node.getAttribute('data-due-iso');
      const target = node.querySelector('[data-due-text]');
      if (iso && target) target.textContent = formatDateTime(iso);
    });
    document.querySelectorAll('[data-updated-iso]').forEach(node => {
      const iso = node.getAttribute('data-updated-iso');
      const target = node.querySelector('[data-updated-text]');
      if (iso && target) target.textContent = formatDateTime(iso);
    });
  }

  function updateProgressUi(progress) {
    if (!progress) return;
    state.progress = progress;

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

      const colCountEl = document.querySelector(`[data-col-count="${status}"]`);
      if (colCountEl) colCountEl.textContent = String(count);

      const emptyEl = document.querySelector(`[data-empty-for="${status}"]`);
      if (emptyEl) emptyEl.hidden = count > 0;
    });
  }

  function findTask(taskId) {
    return state.tasks.find(t => t.id === taskId) || null;
  }

  function upsertTaskInState(updatedTask) {
    const idx = state.tasks.findIndex(t => t.id === updatedTask.id);
    if (idx >= 0) {
      state.tasks[idx] = updatedTask;
    } else {
      state.tasks.push(updatedTask);
    }
  }

  function syncCardDom(task) {
    const card = kanbanEl.querySelector(`.dx-task-card[data-task-id="${task.id}"]`);
    const targetZone = kanbanEl.querySelector(`[data-dropzone-status="${task.status}"]`);
    if (!card || !targetZone) return;

    card.dataset.taskStatus = task.status;

    const select = card.querySelector(`[data-status-select="${task.id}"]`);
    if (select && select.value !== task.status) {
      select.value = task.status;
    }

    const dueEl = card.querySelector('[data-due-iso]');
    if (dueEl) {
      dueEl.classList.toggle('is-overdue', isOverdue(task));
    }

    const updatedEl = card.querySelector('[data-updated-iso]');
    if (updatedEl && task.statusChangedAt) {
      updatedEl.setAttribute('data-updated-iso', task.statusChangedAt);
      const updatedText = updatedEl.querySelector('[data-updated-text]');
      if (updatedText) updatedText.textContent = formatDateTime(task.statusChangedAt);
    }

    const emptyNode = targetZone.querySelector(`[data-empty-for="${task.status}"]`);
    if (emptyNode) {
      targetZone.insertBefore(card, emptyNode);
    } else {
      targetZone.appendChild(card);
    }
  }

  function renderModalHistory(history) {
    if (!modalHistory) return;
    modalHistory.innerHTML = '';

    if (!Array.isArray(history) || history.length === 0) {
      const li = document.createElement('li');
      li.className = 'dx-muted';
      li.textContent = 'No status transitions recorded yet.';
      modalHistory.appendChild(li);
      return;
    }

    history.forEach(item => {
      const li = document.createElement('li');
      li.className = 'dx-history-item';

      const left = document.createElement('div');
      const transition = document.createElement('span');
      transition.className = 'dx-history-transition';
      const toLabel = STATUS_LABELS[item.toStatus] || item.toStatus;
      if (item.fromStatus) {
        const fromLabel = STATUS_LABELS[item.fromStatus] || item.fromStatus;
        transition.textContent = `${fromLabel} to ${toLabel}`;
      } else {
        transition.textContent = `Assigned to ${toLabel}`;
      }
      left.appendChild(transition);

      if (item.note) {
        const note = document.createElement('span');
        note.className = 'dx-history-note';
        note.textContent = item.note;
        left.appendChild(note);
      }

      const time = document.createElement('time');
      time.className = 'dx-mono dx-history-time';
      time.dateTime = item.changedAt;
      time.textContent = formatFullDateTime(item.changedAt);

      li.appendChild(left);
      li.appendChild(time);
      modalHistory.appendChild(li);
    });
  }

  function openTaskModal(taskId) {
    const task = findTask(taskId);
    if (!task || !dialog) return;

    activeTaskId = task.id;
    if (modalKey) modalKey.textContent = task.taskKey;
    if (modalReq) modalReq.textContent = task.requirementId;
    if (modalTitle) modalTitle.textContent = task.title;
    if (modalStatus) {
      modalStatus.value = task.status;
      modalStatus.dataset.status = task.status;
    }

    if (modalDue) {
      const overdue = isOverdue(task);
      modalDue.textContent = `${formatDateTime(task.dueAt)}${overdue ? ' (Overdue)' : ''}`;
      modalDue.classList.toggle('is-overdue', overdue);
    }

    if (modalDesc) modalDesc.textContent = task.description;

    if (modalCriteria) {
      modalCriteria.innerHTML = '';
      (task.acceptanceCriteria || []).forEach(ac => {
        const li = document.createElement('li');
        li.textContent = ac;
        modalCriteria.appendChild(li);
      });
    }

    renderModalHistory(task.history || []);

    if (modalAssigned) {
      modalAssigned.textContent = formatDateTime(task.assignedAt);
    }
    if (modalUpdated) {
      modalUpdated.textContent = formatDateTime(task.statusChangedAt);
    }

    if (!dialog.open) {
      dialog.showModal();
    }
  }

  async function moveTaskToStatus(taskId, targetStatus) {
    const task = findTask(taskId);
    if (!task || task.status === targetStatus) return;

    if (errorEl) errorEl.textContent = '';

    const card = kanbanEl.querySelector(`.dx-task-card[data-task-id="${taskId}"]`);
    const previousStatus = task.status;
    if (card) card.classList.add('is-saving');

    try {
      const url = `/api/simulations/${encodeURIComponent(scenarioCode)}/tasks/${encodeURIComponent(taskId)}/status`;
      const res = await window.dx.api('PATCH', url, { status: targetStatus });

      if (!res.ok || !res.data || !res.data.task) {
        const msg = (res.data && res.data.error) || 'Could not update task status.';
        if (errorEl) errorEl.textContent = msg;
        const select = card && card.querySelector(`[data-status-select="${taskId}"]`);
        if (select) select.value = previousStatus;
        if (activeTaskId === taskId && modalStatus) {
          modalStatus.value = previousStatus;
          modalStatus.dataset.status = previousStatus;
        }
        return;
      }

      const updatedTask = res.data.task;
      upsertTaskInState(updatedTask);
      syncCardDom(updatedTask);
      updateProgressUi(res.data.progress);
      if (searchInput && searchInput.value.trim()) {
        applyBoardSearch();
      }

      if (activeTaskId === taskId && dialog && dialog.open) {
        openTaskModal(taskId);
      }

      showToast('Status Updated', res.data.message || `${updatedTask.taskKey} moved to ${STATUS_LABELS[updatedTask.status]}.`);
    } catch {
      if (errorEl) errorEl.textContent = 'Network error while updating task status.';
      const select = card && card.querySelector(`[data-status-select="${taskId}"]`);
      if (select) select.value = previousStatus;
      if (activeTaskId === taskId && modalStatus) {
        modalStatus.value = previousStatus;
        modalStatus.dataset.status = previousStatus;
      }
    } finally {
      if (card) card.classList.remove('is-saving');
    }
  }

  // Click handlers (open details modal from button or anywhere inside the card)
  kanbanEl.addEventListener('click', e => {
    const btn = e.target.closest('[data-open-task]');
    if (btn) {
      openTaskModal(btn.dataset.openTask);
      return;
    }

    if (e.target.closest('select, option, a, button, input, label')) return;

    const card = e.target.closest('.dx-task-card');
    if (card && card.dataset.taskId) {
      openTaskModal(card.dataset.taskId);
    }
  });

  // Accessible status dropdown changes on cards
  kanbanEl.addEventListener('change', e => {
    const select = e.target.closest('[data-status-select]');
    if (select) {
      void moveTaskToStatus(select.dataset.statusSelect, select.value);
    }
  });

  // HTML5 Drag-and-Drop across columns
  kanbanEl.addEventListener('dragstart', e => {
    const card = e.target.closest('.dx-task-card');
    if (!card) return;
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
        void moveTaskToStatus(taskId, targetStatus);
      }
    });
  });

  // Modal status change & close
  if (modalStatus) {
    modalStatus.addEventListener('change', () => {
      if (activeTaskId) {
        void moveTaskToStatus(activeTaskId, modalStatus.value);
      }
    });
  }

  if (modalClose && dialog) {
    modalClose.addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', e => {
      if (e.target === dialog) dialog.close();
    });
  }

  function applyBoardSearch() {
    if (!kanbanEl) return;
    const term = (searchInput ? searchInput.value : '').trim().toLowerCase();
    kanbanEl.querySelectorAll('.dx-kanban-col').forEach(col => {
      const status = col.dataset.columnStatus;
      let visibleCount = 0;
      col.querySelectorAll('.dx-task-card').forEach(card => {
        const hay = card.dataset.searchText || '';
        const match = !term || hay.includes(term);
        card.hidden = !match;
        if (match) visibleCount++;
      });
      const colCountEl = col.querySelector(`[data-col-count="${status}"]`);
      if (colCountEl) colCountEl.textContent = String(visibleCount);
      const emptyEl = col.querySelector(`[data-empty-for="${status}"]`);
      if (emptyEl) emptyEl.hidden = visibleCount > 0;
    });
  }

  if (searchInput) {
    searchInput.addEventListener('input', applyBoardSearch);
  }

  // In-Hero Board Switcher Popover
  const switcherBtn = document.getElementById('board-switcher-btn');
  const switcherMenu = document.getElementById('board-switcher-menu');

  function closeSwitcherMenu(restoreFocus) {
    if (!switcherMenu || !switcherBtn || switcherMenu.hidden) return;
    switcherMenu.hidden = true;
    switcherBtn.setAttribute('aria-expanded', 'false');
    if (restoreFocus) switcherBtn.focus({ preventScroll: true });
  }

  function openSwitcherMenu() {
    if (!switcherMenu || !switcherBtn) return;
    switcherMenu.hidden = false;
    switcherBtn.setAttribute('aria-expanded', 'true');

    const rect = switcherBtn.getBoundingClientRect();
    const menuW = switcherMenu.offsetWidth || 320;
    const left = Math.min(window.innerWidth - menuW - 12, Math.max(12, rect.left));
    const top = rect.bottom + 8;
    switcherMenu.style.left = `${left}px`;
    switcherMenu.style.top = `${top}px`;
  }

  if (switcherBtn && switcherMenu) {
    switcherBtn.addEventListener('click', e => {
      e.stopPropagation();
      if (switcherMenu.hidden) {
        openSwitcherMenu();
      } else {
        closeSwitcherMenu(false);
      }
    });

    document.addEventListener('click', e => {
      if (!switcherMenu.hidden && !switcherMenu.contains(e.target) && !switcherBtn.contains(e.target)) {
        closeSwitcherMenu(false);
      }
    });

    document.addEventListener('keydown', e => {
      if (switcherMenu.hidden) return;
      if (e.key === 'Escape') {
        e.preventDefault();
        closeSwitcherMenu(true);
      } else if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
        const items = Array.from(switcherMenu.querySelectorAll('[role="menuitem"]'));
        if (!items.length) return;
        e.preventDefault();
        const idx = items.indexOf(document.activeElement);
        const nextIdx = e.key === 'ArrowDown'
          ? (idx + 1) % items.length
          : (idx <= 0 ? items.length - 1 : idx - 1);
        items[nextIdx].focus();
      }
    });

    window.addEventListener('scroll', () => closeSwitcherMenu(false), true);
    window.addEventListener('resize', () => closeSwitcherMenu(false));
    document.addEventListener('dx:close-drawers', () => closeSwitcherMenu(false));
  }

  localizeRenderedDates();
})();
