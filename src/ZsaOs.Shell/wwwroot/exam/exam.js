/**
 * ZSA OS 9.4.1 — Obsidian Cinema Boot Cutscene, Desktop Entry Portal,
 * Flagship Exam / Test Menu & Free-Tier Trolling Engine (exam.js)
 */
(function () {
  'use strict';

  const APP_VERSION = '9.4.1';

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 16);
    }
    return '';
  }

  if (typeof window.ZsaBridge === 'undefined') {
    window.ZsaBridge = {
      _handlers: {},
      send(type, payload) {
        console.log('[ZsaBridge fallback send]', type, payload);
        if (window.chrome && window.chrome.webview) {
          window.chrome.webview.postMessage(JSON.stringify({ type, payload }));
        }
      },
      on(type, fn) {
        if (!this._handlers[type]) this._handlers[type] = [];
        this._handlers[type].push(fn);
      },
      trigger(type, payload) {
        if (this._handlers[type]) {
          this._handlers[type].forEach((fn) => fn(payload));
        }
      },
      playSound(name) {
        this.send('play_sound', { name });
      },
      isWebView() {
        return Boolean(window.chrome && window.chrome.webview);
      }
    };

    window.addEventListener('message', (e) => {
      try {
        const data = typeof e.data === 'string' ? JSON.parse(e.data) : e.data;
        if (data && data.type) {
          window.ZsaBridge.trigger(data.type, data.payload || {});
        }
      } catch (err) {
        console.warn('Bridge parse error:', err);
      }
    });
  }

  const FALLBACK_QUESTIONS = [
    {
      id: 'f_1',
      subject: 'INF.03',
      text: 'Jaki znacznik HTML5 służy do osadzenia kodu skryptowego JavaScript?',
      options: ['<script>', '<javascript>', '<js>', '<code>'],
      correctIndex: 0
    },
    {
      id: 'f_2',
      subject: 'INF.03',
      text: 'Która reguła CSS3 służy do włączenia elastycznego układu flexbox w kontenerze?',
      options: ['display: flex;', 'float: left;', 'align-items: center;', 'container: flexible;'],
      correctIndex: 0
    },
    {
      id: 'f_3',
      subject: 'INF.03',
      text: 'W języku PHP wszystkie zmienne muszą rozpoczynać się od znaku:',
      options: ['$', '#', '@', '&'],
      correctIndex: 0
    },
    {
      id: 'f_4',
      subject: 'INF.03',
      text: 'Które polecenie SQL służy do pobierania rekordów z tabeli relacyjnej bazy danych?',
      options: ['SELECT', 'FETCH', 'EXTRACT', 'GET'],
      correctIndex: 0
    },
    {
      id: 'f_5',
      subject: 'INF.03',
      text: 'Jaki protokół sieciowy zapewnia bezpieczne, szyfrowane przesyłanie stron WWW?',
      options: ['HTTPS', 'HTTP', 'FTP', 'SMTP'],
      correctIndex: 0
    }
  ];

  const REACTIONS_CORRECT = [
    'Brawo! Nauczyciel z INF.03 kiwa głową z uznaniem.',
    'Świetnie! Punkt dodany do rejestru ZSA.',
    'Prawidłowo! Bufetowa w nagrodę odkłada ciepłą bułkę.',
    'Perfekcyjnie! E-Dziennik dopisuje zasłużonego plusa.',
    'Znakomicie! Dyrekcja ZSA potwierdza poprawność odpowiedzi.'
  ];

  const REACTIONS_WRONG = [
    'Pudło! Nauczyciel kręci z politowaniem głową...',
    'Błąd! E-Dziennik odnotował nieprawidłową odpowiedź.',
    'Niestety nie! Warto powtórzyć materiał z INF.03 / INF.04.',
    'Zła odpowiedź! ChatGPT nie pomoże w tej pracowni.',
    'Dyrekcja ZSA zaleca szybką powtórkę przed kolejnym pytaniem.'
  ];

  const BUFFER_STATUS_LINES = [
    'Łączenie z serwerem reklam ZSA Ads (2G)...',
    'Negocjowanie prędkości Free-Tier 56 kbps...',
    'Szukanie najdłuższej reklamy 25s...',
    'Buforowanie 99%... Proszę nie zamykać okna...'
  ];

  const FREE_TICKER_QUIPS = [
    'Posiadacze ZSA ULTRA właśnie nie muszą pisać tego testu...',
    'Użytkownicy ZSA MAX piją teraz kawę w bufecie, a Ty klikasz INF.03...',
    'Kod ZSA2026 daje -20% na ucieczkę przed egzaminem w ZSA Market!',
    'ZSA Guardian 9.4.1 mierzy poziom stresu na Twojej myszce...'
  ];

  const ULTRA_SKIP_DODGE_QUIPS = [
    'Prawie! Ale tylko posiadacze ZSA ULTRA mogą pominąć cały test!',
    'Za wolny kursor! ZSA ULTRA All-in-One wyłącza egzamin bez klikania!',
    'Nice try! Ten przycisk ma alergię na plan Free — sprawdź ZSA Market (kod ZSA2026)!',
    'Uciekł! W planie ZSA ULTRA ten przycisk sam się klika (bo nie ma testu).'
  ];

  const WRONG_STAMP_LABELS = ['BŁĄD!', 'PUDŁO!', 'DO POPRAWY!'];

  const state = {
    version: APP_VERSION,
    playBootCutscene: null,
    examInitReceived: false,
    bootSequenceStarted: false,
    examId: '',
    examKind: 'boot_exam',
    isBootGate: true,
    isRedemption: false,
    skipSplash: false,
    allowSkipToDesktop: false,
    timerEnabled: false,
    timerSecondsPerQuestion: 0,
    studentName: 'Uczniu',
    isDemoPresentation: false,
    isTeacherExam: false,
    isAdminTest: false,
    attemptNumber: 1,
    examStartedAtMs: 0,
    isPremium: false,
    isMaxOrUltra: false,
    isUltra: false,
    dailyExamCoinsEarned: null,
    maxDailyExamCoins: 30,
    examResultSubmitted: false,
    enteringOs: false,
    inWelcomeScreen: false,
    examReason: '',
    subject: 'INF.03',
    title: 'Egzamin wstępny',
    passThreshold: 0.6,
    questions: cloneQuestions(FALLBACK_QUESTIONS),
    questionStatuses: [],
    currentIndex: 0,
    score: 0,
    isAnswered: false,
    isVerifyingTroll: false,
    hintUsedForCurrent: false,
    hintAvailable: true,
    skipAvailable: true,
    isBufferingAd: false,
    bootCompleted: false,
    bootFinishing: false,
    bootLogsFinished: false,
    bootOtaState: 'idle',
    bootOtaPercent: -1,
    // Per-question & per-exam trolling state
    swapUsedForCurrent: false,
    dodgeRemainingForCurrent: 0,
    guardianInterrogated: false,
    guardianModalOpen: false,
    cardTilted: false
  };

  const dom = {
    bootSplash: document.getElementById('boot-splash'),
    bootCinemaCanvas: document.getElementById('boot-cinema-canvas'),
    bootVerTag: document.getElementById('boot-ver-tag'),
    bootProgressBar: document.getElementById('boot-progress-bar'),
    bootProgressPct: document.getElementById('boot-progress-pct'),
    bootTelemetryLive: document.getElementById('boot-telemetry-live'),
    bootTerminalToggle: document.getElementById('boot-terminal-toggle'),
    bootTerminalPanel: document.getElementById('boot-terminal-panel'),
    bootTerminalLog: document.getElementById('boot-terminal-log'),
    welcomeScreen: document.getElementById('welcome-screen'),
    welcomeVersionTag: document.getElementById('welcome-version-tag'),
    welcomeHeading: document.getElementById('welcome-heading'),
    welcomeSubjectBadge: document.getElementById('welcome-subject-badge'),
    welcomeSubjectIcon: document.getElementById('welcome-subject-icon'),
    welcomeSubjectBadgeText: document.getElementById('welcome-subject-badge-text'),
    welcomeTierPill: document.getElementById('welcome-tier-pill'),
    welcomeGreeting: document.getElementById('welcome-greeting'),
    welcomeSubject: document.getElementById('welcome-subject'),
    welcomeQcount: document.getElementById('welcome-qcount'),
    welcomeThreshold: document.getElementById('welcome-threshold'),
    welcomeTimerInfo: document.getElementById('welcome-timer-info'),
    btnWelcomeStart: document.getElementById('btn-welcome-start'),
    btnWelcomeSkip: document.getElementById('btn-welcome-skip'),
    welcomeCurtain: document.getElementById('welcome-curtain'),
    entryPortalCanvas: document.getElementById('entry-portal-canvas'),
    welcomeCurtainKicker: document.getElementById('welcome-curtain-kicker'),
    welcomeCurtainTitle: document.getElementById('welcome-curtain-title'),
    welcomeCurtainSub: document.getElementById('welcome-curtain-sub'),
    curtainSyncFill: document.getElementById('curtain-sync-fill'),
    examContainer: document.getElementById('exam-container'),
    examTitle: document.getElementById('exam-title'),
    subjectBadge: document.getElementById('subject-badge'),
    tierStatusBadge: document.getElementById('tier-status-badge'),
    questionTimerPill: document.getElementById('question-timer-pill'),
    questionTimerText: document.getElementById('question-timer-text'),
    questionTimerTrack: document.getElementById('question-timer-track'),
    questionTimerFill: document.getElementById('question-timer-fill'),
    questionStepper: document.getElementById('question-stepper'),
    passThresholdVal: document.getElementById('pass-threshold-val'),
    currentScoreText: document.getElementById('current-score-text'),
    questionProgressText: document.getElementById('question-progress-text'),
    examProgressFill: document.getElementById('exam-progress-fill'),
    examReasonBanner: document.getElementById('exam-reason-banner'),
    examReasonText: document.getElementById('exam-reason-text'),
    fakeBombBanner: document.getElementById('fake-bomb-banner'),
    fakeBombTimer: document.getElementById('fake-bomb-timer'),
    questionView: document.getElementById('question-view'),
    questionCard: document.getElementById('question-card'),
    questionCategory: document.getElementById('question-category'),
    btnStraightenCard: document.getElementById('btn-straighten-card'),
    questionText: document.getElementById('question-text'),
    optionsGrid: document.getElementById('options-grid'),
    trollBanner: document.getElementById('troll-banner'),
    trollBannerText: document.getElementById('troll-banner-text'),
    reactionBanner: document.getElementById('reaction-banner'),
    reactionIcon: document.getElementById('reaction-icon'),
    reactionText: document.getElementById('reaction-text'),
    btnLifeline: document.getElementById('btn-lifeline'),
    btnSkipQuestion: document.getElementById('btn-skip-question'),
    btnUltraSkipPrank: document.getElementById('btn-ultra-skip-prank'),
    freePrankTicker: document.getElementById('free-prank-ticker'),
    freePrankTickerText: document.getElementById('free-prank-ticker-text'),
    wrongStampOverlay: document.getElementById('wrong-stamp-overlay'),
    lifelineStatus: document.getElementById('lifeline-status'),
    resultView: document.getElementById('result-view'),
    resultCard: document.getElementById('result-card'),
    resultRingFill: document.getElementById('result-ring-fill'),
    resultBadgeIcon: document.getElementById('result-badge-icon'),
    resultHeading: document.getElementById('result-heading'),
    resultScoreLarge: document.getElementById('result-score-large'),
    resultStats: document.getElementById('result-stats'),
    rewardPill: document.getElementById('reward-pill'),
    rewardText: document.getElementById('reward-text'),
    resultMessage: document.getElementById('result-message'),
    btnResultRetry: document.getElementById('btn-result-retry'),
    btnResultEnter: document.getElementById('btn-result-enter'),
    confettiCanvas: document.getElementById('confetti-canvas'),
    adBufferOverlay: document.getElementById('ad-buffer-overlay'),
    bufferPct: document.getElementById('buffer-pct'),
    bufferTitle: document.getElementById('buffer-title'),
    bufferStatus: document.getElementById('buffer-status'),
    bufferBarFill: document.getElementById('buffer-bar-fill'),
    btnBufferPremium: document.getElementById('btn-buffer-premium'),
    guardianModal: document.getElementById('guardian-modal'),
    btnGuardianSwear: document.getElementById('btn-guardian-swear'),
    btnGuardianConfess: document.getElementById('btn-guardian-confess')
  };

  function cloneQuestions(list) {
    return (list || []).map((q) => ({
      id: q.id,
      subject: q.subject,
      text: q.text,
      options: Array.isArray(q.options) ? q.options.slice() : [],
      correctIndex: typeof q.correctIndex === 'number' ? q.correctIndex : 0
    }));
  }

  function resetQuestionStatuses() {
    state.questionStatuses = state.questions.map(() => 'pending');
  }

  function isCleanExamMode() {
    return Boolean(state.isDemoPresentation || state.isTeacherExam || state.isAdminTest);
  }

  function isFreeTier() {
    return !state.isPremium && !state.isMaxOrUltra && !isCleanExamMode();
  }

  function getDisplayVersion() {
    return state.version || APP_VERSION;
  }

  function syncVersionBranding() {
    const ver = getDisplayVersion();
    if (dom.bootVerTag) {
      dom.bootVerTag.textContent = state.isDemoPresentation ? `DEMO ${ver}` : ver;
    }
    if (dom.welcomeVersionTag) {
      dom.welcomeVersionTag.textContent = state.isDemoPresentation ? `ZSA OS DEMO ${ver}` : `ZSA OS ${ver}`;
    }
    if (dom.welcomeCurtainKicker) {
      dom.welcomeCurtainKicker.textContent = state.isDemoPresentation
        ? `ZSA OS DEMO ${ver} • PORTAL PULPITU`
        : `ZSA OS ${ver} • PORTAL PULPITU`;
    }
    if (dom.welcomeCurtainSub) {
      dom.welcomeCurtainSub.textContent = `OTWIERANIE PULPITU ZSA OS ${ver}`;
    }
  }

  function detectPremiumFlag(payload) {
    if (!payload || typeof payload !== 'object') return null;
    if (payload.isDemoPresentation === true) {
      state.isDemoPresentation = true;
    }
    if (typeof payload.dailyExamCoinsEarned === 'number') {
      state.dailyExamCoinsEarned = payload.dailyExamCoinsEarned;
    }
    if (typeof payload.maxDailyExamCoins === 'number' && payload.maxDailyExamCoins > 0) {
      state.maxDailyExamCoins = payload.maxDailyExamCoins;
    }
    const tier = String(payload.planTier || payload.tier || payload.subscriptionTier || payload.planId || (payload.subscription && payload.subscription.planId) || '').toLowerCase();
    if (payload.isUltra === true || tier.includes('ultra')) {
      state.isUltra = true;
      state.isMaxOrUltra = true;
      return true;
    }
    if (payload.isUltra === false) {
      state.isUltra = false;
    }
    if (payload.isMaxOrUltra === true || payload.isMax === true) {
      state.isMaxOrUltra = true;
      return true;
    }
    if (typeof payload.isPremium === 'boolean') return payload.isPremium;
    if (tier.includes('max')) {
      state.isMaxOrUltra = true;
      state.isUltra = false;
      return true;
    }
    if (tier.includes('monthly') || tier.includes('annual') || tier.includes('premium') || tier === 'vip') {
      state.isUltra = false;
      return true;
    }
    if (tier === 'free') {
      state.isMaxOrUltra = false;
      state.isUltra = false;
      return false;
    }
    return null;
  }

  function syncFreeTierPrankUi() {
    const free = isFreeTier();
    const clean = isCleanExamMode();
    if (dom.freePrankTicker) dom.freePrankTicker.classList.toggle('hidden', !free);
    if (dom.btnUltraSkipPrank) {
      dom.btnUltraSkipPrank.classList.toggle('hidden', !free);
      if (!free) dom.btnUltraSkipPrank.style.transform = '';
    }
    if (dom.btnLifeline) dom.btnLifeline.classList.toggle('hidden', clean);
    if (dom.btnSkipQuestion) dom.btnSkipQuestion.classList.toggle('hidden', clean);
    if (dom.lifelineStatus && clean) {
      dom.lifelineStatus.textContent = state.isTeacherExam
        ? 'Tryb sprawdzianu nauczyciela (bez reklam i podpowiedzi)'
        : (state.isAdminTest ? 'Tryb testu administratora' : `Tryb prezentacji ZSA OS ${getDisplayVersion()}`);
    }
  }

  function setPremiumMode(isVip) {
    state.isPremium = Boolean(isVip);
    if (!state.isPremium) state.isMaxOrUltra = false;
    if (dom.tierStatusBadge) {
      if (state.isTeacherExam) {
        dom.tierStatusBadge.textContent = 'SPRAWDZIAN NAUCZYCIELA';
      } else if (state.isAdminTest) {
        dom.tierStatusBadge.textContent = 'TEST ADMINISTRATORA';
      } else if (state.isDemoPresentation) {
        dom.tierStatusBadge.textContent = `ZSA OS ${getDisplayVersion()} DEMO`;
      } else {
        dom.tierStatusBadge.textContent = isFreeTier() ? 'TRYB FREE' : 'ZSA PREMIUM • ZERO TROLLINGU';
      }
      dom.tierStatusBadge.classList.toggle('vip', !isFreeTier());
    }
    syncFreeTierPrankUi();
    if (!isFreeTier()) {
      disableAllActiveTrolls();
    }
  }

  // ==========================================================================
  // ACT I: 60FPS OBSIDIAN CINEMA CANVAS (PERSPECTIVE GRID, BEAM, RINGS, 42 PARTICLES)
  // ==========================================================================

  let bootCanvasRaf = null;
  let bootCanvasStartMs = 0;
  let bootParticles = [];

  function initBootParticles(w, h) {
    const maxParticles = 42;
    bootParticles = [];
    for (let i = 0; i < maxParticles; i++) {
      bootParticles.push({
        x: Math.random() * w,
        y: Math.random() * h,
        vx: (Math.random() - 0.5) * 0.28,
        vy: -(0.18 + Math.random() * 0.42),
        size: Math.random() < 0.35 ? 2.4 : 1.5,
        alpha: 0.2 + Math.random() * 0.55,
        phase: Math.random() * Math.PI * 2,
        cobalt: i % 3 === 0
      });
    }
  }

  function startBootCinemaCanvas() {
    const canvas = dom.bootCinemaCanvas;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    stopBootCinemaCanvas();

    const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    let w = window.innerWidth || 1280;
    let h = window.innerHeight || 720;

    function resize() {
      w = window.innerWidth || 1280;
      h = window.innerHeight || 720;
      canvas.width = Math.round(w * dpr);
      canvas.height = Math.round(h * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
      if (bootParticles.length === 0) initBootParticles(w, h);
    }

    resize();
    bootCanvasStartMs = performance.now();

    const reducedMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    function renderFrame(nowMs) {
      if (state.bootCompleted) {
        bootCanvasRaf = null;
        return;
      }

      const elapsed = (nowMs - bootCanvasStartMs) * 0.001;
      const cx = w * 0.5;
      const horizonY = h * 0.52;

      // 1. Deep Obsidian Base
      ctx.fillStyle = '#0A0D16';
      ctx.fillRect(0, 0, w, h);

      // 2. Soft Volumetric Radial Bloom
      const pulse = 0.88 + 0.12 * Math.sin(elapsed * 2.2);
      const bloomRadius = Math.max(w, h) * 0.46;
      const bloom = ctx.createRadialGradient(cx, horizonY - 26, 8, cx, horizonY - 26, bloomRadius);
      bloom.addColorStop(0, `rgba(38, 72, 199, ${(0.28 * pulse).toFixed(3)})`);
      bloom.addColorStop(0.38, `rgba(96, 165, 250, ${(0.09 * pulse).toFixed(3)})`);
      bloom.addColorStop(1, 'rgba(10, 13, 22, 0)');
      ctx.fillStyle = bloom;
      ctx.fillRect(0, 0, w, h);

      // 3. Animated Perspective Architectural Blueprint Grid (lower + subtle upper plane)
      const gridSpeed = (elapsed * 0.55) % 1;
      ctx.lineWidth = 1;

      // Horizontal perspective lines receding toward center horizon
      const rows = 13;
      for (let i = 0; i < rows; i++) {
        const rawT = (i + gridSpeed) / rows;
        const depth = rawT * rawT * rawT;
        const yBottom = horizonY + depth * (h - horizonY + 40);
        const yTop = horizonY - depth * (horizonY + 40);
        const alpha = Math.min(0.32, depth * 0.42);

        ctx.strokeStyle = `rgba(38, 72, 199, ${alpha.toFixed(3)})`;
        ctx.beginPath();
        ctx.moveTo(0, yBottom);
        ctx.lineTo(w, yBottom);
        ctx.stroke();

        ctx.strokeStyle = `rgba(96, 165, 250, ${(alpha * 0.42).toFixed(3)})`;
        ctx.beginPath();
        ctx.moveTo(0, yTop);
        ctx.lineTo(w, yTop);
        ctx.stroke();
      }

      // Radial perspective meridians fanning from vanishing point
      const spokes = 14;
      for (let s = -spokes; s <= spokes; s++) {
        const spread = s / spokes;
        const farX = cx + spread * w * 1.45;
        const edgeFade = 1 - Math.min(0.75, Math.abs(spread) * 0.72);
        ctx.strokeStyle = `rgba(38, 72, 199, ${(0.22 * edgeFade).toFixed(3)})`;
        ctx.beginPath();
        ctx.moveTo(cx, horizonY);
        ctx.lineTo(farX, h + 10);
        ctx.moveTo(cx, horizonY);
        ctx.lineTo(farX, -10);
        ctx.stroke();
      }

      // 4. Scanning Horizon Light Beam (Cobalt + Electric Blue)
      const beamProgress = (elapsed * 0.42) % 1.25;
      const beamY = h * 0.14 + Math.min(1, beamProgress) * (h * 0.72);
      const beamAlpha = beamProgress > 1 ? Math.max(0, 1 - (beamProgress - 1) * 4) : Math.sin(beamProgress * Math.PI);

      if (beamAlpha > 0.01) {
        const beamGrad = ctx.createLinearGradient(0, beamY - 26, 0, beamY + 26);
        beamGrad.addColorStop(0, 'rgba(38, 72, 199, 0)');
        beamGrad.addColorStop(0.5, `rgba(96, 165, 250, ${(0.18 * beamAlpha).toFixed(3)})`);
        beamGrad.addColorStop(1, 'rgba(38, 72, 199, 0)');
        ctx.fillStyle = beamGrad;
        ctx.fillRect(0, beamY - 26, w, 52);

        const coreGrad = ctx.createLinearGradient(0, 0, w, 0);
        coreGrad.addColorStop(0, 'rgba(38, 72, 199, 0)');
        coreGrad.addColorStop(0.2, `rgba(38, 72, 199, ${(0.55 * beamAlpha).toFixed(3)})`);
        coreGrad.addColorStop(0.5, `rgba(147, 197, 253, ${(0.88 * beamAlpha).toFixed(3)})`);
        coreGrad.addColorStop(0.8, `rgba(38, 72, 199, ${(0.55 * beamAlpha).toFixed(3)})`);
        coreGrad.addColorStop(1, 'rgba(38, 72, 199, 0)');
        ctx.fillStyle = coreGrad;
        ctx.fillRect(0, beamY - 1, w, 2);
      }

      // 5. Dual Counter-Rotating Orbital Precision Rings behind the crest
      const ringCenterY = Math.max(150, h * 0.5 - 78);
      const outerR = Math.min(w, h) * 0.21;
      const innerR = outerR * 0.74;

      ctx.save();
      ctx.translate(cx, ringCenterY);

      // Outer ring (clockwise)
      ctx.save();
      ctx.rotate(elapsed * 0.24);
      ctx.strokeStyle = 'rgba(96, 165, 250, 0.24)';
      ctx.lineWidth = 1.25;
      ctx.setLineDash([18, 12, 4, 12]);
      ctx.beginPath();
      ctx.arc(0, 0, outerR, 0, Math.PI * 2);
      ctx.stroke();
      ctx.setLineDash([]);

      // Degree ticks
      ctx.strokeStyle = 'rgba(96, 165, 250, 0.36)';
      for (let t = 0; t < 24; t++) {
        const ang = (t / 24) * Math.PI * 2;
        const len = t % 6 === 0 ? 9 : 4;
        ctx.beginPath();
        ctx.moveTo(Math.cos(ang) * (outerR + 3), Math.sin(ang) * (outerR + 3));
        ctx.lineTo(Math.cos(ang) * (outerR + 3 + len), Math.sin(ang) * (outerR + 3 + len));
        ctx.stroke();
      }
      ctx.restore();

      // Inner ring (counter-clockwise)
      ctx.save();
      ctx.rotate(-elapsed * 0.38);
      ctx.strokeStyle = 'rgba(38, 72, 199, 0.52)';
      ctx.lineWidth = 1.6;
      for (let seg = 0; seg < 4; seg++) {
        const a0 = seg * (Math.PI * 0.5) + 0.16;
        const a1 = a0 + Math.PI * 0.3;
        ctx.beginPath();
        ctx.arc(0, 0, innerR, a0, a1);
        ctx.stroke();
      }
      ctx.restore();

      ctx.restore();

      // 6. Subtle Drifting Precision Light Particles (capped at 42)
      for (let i = 0; i < bootParticles.length; i++) {
        const p = bootParticles[i];
        p.x += p.vx;
        p.y += p.vy;
        if (p.y < -8) {
          p.y = h + 8;
          p.x = Math.random() * w;
        }
        if (p.x < -8) p.x = w + 8;
        if (p.x > w + 8) p.x = -8;

        const twinkle = 0.55 + 0.45 * Math.sin(elapsed * 2.4 + p.phase);
        const a = (p.alpha * twinkle).toFixed(3);
        ctx.fillStyle = p.cobalt ? `rgba(38, 72, 199, ${a})` : `rgba(147, 197, 253, ${a})`;
        ctx.fillRect(p.x, p.y, p.size, p.size);
      }

      if (!reducedMotion) {
        bootCanvasRaf = requestAnimationFrame(renderFrame);
      }
    }

    bootCanvasRaf = requestAnimationFrame(renderFrame);
  }

  function stopBootCinemaCanvas() {
    if (bootCanvasRaf !== null) {
      cancelAnimationFrame(bootCanvasRaf);
      bootCanvasRaf = null;
    }
  }

  // ==========================================================================
  // ACT III: 60FPS DESKTOP ENTRY PORTAL CANVAS
  // ==========================================================================

  let portalCanvasRaf = null;

  function startEntryPortalCanvas() {
    const canvas = dom.entryPortalCanvas;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    stopEntryPortalCanvas();

    const dpr = Math.min(window.devicePixelRatio || 1, 1.5);
    const w = window.innerWidth || 1280;
    const h = window.innerHeight || 720;
    canvas.width = Math.round(w * dpr);
    canvas.height = Math.round(h * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const startMs = performance.now();

    function drawPortal(nowMs) {
      const t = Math.min(1.5, (nowMs - startMs) * 0.001);
      const cx = w * 0.5;
      const cy = h * 0.5;

      ctx.fillStyle = '#0A0D16';
      ctx.fillRect(0, 0, w, h);

      // Expanding radial cobalt portal glow
      const glowR = Math.max(w, h) * (0.28 + t * 0.32);
      const grad = ctx.createRadialGradient(cx, cy, 10, cx, cy, glowR);
      grad.addColorStop(0, `rgba(96, 165, 250, ${Math.min(0.36, 0.14 + t * 0.16).toFixed(3)})`);
      grad.addColorStop(0.45, 'rgba(38, 72, 199, 0.18)');
      grad.addColorStop(1, 'rgba(10, 13, 22, 0)');
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);

      // Zooming architectural rectangular portal frames
      const frameCount = 9;
      const speed = t * 1.65;
      ctx.lineWidth = 1.1;
      for (let i = 0; i < frameCount; i++) {
        const phase = (i / frameCount + speed) % 1;
        const scale = Math.pow(phase, 2.15) * 1.45;
        const rw = w * scale;
        const rh = h * scale;
        const alpha = Math.sin(phase * Math.PI) * 0.45;
        ctx.strokeStyle = `rgba(96, 165, 250, ${alpha.toFixed(3)})`;
        ctx.strokeRect(cx - rw * 0.5, cy - rh * 0.5, rw, rh);
      }

      // Perspective convergence rays
      const rays = 12;
      ctx.strokeStyle = 'rgba(38, 72, 199, 0.22)';
      for (let r = 0; r < rays; r++) {
        const ang = (r / rays) * Math.PI * 2;
        ctx.beginPath();
        ctx.moveTo(cx + Math.cos(ang) * 44, cy + Math.sin(ang) * 44);
        ctx.lineTo(cx + Math.cos(ang) * Math.max(w, h), cy + Math.sin(ang) * Math.max(w, h));
        ctx.stroke();
      }

      portalCanvasRaf = requestAnimationFrame(drawPortal);
    }

    portalCanvasRaf = requestAnimationFrame(drawPortal);
  }

  function stopEntryPortalCanvas() {
    if (portalCanvasRaf !== null) {
      cancelAnimationFrame(portalCanvasRaf);
      portalCanvasRaf = null;
    }
  }

  // ==========================================================================
  // ACT I & II: BOOT SEQUENCE TIMELINE (~3.8s) + LIVE OTA STATUS + SHUTTER SPLIT
  // ==========================================================================

  const BOOT_LOG_LINES = [
    '[OK] Szyfrowana Baza AES-256-GCM: AKTYWNA',
    '[OK] ZSA Guardian 9.4.1: GOTOWY',
    '[OK] Telemetria ZSA Cloud: POŁĄCZONO',
    '[OK] Optymalizator Wydajności PC: AKTYWNY',
    '[OK] Kalibracja interfejsu Indeks 9.4.1 (Build 9401)...',
    '[OK] Gotowość systemu do autoryzacji ucznia.'
  ];

  let bootProgressInterval = null;
  let bootLogInterval = null;
  let bootFinishTimeout = null;
  let bootShutterTimeout = null;
  let bootOtaCheckTimeout = null;
  let bootInitFallbackTimeout = null;
  let bootOtaDownloadLineEl = null;
  let bootOtaLastStage = '';

  function clearBootTimers() {
    if (bootProgressInterval) { clearInterval(bootProgressInterval); bootProgressInterval = null; }
    if (bootLogInterval) { clearInterval(bootLogInterval); bootLogInterval = null; }
    if (bootFinishTimeout) { clearTimeout(bootFinishTimeout); bootFinishTimeout = null; }
    if (bootShutterTimeout) { clearTimeout(bootShutterTimeout); bootShutterTimeout = null; }
    if (bootOtaCheckTimeout) { clearTimeout(bootOtaCheckTimeout); bootOtaCheckTimeout = null; }
  }

  function setBootProgress(pct) {
    const clamped = Math.max(0, Math.min(100, Math.round(pct)));
    if (dom.bootProgressBar) dom.bootProgressBar.style.width = `${clamped}%`;
    if (dom.bootProgressPct) dom.bootProgressPct.textContent = `${clamped}%`;
  }

  function setLiveTelemetryHtml(html) {
    if (dom.bootTelemetryLive) {
      dom.bootTelemetryLive.innerHTML = html;
    }
  }

  function setTerminalExpanded(expanded) {
    if (!dom.bootTerminalPanel || !dom.bootTerminalToggle) return;
    dom.bootTerminalPanel.classList.toggle('collapsed', !expanded);
    dom.bootTerminalToggle.setAttribute('aria-expanded', expanded ? 'true' : 'false');
  }

  function appendBootOtaLine(prefixTag, tagClass, message, reuseDownloadLine) {
    const html = `<span class="${tagClass}">${escapeHtml(prefixTag)}</span>${escapeHtml(message)}`;
    setLiveTelemetryHtml(html);

    if (!dom.bootTerminalLog) return;

    if (reuseDownloadLine && bootOtaDownloadLineEl && bootOtaDownloadLineEl.parentNode === dom.bootTerminalLog) {
      bootOtaDownloadLineEl.innerHTML = html;
      dom.bootTerminalLog.scrollTop = dom.bootTerminalLog.scrollHeight;
      return;
    }

    const lineDiv = document.createElement('div');
    lineDiv.className = 'term-line';
    lineDiv.innerHTML = html;
    dom.bootTerminalLog.appendChild(lineDiv);
    dom.bootTerminalLog.scrollTop = dom.bootTerminalLog.scrollHeight;

    if (reuseDownloadLine) {
      bootOtaDownloadLineEl = lineDiv;
    }
  }

  function handleBootOtaStatus(payload) {
    if (!payload || typeof payload !== 'object') return;
    const stage = String(payload.stage || 'idle').trim().toLowerCase();
    const message = String(payload.message || '').trim();
    const percent = typeof payload.percent === 'number' && !Number.isNaN(payload.percent)
      ? Math.max(0, Math.min(100, Math.round(payload.percent)))
      : -1;

    state.bootOtaState = stage;
    if (percent >= 0) {
      state.bootOtaPercent = percent;
    }

    if (state.bootCompleted) return;

    if (stage === 'checking') {
      if (bootOtaLastStage !== 'checking') {
        bootOtaLastStage = 'checking';
        bootOtaDownloadLineEl = null;
        appendBootOtaLine('[..]', 'term-info', message || 'Sprawdzanie aktualizacji ZSA OS...', false);
      }
      return;
    }

    if (stage === 'downloading') {
      if (bootOtaCheckTimeout) {
        clearTimeout(bootOtaCheckTimeout);
        bootOtaCheckTimeout = null;
      }
      if (bootProgressInterval) {
        clearInterval(bootProgressInterval);
        bootProgressInterval = null;
      }
      setTerminalExpanded(true);
      bootOtaLastStage = 'downloading';
      appendBootOtaLine(
        '[!!]',
        'term-warn',
        message || `Wykryto aktualizację ZSA OS — pobieranie (${percent >= 0 ? percent : 0}%)...`,
        true
      );
      if (percent >= 0) {
        setBootProgress(Math.max(2, percent));
      }
      return;
    }

    if (stage === 'installing') {
      if (bootOtaCheckTimeout) {
        clearTimeout(bootOtaCheckTimeout);
        bootOtaCheckTimeout = null;
      }
      if (bootProgressInterval) {
        clearInterval(bootProgressInterval);
        bootProgressInterval = null;
      }
      setTerminalExpanded(true);
      bootOtaLastStage = 'installing';
      bootOtaDownloadLineEl = null;
      appendBootOtaLine(
        '[!!]',
        'term-warn',
        message || 'Aktualizacja ZSA OS gotowa — instalowanie i ponowne uruchomienie...',
        false
      );
      setBootProgress(100);
      return;
    }

    // Terminal non-updating stages: up_to_date, offline, error, idle
    if (bootOtaCheckTimeout) {
      clearTimeout(bootOtaCheckTimeout);
      bootOtaCheckTimeout = null;
    }
    bootOtaDownloadLineEl = null;

    if (stage === 'up_to_date') {
      if (bootOtaLastStage !== 'up_to_date') {
        bootOtaLastStage = 'up_to_date';
        appendBootOtaLine('[OK]', 'term-ok', message || `System aktualny (${getDisplayVersion()})`, false);
      }
    } else if (stage === 'offline' || stage === 'error') {
      if (bootOtaLastStage !== stage) {
        bootOtaLastStage = stage;
        appendBootOtaLine('[--]', 'term-dim', message || 'Pominięto sprawdzanie aktualizacji OTA.', false);
      }
    }

    if (state.bootLogsFinished && !state.bootCompleted && !state.bootFinishing) {
      if (bootFinishTimeout) clearTimeout(bootFinishTimeout);
      bootFinishTimeout = setTimeout(() => {
        tryFinishBootSplash();
      }, 320);
    }
  }

  function tryFinishBootSplash() {
    if (state.bootCompleted || state.bootFinishing || !state.bootLogsFinished) return;

    // Hold on the Boot Splash while downloading or installing an OTA update
    if (state.bootOtaState === 'downloading' || state.bootOtaState === 'installing') {
      if (bootOtaCheckTimeout) {
        clearTimeout(bootOtaCheckTimeout);
        bootOtaCheckTimeout = null;
      }
      return;
    }

    // Pause briefly (max 6 seconds) while checking GitHub Releases for a boot-time update
    if (state.bootOtaState === 'checking') {
      if (!bootOtaCheckTimeout) {
        bootOtaCheckTimeout = setTimeout(() => {
          bootOtaCheckTimeout = null;
          if (state.bootOtaState === 'checking' && !state.bootCompleted && !state.bootFinishing) {
            appendBootOtaLine('[--]', 'term-dim', 'Limit czasu sprawdzania aktualizacji — przechodzenie do menu...', false);
            state.bootOtaState = 'offline';
            finishBootSplash();
          }
        }, 6000);
      }
      return;
    }

    finishBootSplash();
  }

  function shouldPlayBootCutsceneNow() {
    if (typeof state.playBootCutscene === 'boolean') {
      return state.playBootCutscene;
    }
    return !state.skipSplash && (state.isBootGate || state.allowSkipToDesktop);
  }

  function scheduleBootCutsceneAfterDoubleRaf() {
    if (state.bootSequenceStarted) return;
    state.bootSequenceStarted = true;

    if (!shouldPlayBootCutsceneNow()) {
      skipBootSequence();
      return;
    }

    // Guarantee Frame 0 is painted visibly before kicking off Act I animations & timeline
    requestAnimationFrame(() => {
      requestAnimationFrame(() => {
        runBootSequence();
      });
    });
  }

  function runBootSequence() {
    if (!shouldPlayBootCutsceneNow()) {
      skipBootSequence();
      return;
    }

    clearBootTimers();
    state.bootLogsFinished = false;
    state.bootFinishing = false;
    syncVersionBranding();

    if (dom.bootSplash) {
      dom.bootSplash.style.display = 'flex';
      dom.bootSplash.classList.remove('shutter-seam-flash', 'shutter-open');
      void dom.bootSplash.offsetWidth;
      dom.bootSplash.classList.add('cinema-playing');
    }

    startBootCinemaCanvas();
    window.ZsaBridge.playSound('startup');

    let currentLine = 0;
    const totalDuration = 3350;
    const intervalTime = Math.round(totalDuration / BOOT_LOG_LINES.length);
    const startTime = Date.now();

    setBootProgress(2);

    bootProgressInterval = setInterval(() => {
      if (state.bootOtaState === 'downloading' || state.bootOtaState === 'installing') {
        clearInterval(bootProgressInterval);
        bootProgressInterval = null;
        return;
      }

      const elapsed = Date.now() - startTime;
      const ratio = Math.min(1, elapsed / totalDuration);
      // Smooth ease-out curve for progress feel
      const eased = 1 - Math.pow(1 - ratio, 1.55);
      setBootProgress(Math.max(2, Math.round(eased * 100)));

      if (elapsed >= totalDuration) {
        setBootProgress(100);
        clearInterval(bootProgressInterval);
        bootProgressInterval = null;
      }
    }, 30);

    function pushNextBootLog() {
      if (currentLine < BOOT_LOG_LINES.length) {
        const text = BOOT_LOG_LINES[currentLine];
        const html = text.replace('[OK]', '<span class="term-ok">[OK]</span>');
        setLiveTelemetryHtml(html);

        if (dom.bootTerminalLog) {
          const lineDiv = document.createElement('div');
          lineDiv.className = 'term-line';
          lineDiv.innerHTML = html;
          dom.bootTerminalLog.appendChild(lineDiv);
          dom.bootTerminalLog.scrollTop = dom.bootTerminalLog.scrollHeight;
        }
        currentLine++;
      } else {
        clearInterval(bootLogInterval);
        bootLogInterval = null;
        state.bootLogsFinished = true;
        bootFinishTimeout = setTimeout(() => {
          tryFinishBootSplash();
        }, 420);
      }
    }

    pushNextBootLog();
    bootLogInterval = setInterval(pushNextBootLog, intervalTime);
  }

  function skipBootSequence() {
    clearBootTimers();
    stopBootCinemaCanvas();
    if (dom.bootSplash) dom.bootSplash.style.display = 'none';
    if (dom.welcomeScreen) dom.welcomeScreen.classList.add('hidden');
    if (dom.examContainer) dom.examContainer.classList.remove('hidden');
    state.bootSequenceStarted = true;
    state.bootCompleted = true;
    state.bootLogsFinished = true;
    state.inWelcomeScreen = false;
    state.examStartedAtMs = Date.now();
    resetQuestionStatuses();
    window.ZsaBridge.send('boot_cutscene_done', {});
    window.ZsaBridge.send('boot_splash_finished', {});
    sendExamProgress('started');
    renderCurrentQuestion(false);
  }

  function finishBootSplash() {
    if (state.bootCompleted || state.bootFinishing) return;
    if (state.bootOtaState === 'downloading' || state.bootOtaState === 'installing') return;

    state.bootFinishing = true;
    if (bootOtaCheckTimeout) {
      clearTimeout(bootOtaCheckTimeout);
      bootOtaCheckTimeout = null;
    }

    window.ZsaBridge.send('boot_cutscene_done', {});
    window.ZsaBridge.send('boot_splash_finished', {});

    // Prepare destination screen underneath the shutters BEFORE they split open
    if (state.skipSplash) {
      beginExamFromWelcome();
    } else {
      showWelcomeScreen(true);
    }

    // ACT II — Phase 1: Flash razor-thin horizontal cobalt energy seam (180ms)
    if (dom.bootSplash) {
      dom.bootSplash.classList.add('shutter-seam-flash');
    }

    bootShutterTimeout = setTimeout(() => {
      // ACT II — Phase 2: Split top & bottom obsidian shutters apart (470ms cubic-bezier(0.76, 0, 0.24, 1))
      if (dom.bootSplash) {
        dom.bootSplash.classList.add('shutter-open');
      }

      bootFinishTimeout = setTimeout(() => {
        stopBootCinemaCanvas();
        if (dom.bootSplash) {
          dom.bootSplash.style.display = 'none';
        }
        state.bootCompleted = true;
        state.bootFinishing = false;
      }, 480);
    }, 180);
  }

  // ==========================================================================
  // PHASE 2: REDESIGNED WELCOME / TEST MENU
  // ==========================================================================

  function resolveSubjectVisual(subjectRaw) {
    const upper = String(subjectRaw || 'INF.03').trim().toUpperCase();
    if (upper.includes('INF.04') || upper.includes('INF04')) {
      return { theme: 'inf04', iconName: 'cpu', label: upper };
    }
    if (upper.includes('MATEM')) {
      return { theme: 'math', iconName: 'calculator', label: upper };
    }
    if (upper.includes('POLSK')) {
      return { theme: 'polish', iconName: 'book', label: upper };
    }
    if (upper.includes('ANGIEL') || upper.includes('ENGL')) {
      return { theme: 'english', iconName: 'globe', label: upper };
    }
    return { theme: 'inf03', iconName: 'code', label: upper || 'INF.03' };
  }

  function syncWelcomeScreen() {
    syncVersionBranding();

    const ver = getDisplayVersion();
    const subjectStr = state.subject || 'INF.03';
    const subjVis = resolveSubjectVisual(subjectStr);

    if (dom.welcomeSubject) dom.welcomeSubject.textContent = subjectStr;
    if (dom.welcomeSubjectBadge) {
      dom.welcomeSubjectBadge.setAttribute('data-subject-theme', subjVis.theme);
    }
    if (dom.welcomeSubjectIcon) {
      dom.welcomeSubjectIcon.innerHTML = icon(subjVis.iconName, 16);
    }
    if (dom.welcomeSubjectBadgeText) {
      dom.welcomeSubjectBadgeText.textContent = subjVis.label;
    }

    if (dom.welcomeQcount) {
      const n = state.questions.length;
      dom.welcomeQcount.textContent = n === 1 ? '1 pytanie' : (n >= 2 && n <= 4 ? `${n} pytania` : `${n} pytań`);
    }
    if (dom.welcomeThreshold) dom.welcomeThreshold.textContent = `min. ${Math.round(state.passThreshold * 100)}%`;
    if (dom.welcomeTimerInfo) {
      dom.welcomeTimerInfo.textContent = (state.timerEnabled && state.timerSecondsPerQuestion > 0)
        ? `${state.timerSecondsPerQuestion}s / pytanie`
        : 'Bez limitu';
    }
    if (dom.welcomeTierPill) {
      dom.welcomeTierPill.textContent = state.isDemoPresentation
        ? `DEMO ${ver}`
        : (state.isUltra ? 'ZSA ULTRA' : (state.isMaxOrUltra ? 'ZSA MAX' : (state.isPremium ? 'ZSA PREMIUM' : 'STANDARD')));
    }

    const name = (state.studentName || '').trim();
    const hasCustomName = Boolean(name && name.toLowerCase() !== 'uczniu' && name.toLowerCase() !== 'uczeń');
    if (dom.welcomeHeading) {
      dom.welcomeHeading.textContent = hasCustomName ? `Witaj, ${name}` : `Witaj w ZSA OS ${ver}`;
    }
    if (dom.welcomeGreeting) {
      dom.welcomeGreeting.textContent = state.allowSkipToDesktop
        ? 'System jest gotowy do pracy. Możesz rozwiązać test kwalifikacyjny albo przejść bezpośrednio na pulpit.'
        : 'System jest gotowy do pracy. Rozwiąż krótki test kwalifikacyjny, aby odblokować pełny dostęp do pulpitu.';
    }
    if (dom.btnWelcomeSkip) {
      dom.btnWelcomeSkip.classList.toggle('hidden', !state.allowSkipToDesktop);
    }
  }

  function showWelcomeScreen(withStagger) {
    state.inWelcomeScreen = true;
    syncWelcomeScreen();
    if (dom.examContainer) dom.examContainer.classList.add('hidden');
    if (dom.welcomeScreen) {
      dom.welcomeScreen.classList.remove('hidden', 'welcome-stagger-enter');
      if (withStagger) {
        void dom.welcomeScreen.offsetWidth;
        dom.welcomeScreen.classList.add('welcome-stagger-enter');
      }
    }
  }

  function beginExamFromWelcome() {
    state.inWelcomeScreen = false;
    state.examStartedAtMs = Date.now();
    resetQuestionStatuses();
    if (dom.welcomeScreen) dom.welcomeScreen.classList.add('hidden');
    if (dom.examContainer) dom.examContainer.classList.remove('hidden');
    sendExamProgress('started');
    renderCurrentQuestion(false);
  }

  // ==========================================================================
  // ACT III: WOW DESKTOP ENTRY CUTSCENE (~1.35s)
  // ==========================================================================

  function triggerEnterOsCurtain() {
    if (state.enteringOs) return;
    state.enteringOs = true;
    stopQuestionTimer();
    stopFakeBomb();
    stopConfetti();
    stopBootCinemaCanvas();

    // Immediately notify ShellCoordinator to pre-warm wallpaper + taskbar invisibly behind BootExamWindow
    window.ZsaBridge.send('prepare_desktop_behind', { examId: state.examId || '' });

    syncVersionBranding();
    const name = (state.studentName || '').trim() || 'Uczniu';
    if (dom.welcomeCurtainTitle) {
      dom.welcomeCurtainTitle.textContent = `WITAJ, ${name.toUpperCase()}`;
    }

    if (dom.curtainSyncFill) {
      dom.curtainSyncFill.style.transition = 'none';
      dom.curtainSyncFill.style.width = '0%';
    }

    if (dom.welcomeCurtain) {
      dom.welcomeCurtain.classList.remove('hidden', 'visible', 'glow-peak');
      void dom.welcomeCurtain.offsetWidth;
      dom.welcomeCurtain.classList.add('visible');
    }

    startEntryPortalCanvas();

    requestAnimationFrame(() => {
      requestAnimationFrame(() => {
        if (dom.curtainSyncFill) {
          dom.curtainSyncFill.style.transition = 'width 1120ms cubic-bezier(0.22, 1, 0.36, 1)';
          dom.curtainSyncFill.style.width = '100%';
        }
      });
    });

    // Smooth radial glow peak right before handing off to ShellCoordinator native reveal
    setTimeout(() => {
      if (dom.welcomeCurtain) {
        dom.welcomeCurtain.classList.add('glow-peak');
      }
    }, 1070);

    setTimeout(() => {
      stopEntryPortalCanvas();
      window.ZsaBridge.send('enter_os_confirmed', { examId: state.examId || '' });
    }, 1350);
  }

  // ==========================================================================
  // REAL PER-QUESTION COUNTDOWN TIMER & LIVE EXAM PROGRESS
  // ==========================================================================

  let questionTimerInterval = null;
  let questionTimerDeadlineMs = 0;

  function stopQuestionTimer() {
    if (questionTimerInterval) {
      clearInterval(questionTimerInterval);
      questionTimerInterval = null;
    }
  }

  function startQuestionTimer() {
    stopQuestionTimer();
    const active = Boolean(state.timerEnabled && state.timerSecondsPerQuestion > 0);
    if (dom.questionTimerPill) dom.questionTimerPill.classList.toggle('hidden', !active);
    if (dom.questionTimerTrack) dom.questionTimerTrack.classList.toggle('hidden', !active);
    if (!active) return;

    const totalMs = state.timerSecondsPerQuestion * 1000;
    questionTimerDeadlineMs = Date.now() + totalMs;

    function tick() {
      if (state.isAnswered || state.inWelcomeScreen || !state.bootCompleted) {
        stopQuestionTimer();
        return;
      }
      const remainingMs = Math.max(0, questionTimerDeadlineMs - Date.now());
      const secCeil = Math.ceil(remainingMs / 1000);
      const ratio = Math.max(0, Math.min(1, remainingMs / totalMs));

      if (dom.questionTimerText) dom.questionTimerText.textContent = `${secCeil}s`;
      if (dom.questionTimerFill) {
        dom.questionTimerFill.style.transform = `scaleX(${ratio})`;
        dom.questionTimerFill.classList.toggle('warning', secCeil <= 10 && secCeil > 5);
        dom.questionTimerFill.classList.toggle('danger', secCeil <= 5);
      }
      if (dom.questionTimerPill) {
        dom.questionTimerPill.classList.toggle('warning', secCeil <= 10 && secCeil > 5);
        dom.questionTimerPill.classList.toggle('danger', secCeil <= 5);
      }

      if (remainingMs <= 0) {
        stopQuestionTimer();
        handleOptionSelect(-1, true);
      }
    }

    tick();
    questionTimerInterval = setInterval(tick, 100);
  }

  function sendExamProgress(status) {
    window.ZsaBridge.send('exam_progress', {
      examId: state.examId || '',
      subject: state.subject || 'INF.03',
      currentQuestion: Math.min(state.currentIndex + 1, state.questions.length),
      totalQuestions: state.questions.length,
      currentScore: state.score,
      status: status || 'in_progress'
    });
  }

  // ==========================================================================
  // EXAM TROLLING ENGINE (FREE TIER ONLY — DISABLED FOR PREMIUM/MAX/ULTRA/DEMO/TEACHER/ADMIN)
  // ==========================================================================

  let fakeBombInterval = null;
  let trollVerifyTimeout = null;
  let guardianDelayTimeout = null;
  const FAKE_BOMB_STEPS = ['5.0s', '4.0s', '3.0s', '2.0s', '1.0s', '0.9s', '0.89s', '0.889s', '0.8889s', '0.88889s'];

  function stopFakeBomb() {
    if (fakeBombInterval) {
      clearInterval(fakeBombInterval);
      fakeBombInterval = null;
    }
    if (dom.fakeBombBanner) dom.fakeBombBanner.classList.add('hidden');
  }

  function startFakeBomb() {
    stopFakeBomb();
    if (!isFreeTier() || !dom.fakeBombBanner || !dom.fakeBombTimer) return;
    let stepIdx = 0;
    dom.fakeBombTimer.textContent = FAKE_BOMB_STEPS[0];
    dom.fakeBombBanner.classList.remove('hidden');
    window.ZsaBridge.playSound('alarm');

    fakeBombInterval = setInterval(() => {
      if (!isFreeTier() || state.isAnswered) {
        stopFakeBomb();
        return;
      }
      stepIdx = Math.min(stepIdx + 1, FAKE_BOMB_STEPS.length - 1);
      dom.fakeBombTimer.textContent = FAKE_BOMB_STEPS[stepIdx];
    }, 900);
  }

  function setCardTilt(tilted) {
    state.cardTilted = Boolean(tilted) && isFreeTier();
    if (dom.questionCard) dom.questionCard.classList.toggle('tilted-card', state.cardTilted);
    if (dom.btnStraightenCard) dom.btnStraightenCard.classList.toggle('hidden', !state.cardTilted);
  }

  function showTrollBanner(msg) {
    if (!dom.trollBanner || !dom.trollBannerText) return;
    dom.trollBannerText.textContent = msg;
    dom.trollBanner.classList.remove('hidden');
  }

  function hideTrollBanner() {
    if (dom.trollBanner) dom.trollBanner.classList.add('hidden');
  }

  function openGuardianInterrogation() {
    if (!isFreeTier() || state.guardianInterrogated || state.isAnswered || !dom.guardianModal) return;
    state.guardianInterrogated = true;
    state.guardianModalOpen = true;
    dom.guardianModal.classList.remove('hidden');
    window.ZsaBridge.playSound('bell');
  }

  function closeGuardianInterrogation(confessed) {
    state.guardianModalOpen = false;
    if (dom.guardianModal) dom.guardianModal.classList.add('hidden');
    if (confessed) {
      showTrollBanner('ZSA Guardian zapisał Twoje przyznanie się! Ale i tak dokończ egzamin samodzielnie.');
      window.ZsaBridge.playSound('fail');
    } else {
      showTrollBanner('Przysięga na INF.03 przyjęta. ZSA Guardian obserwuje dalej...');
    }
  }

  function disableAllActiveTrolls() {
    stopFakeBomb();
    setCardTilt(false);
    hideTrollBanner();
    state.dodgeRemainingForCurrent = 0;
    state.guardianModalOpen = false;
    if (dom.guardianModal) dom.guardianModal.classList.add('hidden');
    if (guardianDelayTimeout) { clearTimeout(guardianDelayTimeout); guardianDelayTimeout = null; }
  }

  let ultraDodgeCount = 0;
  let freeTickerIdx = 0;
  let freeTickerInterval = null;

  function startFreePrankTicker() {
    if (freeTickerInterval) clearInterval(freeTickerInterval);
    syncFreeTierPrankUi();
    if (!dom.freePrankTickerText) return;
    dom.freePrankTickerText.textContent = FREE_TICKER_QUIPS[0];
    freeTickerInterval = setInterval(() => {
      if (!isFreeTier() || !dom.freePrankTickerText) return;
      freeTickerIdx = (freeTickerIdx + 1) % FREE_TICKER_QUIPS.length;
      dom.freePrankTickerText.textContent = FREE_TICKER_QUIPS[freeTickerIdx];
    }, 5200);
  }

  function dodgeUltraSkipButton() {
    if (!isFreeTier() || !dom.btnUltraSkipPrank) return;
    ultraDodgeCount++;
    const dirX = (ultraDodgeCount % 2 === 0 ? 1 : -1) * (58 + (ultraDodgeCount % 3) * 34);
    const dirY = (ultraDodgeCount % 3 === 0 ? -36 : (ultraDodgeCount % 2 === 0 ? -24 : 20));
    dom.btnUltraSkipPrank.style.transform = `translate(${dirX}px, ${dirY}px)`;
    const quip = ULTRA_SKIP_DODGE_QUIPS[(ultraDodgeCount - 1) % ULTRA_SKIP_DODGE_QUIPS.length];
    showTrollBanner(quip);
    window.ZsaBridge.playSound('bell');
  }

  function triggerWrongAnswerPrankFlash() {
    if (!isFreeTier()) return;
    if (dom.questionCard) {
      dom.questionCard.classList.remove('prank-wrong-shake');
      void dom.questionCard.offsetWidth;
      dom.questionCard.classList.add('prank-wrong-shake');
    }
    if (dom.wrongStampOverlay) {
      const span = dom.wrongStampOverlay.querySelector('span');
      if (span) {
        span.textContent = WRONG_STAMP_LABELS[Math.floor(Math.random() * WRONG_STAMP_LABELS.length)];
      }
      dom.wrongStampOverlay.classList.remove('flash');
      void dom.wrongStampOverlay.offsetWidth;
      dom.wrongStampOverlay.classList.add('flash');
    }
  }

  function armTrollsForCurrentQuestion() {
    stopFakeBomb();
    hideTrollBanner();
    setCardTilt(false);
    if (dom.btnUltraSkipPrank) dom.btnUltraSkipPrank.style.transform = '';
    if (guardianDelayTimeout) { clearTimeout(guardianDelayTimeout); guardianDelayTimeout = null; }

    state.swapUsedForCurrent = false;
    state.dodgeRemainingForCurrent = 0;

    if (!isFreeTier()) return;

    // 1. Dodge Troll (~45% of questions): correct button dodges up to 2 times on hover
    if (Math.random() < 0.45) {
      state.dodgeRemainingForCurrent = 2;
    }

    // 2. Krzywa Karta (~40% of questions)
    if (Math.random() < 0.40) {
      setCardTilt(true);
    }

    // 3. Fałszywa Bomba 5s (~35% of questions)
    if (Math.random() < 0.35) {
      startFakeBomb();
    }

    // 4. Przesłuchanie Guardiana (once per free exam, around question 2-3)
    if (!state.guardianInterrogated && state.questions.length >= 2 && (state.currentIndex === 1 || (state.currentIndex === 2 && Math.random() < 0.7))) {
      guardianDelayTimeout = setTimeout(() => {
        if (!state.isAnswered && !state.isBufferingAd && isFreeTier()) {
          openGuardianInterrogation();
        }
      }, 950);
    }
  }

  function tryDodgeCorrectCard(cardEl) {
    if (!isFreeTier() || state.isAnswered || state.isVerifyingTroll || state.dodgeRemainingForCurrent <= 0) return;
    const q = state.questions[state.currentIndex];
    if (!q) return;

    const cardIdx = Number(cardEl.dataset.index);
    if (cardIdx !== q.correctIndex) return;

    const siblings = Array.from(dom.optionsGrid.querySelectorAll('.option-card')).filter(
      (el) => el !== cardEl && !el.classList.contains('eliminated')
    );
    if (siblings.length === 0) return;

    const target = siblings[Math.floor(Math.random() * siblings.length)];
    swapDomNodes(cardEl, target);

    state.dodgeRemainingForCurrent--;
    cardEl.classList.remove('troll-swapped');
    target.classList.remove('troll-swapped');
    void cardEl.offsetWidth;
    cardEl.classList.add('troll-swapped');
    target.classList.add('troll-swapped');

    showTrollBanner('Uciekający przycisk! ZSA Free utrudnia kliknięcie poprawnej odpowiedzi (Wyłącz w ZSA Premium!).');
  }

  function swapDomNodes(a, b) {
    if (!a || !b || a === b || !a.parentNode || a.parentNode !== b.parentNode) return;
    const parent = a.parentNode;
    const aNext = a.nextSibling === b ? a : a.nextSibling;
    parent.insertBefore(a, b);
    parent.insertBefore(b, aNext);
  }

  function triggerSwapTroll(selectedIndex) {
    const q = state.questions[state.currentIndex];
    const cards = Array.from(dom.optionsGrid.querySelectorAll('.option-card'));
    const wrongCandidates = [];
    for (let i = 0; i < q.options.length; i++) {
      if (i === q.correctIndex) continue;
      const c = cards.find((el) => Number(el.dataset.index) === i);
      if (c && !c.classList.contains('eliminated')) {
        wrongCandidates.push(i);
      }
    }

    if (wrongCandidates.length === 0) return false;

    state.swapUsedForCurrent = true;
    state.isVerifyingTroll = true;
    cards.forEach((c) => c.classList.add('disabled'));
    showTrollBanner('Weryfikacja ZSA... Chwila...');

    const swapTargetIndex = wrongCandidates[Math.floor(Math.random() * wrongCandidates.length)];

    trollVerifyTimeout = setTimeout(() => {
      // Swap option text AND correctIndex so test stays 100% passable
      const oldCorrectText = q.options[selectedIndex];
      const oldWrongText = q.options[swapTargetIndex];
      q.options[selectedIndex] = oldWrongText;
      q.options[swapTargetIndex] = oldCorrectText;
      q.correctIndex = swapTargetIndex;

      const cardA = cards.find((el) => Number(el.dataset.index) === selectedIndex);
      const cardB = cards.find((el) => Number(el.dataset.index) === swapTargetIndex);

      if (cardA) {
        const t = cardA.querySelector('.option-text');
        if (t) t.textContent = q.options[selectedIndex];
        cardA.classList.remove('troll-swapped');
        void cardA.offsetWidth;
        cardA.classList.add('troll-swapped');
      }
      if (cardB) {
        const t = cardB.querySelector('.option-text');
        if (t) t.textContent = q.options[swapTargetIndex];
        cardB.classList.remove('troll-swapped');
        void cardB.offsetWidth;
        cardB.classList.add('troll-swapped');
      }

      cards.forEach((c) => {
        if (!c.classList.contains('eliminated')) c.classList.remove('disabled');
      });

      state.isVerifyingTroll = false;
      window.ZsaBridge.playSound('fail');
      showTrollBanner('UPS! Odpowiedzi się właśnie zmieniły! Znajdź poprawną ponownie (Wyłącz trolling w ZSA Premium!)');
    }, 450);

    return true;
  }

  // ==========================================================================
  // PHASE B: EXAM LOGIC + SEGMENTED STEPPER + SMOOTH QUESTION TRANSITIONS
  // ==========================================================================

  let questionTransitionTimeout = null;
  let questionEnterCleanupTimeout = null;

  function renderQuestionStepper() {
    if (!dom.questionStepper) return;
    const total = state.questions.length;
    dom.questionStepper.classList.toggle('hidden', total <= 0);
    if (total <= 0) return;

    if (state.questionStatuses.length !== total) {
      resetQuestionStatuses();
    }

    const showNumbers = total <= 14;
    dom.questionStepper.innerHTML = '';
    for (let i = 0; i < total; i++) {
      const seg = document.createElement('div');
      const status = state.questionStatuses[i] || 'pending';
      let cls = 'stepper-seg';
      if (status === 'correct') cls += ' correct';
      else if (status === 'wrong') cls += ' wrong';
      else if (i === state.currentIndex) cls += ' active';
      else cls += ' pending';

      seg.className = cls;
      seg.title = `Pytanie ${i + 1}`;
      seg.innerHTML = showNumbers
        ? `<span class="stepper-seg-dot"></span><span>${i + 1}</span>`
        : '<span class="stepper-seg-dot"></span>';
      dom.questionStepper.appendChild(seg);
    }
  }

  function updateExamReasonBanner() {
    if (!dom.examReasonBanner || !dom.examReasonText) return;
    const reason = String(state.examReason || '').trim();
    if (reason) {
      dom.examReasonText.textContent = reason;
      dom.examReasonBanner.classList.remove('hidden');
    } else {
      dom.examReasonText.textContent = '';
      dom.examReasonBanner.classList.add('hidden');
    }
  }

  function updateHeaderMeta() {
    if (dom.examTitle) dom.examTitle.textContent = state.title || 'Egzamin wstępny';
    if (dom.subjectBadge) dom.subjectBadge.textContent = state.subject ? `PRZEDMIOT: ${state.subject}` : 'EGZAMIN WSTĘPNY • INF.03';
    if (dom.passThresholdVal) dom.passThresholdVal.textContent = `min. ${Math.round(state.passThreshold * 100)}%`;
    if (dom.currentScoreText) dom.currentScoreText.textContent = `${state.score} / ${state.questions.length}`;
    if (dom.questionProgressText) dom.questionProgressText.textContent = `${Math.min(state.currentIndex + 1, state.questions.length)} / ${state.questions.length}`;

    const progressPercent = state.questions.length > 0 ? (state.currentIndex / state.questions.length) * 100 : 0;
    if (dom.examProgressFill) dom.examProgressFill.style.width = `${progressPercent}%`;
    updateExamReasonBanner();
    renderQuestionStepper();
  }

  function updateLifelineButtons() {
    const busy = state.isAnswered || state.isBufferingAd || state.isVerifyingTroll;
    if (dom.btnLifeline) dom.btnLifeline.disabled = !state.hintAvailable || state.hintUsedForCurrent || busy;
    if (dom.btnSkipQuestion) dom.btnSkipQuestion.disabled = !state.skipAvailable || busy;

    if (dom.lifelineStatus && !isCleanExamMode()) {
      if (state.hintAvailable && state.skipAvailable) {
        dom.lifelineStatus.textContent = 'Koła ratunkowe dostępne (50/50 oraz Pomiń pytanie)';
      } else if (state.hintAvailable) {
        dom.lifelineStatus.textContent = 'Dostępne: Podpowiedź 50/50';
      } else if (state.skipAvailable) {
        dom.lifelineStatus.textContent = 'Dostępne: Pomiń pytanie';
      } else {
        dom.lifelineStatus.textContent = 'Wszystkie koła ratunkowe wykorzystane';
      }
    }
  }

  function advanceToNextQuestion() {
    if (questionTransitionTimeout) {
      clearTimeout(questionTransitionTimeout);
      questionTransitionTimeout = null;
    }

    const nextIndex = state.currentIndex + 1;
    if (nextIndex >= state.questions.length) {
      state.currentIndex = nextIndex;
      renderCurrentQuestion(false);
      return;
    }

    if (dom.questionCard) {
      dom.questionCard.classList.remove('question-enter-right', 'prank-wrong-shake');
      void dom.questionCard.offsetWidth;
      dom.questionCard.classList.add('question-exit-left');
    }

    questionTransitionTimeout = setTimeout(() => {
      questionTransitionTimeout = null;
      state.currentIndex = nextIndex;
      renderCurrentQuestion(true);
    }, 145);
  }

  function renderCurrentQuestion(animateEnter) {
    if (state.currentIndex >= state.questions.length) {
      stopQuestionTimer();
      stopFakeBomb();
      setCardTilt(false);
      showResultScreen();
      return;
    }

    if (questionEnterCleanupTimeout) {
      clearTimeout(questionEnterCleanupTimeout);
      questionEnterCleanupTimeout = null;
    }

    state.isAnswered = false;
    state.isVerifyingTroll = false;
    state.hintUsedForCurrent = false;
    if (dom.reactionBanner) dom.reactionBanner.className = 'reaction-banner hidden';

    if (dom.questionCard) {
      dom.questionCard.classList.remove('question-exit-left', 'question-enter-right', 'prank-wrong-shake');
    }

    updateHeaderMeta();
    updateLifelineButtons();

    const q = state.questions[state.currentIndex];
    if (dom.questionCategory) dom.questionCategory.textContent = `${q.subject || state.subject} • PYTANIE ${state.currentIndex + 1}`;
    if (dom.questionText) dom.questionText.textContent = q.text;
    if (dom.optionsGrid) dom.optionsGrid.innerHTML = '';

    const letters = ['A', 'B', 'C', 'D'];
    q.options.forEach((optText, index) => {
      const card = document.createElement('div');
      card.className = 'option-card';
      card.dataset.index = String(index);
      card.tabIndex = 0;

      card.innerHTML = `
        <div class="option-letter">${letters[index] || index + 1}</div>
        <div class="option-text">${escapeHtml(optText)}</div>
        <span class="option-state-icon" aria-hidden="true"></span>
      `;

      card.addEventListener('mouseenter', () => tryDodgeCorrectCard(card));
      card.addEventListener('click', () => handleOptionSelect(Number(card.dataset.index), false));
      card.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          handleOptionSelect(Number(card.dataset.index), false);
        }
      });

      dom.optionsGrid.appendChild(card);
    });

    if (animateEnter && dom.questionCard) {
      void dom.questionCard.offsetWidth;
      dom.questionCard.classList.add('question-enter-right');
      questionEnterCleanupTimeout = setTimeout(() => {
        questionEnterCleanupTimeout = null;
        if (dom.questionCard) dom.questionCard.classList.remove('question-enter-right');
      }, 280);
    }

    armTrollsForCurrentQuestion();
    startQuestionTimer();
  }

  function handleOptionSelect(selectedIndex, isTimeout) {
    if (state.isAnswered || state.isVerifyingTroll || state.isBufferingAd || state.guardianModalOpen) return;

    const q = state.questions[state.currentIndex];
    if (!q) return;

    // Free-tier Swap Troll: ~40% chance when clicking the CORRECT answer (max 1x/question)
    if (!isTimeout && isFreeTier() && !state.swapUsedForCurrent && selectedIndex === q.correctIndex && Math.random() < 0.40) {
      if (triggerSwapTroll(selectedIndex)) {
        return;
      }
    }

    state.isAnswered = true;
    stopQuestionTimer();
    stopFakeBomb();
    hideTrollBanner();
    updateLifelineButtons();

    const isCorrect = !isTimeout && selectedIndex === q.correctIndex;
    state.questionStatuses[state.currentIndex] = isCorrect ? 'correct' : 'wrong';

    const cards = dom.optionsGrid.querySelectorAll('.option-card');
    cards.forEach((card) => {
      const idx = Number(card.dataset.index);
      const stateIcon = card.querySelector('.option-state-icon');
      card.classList.add('disabled');
      if (idx === q.correctIndex) {
        card.classList.add('correct');
        if (stateIcon) stateIcon.innerHTML = icon('check-circle', 18);
      } else if (!isTimeout && idx === selectedIndex) {
        card.classList.add('wrong');
        if (stateIcon) stateIcon.innerHTML = icon('x-circle', 18);
      }
    });

    if (isCorrect) {
      state.score++;
      window.ZsaBridge.playSound('coin');
      showReaction(true);
    } else {
      window.ZsaBridge.playSound('fail');
      triggerWrongAnswerPrankFlash();
      showReaction(false, isTimeout ? 'Czas na odpowiedź minął! Przechodzenie do kolejnego pytania...' : undefined);
    }

    updateHeaderMeta();
    sendExamProgress('in_progress');

    setTimeout(() => {
      advanceToNextQuestion();
    }, 980);
  }

  function showReaction(isCorrect, customText) {
    const list = isCorrect ? REACTIONS_CORRECT : REACTIONS_WRONG;
    const text = customText || list[Math.floor(Math.random() * list.length)];

    if (dom.reactionIcon) dom.reactionIcon.innerHTML = icon(isCorrect ? 'check-circle' : 'x-circle', 18);
    if (dom.reactionText) dom.reactionText.textContent = text;
    if (dom.reactionBanner) dom.reactionBanner.className = `reaction-banner ${isCorrect ? 'correct' : 'wrong'}`;
  }

  // ==========================================================================
  // 5-SECOND FAKE 2G AD BUFFERING + 25s LIFELINE ADS (50/50 & SKIP)
  // ==========================================================================

  let bufferAnimInterval = null;
  let bufferCompleteTimeout = null;
  let standaloneAdFallbackTimeout = null;

  function clearBufferTimers() {
    if (bufferAnimInterval) { clearInterval(bufferAnimInterval); bufferAnimInterval = null; }
    if (bufferCompleteTimeout) { clearTimeout(bufferCompleteTimeout); bufferCompleteTimeout = null; }
    if (standaloneAdFallbackTimeout) { clearTimeout(standaloneAdFallbackTimeout); standaloneAdFallbackTimeout = null; }
  }

  function startSlowAdBuffer(mode) {
    if (state.isBufferingAd || state.isAnswered || state.isVerifyingTroll) return;
    if (mode === 'hint' && (!state.hintAvailable || state.hintUsedForCurrent)) return;
    if (mode === 'skip' && !state.skipAvailable) return;

    clearBufferTimers();
    state.isBufferingAd = true;
    updateLifelineButtons();

    if (dom.bufferTitle) {
      dom.bufferTitle.textContent = mode === 'skip'
        ? 'Ładowanie reklamy 25s (Pomiń pytanie)...'
        : 'Ładowanie reklamy 25s (Podpowiedź 50/50)...';
    }
    if (dom.bufferStatus) dom.bufferStatus.textContent = BUFFER_STATUS_LINES[0];
    if (dom.bufferPct) dom.bufferPct.textContent = '4%';
    if (dom.bufferBarFill) dom.bufferBarFill.style.width = '4%';
    if (dom.adBufferOverlay) dom.adBufferOverlay.classList.remove('hidden');

    const totalMs = 5000;
    const startedAt = Date.now();

    bufferAnimInterval = setInterval(() => {
      const elapsed = Date.now() - startedAt;
      const ratio = Math.min(1, elapsed / totalMs);
      let pct;
      if (ratio < 0.3) pct = Math.round(4 + (ratio / 0.3) * 38);
      else if (ratio < 0.7) pct = Math.round(42 + ((ratio - 0.3) / 0.4) * 47);
      else pct = Math.min(99, Math.round(89 + ((ratio - 0.7) / 0.3) * 10));

      if (dom.bufferPct) dom.bufferPct.textContent = `${pct}%`;
      if (dom.bufferBarFill) dom.bufferBarFill.style.width = `${pct}%`;

      const lineIdx = Math.min(BUFFER_STATUS_LINES.length - 1, Math.floor(ratio * BUFFER_STATUS_LINES.length));
      if (dom.bufferStatus) dom.bufferStatus.textContent = BUFFER_STATUS_LINES[lineIdx];
    }, 120);

    bufferCompleteTimeout = setTimeout(() => {
      clearBufferTimers();
      if (dom.adBufferOverlay) dom.adBufferOverlay.classList.add('hidden');
      state.isBufferingAd = false;

      if (mode === 'hint') {
        if (dom.lifelineStatus) dom.lifelineStatus.textContent = 'Oglądanie reklamy 25s dla podpowiedzi 50/50...';
        window.ZsaBridge.send('exam_request_hint_ad', { durationSeconds: 25, isLongExamAd: true });
        if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
          standaloneAdFallbackTimeout = setTimeout(() => applyHint5050(), 600);
        }
      } else {
        if (dom.lifelineStatus) dom.lifelineStatus.textContent = 'Oglądanie reklamy 25s dla pominięcia pytania...';
        window.ZsaBridge.send('exam_request_skip_ad', { durationSeconds: 25, isLongExamAd: true });
        if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
          standaloneAdFallbackTimeout = setTimeout(() => applySkipQuestion(), 600);
        }
      }
    }, totalMs);
  }

  function applyHint5050() {
    if (standaloneAdFallbackTimeout) { clearTimeout(standaloneAdFallbackTimeout); standaloneAdFallbackTimeout = null; }
    if (state.hintUsedForCurrent || state.isAnswered) return;

    state.hintAvailable = false;
    state.hintUsedForCurrent = true;
    updateLifelineButtons();

    const q = state.questions[state.currentIndex];
    if (!q) return;

    const wrongIndices = [];
    q.options.forEach((_, idx) => {
      if (idx !== q.correctIndex) wrongIndices.push(idx);
    });

    shuffleArray(wrongIndices);
    const toEliminate = wrongIndices.slice(0, 2);

    const cards = Array.from(dom.optionsGrid.querySelectorAll('.option-card'));
    toEliminate.forEach((idx) => {
      const card = cards.find((el) => Number(el.dataset.index) === idx);
      if (card) {
        card.classList.add('eliminated');
        const textElem = card.querySelector('.option-text');
        if (textElem) {
          textElem.innerHTML += ' <span style="color:#9F3541;font-size:0.74rem;font-weight:700;">[ODRZUCONE 50/50]</span>';
        }
      }
    });

    window.ZsaBridge.playSound('bell');
  }

  function applySkipQuestion() {
    if (standaloneAdFallbackTimeout) { clearTimeout(standaloneAdFallbackTimeout); standaloneAdFallbackTimeout = null; }
    if (state.isAnswered || state.currentIndex >= state.questions.length) return;

    state.isAnswered = true;
    state.skipAvailable = false;
    state.questionStatuses[state.currentIndex] = 'correct';
    stopQuestionTimer();
    stopFakeBomb();
    hideTrollBanner();
    updateLifelineButtons();

    const cards = dom.optionsGrid.querySelectorAll('.option-card');
    const q = state.questions[state.currentIndex];
    cards.forEach((card) => {
      card.classList.add('disabled');
      if (q && Number(card.dataset.index) === q.correctIndex) {
        card.classList.add('correct');
        const stateIcon = card.querySelector('.option-state-icon');
        if (stateIcon) stateIcon.innerHTML = icon('check-circle', 18);
      }
    });

    state.score++;
    window.ZsaBridge.playSound('coin');
    showReaction(true, 'Pytanie pominięte i zaliczone przez sponsora ZSA Ads (Reklama 25s)!');
    updateHeaderMeta();
    sendExamProgress('in_progress');

    setTimeout(() => {
      advanceToNextQuestion();
    }, 980);
  }

  // ==========================================================================
  // RESULT SCREEN — ANIMATED SCORE RING, COUNTER & CONFETTI
  // ==========================================================================

  let scoreCounterRaf = null;

  function animateScoreCounter(targetPercent, durationMs) {
    if (scoreCounterRaf !== null) {
      cancelAnimationFrame(scoreCounterRaf);
      scoreCounterRaf = null;
    }
    if (!dom.resultScoreLarge) return;

    const start = performance.now();
    const target = Math.max(0, Math.min(100, Math.round(targetPercent)));
    dom.resultScoreLarge.textContent = '0%';

    function step(now) {
      const progress = Math.min(1, (now - start) / durationMs);
      const eased = 1 - Math.pow(1 - progress, 3);
      const current = Math.round(target * eased);
      dom.resultScoreLarge.textContent = `${current}%`;
      if (progress < 1) {
        scoreCounterRaf = requestAnimationFrame(step);
      } else {
        dom.resultScoreLarge.textContent = `${target}%`;
        scoreCounterRaf = null;
      }
    }

    scoreCounterRaf = requestAnimationFrame(step);
  }

  function computeExamRewardPreview(score, total, passed) {
    if (!passed) {
      return { coinsDelta: 0, pointsDelta: -15, passed: false };
    }
    const ratio = total > 0 ? (score / total) : 0;
    const baseCoins = (total > 0 && score >= total)
      ? 8
      : (total > 0 && ratio >= 0.8 ? 5 : 3);
    const desiredCoins = state.isUltra
      ? Math.floor(baseCoins * 1.25 + 0.5)
      : baseCoins;
    let coinsDelta = desiredCoins;
    if (typeof state.dailyExamCoinsEarned === 'number' && state.maxDailyExamCoins > 0) {
      const remaining = Math.max(0, state.maxDailyExamCoins - state.dailyExamCoinsEarned);
      coinsDelta = Math.min(desiredCoins, remaining);
    }
    const pointsDelta = 25 + score * 5;
    return { coinsDelta, pointsDelta, passed: true };
  }

  function renderRewardPill(passed, coinsDelta, pointsDelta) {
    if (!dom.rewardText) return;
    if (passed) {
      if (dom.rewardPill) dom.rewardPill.className = 'reward-pill';
      const coinPart = coinsDelta > 0
        ? `+${coinsDelta} ZSA Coins`
        : `+0 ZSA Coins (limit dzienny ${state.maxDailyExamCoins || 30} Coins)`;
      const ptsPart = pointsDelta >= 0 ? `+${pointsDelta}` : String(pointsDelta);
      dom.rewardText.textContent = `${coinPart} • ${ptsPart} PKT W DZIENNIKU`;
    } else {
      if (dom.rewardPill) dom.rewardPill.className = 'reward-pill penalty';
      dom.rewardText.textContent = `${pointsDelta} PKT W DZIENNIKU`;
    }
  }

  function showResultScreen() {
    stopQuestionTimer();
    dom.questionView.classList.add('hidden');
    dom.resultView.classList.remove('hidden');
    dom.examProgressFill.style.width = '100%';
    if (dom.questionTimerPill) dom.questionTimerPill.classList.add('hidden');
    if (dom.questionTimerTrack) dom.questionTimerTrack.classList.add('hidden');
    renderQuestionStepper();

    const total = state.questions.length;
    const ratio = total > 0 ? (state.score / total) : 0;
    const percent = Math.round(ratio * 100);
    const passed = ratio >= state.passThreshold;
    const durationSec = state.examStartedAtMs > 0
      ? Math.max(1, Math.round((Date.now() - state.examStartedAtMs) / 1000))
      : 0;
    const preview = computeExamRewardPreview(state.score, total, passed);
    const isMandatoryBootGate = Boolean(state.isBootGate && !state.allowSkipToDesktop);
    const canEnterOs = passed || !isMandatoryBootGate;

    if (dom.resultCard) {
      dom.resultCard.classList.remove('result-passed', 'result-failed');
      dom.resultCard.classList.add(passed ? 'result-passed' : 'result-failed');
    }

    dom.resultStats.textContent = `Poprawnych odpowiedzi: ${state.score} z ${total} (Wymagano min. ${Math.round(state.passThreshold * 100)}%) • Próba #${state.attemptNumber}`;
    animateScoreCounter(percent, 860);

    if (dom.resultRingFill) {
      const circumference = 2 * Math.PI * 52;
      dom.resultRingFill.classList.remove('passed', 'failed');
      dom.resultRingFill.classList.add(passed ? 'passed' : 'failed');
      dom.resultRingFill.style.transition = 'none';
      dom.resultRingFill.style.strokeDashoffset = String(circumference);
      requestAnimationFrame(() => {
        requestAnimationFrame(() => {
          dom.resultRingFill.style.transition = 'stroke-dashoffset 0.9s cubic-bezier(0.22, 1, 0.36, 1), stroke 0.25s ease';
          dom.resultRingFill.style.strokeDashoffset = String(circumference * (1 - Math.max(0, Math.min(1, ratio))));
        });
      });
    }

    if (!state.examResultSubmitted) {
      state.examResultSubmitted = true;
      sendExamProgress('completed');
      window.ZsaBridge.send('exam_completed', {
        examId: state.examId || '',
        kind: state.examKind || 'boot_exam',
        subject: state.subject,
        score: state.score,
        total: total,
        percent: percent,
        passed: passed,
        durationSec: durationSec,
        attemptNumber: state.attemptNumber,
        isBootGate: state.isBootGate,
        isRedemption: state.isRedemption
      });
    }

    if (passed) {
      window.ZsaBridge.playSound('pass');
      startConfetti();

      dom.resultHeading.textContent = 'EGZAMIN ZDANY';
      renderRewardPill(true, preview.coinsDelta, preview.pointsDelta);
      dom.resultMessage.textContent = `Znakomicie! Zezwolono na pełny dostęp do środowiska ZSA OS ${getDisplayVersion()}.`;
    } else {
      window.ZsaBridge.playSound('fail');

      dom.resultHeading.textContent = 'EGZAMIN NIEZDANY';
      renderRewardPill(false, 0, preview.pointsDelta);
      dom.resultMessage.textContent = isMandatoryBootGate
        ? 'Zbyt mała liczba poprawnych odpowiedzi. Spróbuj jeszcze raz, aby odblokować pulpit.'
        : 'Zbyt mała liczba poprawnych odpowiedzi. Możesz spróbować ponownie lub wrócić do systemu.';
    }

    if (dom.btnResultRetry) {
      dom.btnResultRetry.disabled = false;
      dom.btnResultRetry.onclick = () => {
        state.attemptNumber += 1;
        state.examResultSubmitted = false;
        if (window.ZsaBridge.isWebView && window.ZsaBridge.isWebView()) {
          dom.btnResultRetry.disabled = true;
          window.ZsaBridge.send('exam_request_retry', {
            examId: state.examId,
            attemptNumber: state.attemptNumber
          });
        } else {
          resetExam();
        }
      };
    }

    if (dom.btnResultEnter) {
      dom.btnResultEnter.disabled = !canEnterOs;
      dom.btnResultEnter.classList.toggle('enter-ready-glow', Boolean(passed && canEnterOs));
      dom.btnResultEnter.onclick = () => {
        if (!canEnterOs) return;
        triggerEnterOsCurtain();
      };
    }
  }

  function resetExam() {
    clearBufferTimers();
    stopQuestionTimer();
    if (trollVerifyTimeout) { clearTimeout(trollVerifyTimeout); trollVerifyTimeout = null; }
    if (questionTransitionTimeout) { clearTimeout(questionTransitionTimeout); questionTransitionTimeout = null; }
    state.currentIndex = 0;
    state.score = 0;
    state.isAnswered = false;
    state.isVerifyingTroll = false;
    state.hintAvailable = true;
    state.skipAvailable = true;
    state.hintUsedForCurrent = false;
    state.guardianInterrogated = false;
    state.examResultSubmitted = false;
    state.examStartedAtMs = Date.now();
    resetQuestionStatuses();

    stopConfetti();
    if (dom.welcomeScreen) dom.welcomeScreen.classList.add('hidden');
    if (dom.examContainer) dom.examContainer.classList.remove('hidden');
    dom.resultView.classList.add('hidden');
    dom.questionView.classList.remove('hidden');
    sendExamProgress('started');
    renderCurrentQuestion(false);
  }

  // ==========================================================================
  // BRIDGE LISTENERS (REGISTERED ONCE)
  // ==========================================================================

  window.ZsaBridge.on('state_update', (payload) => {
    if (payload && typeof payload.userName === 'string' && payload.userName.trim()) {
      state.studentName = payload.userName.trim();
    }
    const prem = detectPremiumFlag(payload);
    if (prem !== null) {
      setPremiumMode(prem);
    }
    syncVersionBranding();
    if (state.inWelcomeScreen) {
      syncWelcomeScreen();
    }
  });

  window.ZsaBridge.on('exam_init', (payload) => {
    if (!payload) return;

    if (bootInitFallbackTimeout) {
      clearTimeout(bootInitFallbackTimeout);
      bootInitFallbackTimeout = null;
    }
    state.examInitReceived = true;

    if (typeof payload.version === 'string' && payload.version.trim()) {
      state.version = payload.version.trim();
    }
    if (typeof payload.playBootCutscene === 'boolean') {
      state.playBootCutscene = payload.playBootCutscene;
    } else {
      state.playBootCutscene = null;
    }

    if (typeof payload.examId === 'string' && payload.examId) state.examId = payload.examId;
    if (typeof payload.examKind === 'string' && payload.examKind) state.examKind = payload.examKind;
    if (typeof payload.isTeacherExam === 'boolean') state.isTeacherExam = payload.isTeacherExam;
    else state.isTeacherExam = state.examKind === 'teacher_exam';
    if (typeof payload.isAdminTest === 'boolean') state.isAdminTest = payload.isAdminTest;
    else state.isAdminTest = state.examKind === 'admin_test';
    if (typeof payload.timerEnabled === 'boolean') state.timerEnabled = payload.timerEnabled;
    if (typeof payload.timerSecondsPerQuestion === 'number') state.timerSecondsPerQuestion = payload.timerSecondsPerQuestion;
    if (typeof payload.allowSkipToDesktop === 'boolean') state.allowSkipToDesktop = payload.allowSkipToDesktop;
    if (typeof payload.studentName === 'string' && payload.studentName.trim()) state.studentName = payload.studentName.trim();

    const prem = detectPremiumFlag(payload);
    if (prem !== null) setPremiumMode(prem);
    else setPremiumMode(state.isPremium);

    if (payload.subject) state.subject = payload.subject;
    if (payload.title) state.title = payload.title;
    if (typeof payload.passThreshold === 'number') state.passThreshold = payload.passThreshold;
    if (typeof payload.isBootGate === 'boolean') state.isBootGate = payload.isBootGate;
    if (typeof payload.isRedemption === 'boolean') state.isRedemption = payload.isRedemption;
    if (typeof payload.skipSplash === 'boolean') state.skipSplash = payload.skipSplash;
    if (typeof payload.examReason === 'string') state.examReason = payload.examReason;
    else if (payload.examReason === null) state.examReason = '';

    if (Array.isArray(payload.questions) && payload.questions.length > 0) {
      state.questions = cloneQuestions(payload.questions);
    }

    state.currentIndex = 0;
    state.score = 0;
    state.isAnswered = false;
    state.isVerifyingTroll = false;
    state.hintAvailable = true;
    state.skipAvailable = true;
    state.hintUsedForCurrent = false;
    state.guardianInterrogated = false;
    state.examResultSubmitted = false;
    resetQuestionStatuses();
    syncVersionBranding();

    if (!state.bootSequenceStarted) {
      updateExamReasonBanner();
      syncWelcomeScreen();
      scheduleBootCutsceneAfterDoubleRaf();
      return;
    }

    if (!shouldPlayBootCutsceneNow()) {
      skipBootSequence();
    } else if (state.bootCompleted) {
      if (state.inWelcomeScreen) {
        syncWelcomeScreen();
      } else {
        resetExam();
      }
    } else {
      updateExamReasonBanner();
      syncWelcomeScreen();
    }
  });

  window.ZsaBridge.on('boot_ota_status', (payload) => {
    handleBootOtaStatus(payload);
  });

  window.ZsaBridge.on('exam_hint_granted', () => {
    applyHint5050();
  });

  window.ZsaBridge.on('exam_skip_granted', () => {
    applySkipQuestion();
  });

  window.ZsaBridge.on('exam_result_confirmed', (payload) => {
    if (!payload || typeof payload !== 'object') return;
    const passed = Boolean(payload.passed);
    const coinsDelta = Number(payload.coinsDelta || 0);
    const pointsDelta = Number(payload.pointsDelta || 0);
    if (typeof state.dailyExamCoinsEarned === 'number' && coinsDelta > 0) {
      state.dailyExamCoinsEarned += coinsDelta;
    }
    renderRewardPill(passed, coinsDelta, pointsDelta);
  });

  window.addEventListener('keydown', (e) => {
    if (e.ctrlKey && e.shiftKey && e.altKey && (e.key === 'W' || e.key === 'w')) {
      e.preventDefault();
      window.ZsaBridge.send('open_app', { app: 'emergency_exit' });
      window.ZsaBridge.send('close_window', {});
      return;
    }

    if (!state.isAnswered && !state.isVerifyingTroll && !state.isBufferingAd && !state.guardianModalOpen && state.bootCompleted && !state.inWelcomeScreen && dom.resultView.classList.contains('hidden')) {
      let visualPos = -1;
      if (e.key === '1' || e.key.toUpperCase() === 'A') visualPos = 0;
      else if (e.key === '2' || e.key.toUpperCase() === 'B') visualPos = 1;
      else if (e.key === '3' || e.key.toUpperCase() === 'C') visualPos = 2;
      else if (e.key === '4' || e.key.toUpperCase() === 'D') visualPos = 3;

      if (visualPos >= 0) {
        const cards = dom.optionsGrid.querySelectorAll('.option-card');
        if (cards[visualPos] && !cards[visualPos].classList.contains('eliminated')) {
          handleOptionSelect(Number(cards[visualPos].dataset.index), false);
        }
      }
    }
  });

  // Confetti Canvas 2D
  let confettiAnimId = null;
  const particles = [];

  function startConfetti() {
    const canvas = dom.confettiCanvas;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    canvas.width = window.innerWidth;
    canvas.height = window.innerHeight;

    particles.length = 0;
    const colors = ['#2648C7', '#60A5FA', '#16A34A', '#EAB308', '#FCFAF3'];

    for (let i = 0; i < 80; i++) {
      particles.push({
        x: Math.random() * canvas.width,
        y: Math.random() * canvas.height - canvas.height,
        size: Math.random() * 7 + 4,
        color: colors[Math.floor(Math.random() * colors.length)],
        speedY: Math.random() * 3 + 2,
        speedX: (Math.random() - 0.5) * 2.5,
        angle: Math.random() * 360,
        spin: (Math.random() - 0.5) * 8
      });
    }

    function render() {
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      particles.forEach((p) => {
        p.y += p.speedY;
        p.x += p.speedX;
        p.angle += p.spin;

        ctx.save();
        ctx.translate(p.x, p.y);
        ctx.rotate((p.angle * Math.PI) / 180);
        ctx.fillStyle = p.color;
        ctx.fillRect(-p.size / 2, -p.size / 2, p.size, p.size * 1.4);
        ctx.restore();

        if (p.y > canvas.height) {
          p.y = -20;
          p.x = Math.random() * canvas.width;
        }
      });

      confettiAnimId = requestAnimationFrame(render);
    }

    render();
  }

  function stopConfetti() {
    if (confettiAnimId) {
      cancelAnimationFrame(confettiAnimId);
      confettiAnimId = null;
    }
    const canvas = dom.confettiCanvas;
    if (canvas) {
      const ctx = canvas.getContext('2d');
      ctx.clearRect(0, 0, canvas.width, canvas.height);
    }
  }

  window.addEventListener('resize', () => {
    if (dom.confettiCanvas) {
      dom.confettiCanvas.width = window.innerWidth;
      dom.confettiCanvas.height = window.innerHeight;
    }
    if (!state.bootCompleted && dom.bootCinemaCanvas && bootCanvasRaf !== null) {
      startBootCinemaCanvas();
    }
  });

  function escapeHtml(str) {
    if (!str) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function shuffleArray(arr) {
    for (let i = arr.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [arr[i], arr[j]] = [arr[j], arr[i]];
    }
  }

  document.addEventListener('DOMContentLoaded', () => {
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
    resetQuestionStatuses();
    syncVersionBranding();

    if (dom.bootTerminalToggle && dom.bootTerminalPanel) {
      dom.bootTerminalToggle.addEventListener('click', () => {
        const isCollapsed = dom.bootTerminalPanel.classList.contains('collapsed');
        setTerminalExpanded(isCollapsed);
      });
    }

    if (dom.btnWelcomeStart) dom.btnWelcomeStart.addEventListener('click', () => beginExamFromWelcome());
    if (dom.btnWelcomeSkip) dom.btnWelcomeSkip.addEventListener('click', () => triggerEnterOsCurtain());
    if (dom.btnLifeline) dom.btnLifeline.addEventListener('click', () => startSlowAdBuffer('hint'));
    if (dom.btnSkipQuestion) dom.btnSkipQuestion.addEventListener('click', () => startSlowAdBuffer('skip'));
    if (dom.btnUltraSkipPrank) {
      dom.btnUltraSkipPrank.addEventListener('mouseenter', dodgeUltraSkipButton);
      dom.btnUltraSkipPrank.addEventListener('click', () => {
        if (!isFreeTier()) return;
        dodgeUltraSkipButton();
        window.ZsaBridge.send('open_app', { app: 'market' });
      });
    }
    startFreePrankTicker();
    if (dom.btnStraightenCard) {
      dom.btnStraightenCard.addEventListener('click', () => {
        window.ZsaBridge.send('open_app', { app: 'market' });
      });
    }
    if (dom.btnBufferPremium) {
      dom.btnBufferPremium.addEventListener('click', () => {
        window.ZsaBridge.send('open_app', { app: 'market' });
      });
    }
    if (dom.btnGuardianSwear) {
      dom.btnGuardianSwear.addEventListener('click', () => closeGuardianInterrogation(false));
    }
    if (dom.btnGuardianConfess) {
      dom.btnGuardianConfess.addEventListener('click', () => closeGuardianInterrogation(true));
    }

    // Paint initial obsidian frame immediately so WebView2 never flashes empty canvas
    startBootCinemaCanvas();

    // Signal native WPF BootExamWindow to fade out NativePreloader & request state
    window.ZsaBridge.send('boot_ready', { version: getDisplayVersion() });
    window.ZsaBridge.send('get_state', {});

    // Wait for exam_init from C# host, with 600ms safety fallback for standalone browser preview
    bootInitFallbackTimeout = setTimeout(() => {
      bootInitFallbackTimeout = null;
      if (!state.examInitReceived && !state.bootSequenceStarted) {
        syncWelcomeScreen();
        scheduleBootCutsceneAfterDoubleRaf();
      }
    }, 600);
  });
})();
