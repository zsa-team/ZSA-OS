/**
 * ZSA OS 9.4.0 — Interactive Indeks Pulpit & Architectural Wallpaper (wallpaper.js)
 * - 60fps Canvas blueprint hairline grid, magnetic cobalt crosshairs & cursor trails
 * - Occlusion pause (wallpaper_perf: paused) + Weak-PC DPR 1.0 cap + WOW staggered desktop_reveal
 * - Real interactive desktop icons snapped to a clean Indeks grid
 * - Click, Ctrl+Click multi-select, rubber-band drag-box selection, drag-and-drop to any grid cell
 * - Double-click to open, right-click Indeks context menu (Otwórz, Nowy folder, Zmień nazwę, Usuń, Odśwież)
 * - Top-center PULPIT INCOGNITO • ZERO ŚLADÓW strip
 * - Bottom-left PC info & clock corner stamp toggled by state.settings.showDesktopPcInfo (default true)
 */
(function () {
  'use strict';

  const canvas = document.getElementById('wallpaper-canvas');
  const ctx = canvas ? canvas.getContext('2d') : null;
  const cornerStampEl = document.getElementById('corner-stamp');
  const clockEl = document.getElementById('wp-clock');
  const secondsEl = document.getElementById('wp-seconds');
  const dateEl = document.getElementById('wp-date');
  const stationEl = document.getElementById('wp-station');
  const versionEl = document.querySelector('.stamp-version');
  const coordXEl = document.getElementById('wp-coord-x');
  const coordYEl = document.getElementById('wp-coord-y');

  const incognitoStripEl = document.getElementById('incognito-strip');
  const btnIncognitoExit = document.getElementById('btn-incognito-exit');

  const stageEl = document.getElementById('desktop-stage');
  const gridEl = document.getElementById('desktop-grid');
  const dropIndicatorEl = document.getElementById('desktop-drop-indicator');
  const rubberBandEl = document.getElementById('rubber-band');

  const ctxMenuEl = document.getElementById('desktop-context-menu');
  const ctxOpenEl = document.getElementById('ctx-open');
  const ctxRenameEl = document.getElementById('ctx-rename');
  const ctxDeleteEl = document.getElementById('ctx-delete');
  const ctxSepDeleteEl = document.getElementById('ctx-sep-delete');

  const renameOverlayEl = document.getElementById('rename-overlay');
  const renameFormEl = document.getElementById('rename-form');
  const renameInputEl = document.getElementById('rename-input');
  const renameCancelEl = document.getElementById('rename-cancel');

  const DAYS_PL = [
    'Niedziela', 'Poniedziałek', 'Wtorek', 'Środa', 'Czwartek', 'Piątek', 'Sobota'
  ];
  const MONTHS_PL = [
    'stycznia', 'lutego', 'marca', 'kwietnia', 'maja', 'czerwca',
    'lipca', 'sierpnia', 'września', 'października', 'listopada', 'grudnia'
  ];

  const PALETTES = {
    default: {
      canvas: '#F5F2E8',
      gridMinor: 'rgba(137, 141, 128, 0.18)',
      gridMajor: 'rgba(137, 141, 128, 0.34)',
      accent: '#2648C7',
      accentRgb: '38, 72, 199',
      inkRgb: '34, 36, 33'
    },
    gold: {
      canvas: '#13100B',
      gridMinor: 'rgba(232, 190, 81, 0.08)',
      gridMajor: 'rgba(232, 190, 81, 0.18)',
      accent: '#E8BE51',
      accentRgb: '232, 190, 81',
      inkRgb: '250, 246, 237'
    },
    matrix: {
      canvas: '#08110B',
      gridMinor: 'rgba(98, 216, 134, 0.09)',
      gridMajor: 'rgba(98, 216, 134, 0.20)',
      accent: '#62D886',
      accentRgb: '98, 216, 134',
      inkRgb: '226, 251, 233'
    }
  };

  // Grid geometry constants
  const GRID_PAD_X = 16;
  const GRID_PAD_Y = 16;
  const CELL_W = 94;
  const CELL_H = 100;

  let activeThemeKey = 'default';
  let width = window.innerWidth;
  let height = window.innerHeight;
  let weakPcMode = false;
  let canvasPaused = false;
  let rafId = null;
  let dpr = Math.min(window.devicePixelRatio || 1, 2);

  // Desktop state
  let desktopItems = [];
  const selectedIds = new Set();
  let isIncognito = false;
  let renameTargetPath = null;
  let pendingNewFolderRename = null;
  let contextTargetCell = { col: 0, row: 0 };

  // Interaction state
  let rubberBandState = null;
  let dragState = null;

  // Smooth cursor tracking
  const mouse = {
    targetX: width * 0.5,
    targetY: height * 0.5,
    x: width * 0.5,
    y: height * 0.5,
    active: false,
    lastTrailX: width * 0.5,
    lastTrailY: height * 0.5
  };

  const trails = [];
  const MAX_TRAILS = 38;
  const marks = [];

  function seedMarks() {
    marks.length = 0;
    for (let i = 0; i < 14; i++) {
      marks.push({
        nx: (0.08 + ((i * 0.173) % 0.84)),
        ny: (0.10 + ((i * 0.291) % 0.78)),
        size: 5 + (i % 3) * 3,
        phase: i * 0.75,
        depth: 0.4 + (i % 4) * 0.25
      });
    }
  }

  function resolveThemeKey() {
    if (document.body.classList.contains('theme-gold')) return 'gold';
    if (document.body.classList.contains('theme-matrix')) return 'matrix';
    return activeThemeKey;
  }

  function getMaxCols() {
    const usableW = Math.max(CELL_W, window.innerWidth - GRID_PAD_X * 2);
    return Math.max(1, Math.floor(usableW / CELL_W));
  }

  function getMaxRows() {
    const bottomGuard = document.body.classList.contains('windows-desktop-mode') ? 48 : 8;
    const usableH = Math.max(CELL_H, window.innerHeight - bottomGuard - GRID_PAD_Y * 2);
    return Math.max(1, Math.floor(usableH / CELL_H));
  }

  function cellToPixel(col, row) {
    return {
      x: GRID_PAD_X + col * CELL_W,
      y: GRID_PAD_Y + row * CELL_H
    };
  }

  function pixelToCell(clientX, clientY) {
    const col = Math.max(0, Math.min(getMaxCols() - 1, Math.floor((clientX - GRID_PAD_X) / CELL_W)));
    const row = Math.max(0, Math.min(getMaxRows() - 1, Math.floor((clientY - GRID_PAD_Y) / CELL_H)));
    return { col, row };
  }

  function setIncognitoState(active) {
    isIncognito = Boolean(active);
    if (incognitoStripEl) {
      incognitoStripEl.hidden = !isIncognito;
    }
    if (ctxDeleteEl) {
      ctxDeleteEl.textContent = isIncognito ? 'Usuń (Zero-Fill)' : 'Usuń';
    }
  }

  function applyStationInfo(payload) {
    if (!payload || typeof payload !== 'object') return;

    if (payload.activeTheme) {
      const t = String(payload.activeTheme).toLowerCase();
      activeThemeKey = (t === 'gold' || t === 'matrix') ? t : 'default';
      if (window.ZsaBridge && typeof window.ZsaBridge.applyTheme === 'function') {
        window.ZsaBridge.applyTheme(activeThemeKey);
      }
    }

    const station = payload.stationDisplayName || payload.stationName || payload.computerName || payload.userName;
    if (station && stationEl) {
      stationEl.textContent = String(station);
    }

    // Toggle bottom-left corner stamp based on state.settings.showDesktopPcInfo (default true)
    if (cornerStampEl) {
      const settings = payload.settings;
      const showPcInfo = (!settings || settings.showDesktopPcInfo === undefined || settings.showDesktopPcInfo === null)
        ? true
        : Boolean(settings.showDesktopPcInfo);
      cornerStampEl.classList.toggle('stamp-hidden', !showPcInfo);
    }
  }

  // ==================== DESKTOP ICONS RENDERING ====================
  function renderDesktopIcons() {
    if (!gridEl) return;

    // Prune stale selections
    const validIds = new Set(desktopItems.map(i => i.id));
    for (const id of Array.from(selectedIds)) {
      if (!validIds.has(id)) selectedIds.delete(id);
    }

    gridEl.innerHTML = '';
    const maxCols = getMaxCols();
    const maxRows = getMaxRows();

    for (const item of desktopItems) {
      const col = Math.max(0, Math.min(maxCols - 1, Number(item.col) || 0));
      const row = Math.max(0, Math.min(maxRows - 1, Number(item.row) || 0));
      const pos = cellToPixel(col, row);

      const tile = document.createElement('div');
      tile.className = 'desktop-tile' + (selectedIds.has(item.id) ? ' selected' : '');
      tile.dataset.id = item.id;
      tile.dataset.path = item.fullPath;
      tile.dataset.col = String(col);
      tile.dataset.row = String(row);
      tile.style.left = pos.x + 'px';
      tile.style.top = pos.y + 'px';
      tile.title = item.name;

      const iconWrap = document.createElement('div');
      iconWrap.className = 'desktop-tile-icon-wrap';

      if (item.iconUrl) {
        const img = document.createElement('img');
        img.className = 'desktop-tile-icon';
        img.src = item.iconUrl;
        img.alt = '';
        img.draggable = false;
        iconWrap.appendChild(img);
      } else {
        const fb = document.createElement('div');
        fb.className = 'desktop-tile-fallback';
        fb.textContent = item.isDirectory ? 'DIR' : (item.extension ? item.extension.replace('.', '').slice(0, 3).toUpperCase() : 'DOC');
        iconWrap.appendChild(fb);
      }

      const label = document.createElement('div');
      label.className = 'desktop-tile-label';
      label.textContent = item.name;

      tile.appendChild(iconWrap);
      tile.appendChild(label);
      gridEl.appendChild(tile);
    }

    // If we just created a new folder, automatically open rename prompt for it
    if (pendingNewFolderRename) {
      const targetPath = pendingNewFolderRename;
      pendingNewFolderRename = null;
      const found = desktopItems.find(i => i.fullPath.toLowerCase() === targetPath.toLowerCase());
      if (found) {
        selectedIds.clear();
        selectedIds.add(found.id);
        updateSelectionClasses();
        openRenameModal(found);
      }
    }
  }

  function updateSelectionClasses() {
    if (!gridEl) return;
    const tiles = gridEl.querySelectorAll('.desktop-tile');
    for (const tile of tiles) {
      tile.classList.toggle('selected', selectedIds.has(tile.dataset.id));
    }
  }

  function findItemById(id) {
    return desktopItems.find(i => i.id === id) || null;
  }

  function getSelectedItems() {
    return desktopItems.filter(i => selectedIds.has(i.id));
  }

  // ==================== CONTEXT MENU ====================
  function hideContextMenu() {
    if (ctxMenuEl) ctxMenuEl.hidden = true;
  }

  function showContextMenu(clientX, clientY, clickedItem) {
    if (!ctxMenuEl) return;

    const hasSelection = selectedIds.size > 0;
    const singleSelected = selectedIds.size === 1;

    if (ctxOpenEl) ctxOpenEl.hidden = !clickedItem && !hasSelection;
    if (ctxRenameEl) ctxRenameEl.hidden = !singleSelected;
    if (ctxDeleteEl) {
      ctxDeleteEl.hidden = !hasSelection;
      ctxDeleteEl.textContent = isIncognito
        ? (selectedIds.size > 1 ? `Usuń (${selectedIds.size}) — Zero-Fill` : 'Usuń (Zero-Fill)')
        : (selectedIds.size > 1 ? `Usuń (${selectedIds.size})` : 'Usuń');
    }
    if (ctxSepDeleteEl) ctxSepDeleteEl.hidden = !hasSelection;

    ctxMenuEl.hidden = false;
    const rect = ctxMenuEl.getBoundingClientRect();
    const x = Math.min(clientX, window.innerWidth - rect.width - 8);
    const y = Math.min(clientY, window.innerHeight - rect.height - 8);
    ctxMenuEl.style.left = Math.max(8, x) + 'px';
    ctxMenuEl.style.top = Math.max(8, y) + 'px';
  }

  // ==================== RENAME MODAL ====================
  function openRenameModal(item) {
    if (!item || !renameOverlayEl || !renameInputEl) return;
    renameTargetPath = item.fullPath;
    renameInputEl.value = item.name;
    renameOverlayEl.hidden = false;

    if (window.ZsaBridge) {
      window.ZsaBridge.send('desktop_rename_focus', { active: true });
    }

    setTimeout(() => {
      renameInputEl.focus();
      const dotIdx = item.isDirectory ? -1 : item.name.lastIndexOf('.');
      if (dotIdx > 0) {
        renameInputEl.setSelectionRange(0, dotIdx);
      } else {
        renameInputEl.select();
      }
    }, 30);
  }

  function closeRenameModal() {
    renameTargetPath = null;
    if (renameOverlayEl) renameOverlayEl.hidden = true;
    if (window.ZsaBridge) {
      window.ZsaBridge.send('desktop_rename_focus', { active: false });
    }
  }

  if (renameFormEl) {
    renameFormEl.addEventListener('submit', (e) => {
      e.preventDefault();
      const newName = renameInputEl ? renameInputEl.value.trim() : '';
      const path = renameTargetPath;
      closeRenameModal();
      if (path && newName && window.ZsaBridge) {
        window.ZsaBridge.send('desktop_rename_item', { path, newName });
      }
    });
  }

  if (renameCancelEl) {
    renameCancelEl.addEventListener('click', closeRenameModal);
  }

  if (btnIncognitoExit) {
    btnIncognitoExit.addEventListener('click', () => {
      if (window.ZsaBridge) {
        window.ZsaBridge.send('desktop_exit_incognito', {});
      }
    });
  }

  // Context menu action clicks
  if (ctxMenuEl) {
    ctxMenuEl.addEventListener('click', (e) => {
      const btn = e.target.closest('.ctx-item');
      if (!btn) return;
      const action = btn.dataset.action;
      hideContextMenu();

      const selected = getSelectedItems();
      if (action === 'open' && selected.length > 0 && window.ZsaBridge) {
        for (const item of selected) {
          window.ZsaBridge.send('desktop_open_item', { path: item.fullPath });
        }
      } else if (action === 'new_folder' && window.ZsaBridge) {
        window.ZsaBridge.send('desktop_create_folder', {
          col: contextTargetCell.col,
          row: contextTargetCell.row
        });
      } else if (action === 'rename' && selected.length === 1) {
        openRenameModal(selected[0]);
      } else if (action === 'delete' && selected.length > 0 && window.ZsaBridge) {
        window.ZsaBridge.send('desktop_delete_items', {
          paths: selected.map(s => s.fullPath)
        });
      } else if (action === 'refresh' && window.ZsaBridge) {
        window.ZsaBridge.send('desktop_refresh', { maxRows: getMaxRows() });
      }
    });
  }

  // ==================== POINTER INTERACTIONS (CLICK, MULTI-SELECT, RUBBER-BAND, DRAG-AND-DROP) ====================
  if (stageEl) {
    stageEl.addEventListener('pointerdown', (e) => {
      if (renameOverlayEl && !renameOverlayEl.hidden) return;
      hideContextMenu();

      if (e.button !== 0) return;

      const tile = e.target.closest('.desktop-tile');
      if (tile) {
        const id = tile.dataset.id;
        if (e.ctrlKey || e.metaKey) {
          if (selectedIds.has(id)) {
            selectedIds.delete(id);
          } else {
            selectedIds.add(id);
          }
          updateSelectionClasses();
        } else {
          if (!selectedIds.has(id)) {
            selectedIds.clear();
            selectedIds.add(id);
            updateSelectionClasses();
          }
        }

        // Prepare drag-and-drop for all selected items
        const draggedItems = getSelectedItems();
        const anchorItem = findItemById(id);
        if (anchorItem && draggedItems.length > 0) {
          dragState = {
            startX: e.clientX,
            startY: e.clientY,
            anchorItem,
            items: draggedItems.map(it => ({
              id: it.id,
              fullPath: it.fullPath,
              origCol: Number(it.col) || 0,
              origRow: Number(it.row) || 0,
              el: gridEl.querySelector(`.desktop-tile[data-id="${CSS.escape(it.id)}"]`)
            })),
            active: false,
            targetCol: Number(anchorItem.col) || 0,
            targetRow: Number(anchorItem.row) || 0
          };
        }
        return;
      }

      // Empty desktop click: start rubber-band selection
      if (!e.ctrlKey && !e.metaKey) {
        selectedIds.clear();
        updateSelectionClasses();
      }

      rubberBandState = {
        startX: e.clientX,
        startY: e.clientY,
        baseSelection: new Set(selectedIds),
        active: false
      };
    });

    stageEl.addEventListener('dblclick', (e) => {
      const tile = e.target.closest('.desktop-tile');
      if (!tile) return;
      const item = findItemById(tile.dataset.id);
      if (item && window.ZsaBridge) {
        window.ZsaBridge.send('desktop_open_item', { path: item.fullPath });
      }
    });

    stageEl.addEventListener('contextmenu', (e) => {
      e.preventDefault();
      if (renameOverlayEl && !renameOverlayEl.hidden) return;

      contextTargetCell = pixelToCell(e.clientX, e.clientY);
      const tile = e.target.closest('.desktop-tile');
      let clickedItem = null;
      if (tile) {
        const id = tile.dataset.id;
        clickedItem = findItemById(id);
        if (!selectedIds.has(id)) {
          selectedIds.clear();
          selectedIds.add(id);
          updateSelectionClasses();
        }
      } else {
        selectedIds.clear();
        updateSelectionClasses();
      }

      showContextMenu(e.clientX, e.clientY, clickedItem);
    });
  }

  window.addEventListener('pointermove', (e) => {
    handleCursorUpdate(e.clientX, e.clientY);

    // Drag-and-drop icons
    if (dragState) {
      const dx = e.clientX - dragState.startX;
      const dy = e.clientY - dragState.startY;
      if (!dragState.active && Math.hypot(dx, dy) > 6) {
        dragState.active = true;
        for (const it of dragState.items) {
          if (it.el) it.el.classList.add('dragging');
        }
      }

      if (dragState.active) {
        for (const it of dragState.items) {
          if (it.el) {
            it.el.style.transform = `translate3d(${dx}px, ${dy}px, 0)`;
          }
        }

        const cell = pixelToCell(e.clientX, e.clientY);
        dragState.targetCol = cell.col;
        dragState.targetRow = cell.row;

        if (dropIndicatorEl) {
          const px = cellToPixel(cell.col, cell.row);
          dropIndicatorEl.style.left = px.x + 'px';
          dropIndicatorEl.style.top = px.y + 'px';
          dropIndicatorEl.hidden = false;
        }
      }
      return;
    }

    // Rubber-band drag-box selection
    if (rubberBandState) {
      const dx = e.clientX - rubberBandState.startX;
      const dy = e.clientY - rubberBandState.startY;
      if (!rubberBandState.active && Math.hypot(dx, dy) > 4) {
        rubberBandState.active = true;
        if (rubberBandEl) rubberBandEl.hidden = false;
      }

      if (rubberBandState.active && rubberBandEl) {
        const left = Math.min(rubberBandState.startX, e.clientX);
        const top = Math.min(rubberBandState.startY, e.clientY);
        const w = Math.abs(dx);
        const h = Math.abs(dy);

        rubberBandEl.style.left = left + 'px';
        rubberBandEl.style.top = top + 'px';
        rubberBandEl.style.width = w + 'px';
        rubberBandEl.style.height = h + 'px';

        const boxRight = left + w;
        const boxBottom = top + h;

        selectedIds.clear();
        for (const id of rubberBandState.baseSelection) selectedIds.add(id);

        const tiles = gridEl ? gridEl.querySelectorAll('.desktop-tile') : [];
        for (const tile of tiles) {
          const r = tile.getBoundingClientRect();
          const intersects = !(r.right < left || r.left > boxRight || r.bottom < top || r.top > boxBottom);
          if (intersects) {
            selectedIds.add(tile.dataset.id);
          }
        }
        updateSelectionClasses();
      }
    }
  }, { passive: true });

  window.addEventListener('pointerup', () => {
    if (dragState) {
      const wasDragging = dragState.active;
      const dCol = dragState.targetCol - (Number(dragState.anchorItem.col) || 0);
      const dRow = dragState.targetRow - (Number(dragState.anchorItem.row) || 0);

      for (const it of dragState.items) {
        if (it.el) {
          it.el.classList.remove('dragging');
          it.el.style.transform = '';
        }
      }
      if (dropIndicatorEl) dropIndicatorEl.hidden = true;

      if (wasDragging && (dCol !== 0 || dRow !== 0)) {
        const maxCols = getMaxCols();
        const maxRows = getMaxRows();
        const movingIds = new Set(dragState.items.map(i => i.id));
        const occupied = new Set();

        for (const existing of desktopItems) {
          if (!movingIds.has(existing.id)) {
            occupied.add(`${existing.col},${existing.row}`);
          }
        }

        const moves = [];
        for (const it of dragState.items) {
          let targetCol = Math.max(0, Math.min(maxCols - 1, it.origCol + dCol));
          let targetRow = Math.max(0, Math.min(maxRows - 1, it.origRow + dRow));

          // Find nearest free cell if target is occupied
          while (occupied.has(`${targetCol},${targetRow}`)) {
            targetRow++;
            if (targetRow >= maxRows) {
              targetRow = 0;
              targetCol = (targetCol + 1) % maxCols;
            }
          }

          occupied.add(`${targetCol},${targetRow}`);
          const model = findItemById(it.id);
          if (model) {
            model.col = targetCol;
            model.row = targetRow;
          }
          moves.push({ path: it.fullPath, col: targetCol, row: targetRow });
        }

        renderDesktopIcons();
        if (window.ZsaBridge && moves.length > 0) {
          window.ZsaBridge.send('desktop_move_items', { moves });
        }
      }

      dragState = null;
    }

    if (rubberBandState) {
      rubberBandState = null;
      if (rubberBandEl) rubberBandEl.hidden = true;
    }
  });

  window.addEventListener('keydown', (e) => {
    if (renameOverlayEl && !renameOverlayEl.hidden) {
      if (e.key === 'Escape') {
        e.preventDefault();
        closeRenameModal();
      }
      return;
    }

    if (e.key === 'Escape') {
      hideContextMenu();
      selectedIds.clear();
      updateSelectionClasses();
    } else if (e.key === 'F2') {
      const selected = getSelectedItems();
      if (selected.length === 1) {
        e.preventDefault();
        openRenameModal(selected[0]);
      }
    } else if (e.key === 'Delete') {
      const selected = getSelectedItems();
      if (selected.length > 0 && window.ZsaBridge) {
        e.preventDefault();
        window.ZsaBridge.send('desktop_delete_items', { paths: selected.map(s => s.fullPath) });
      }
    } else if (e.key === 'Enter') {
      const selected = getSelectedItems();
      if (selected.length > 0 && window.ZsaBridge) {
        e.preventDefault();
        for (const item of selected) {
          window.ZsaBridge.send('desktop_open_item', { path: item.fullPath });
        }
      }
    } else if (e.key === 'F5') {
      e.preventDefault();
      if (window.ZsaBridge) {
        window.ZsaBridge.send('desktop_refresh', { maxRows: getMaxRows() });
      }
    }
  });

  // ==================== CANVAS ARCHITECTURAL BLUEPRINT RENDERER ====================
  function resizeCanvas() {
    if (!canvas || !ctx) return;
    width = window.innerWidth;
    height = window.innerHeight;
    dpr = weakPcMode ? 1 : Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.floor(width * dpr);
    canvas.height = Math.floor(height * dpr);
    canvas.style.width = width + 'px';
    canvas.style.height = height + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    renderDesktopIcons();
    if (canvasPaused) {
      drawSingleStaticFrame();
    }
  }

  function setCanvasPaused(paused) {
    const next = Boolean(paused);
    if (canvasPaused === next) return;
    canvasPaused = next;
    if (canvasPaused) {
      if (rafId !== null) {
        cancelAnimationFrame(rafId);
        rafId = null;
      }
    } else if (rafId === null) {
      rafId = requestAnimationFrame(drawFrame);
    }
  }

  function setWeakPcMode(weakPc) {
    const next = Boolean(weakPc);
    if (weakPcMode === next) return;
    weakPcMode = next;
    document.body.classList.toggle('weak-pc-mode', weakPcMode);
    resizeCanvas();
  }

  function playDesktopReveal() {
    if (cornerStampEl) {
      cornerStampEl.classList.remove('reveal-in');
      void cornerStampEl.offsetWidth;
      cornerStampEl.classList.add('reveal-in');
    }

    if (!gridEl) return;
    const tiles = gridEl.querySelectorAll('.desktop-tile');
    tiles.forEach((tile, idx) => {
      tile.classList.remove('reveal-in');
      tile.style.setProperty('--reveal-delay', `${Math.min(idx, 18) * 28}ms`);
    });
    void gridEl.offsetWidth;
    tiles.forEach((tile) => {
      tile.classList.add('reveal-in');
    });
  }

  function drawSingleStaticFrame() {
    if (!ctx) return;
    const pal = PALETTES[resolveThemeKey()] || PALETTES.default;
    ctx.fillStyle = pal.canvas;
    ctx.fillRect(0, 0, width, height);
  }

  function updateClock() {
    const now = new Date();
    const pad = (n) => String(n).padStart(2, '0');
    if (clockEl) clockEl.textContent = `${pad(now.getHours())}:${pad(now.getMinutes())}`;
    if (secondsEl) secondsEl.textContent = `:${pad(now.getSeconds())}`;
    if (dateEl) {
      const dayName = DAYS_PL[now.getDay()];
      const monthName = MONTHS_PL[now.getMonth()];
      dateEl.textContent = `${dayName}, ${now.getDate()} ${monthName} ${now.getFullYear()}`;
    }
  }

  function pushTrail(x, y) {
    const dx = x - mouse.lastTrailX;
    const dy = y - mouse.lastTrailY;
    const dist = Math.hypot(dx, dy);
    if (dist < 18) return;

    mouse.lastTrailX = x;
    mouse.lastTrailY = y;

    trails.push({
      x,
      y,
      size: Math.min(18, 6 + dist * 0.14),
      alpha: 0.72,
      kind: trails.length % 3
    });
    if (trails.length > MAX_TRAILS) {
      trails.shift();
    }
  }

  function drawFrame(nowMs) {
    if (!ctx || canvasPaused) {
      rafId = null;
      return;
    }

    const pal = PALETTES[resolveThemeKey()] || PALETTES.default;
    const t = nowMs * 0.001;

    mouse.x += (mouse.targetX - mouse.x) * 0.12;
    mouse.y += (mouse.targetY - mouse.y) * 0.12;

    const normX = width > 0 ? (mouse.x / width - 0.5) * 2 : 0;
    const normY = height > 0 ? (mouse.y / height - 0.5) * 2 : 0;

    // 1. Background fill
    ctx.fillStyle = pal.canvas;
    ctx.fillRect(0, 0, width, height);

    // 2. Parallax architectural blueprint hairline grid
    const cell = 44;
    const majorEvery = 4;
    const shiftX = -normX * 18;
    const shiftY = -normY * 14;

    const startCol = Math.floor((-shiftX - cell) / cell);
    const endCol = Math.ceil((width - shiftX + cell) / cell);
    const startRow = Math.floor((-shiftY - cell) / cell);
    const endRow = Math.ceil((height - shiftY + cell) / cell);

    ctx.beginPath();
    ctx.lineWidth = 1;
    ctx.strokeStyle = pal.gridMinor;
    for (let c = startCol; c <= endCol; c++) {
      if (c % majorEvery === 0) continue;
      const x = Math.round(c * cell + shiftX) + 0.5;
      ctx.moveTo(x, 0);
      ctx.lineTo(x, height);
    }
    for (let r = startRow; r <= endRow; r++) {
      if (r % majorEvery === 0) continue;
      const y = Math.round(r * cell + shiftY) + 0.5;
      ctx.moveTo(0, y);
      ctx.lineTo(width, y);
    }
    ctx.stroke();

    ctx.beginPath();
    ctx.lineWidth = 1;
    ctx.strokeStyle = pal.gridMajor;
    for (let c = startCol; c <= endCol; c++) {
      if (c % majorEvery !== 0) continue;
      const x = Math.round(c * cell + shiftX) + 0.5;
      ctx.moveTo(x, 0);
      ctx.lineTo(x, height);
    }
    for (let r = startRow; r <= endRow; r++) {
      if (r % majorEvery !== 0) continue;
      const y = Math.round(r * cell + shiftY) + 0.5;
      ctx.moveTo(0, y);
      ctx.lineTo(width, y);
    }
    ctx.stroke();

    // 3. Subtle architectural calibration crosses
    ctx.lineWidth = 1;
    for (let i = 0; i < marks.length; i++) {
      const m = marks[i];
      const mx = m.nx * width + shiftX * m.depth + Math.sin(t * 0.45 + m.phase) * 3;
      const my = m.ny * height + shiftY * m.depth + Math.cos(t * 0.4 + m.phase) * 3;
      const d = Math.hypot(mouse.x - mx, mouse.y - my);
      const near = Math.max(0, 1 - d / 240);

      ctx.strokeStyle = near > 0.05
        ? `rgba(${pal.accentRgb}, ${(0.25 + near * 0.65).toFixed(3)})`
        : `rgba(${pal.inkRgb}, 0.18)`;

      const s = m.size + near * 4;
      ctx.beginPath();
      ctx.moveTo(mx - s, my);
      ctx.lineTo(mx + s, my);
      ctx.moveTo(mx, my - s);
      ctx.lineTo(mx, my + s);
      ctx.stroke();
    }

    // 4. Fading geometric cursor trails
    for (let i = trails.length - 1; i >= 0; i--) {
      const tr = trails[i];
      tr.alpha -= 0.014;
      if (tr.alpha <= 0.01) {
        trails.splice(i, 1);
        continue;
      }

      const half = tr.size * 0.5;
      ctx.strokeStyle = `rgba(${pal.accentRgb}, ${(tr.alpha * 0.55).toFixed(3)})`;
      ctx.lineWidth = 1;

      if (tr.kind === 0) {
        ctx.strokeRect(Math.round(tr.x - half) + 0.5, Math.round(tr.y - half) + 0.5, Math.round(tr.size), Math.round(tr.size));
      } else if (tr.kind === 1) {
        const b = Math.max(4, half * 0.7);
        ctx.beginPath();
        ctx.moveTo(tr.x - half, tr.y - half + b);
        ctx.lineTo(tr.x - half, tr.y - half);
        ctx.lineTo(tr.x - half + b, tr.y - half);
        ctx.moveTo(tr.x + half - b, tr.y + half);
        ctx.lineTo(tr.x + half, tr.y + half);
        ctx.lineTo(tr.x + half, tr.y + half - b);
        ctx.stroke();
      } else {
        ctx.beginPath();
        ctx.moveTo(tr.x - half * 0.7, tr.y);
        ctx.lineTo(tr.x + half * 0.7, tr.y);
        ctx.moveTo(tr.x, tr.y - half * 0.7);
        ctx.lineTo(tr.x, tr.y + half * 0.7);
        ctx.stroke();
      }
    }

    // 5. Magnetic cobalt coordinate crosshairs
    if (mouse.active) {
      const nearestMajorX = Math.round((mouse.x - shiftX) / (cell * majorEvery)) * (cell * majorEvery) + shiftX;
      const nearestMajorY = Math.round((mouse.y - shiftY) / (cell * majorEvery)) * (cell * majorEvery) + shiftY;
      const snapDist = Math.hypot(mouse.x - nearestMajorX, mouse.y - nearestMajorY);
      const snapFactor = snapDist < 42 ? (1 - snapDist / 42) * 0.45 : 0;

      const cx = Math.round(mouse.x + (nearestMajorX - mouse.x) * snapFactor) + 0.5;
      const cy = Math.round(mouse.y + (nearestMajorY - mouse.y) * snapFactor) + 0.5;

      ctx.strokeStyle = `rgba(${pal.accentRgb}, 0.14)`;
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.moveTo(cx, 0);
      ctx.lineTo(cx, height);
      ctx.moveTo(0, cy);
      ctx.lineTo(width, cy);
      ctx.stroke();

      ctx.strokeStyle = `rgba(${pal.accentRgb}, 0.72)`;
      ctx.lineWidth = 1.25;
      const r = 13;
      ctx.strokeRect(cx - r, cy - r, r * 2, r * 2);

      ctx.fillStyle = pal.accent;
      ctx.fillRect(cx - 2, cy - 2, 4, 4);
    }

    rafId = canvasPaused ? null : requestAnimationFrame(drawFrame);
  }

  function handleCursorUpdate(rawX, rawY) {
    if (!Number.isFinite(rawX) || !Number.isFinite(rawY)) return;
    const cx = Math.max(0, Math.min(width, rawX));
    const cy = Math.max(0, Math.min(height, rawY));
    mouse.active = true;
    mouse.targetX = cx;
    mouse.targetY = cy;
    pushTrail(cx, cy);

    if (coordXEl) coordXEl.textContent = String(Math.round(cx)).padStart(4, '0');
    if (coordYEl) coordYEl.textContent = String(Math.round(cy)).padStart(4, '0');
  }

  window.addEventListener('resize', resizeCanvas);

  window.addEventListener('pointerleave', () => {
    mouse.active = false;
    mouse.targetX = width * 0.5;
    mouse.targetY = height * 0.5;
  });

  // ==================== BRIDGE SUBSCRIPTIONS ====================
  if (window.ZsaBridge) {
    window.ZsaBridge.on('state_update', (payload) => {
      applyStationInfo(payload);
    });

    window.ZsaBridge.on('theme_select', (payload) => {
      if (payload && payload.theme) {
        const t = String(payload.theme).toLowerCase();
        activeThemeKey = (t === 'gold' || t === 'matrix') ? t : 'default';
      }
    });

    window.ZsaBridge.on('cursor_move', (payload) => {
      if (!payload || typeof payload !== 'object') return;
      const px = Number(payload.x);
      const py = Number(payload.y);
      if (!Number.isFinite(px) || !Number.isFinite(py)) return;
      const srcW = Number(payload.width);
      const srcH = Number(payload.height);
      const mappedX = (Number.isFinite(srcW) && srcW > 0) ? (px / srcW) * width : px;
      const mappedY = (Number.isFinite(srcH) && srcH > 0) ? (py / srcH) * height : py;
      handleCursorUpdate(mappedX, mappedY);
    });

    window.ZsaBridge.on('windows_mode', (payload) => {
      const isWinMode = Boolean(payload && payload.active);
      document.body.classList.toggle('windows-desktop-mode', isWinMode);
      if (versionEl) {
        versionEl.textContent = isWinMode ? 'ZSA OS 9.4.0 • TRYB WINDOWS' : 'ZSA OS 9.4.0';
      }
    });

    window.ZsaBridge.on('wallpaper_perf', (payload) => {
      if (!payload || typeof payload !== 'object') return;
      if (payload.weakPc !== undefined) {
        setWeakPcMode(Boolean(payload.weakPc));
      }
      if (payload.paused !== undefined) {
        setCanvasPaused(Boolean(payload.paused));
      }
    });

    window.ZsaBridge.on('desktop_reveal', () => {
      playDesktopReveal();
    });

    window.ZsaBridge.on('incognito_state', (payload) => {
      setIncognitoState(Boolean(payload && payload.active));
    });

    window.ZsaBridge.on('desktop_icons_update', (payload) => {
      if (!payload || typeof payload !== 'object') return;
      if (payload.isIncognito !== undefined) {
        setIncognitoState(Boolean(payload.isIncognito));
      }
      desktopItems = Array.isArray(payload.items) ? payload.items : [];
      renderDesktopIcons();
    });

    window.ZsaBridge.on('desktop_folder_created', (payload) => {
      if (payload && payload.path) {
        pendingNewFolderRename = String(payload.path);
      }
    });

    // Request initial icons once ready
    window.ZsaBridge.send('desktop_get_icons', { maxRows: getMaxRows() });
  }

  // Init
  seedMarks();
  resizeCanvas();
  updateClock();
  setInterval(updateClock, 1000);
  rafId = requestAnimationFrame(drawFrame);
})();
