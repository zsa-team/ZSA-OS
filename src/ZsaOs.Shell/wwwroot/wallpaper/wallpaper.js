/**
 * ZSA OS 9.2.0 — Interactive Mouse-Reactive Architectural Indeks Wallpaper (wallpaper.js)
 * 60fps Canvas blueprint hairline grid with parallax, magnetic cobalt crosshairs,
 * fading geometric cursor trails, 3D leaning ZSA bookmark emblem, and live Polish clock stamp.
 * Supports both direct pointermove and WorkerW GetCursorPos bridge events (`cursor_move`).
 */
(function () {
  'use strict';

  const canvas = document.getElementById('wallpaper-canvas');
  const ctx = canvas ? canvas.getContext('2d') : null;
  const emblemRig = document.getElementById('emblem-rig');
  const clockEl = document.getElementById('wp-clock');
  const secondsEl = document.getElementById('wp-seconds');
  const dateEl = document.getElementById('wp-date');
  const stationEl = document.getElementById('wp-station');
  const versionEl = document.querySelector('.stamp-version');
  const coordXEl = document.getElementById('wp-coord-x');
  const coordYEl = document.getElementById('wp-coord-y');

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

  let activeThemeKey = 'default';
  let width = window.innerWidth;
  let height = window.innerHeight;
  let dpr = Math.min(window.devicePixelRatio || 1, 2);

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

  // Geometric fading cursor trails
  const trails = [];
  const MAX_TRAILS = 38;

  // Subtle architectural floating calibration marks
  const marks = [];
  function seedMarks() {
    marks.length = 0;
    const count = 14;
    for (let i = 0; i < count; i++) {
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
  }

  function resizeCanvas() {
    if (!canvas || !ctx) return;
    width = window.innerWidth;
    height = window.innerHeight;
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.floor(width * dpr);
    canvas.height = Math.floor(height * dpr);
    canvas.style.width = width + 'px';
    canvas.style.height = height + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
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

    // Snap geometric tick near nearest grid intersection or cursor
    trails.push({
      x: x,
      y: y,
      size: Math.min(18, 6 + dist * 0.14),
      alpha: 0.72,
      kind: trails.length % 3 // 0 = square, 1 = corner bracket, 2 = cross tick
    });
    if (trails.length > MAX_TRAILS) {
      trails.shift();
    }
  }

  function drawFrame(nowMs) {
    if (!ctx) return;

    const pal = PALETTES[resolveThemeKey()] || PALETTES.default;
    const t = nowMs * 0.001;

    // Smooth lerp toward mouse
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

    // Minor lines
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

    // Major lines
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

    // 3. Subtle architectural calibration crosses that react to cursor proximity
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

    // 5. Magnetic cobalt coordinate crosshairs snapping subtly to major grid intersections
    if (mouse.active) {
      const nearestMajorX = Math.round((mouse.x - shiftX) / (cell * majorEvery)) * (cell * majorEvery) + shiftX;
      const nearestMajorY = Math.round((mouse.y - shiftY) / (cell * majorEvery)) * (cell * majorEvery) + shiftY;
      const snapDist = Math.hypot(mouse.x - nearestMajorX, mouse.y - nearestMajorY);
      const snapFactor = snapDist < 42 ? (1 - snapDist / 42) * 0.45 : 0;

      const cx = Math.round(mouse.x + (nearestMajorX - mouse.x) * snapFactor) + 0.5;
      const cy = Math.round(mouse.y + (nearestMajorY - mouse.y) * snapFactor) + 0.5;

      // Full-screen subtle hairline axes
      ctx.strokeStyle = `rgba(${pal.accentRgb}, 0.14)`;
      ctx.lineWidth = 1;
      ctx.beginPath();
      ctx.moveTo(cx, 0);
      ctx.lineTo(cx, height);
      ctx.moveTo(0, cy);
      ctx.lineTo(width, cy);
      ctx.stroke();

      // Crisp cobalt reticle around cursor
      ctx.strokeStyle = `rgba(${pal.accentRgb}, 0.72)`;
      ctx.lineWidth = 1.25;
      const r = 13;
      ctx.strokeRect(cx - r, cy - r, r * 2, r * 2);

      // Center precision dot
      ctx.fillStyle = pal.accent;
      ctx.fillRect(cx - 2, cy - 2, 4, 4);
    }

    // 6. Subtle 3D lean on the split-diagonal ZSA bookmark emblem
    if (emblemRig) {
      const rotY = normX * 9.5;
      const rotX = -normY * 7.5;
      const floatY = Math.sin(t * 1.1) * 3.5;
      const tx = normX * 10;
      const ty = normY * 7 + floatY;
      emblemRig.style.transform = `translate3d(${tx.toFixed(2)}px, ${ty.toFixed(2)}px, 0) rotateX(${rotX.toFixed(2)}deg) rotateY(${rotY.toFixed(2)}deg)`;
    }

    requestAnimationFrame(drawFrame);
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

  // Event listeners
  window.addEventListener('resize', resizeCanvas);

  window.addEventListener('pointermove', (e) => {
    handleCursorUpdate(e.clientX, e.clientY);
  }, { passive: true });

  window.addEventListener('pointerleave', () => {
    mouse.active = false;
    mouse.targetX = width * 0.5;
    mouse.targetY = height * 0.5;
  });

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
        versionEl.textContent = isWinMode ? 'ZSA OS 9.2.0 • TRYB WINDOWS' : 'ZSA OS 9.2.0';
      }
    });
  }

  // Init
  seedMarks();
  resizeCanvas();
  updateClock();
  setInterval(updateClock, 1000);
  requestAnimationFrame(drawFrame);
})();
