/**
 * ZSA OS 9.3.0 — BRAMKA EGZAMINACYJNA, BOOT SPLASH & EXAM TROLLING ENGINE (exam.js)
 * Features:
 * - Free-tier Exam Trolling Engine (100% disabled on Premium/MAX/ULTRA):
 *   1. Podmianka Odpowiedzi (Swap Troll, ~40% on correct click, max 1x/question)
 *   2. Uciekający Przycisk (Dodge Troll, swaps DOM order up to 2x on hover)
 *   3. Fałszywa Bomba 5s (5.0 -> 1.0 -> 0.9 -> 0.89 -> 0.889...)
 *   4. Przesłuchanie Guardiana (swapped button colors modal)
 *   5. Krzywa Karta (3deg tilt + "Wyprostuj w ZSA Premium")
 *   6. Uciekający przycisk "Pomiń test (tylko ULTRA)" + cheeky top ticker + dramatic wrong-answer stamp flash
 * - 5s Fake 2G Ad Buffering overlay for 50/50 & Skip Question (25s ads)
 */
(function () {
  'use strict';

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
          this._handlers[type].forEach(fn => fn(payload));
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
    'ZSA Guardian 9.3.0 mierzy poziom stresu na Twojej myszce...'
  ];

  const ULTRA_SKIP_DODGE_QUIPS = [
    'Prawie! Ale tylko posiadacze ZSA ULTRA mogą pominąć cały test!',
    'Za wolny kursor! ZSA ULTRA All-in-One wyłącza egzamin bez klikania!',
    'Nice try! Ten przycisk ma alergię na plan Free — sprawdź ZSA Market (kod ZSA2026)!',
    'Uciekł! W planie ZSA ULTRA ten przycisk sam się klika (bo nie ma testu).'
  ];

  const WRONG_STAMP_LABELS = ['BŁĄD!', 'PUDŁO!', 'DO POPRAWY!'];

  const state = {
    isBootGate: true,
    isRedemption: false,
    skipSplash: false,
    isPremium: false,
    isMaxOrUltra: false,
    isUltra: false,
    dailyExamCoinsEarned: null,
    maxDailyExamCoins: 30,
    examResultSubmitted: false,
    examReason: '',
    subject: 'INF.03',
    title: 'Egzamin wstępny',
    passThreshold: 0.6,
    questions: cloneQuestions(FALLBACK_QUESTIONS),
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
    bootProgressBar: document.getElementById('boot-progress-bar'),
    bootTerminalLog: document.getElementById('boot-terminal-log'),
    examContainer: document.getElementById('exam-container'),
    examTitle: document.getElementById('exam-title'),
    subjectBadge: document.getElementById('subject-badge'),
    tierStatusBadge: document.getElementById('tier-status-badge'),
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
    resultBadgeIcon: document.getElementById('result-badge-icon'),
    resultHeading: document.getElementById('result-heading'),
    resultScoreLarge: document.getElementById('result-score-large'),
    resultStats: document.getElementById('result-stats'),
    rewardPill: document.getElementById('reward-pill'),
    rewardText: document.getElementById('reward-text'),
    resultMessage: document.getElementById('result-message'),
    btnResultAction: document.getElementById('btn-result-action'),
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

  function isFreeTier() {
    return !state.isPremium && !state.isMaxOrUltra && !state.isDemoPresentation;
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
    if (dom.freePrankTicker) dom.freePrankTicker.classList.toggle('hidden', !free);
    if (dom.btnUltraSkipPrank) {
      dom.btnUltraSkipPrank.classList.toggle('hidden', !free);
      if (!free) dom.btnUltraSkipPrank.style.transform = '';
    }
  }

  function setPremiumMode(isVip) {
    state.isPremium = Boolean(isVip);
    if (!state.isPremium) state.isMaxOrUltra = false;
    if (dom.tierStatusBadge) {
      dom.tierStatusBadge.textContent = state.isDemoPresentation
        ? 'ZSA OS 9.3.0 DEMO'
        : (isFreeTier() ? 'TRYB FREE' : 'ZSA PREMIUM • ZERO TROLLINGU');
      dom.tierStatusBadge.classList.toggle('vip', !isFreeTier());
    }
    syncFreeTierPrankUi();
    if (!isFreeTier()) {
      disableAllActiveTrolls();
    }
  }

  // ==========================================================================
  // PHASE A: BOOT SPLASH SEQUENCE + LIVE BOOT-TIME OTA UPDATE STATUS
  // ==========================================================================

  const BOOT_LOG_LINES = [
    '[OK] Uruchamianie jądra ZSA-NT 9.3.0 (AT MANS Łomża)...',
    '[OK] Montowanie systemu plików BufetFS...',
    '[OK] Weryfikacja integralności rejestru e-Dziennika...',
    '[OK] Aktywacja zapory ZSA Guardian v9.3.0...',
    '[OK] Wczytywanie reguł ochrony pracowni...',
    '[OK] Losowanie zestawu egzaminacyjnego ZSA OS 9.3.0...',
    '[OK] Gotowość systemu do autoryzacji ucznia.'
  ];

  let bootProgressInterval = null;
  let bootLogInterval = null;
  let bootFinishTimeout = null;
  let bootOtaCheckTimeout = null;
  let bootOtaDownloadLineEl = null;
  let bootOtaLastStage = '';

  function clearBootTimers() {
    if (bootProgressInterval) { clearInterval(bootProgressInterval); bootProgressInterval = null; }
    if (bootLogInterval) { clearInterval(bootLogInterval); bootLogInterval = null; }
    if (bootFinishTimeout) { clearTimeout(bootFinishTimeout); bootFinishTimeout = null; }
    if (bootOtaCheckTimeout) { clearTimeout(bootOtaCheckTimeout); bootOtaCheckTimeout = null; }
  }

  function appendBootOtaLine(prefixTag, tagClass, message, reuseDownloadLine) {
    if (!dom.bootTerminalLog) return;
    const html = `<span class="${tagClass}">${escapeHtml(prefixTag)}</span>${escapeHtml(message)}`;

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
      bootOtaLastStage = 'downloading';
      appendBootOtaLine(
        '[!!]',
        'term-warn',
        message || `Wykryto aktualizację ZSA OS — pobieranie (${percent >= 0 ? percent : 0}%)...`,
        true
      );
      if (dom.bootProgressBar && percent >= 0) {
        dom.bootProgressBar.style.width = Math.max(2, percent) + '%';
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
      bootOtaLastStage = 'installing';
      bootOtaDownloadLineEl = null;
      appendBootOtaLine(
        '[!!]',
        'term-warn',
        message || 'Aktualizacja ZSA OS gotowa — instalowanie i ponowne uruchomienie...',
        false
      );
      if (dom.bootProgressBar) {
        dom.bootProgressBar.style.width = '100%';
      }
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
        appendBootOtaLine('[OK]', 'term-ok', message || 'System aktualny (9.3.0)', false);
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
      }, 350);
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
            appendBootOtaLine('[--]', 'term-dim', 'Limit czasu sprawdzania aktualizacji — przechodzenie do egzaminu...', false);
            state.bootOtaState = 'offline';
            finishBootSplash();
          }
        }, 6000);
      }
      return;
    }

    finishBootSplash();
  }

  function runBootSequence() {
    if (!state.isBootGate || state.skipSplash) {
      skipBootSequence();
      return;
    }

    clearBootTimers();
    state.bootLogsFinished = false;
    state.bootFinishing = false;
    window.ZsaBridge.playSound('startup');

    let currentLine = 0;
    const totalDuration = 3000;
    const intervalTime = totalDuration / BOOT_LOG_LINES.length;
    const startTime = Date.now();

    bootProgressInterval = setInterval(() => {
      if (state.bootOtaState === 'downloading' || state.bootOtaState === 'installing') {
        clearInterval(bootProgressInterval);
        bootProgressInterval = null;
        return;
      }

      const elapsed = Date.now() - startTime;
      const progress = Math.min(100, Math.floor((elapsed / totalDuration) * 100));
      if (dom.bootProgressBar) dom.bootProgressBar.style.width = progress + '%';

      if (elapsed >= totalDuration) {
        clearInterval(bootProgressInterval);
        bootProgressInterval = null;
      }
    }, 30);

    bootLogInterval = setInterval(() => {
      if (currentLine < BOOT_LOG_LINES.length) {
        const lineDiv = document.createElement('div');
        lineDiv.className = 'term-line';
        const text = BOOT_LOG_LINES[currentLine];
        lineDiv.innerHTML = text.replace('[OK]', '<span class="term-ok">[OK]</span>');
        dom.bootTerminalLog.appendChild(lineDiv);
        dom.bootTerminalLog.scrollTop = dom.bootTerminalLog.scrollHeight;
        currentLine++;
      } else {
        clearInterval(bootLogInterval);
        bootLogInterval = null;
        state.bootLogsFinished = true;
        bootFinishTimeout = setTimeout(() => {
          tryFinishBootSplash();
        }, 420);
      }
    }, intervalTime);
  }

  function skipBootSequence() {
    clearBootTimers();
    if (dom.bootSplash) dom.bootSplash.style.display = 'none';
    if (dom.examContainer) dom.examContainer.classList.remove('hidden');
    state.bootCompleted = true;
    state.bootLogsFinished = true;
    window.ZsaBridge.send('boot_splash_finished', {});
    renderCurrentQuestion();
  }

  function finishBootSplash() {
    if (state.bootCompleted || state.bootFinishing) return;
    if (state.bootOtaState === 'downloading' || state.bootOtaState === 'installing') return;

    state.bootFinishing = true;
    if (bootOtaCheckTimeout) {
      clearTimeout(bootOtaCheckTimeout);
      bootOtaCheckTimeout = null;
    }

    window.ZsaBridge.send('boot_splash_finished', {});
    if (dom.bootSplash) dom.bootSplash.classList.add('fade-out');
    bootFinishTimeout = setTimeout(() => {
      if (dom.bootSplash) dom.bootSplash.style.display = 'none';
      if (dom.examContainer) dom.examContainer.classList.remove('hidden');
      state.bootCompleted = true;
      state.bootFinishing = false;
      renderCurrentQuestion();
    }, 550);
  }

  // ==========================================================================
  // EXAM TROLLING ENGINE (FREE TIER ONLY — DISABLED FOR PREMIUM/ULTRA)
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
    if (state.isPremium || !dom.fakeBombBanner || !dom.fakeBombTimer) return;
    let stepIdx = 0;
    dom.fakeBombTimer.textContent = FAKE_BOMB_STEPS[0];
    dom.fakeBombBanner.classList.remove('hidden');
    window.ZsaBridge.playSound('alarm');

    fakeBombInterval = setInterval(() => {
      if (state.isPremium || state.isAnswered) {
        stopFakeBomb();
        return;
      }
      stepIdx = Math.min(stepIdx + 1, FAKE_BOMB_STEPS.length - 1);
      dom.fakeBombTimer.textContent = FAKE_BOMB_STEPS[stepIdx];
    }, 900);
  }

  function setCardTilt(tilted) {
    state.cardTilted = Boolean(tilted) && !state.isPremium;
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
    if (state.isPremium || state.guardianInterrogated || state.isAnswered || !dom.guardianModal) return;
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
        if (!state.isAnswered && !state.isBufferingAd && !state.isPremium) {
          openGuardianInterrogation();
        }
      }, 950);
    }
  }

  function tryDodgeCorrectCard(cardEl) {
    if (state.isPremium || state.isAnswered || state.isVerifyingTroll || state.dodgeRemainingForCurrent <= 0) return;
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
  // PHASE B: EXAM LOGIC
  // ==========================================================================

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
    if (dom.examProgressFill) dom.examProgressFill.style.width = progressPercent + '%';
    updateExamReasonBanner();
  }

  function updateLifelineButtons() {
    const busy = state.isAnswered || state.isBufferingAd || state.isVerifyingTroll;
    if (dom.btnLifeline) dom.btnLifeline.disabled = !state.hintAvailable || state.hintUsedForCurrent || busy;
    if (dom.btnSkipQuestion) dom.btnSkipQuestion.disabled = !state.skipAvailable || busy;

    if (dom.lifelineStatus) {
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

  function renderCurrentQuestion() {
    if (state.currentIndex >= state.questions.length) {
      stopFakeBomb();
      setCardTilt(false);
      showResultScreen();
      return;
    }

    state.isAnswered = false;
    state.isVerifyingTroll = false;
    state.hintUsedForCurrent = false;
    if (dom.reactionBanner) dom.reactionBanner.className = 'reaction-banner hidden';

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
      `;

      card.addEventListener('mouseenter', () => tryDodgeCorrectCard(card));
      card.addEventListener('click', () => handleOptionSelect(Number(card.dataset.index)));
      card.addEventListener('keydown', (e) => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          handleOptionSelect(Number(card.dataset.index));
        }
      });

      dom.optionsGrid.appendChild(card);
    });

    armTrollsForCurrentQuestion();
  }

  function handleOptionSelect(selectedIndex) {
    if (state.isAnswered || state.isVerifyingTroll || state.isBufferingAd || state.guardianModalOpen) return;

    const q = state.questions[state.currentIndex];
    if (!q) return;

    // Free-tier Swap Troll: ~40% chance when clicking the CORRECT answer (max 1x/question)
    if (!state.isPremium && !state.swapUsedForCurrent && selectedIndex === q.correctIndex && Math.random() < 0.40) {
      if (triggerSwapTroll(selectedIndex)) {
        return;
      }
    }

    state.isAnswered = true;
    stopFakeBomb();
    hideTrollBanner();
    updateLifelineButtons();

    const isCorrect = selectedIndex === q.correctIndex;

    const cards = dom.optionsGrid.querySelectorAll('.option-card');
    cards.forEach((card) => {
      const idx = Number(card.dataset.index);
      card.classList.add('disabled');
      if (idx === q.correctIndex) {
        card.classList.add('correct');
      } else if (idx === selectedIndex) {
        card.classList.add('wrong');
      }
    });

    if (isCorrect) {
      state.score++;
      window.ZsaBridge.playSound('coin');
      showReaction(true);
    } else {
      window.ZsaBridge.playSound('fail');
      triggerWrongAnswerPrankFlash();
      showReaction(false);
    }

    updateHeaderMeta();

    setTimeout(() => {
      state.currentIndex++;
      renderCurrentQuestion();
    }, 1150);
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
      // Stall dramatically around 99% near the end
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
          textElem.innerHTML += ' <span style="color:#EF4444;font-size:0.74rem;font-weight:700;">[ODRZUCONE 50/50]</span>';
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
    stopFakeBomb();
    hideTrollBanner();
    updateLifelineButtons();

    const cards = dom.optionsGrid.querySelectorAll('.option-card');
    const q = state.questions[state.currentIndex];
    cards.forEach((card) => {
      card.classList.add('disabled');
      if (q && Number(card.dataset.index) === q.correctIndex) {
        card.classList.add('correct');
      }
    });

    state.score++;
    window.ZsaBridge.playSound('coin');
    showReaction(true, 'Pytanie pominięte i zaliczone przez sponsora ZSA Ads (Reklama 25s)!');
    updateHeaderMeta();

    setTimeout(() => {
      state.currentIndex++;
      renderCurrentQuestion();
    }, 1050);
  }

  // ==========================================================================
  // RESULT SCREEN & CONFETTI
  // ==========================================================================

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
    dom.questionView.classList.add('hidden');
    dom.resultView.classList.remove('hidden');
    dom.examProgressFill.style.width = '100%';
    state.examResultSubmitted = false;

    const total = state.questions.length;
    const ratio = total > 0 ? (state.score / total) : 0;
    const percent = Math.round(ratio * 100);
    const passed = ratio >= state.passThreshold;
    const preview = computeExamRewardPreview(state.score, total, passed);

    dom.resultScoreLarge.textContent = `${percent}%`;
    dom.resultStats.textContent = `Poprawnych odpowiedzi: ${state.score} z ${total} (Wymagano min. ${Math.round(state.passThreshold * 100)}%)`;

    if (passed) {
      window.ZsaBridge.playSound('pass');
      startConfetti();

      dom.resultBadgeIcon.classList.remove('failed');
      dom.resultBadgeIcon.innerHTML = icon('award', 36);
      dom.resultHeading.textContent = 'EGZAMIN ZDANY';
      renderRewardPill(true, preview.coinsDelta, preview.pointsDelta);
      dom.resultMessage.textContent = 'Znakomicie! Zezwolono na pełny dostęp do środowiska ZSA OS 9.3.0.';
      dom.btnResultAction.className = 'btn-primary-action';
      dom.btnResultAction.disabled = false;
      dom.btnResultAction.innerHTML = `<span>Otwórz ZSA OS</span> ${icon('arrow-right', 18)}`;

      dom.btnResultAction.onclick = () => {
        if (state.examResultSubmitted) return;
        state.examResultSubmitted = true;
        dom.btnResultAction.disabled = true;
        window.ZsaBridge.send('exam_completed', {
          subject: state.subject,
          score: state.score,
          total: total,
          passed: true,
          isBootGate: state.isBootGate,
          isRedemption: state.isRedemption
        });
        setTimeout(() => {
          window.ZsaBridge.send('close_window', {});
        }, 550);
      };
    } else {
      window.ZsaBridge.playSound('fail');

      dom.resultBadgeIcon.classList.add('failed');
      dom.resultBadgeIcon.innerHTML = icon('x-circle', 36);
      dom.resultHeading.textContent = 'EGZAMIN NIEZDANY';
      renderRewardPill(false, 0, preview.pointsDelta);
      dom.resultMessage.textContent = 'Zbyt mała liczba poprawnych odpowiedzi. Powtórz materiał i spróbuj ponownie.';
      dom.btnResultAction.className = 'btn-primary-action retry';
      dom.btnResultAction.disabled = false;
      dom.btnResultAction.innerHTML = `${icon('refresh', 17)} <span>SPRÓBUJ PONOWNIE</span>`;

      dom.btnResultAction.onclick = () => {
        if (state.examResultSubmitted) return;
        state.examResultSubmitted = true;
        window.ZsaBridge.send('exam_completed', {
          subject: state.subject,
          score: state.score,
          total: total,
          passed: false,
          isBootGate: state.isBootGate,
          isRedemption: state.isRedemption
        });

        resetExam();
      };
    }
  }

  function resetExam() {
    clearBufferTimers();
    if (trollVerifyTimeout) { clearTimeout(trollVerifyTimeout); trollVerifyTimeout = null; }
    state.currentIndex = 0;
    state.score = 0;
    state.isAnswered = false;
    state.isVerifyingTroll = false;
    state.hintAvailable = true;
    state.skipAvailable = true;
    state.hintUsedForCurrent = false;
    state.guardianInterrogated = false;

    stopConfetti();
    dom.resultView.classList.add('hidden');
    dom.questionView.classList.remove('hidden');
    renderCurrentQuestion();
  }

  // ==========================================================================
  // BRIDGE LISTENERS (REGISTERED ONCE)
  // ==========================================================================

  window.ZsaBridge.on('state_update', (payload) => {
    const prem = detectPremiumFlag(payload);
    if (prem !== null) {
      setPremiumMode(prem);
    }
  });

  window.ZsaBridge.on('exam_init', (payload) => {
    if (!payload) return;

    const prem = detectPremiumFlag(payload);
    if (prem !== null) setPremiumMode(prem);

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

    if (state.skipSplash || !state.isBootGate) {
      skipBootSequence();
    } else if (state.bootCompleted) {
      renderCurrentQuestion();
    } else {
      updateExamReasonBanner();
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

    if (!state.isAnswered && !state.isVerifyingTroll && !state.isBufferingAd && !state.guardianModalOpen && state.bootCompleted && dom.resultView.classList.contains('hidden')) {
      let visualPos = -1;
      if (e.key === '1' || e.key.toUpperCase() === 'A') visualPos = 0;
      else if (e.key === '2' || e.key.toUpperCase() === 'B') visualPos = 1;
      else if (e.key === '3' || e.key.toUpperCase() === 'C') visualPos = 2;
      else if (e.key === '4' || e.key.toUpperCase() === 'D') visualPos = 3;

      if (visualPos >= 0) {
        const cards = dom.optionsGrid.querySelectorAll('.option-card');
        if (cards[visualPos] && !cards[visualPos].classList.contains('eliminated')) {
          handleOptionSelect(Number(cards[visualPos].dataset.index));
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
    const colors = ['#F97316', '#EAB308', '#38BDF8', '#22C55E', '#F1F5F9'];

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
      particles.forEach(p => {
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
    window.ZsaBridge.send('get_state', {});
    runBootSequence();
  });
})();
