/**
 * ZSA OS 9.4.2 — ZSA Trolling Overlay Engine (troll.js)
 * Handles troll_init & troll_frame for ALL overlay troll modes:
 * - fps_1: Frozen desktop canvas updated via troll_frame once per second + 1 FPS HUD
 * - meme_5m: Full-screen meme image + timer + ZSA ULTRA immunity CTA
 * - mega_snake: Full-screen ZSA Mega-Snake starting with 18 segments + 5s chaotic events
 * - hell_schedule: Phase 1 Survey -> Phase 2 Fullscreen 2-min 20-lessons/day Hell Timetable
 * - click_monetize: Click-chaser spawning persistent "KUP ZSA PREMIUM! BLIK!" popups
 * - upside_down: Captured desktop flipped rotate(180deg) + timer
 * - black_mono: Stark black-and-monochrome desaturated overlay filter + timer
 * Sends troll_completed { trollId } when timer/goal finishes.
 */
(function () {
  'use strict';

  const SCHOOL_SUBJECTS = [
    'Matematyka',
    'Język polski',
    'Fizyka',
    'Chemia',
    'Historia',
    'Bazy danych SQL',
    'Sieci komputerowe',
    'PHP / INF.03',
    'Biologia',
    'Wychowanie fizyczne'
  ];

  const BLIK_TAUNTS = [
    'KUP ZSA PREMIUM! BLIK!',
    'BRAK SUBSKRYPCJI! WYKONAJ PRZELEW BLIK!',
    'KLIKNIĘCIE PŁATNE W PLANIE FREE — KOD ZSA2026!',
    'ODBLOKUJ MYSZKĘ W ZSA ULTRA (-40% ROCZNIE)!'
  ];

  const state = {
    trollId: 'fps_1',
    durationSeconds: 30,
    remainingSeconds: 30,
    senderLabel: 'ZSA TROLLING ENGINE',
    completed: false,
    selectedSubject: 'Matematyka',
    clickCount: 0
  };

  const dom = {
    viewDesktop: document.getElementById('view-desktop-effect'),
    desktopCanvas: document.getElementById('desktop-effect-canvas'),
    monoOverlay: document.getElementById('mono-film-overlay'),
    desktopHudTitle: document.getElementById('desktop-hud-title'),
    desktopHudSender: document.getElementById('desktop-hud-sender'),
    desktopHudTimer: document.getElementById('desktop-hud-timer'),

    viewMeme: document.getElementById('view-meme'),
    memeHudSender: document.getElementById('meme-hud-sender'),
    memeTimer: document.getElementById('meme-timer'),
    memeImage: document.getElementById('meme-image'),
    memeTitle: document.getElementById('meme-title'),
    memeCaption: document.getElementById('meme-caption'),

    viewSnake: document.getElementById('view-snake'),
    snakeCanvas: document.getElementById('snake-canvas'),
    snakeSender: document.getElementById('snake-sender'),
    snakeScore: document.getElementById('snake-score'),
    snakeTarget: document.getElementById('snake-target'),
    snakeLength: document.getElementById('snake-length'),
    snakeTimer: document.getElementById('snake-timer'),
    snakeEventBanner: document.getElementById('snake-event-banner'),
    snakeEventText: document.getElementById('snake-event-text'),
    snakeFakeAlarm: document.getElementById('snake-fake-alarm'),

    viewHell: document.getElementById('view-hell-schedule'),
    hellSurveyStage: document.getElementById('hell-survey-stage'),
    hellSubjectChips: document.getElementById('hell-subject-chips'),
    hellReasonInput: document.getElementById('hell-reason-input'),
    btnSubmitSurvey: document.getElementById('btn-submit-hell-survey'),
    hellTimetableStage: document.getElementById('hell-timetable-stage'),
    hellTtTitle: document.getElementById('hell-tt-title'),
    hellTtReason: document.getElementById('hell-tt-reason'),
    hellTtTimer: document.getElementById('hell-tt-timer'),
    hellTtBody: document.getElementById('hell-tt-body'),

    viewClick: document.getElementById('view-click-monetize'),
    clickStage: document.getElementById('click-chaser-stage'),
    clickCounterLabel: document.getElementById('click-counter-label'),
    clickTimer: document.getElementById('click-timer'),
    clickPopupsLayer: document.getElementById('click-popups-layer')
  };

  let countdownInterval = null;
  let lastFramePaintAt = 0;

  function formatMMSS(sec) {
    const s = Math.max(0, Math.floor(sec));
    const m = Math.floor(s / 60);
    const rem = s % 60;
    return `${String(m).padStart(2, '0')}:${String(rem).padStart(2, '0')}`;
  }

  function escapeHtml(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function normalizeTrollId(raw) {
    const key = String(raw || '').trim().toLowerCase();
    if (key === '1fps' || key === 'fps1' || key === 'fps_1') return 'fps_1';
    if (key === 'meme' || key === 'meme_5m' || key === 'meme5m') return 'meme_5m';
    if (key === 'snake' || key === 'mega_snake' || key === 'megasnake') return 'mega_snake';
    if (key === 'schedule' || key === 'hell_schedule' || key === 'hellschedule') return 'hell_schedule';
    if (key === 'click' || key === 'monetize' || key === 'click_monetize') return 'click_monetize';
    if (key === 'upside' || key === 'upside_down' || key === 'flip') return 'upside_down';
    if (key === 'mono' || key === 'black_mono' || key === 'bw') return 'black_mono';
    return key || 'fps_1';
  }

  function hideAllViews() {
    [dom.viewDesktop, dom.viewMeme, dom.viewSnake, dom.viewHell, dom.viewClick].forEach((v) => {
      if (v) v.classList.add('hidden');
    });
    document.body.classList.remove('mode-transparent', 'mode-black-mono');
    if (dom.desktopCanvas) {
      dom.desktopCanvas.classList.remove('flipped-180', 'black-mono-filter');
    }
    if (dom.monoOverlay) dom.monoOverlay.classList.add('hidden');
  }

  function stopAllTimers() {
    if (countdownInterval) {
      clearInterval(countdownInterval);
      countdownInterval = null;
    }
    stopSnakeEngine();
  }

  function finishTroll(extra) {
    if (state.completed) return;
    state.completed = true;
    stopAllTimers();

    if (window.ZsaBridge) {
      window.ZsaBridge.send('troll_completed', Object.assign({ trollId: state.trollId }, extra || {}));
    }
  }

  function startCountdown(seconds, timerEl) {
    if (countdownInterval) clearInterval(countdownInterval);
    state.remainingSeconds = Math.max(1, Number(seconds) || 30);
    if (timerEl) timerEl.textContent = formatMMSS(state.remainingSeconds);

    countdownInterval = setInterval(() => {
      state.remainingSeconds--;
      if (timerEl) timerEl.textContent = formatMMSS(state.remainingSeconds);
      if (state.remainingSeconds <= 0) {
        finishTroll({});
      }
    }, 1000);
  }

  // ==================== DESKTOP CANVAS FRAME PAINTER (fps_1, upside_down, black_mono) ====================
  function drawDesktopFrame(dataUrl, forceImmediate) {
    const canvas = dom.desktopCanvas;
    if (!canvas) return;

    const now = performance.now();
    // Enforce true 1 FPS throttle in fps_1 mode
    if (!forceImmediate && state.trollId === 'fps_1' && (now - lastFramePaintAt) < 950) {
      return;
    }
    lastFramePaintAt = now;

    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    canvas.width = window.innerWidth;
    canvas.height = window.innerHeight;

    if (!dataUrl) {
      ctx.fillStyle = state.trollId === 'black_mono' ? '#0A0A0A' : '#080D1A';
      ctx.fillRect(0, 0, canvas.width, canvas.height);
      ctx.strokeStyle = 'rgba(255,255,255,0.06)';
      for (let x = 0; x < canvas.width; x += 48) {
        ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, canvas.height); ctx.stroke();
      }
      for (let y = 0; y < canvas.height; y += 48) {
        ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(canvas.width, y); ctx.stroke();
      }
      ctx.fillStyle = 'rgba(248,250,252,0.5)';
      ctx.font = 'bold 24px Consolas, monospace';
      ctx.textAlign = 'center';
      ctx.fillText(
        state.trollId === 'fps_1' ? 'ZSA 1 FPS CAPTURE BUFFER • OCZEKIWANIE NA KLATKĘ...' :
        state.trollId === 'upside_down' ? 'TRYB DO GÓRY NOGAMI (180°) • ZSA OS 9.4.2' :
        'TRYB CZARNO-BIAŁY NOIR • ZSA OS 9.4.2',
        canvas.width / 2,
        canvas.height / 2
      );
      return;
    }

    const img = new Image();
    img.onload = () => {
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
    };
    img.src = dataUrl;
  }

  function initDesktopEffectMode(mode, payload) {
    if (dom.viewDesktop) dom.viewDesktop.classList.remove('hidden');

    if (mode === 'fps_1') {
      if (dom.desktopHudTitle) dom.desktopHudTitle.textContent = '1 FPS MODE • ZSA TROLLING ENGINE';
    } else if (mode === 'upside_down') {
      if (dom.desktopHudTitle) dom.desktopHudTitle.textContent = 'TRYB 180° DO GÓRY NOGAMI • ZSA TROLL';
      if (dom.desktopCanvas) dom.desktopCanvas.classList.add('flipped-180');
    } else if (mode === 'black_mono') {
      document.body.classList.add('mode-black-mono');
      if (dom.desktopHudTitle) dom.desktopHudTitle.textContent = 'TRYB MONOCHROMATYCZNY • ZERO KOLORÓW';
      if (dom.desktopCanvas) dom.desktopCanvas.classList.add('black-mono-filter');
      if (dom.monoOverlay) dom.monoOverlay.classList.remove('hidden');
    }

    if (dom.desktopHudSender) dom.desktopHudSender.textContent = `OD: ${state.senderLabel}`;
    drawDesktopFrame(payload.screenshotDataUrl || '', true);
    startCountdown(payload.durationSeconds || 30, dom.desktopHudTimer);
  }

  // ==================== MODE 2: MEME 5M ====================
  function initMemeMode(payload) {
    if (dom.viewMeme) dom.viewMeme.classList.remove('hidden');
    if (dom.memeHudSender) dom.memeHudSender.textContent = `OD: ${state.senderLabel}`;
    if (dom.memeTitle) dom.memeTitle.textContent = payload.memeTitle || 'OFICJALNY MEM ZSA OS 9.4.2';
    if (dom.memeCaption) dom.memeCaption.textContent = payload.memeCaption || 'Aktywuj ZSA ULTRA, aby zablokować ataki memowe na 100%!';

    if (dom.memeImage) {
      dom.memeImage.onerror = () => {
        dom.memeImage.onerror = null;
        dom.memeImage.src = '../../assets/memes/meme_01.png';
      };
      dom.memeImage.src = payload.memeUrl || '../../assets/memes/meme_01.png';
    }

    startCountdown(payload.durationSeconds || 300, dom.memeTimer);
  }

  // ==================== MODE 3: MEGA SNAKE (18 SEGMENTS + 5s CHAOS EVENTS) ====================
  const SNAKE_COLS = 38;
  const SNAKE_ROWS = 24;
  const SNAKE_CELL = 20;
  const INITIAL_SNAKE_LEN = 18;

  const snake = {
    body: [],
    dir: { x: 1, y: 0 },
    nextDir: { x: 1, y: 0 },
    food: { x: 28, y: 12 },
    score: 0,
    targetScore: 10,
    invertedControls: false,
    turboSpeed: false,
    loopId: null,
    chaosId: null,
    alarmTimeout: null,
    active: false
  };

  function spawnSnakeBody() {
    snake.body = [];
    const startX = 20;
    const startY = 12;
    for (let i = 0; i < INITIAL_SNAKE_LEN; i++) {
      snake.body.push({ x: startX - i, y: startY });
    }
    snake.dir = { x: 1, y: 0 };
    snake.nextDir = { x: 1, y: 0 };
  }

  function placeSnakeFood() {
    for (let attempt = 0; attempt < 100; attempt++) {
      const fx = Math.floor(Math.random() * SNAKE_COLS);
      const fy = Math.floor(Math.random() * SNAKE_ROWS);
      const onBody = snake.body.some((seg) => seg.x === fx && seg.y === fy);
      if (!onBody) {
        snake.food = { x: fx, y: fy };
        return;
      }
    }
    snake.food = { x: 5, y: 5 };
  }

  function updateSnakeHud() {
    if (dom.snakeScore) dom.snakeScore.textContent = String(snake.score);
    if (dom.snakeTarget) dom.snakeTarget.textContent = String(snake.targetScore);
    if (dom.snakeLength) dom.snakeLength.textContent = String(snake.body.length);
  }

  function setSnakeBanner(text, isChaos) {
    if (!dom.snakeEventBanner || !dom.snakeEventText) return;
    dom.snakeEventText.textContent = text;
    dom.snakeEventBanner.classList.toggle('chaos', Boolean(isChaos));
  }

  function restartSnakeLoop() {
    if (snake.loopId) clearInterval(snake.loopId);
    const tickMs = snake.turboSpeed ? 62 : 115;
    snake.loopId = setInterval(stepSnake, tickMs);
  }

  function triggerChaosEvent() {
    if (!snake.active || state.completed) return;

    // Reset transient effects first
    snake.invertedControls = false;
    snake.turboSpeed = false;
    if (dom.snakeFakeAlarm) dom.snakeFakeAlarm.classList.add('hidden');

    const roll = Math.floor(Math.random() * 4);
    if (roll === 0) {
      snake.invertedControls = true;
      setSnakeBanner('INWERSJA STEROWANIA! Strzałki i WASD działają odwrotnie przez 5s!', true);
    } else if (roll === 1) {
      placeSnakeFood();
      setSnakeBanner('TELEPORT JEDZENIA! Jabłko ZSA uciekło w inne miejsce!', true);
    } else if (roll === 2) {
      setSnakeBanner('FAŁSZYWY ALARM! Mister E. zbliża się do sali 603!', true);
      if (dom.snakeFakeAlarm) dom.snakeFakeAlarm.classList.remove('hidden');
      if (snake.alarmTimeout) clearTimeout(snake.alarmTimeout);
      snake.alarmTimeout = setTimeout(() => {
        if (dom.snakeFakeAlarm) dom.snakeFakeAlarm.classList.add('hidden');
      }, 2100);
    } else {
      snake.turboSpeed = true;
      setSnakeBanner('TURBO PRĘDKOŚĆ! 2x tempo Mega-Węża przez 5s!', true);
    }

    if (window.ZsaBridge) window.ZsaBridge.playSound('bell');
    restartSnakeLoop();
  }

  function stepSnake() {
    if (!snake.active || state.completed) return;

    snake.dir = snake.nextDir;
    const head = snake.body[0];
    const nextHead = { x: head.x + snake.dir.x, y: head.y + snake.dir.y };

    const hitWall = nextHead.x < 0 || nextHead.x >= SNAKE_COLS || nextHead.y < 0 || nextHead.y >= SNAKE_ROWS;
    const hitSelf = snake.body.some((seg) => seg.x === nextHead.x && seg.y === nextHead.y);

    if (hitWall || hitSelf) {
      if (window.ZsaBridge) window.ZsaBridge.playSound('fail');
      spawnSnakeBody();
      setSnakeBanner('KOLIZJA! Mega-Wąż wraca do 18 segmentów — graj dalej!', true);
      updateSnakeHud();
      drawSnake();
      return;
    }

    snake.body.unshift(nextHead);

    if (nextHead.x === snake.food.x && nextHead.y === snake.food.y) {
      snake.score++;
      if (window.ZsaBridge) window.ZsaBridge.playSound('coin');
      placeSnakeFood();
      updateSnakeHud();

      if (snake.score >= snake.targetScore) {
        drawSnake();
        finishTroll({ score: snake.score });
        return;
      }
    } else {
      snake.body.pop();
    }

    drawSnake();
  }

  function drawSnake() {
    const canvas = dom.snakeCanvas;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    ctx.fillStyle = '#090F1D';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    // Subtle grid
    ctx.strokeStyle = 'rgba(148, 163, 184, 0.08)';
    ctx.lineWidth = 1;
    for (let x = 0; x <= SNAKE_COLS; x++) {
      ctx.beginPath(); ctx.moveTo(x * SNAKE_CELL, 0); ctx.lineTo(x * SNAKE_CELL, canvas.height); ctx.stroke();
    }
    for (let y = 0; y <= SNAKE_ROWS; y++) {
      ctx.beginPath(); ctx.moveTo(0, y * SNAKE_CELL); ctx.lineTo(canvas.width, y * SNAKE_CELL); ctx.stroke();
    }

    // Food (golden ZSA Coin apple)
    ctx.fillStyle = '#FACC15';
    ctx.beginPath();
    ctx.arc(
      snake.food.x * SNAKE_CELL + SNAKE_CELL / 2,
      snake.food.y * SNAKE_CELL + SNAKE_CELL / 2,
      SNAKE_CELL * 0.4,
      0,
      Math.PI * 2
    );
    ctx.fill();

    // Snake segments (starts HUGE at 18!)
    snake.body.forEach((seg, idx) => {
      const ratio = idx / Math.max(1, snake.body.length);
      if (idx === 0) {
        ctx.fillStyle = snake.invertedControls ? '#EF4444' : '#F97316';
      } else {
        ctx.fillStyle = idx % 2 === 0
          ? `rgba(234, 179, 8, ${(1 - ratio * 0.45).toFixed(2)})`
          : `rgba(249, 115, 22, ${(0.95 - ratio * 0.45).toFixed(2)})`;
      }
      ctx.fillRect(seg.x * SNAKE_CELL + 1.5, seg.y * SNAKE_CELL + 1.5, SNAKE_CELL - 3, SNAKE_CELL - 3);
    });
  }

  function stopSnakeEngine() {
    snake.active = false;
    if (snake.loopId) { clearInterval(snake.loopId); snake.loopId = null; }
    if (snake.chaosId) { clearInterval(snake.chaosId); snake.chaosId = null; }
    if (snake.alarmTimeout) { clearTimeout(snake.alarmTimeout); snake.alarmTimeout = null; }
  }

  function initMegaSnakeMode(payload) {
    if (dom.viewSnake) dom.viewSnake.classList.remove('hidden');
    if (dom.snakeSender) dom.snakeSender.textContent = `OD: ${state.senderLabel} • START: 18 SEGMENTÓW`;

    snake.score = 0;
    snake.targetScore = (typeof payload.targetScore === 'number' && payload.targetScore > 0) ? payload.targetScore : 10;
    snake.invertedControls = false;
    snake.turboSpeed = false;
    snake.active = true;

    spawnSnakeBody();
    placeSnakeFood();
    updateSnakeHud();
    setSnakeBanner('Sterowanie: Strzałki / WASD. Co 5 sekund losowy efekt trollujący!', false);
    drawSnake();

    restartSnakeLoop();
    snake.chaosId = setInterval(triggerChaosEvent, 5000);
    startCountdown(payload.durationSeconds || 120, dom.snakeTimer);
  }

  // ==================== MODE 4: HELL SCHEDULE (SURVEY -> 20 LESSONS/DAY) ====================
  function buildHellTimetableRows(subjectName) {
    if (!dom.hellTtBody) return;
    const rows = [];
    let totalMinutes = 7 * 60; // 07:00 start

    for (let lesson = 1; lesson <= 20; lesson++) {
      const startH = Math.floor(totalMinutes / 60);
      const startM = totalMinutes % 60;
      const endMin = totalMinutes + 45;
      const endH = Math.floor(endMin / 60);
      const endM = endMin % 60;
      const timeStr = `${String(startH).padStart(2, '0')}:${String(startM).padStart(2, '0')} – ${String(endH).padStart(2, '0')}:${String(endM).padStart(2, '0')}`;
      totalMinutes += 50; // 45m lesson + 5m break

      const tag = lesson % 4 === 0 ? 'KARTKÓWKA OBOWIĄZKOWA' : (lesson % 5 === 0 ? 'ODPYTYWANIE PRZY TABLICY' : 'SALA 603 • OBECNOŚĆ 100%');
      rows.push(`
        <tr>
          <td class="hell-tt-nr">${lesson}.</td>
          <td class="hell-tt-time">${timeStr}</td>
          <td class="hell-tt-cell">${escapeHtml(subjectName)}<small>${tag}</small></td>
          <td class="hell-tt-cell">${escapeHtml(subjectName)}<small>${tag}</small></td>
          <td class="hell-tt-cell">${escapeHtml(subjectName)}<small>${tag}</small></td>
          <td class="hell-tt-cell">${escapeHtml(subjectName)}<small>${tag}</small></td>
          <td class="hell-tt-cell">${escapeHtml(subjectName)}<small>${tag}</small></td>
        </tr>
      `);
    }

    dom.hellTtBody.innerHTML = rows.join('');
  }

  function submitHellSurvey() {
    const subject = state.selectedSubject || 'Matematyka';
    const rawReason = dom.hellReasonInput ? dom.hellReasonInput.value.trim() : '';
    const reason = rawReason || 'Bo tak i już (brak argumentacji ucznia)';

    if (window.ZsaBridge) {
      window.ZsaBridge.send('troll_hell_schedule_submit', { subject: subject, reason: reason });
      window.ZsaBridge.playSound('alarm');
    }

    if (dom.hellSurveyStage) dom.hellSurveyStage.classList.add('hidden');
    if (dom.hellTimetableStage) dom.hellTimetableStage.classList.remove('hidden');
    if (dom.hellTtTitle) dom.hellTtTitle.textContent = `PIEKIELNY PLAN LEKCJI: ${subject.toUpperCase()} (20 LEKCJI DZIENNIE!)`;
    if (dom.hellTtReason) {
      dom.hellTtReason.textContent = `Twój powód: „${reason}” — Rada ZSA zwiększyła wymiar zajęć do 100 lekcji w tygodniu!`;
    }

    buildHellTimetableRows(subject);
    startCountdown(state.durationSeconds || 120, dom.hellTtTimer);
  }

  function initHellScheduleMode(payload) {
    state.durationSeconds = (typeof payload.durationSeconds === 'number' && payload.durationSeconds > 0)
      ? payload.durationSeconds
      : 120;

    if (dom.viewHell) dom.viewHell.classList.remove('hidden');
    if (dom.hellSurveyStage) dom.hellSurveyStage.classList.remove('hidden');
    if (dom.hellTimetableStage) dom.hellTimetableStage.classList.add('hidden');

    if (dom.hellSubjectChips) {
      dom.hellSubjectChips.innerHTML = SCHOOL_SUBJECTS.map((subj, idx) => `
        <button type="button" class="subject-chip${idx === 0 ? ' selected' : ''}" data-subject="${escapeHtml(subj)}">
          ${escapeHtml(subj)}
        </button>
      `).join('');

      state.selectedSubject = SCHOOL_SUBJECTS[0];
      dom.hellSubjectChips.querySelectorAll('.subject-chip').forEach((chip) => {
        chip.addEventListener('click', () => {
          dom.hellSubjectChips.querySelectorAll('.subject-chip').forEach((c) => c.classList.remove('selected'));
          chip.classList.add('selected');
          state.selectedSubject = chip.dataset.subject || SCHOOL_SUBJECTS[0];
        });
      });
    }
  }

  // ==================== MODE 5: CLICK MONETIZE ====================
  function spawnBlikPopup(clientX, clientY) {
    if (!dom.clickPopupsLayer) return;

    state.clickCount++;
    if (dom.clickCounterLabel) dom.clickCounterLabel.textContent = `KLIKNIĘCIA: ${state.clickCount}`;

    // Cap to 40 popups so DOM remains super snappy
    while (dom.clickPopupsLayer.children.length >= 40) {
      dom.clickPopupsLayer.removeChild(dom.clickPopupsLayer.firstChild);
    }

    const x = Math.max(12, Math.min(window.innerWidth - 290, clientX - 135 + (Math.random() - 0.5) * 28));
    const y = Math.max(76, Math.min(window.innerHeight - 170, clientY - 60 + (Math.random() - 0.5) * 28));
    const title = BLIK_TAUNTS[state.clickCount % BLIK_TAUNTS.length];

    const popup = document.createElement('div');
    popup.className = 'blik-popup';
    popup.style.left = `${Math.round(x)}px`;
    popup.style.top = `${Math.round(y)}px`;
    popup.innerHTML = `
      <div class="blik-popup-head">
        <span>ZSA PAYWALL #${state.clickCount}</span>
        <button type="button" class="blik-popup-close" title="Zamknij">X</button>
      </div>
      <div class="blik-popup-body">
        <div class="blik-popup-title">${escapeHtml(title)}</div>
        <div class="blik-popup-text">Aby kliknąć bez blokady, aktywuj ZSA Premium (-40% rocznie, kod ZSA2026) lub zapłać BLIK!</div>
        <button type="button" class="zsa-btn zsa-btn-gold blik-popup-btn">KUP ZSA PREMIUM! BLIK!</button>
      </div>
    `;

    popup.querySelector('.blik-popup-close').addEventListener('click', (ev) => {
      ev.stopPropagation();
      // Fake close spawns another popup!
      spawnBlikPopup(ev.clientX + 26, ev.clientY + 26);
    });

    popup.querySelector('.blik-popup-btn').addEventListener('click', (ev) => {
      ev.stopPropagation();
      if (window.ZsaBridge) window.ZsaBridge.send('open_app', { app: 'market' });
    });

    dom.clickPopupsLayer.appendChild(popup);
    if (window.ZsaBridge) window.ZsaBridge.playSound('coin');
  }

  function initClickMonetizeMode(payload) {
    state.clickCount = 0;
    document.body.classList.add('mode-transparent');
    if (dom.viewClick) dom.viewClick.classList.remove('hidden');
    if (dom.clickPopupsLayer) dom.clickPopupsLayer.innerHTML = '';
    if (dom.clickCounterLabel) dom.clickCounterLabel.textContent = 'KLIKNIĘCIA: 0';
    startCountdown(payload.durationSeconds || 45, dom.clickTimer);
  }

  // ==================== MASTER TROLL DISPATCHER ====================
  function initTroll(payload) {
    const data = payload || {};
    stopAllTimers();
    hideAllViews();

    state.completed = false;
    state.trollId = normalizeTrollId(data.trollId || data.mode || 'fps_1');
    state.durationSeconds = (typeof data.durationSeconds === 'number' && data.durationSeconds > 0)
      ? data.durationSeconds
      : (state.trollId === 'meme_5m' ? 300 : (state.trollId === 'hell_schedule' ? 120 : 30));
    state.senderLabel = data.senderLabel || 'ZSA TROLLING ENGINE';

    if (state.trollId === 'fps_1' || state.trollId === 'upside_down' || state.trollId === 'black_mono') {
      initDesktopEffectMode(state.trollId, data);
    } else if (state.trollId === 'meme_5m') {
      initMemeMode(data);
    } else if (state.trollId === 'mega_snake') {
      initMegaSnakeMode(data);
    } else if (state.trollId === 'hell_schedule') {
      initHellScheduleMode(data);
    } else if (state.trollId === 'click_monetize') {
      initClickMonetizeMode(data);
    } else {
      initDesktopEffectMode('fps_1', data);
    }
  }

  // ==================== EVENTS & BRIDGE ====================
  window.addEventListener('keydown', (e) => {
    if (!snake.active || state.completed) return;
    let dx = 0;
    let dy = 0;
    const key = e.key.toLowerCase();
    if (key === 'arrowup' || key === 'w') dy = -1;
    else if (key === 'arrowdown' || key === 's') dy = 1;
    else if (key === 'arrowleft' || key === 'a') dx = -1;
    else if (key === 'arrowright' || key === 'd') dx = 1;
    else return;

    e.preventDefault();
    if (snake.invertedControls) {
      dx = -dx;
      dy = -dy;
    }

    // Prevent 180-degree instant self-reversal
    if (dx === -snake.dir.x && dy === -snake.dir.y) return;
    snake.nextDir = { x: dx, y: dy };
  });

  document.addEventListener('DOMContentLoaded', () => {
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);

    document.querySelectorAll('[data-open-market="true"]').forEach((btn) => {
      btn.addEventListener('click', (ev) => {
        ev.stopPropagation();
        if (window.ZsaBridge) window.ZsaBridge.send('open_app', { app: 'market' });
      });
    });

    if (dom.btnSubmitSurvey) {
      dom.btnSubmitSurvey.addEventListener('click', submitHellSurvey);
    }

    if (dom.clickStage) {
      dom.clickStage.addEventListener('pointerdown', (e) => {
        if (state.trollId !== 'click_monetize' || state.completed) return;
        if (e.target && e.target.closest && (e.target.closest('.troll-hud-bar') || e.target.closest('.blik-popup'))) {
          return;
        }
        spawnBlikPopup(e.clientX, e.clientY);
      });
    }

    if (window.ZsaBridge) {
      window.ZsaBridge.on('troll_init', (payload) => {
        initTroll(payload);
      });

      window.ZsaBridge.on('troll_frame', (payload) => {
        if (!payload || !payload.screenshotDataUrl) return;
        if (state.trollId === 'fps_1' || state.trollId === 'upside_down' || state.trollId === 'black_mono') {
          drawDesktopFrame(payload.screenshotDataUrl, false);
        }
      });
    }
  });
})();
