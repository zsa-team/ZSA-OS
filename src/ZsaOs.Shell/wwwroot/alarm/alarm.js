/**
 * ZSA OS 7.0 — POLICE DETENTION INTRO & OFFICIAL LEGAL INDICTMENT (alarm.js)
 * Phase 1: 0–1.9s police siren + mugshot shutter flash + slamming stamp (skippable on click)
 * Phase 2: Archival ivory legal "AKT OSKARŻENIA" with suspect mugshot & RemarksLog sins list
 */
(function () {
  'use strict';

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 16);
    }
    return '';
  }

  function escapeHtml(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  if (typeof window.ZsaBridge === 'undefined') {
    window.ZsaBridge = {
      _handlers: {},
      send(type, payload) {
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

  function formatNowTimestamp() {
    const d = new Date();
    const pad = (n) => String(n).padStart(2, '0');
    return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}`;
  }

  function generateCaseNumber() {
    const num = String(Math.floor(100 + Math.random() * 899));
    return `ZSA/603/2026/${num}`;
  }

  const LEGAL_CHARGES = {
    AI: {
      badge: 'KWALIFIKACJA: AI / LLM',
      article: 'Art. 404 §1 Kodeksu INF.03',
      severity: 'WYKROCZENIE CIĘŻKIE',
      heading: 'Nielegalne przywołanie modelu Sztucznej Inteligencji (LLM)',
      subtext: 'Oskarżony podjął próbę przerzucenia myślenia na zewnętrzny model językowy z rażącym naruszeniem §12 ust. 4 Regulaminu Pracowni AT MANS.'
    },
    GAME: {
      badge: 'KWALIFIKACJA: GRA POZA MARKETEM',
      article: 'Art. 603 §2 Dekretu Mister E.',
      severity: 'NARUSZENIE RYGORU',
      heading: 'Uruchomienie nieautoryzowanej gry poza ZSA Market',
      subtext: 'Wykryto proces rozrywkowy nieposiadający pieczęci Rady Pedagogicznej ZSA OS 7.0. Legalna rozrywka wyłącznie w Centrum Gier ZSA.'
    },
    GAME_SITE: {
      badge: 'KWALIFIKACJA: SERWIS Z GRAMI',
      article: 'Art. 403 §3 Rozporządzenia ZSA Guardian',
      severity: 'SABOTAŻ PRZEGLĄDARKI',
      heading: 'Otwarcie niedozwolonego serwisu z grami przeglądarkowymi',
      subtext: 'ZSA Guardian 7.0 natychmiast zneutralizował podejrzaną kartę w przeglądarce. Tłumaczenie „to test silnika WebGL” zostało odrzucone.'
    }
  };

  const SATIRICAL_FIRST_OFFENSE_SINS = [
    {
      time: 'OKOLICZNOŚĆ',
      title: 'Dodatkowo: podejrzany brak entuzjazmu przed kartkówką z SQL',
      delta: 'NOTATKA'
    },
    {
      time: 'OKOLICZNOŚĆ',
      title: 'Dodatkowo: nieautoryzowane westchnięcie na widok błędu kompilacji',
      delta: 'UWAGA'
    }
  ];

  const state = {
    violationType: 'AI',
    targetName: 'ChatGPT (chatgpt.com)',
    penaltyPoints: 50,
    strikes: 1,
    maxStrikes: 3,
    userName: 'Uczeń AT MANS',
    className: '',
    caseNumber: generateCaseNumber(),
    timestamp: formatNowTimestamp(),
    recentSins: [],
    redemptionQuest: {
      adsWatched: 0,
      adsRequired: 3,
      newsViewed: 0,
      newsRequired: 3,
      examPassed: false
    }
  };

  const dom = {
    introOverlay: document.getElementById('detention-intro'),
    cameraFlashLayer: document.getElementById('camera-flash-layer'),
    detentionStamp: document.getElementById('detention-stamp'),
    introCaseCode: document.getElementById('intro-case-code'),
    introProgressFill: document.getElementById('intro-progress-fill'),
    introStatusLine: document.getElementById('intro-status-line'),
    detentionFrame: document.getElementById('detention-frame'),

    caseNumber: document.getElementById('case-number'),
    caseTimestamp: document.getElementById('case-timestamp'),
    classificationBadge: document.getElementById('classification-badge'),
    mugshotPlacardId: document.getElementById('mugshot-placard-id'),
    suspectName: document.getElementById('suspect-name'),
    suspectClass: document.getElementById('suspect-class'),
    targetName: document.getElementById('target-name'),

    chargeArticle: document.getElementById('charge-article'),
    chargeSeverity: document.getElementById('charge-severity'),
    violationHeading: document.getElementById('violation-heading'),
    violationSubtext: document.getElementById('violation-subtext'),

    sinsCountBadge: document.getElementById('sins-count-badge'),
    sinsList: document.getElementById('sins-list'),

    penaltyVal: document.getElementById('penalty-val'),
    strikesCounter: document.getElementById('strikes-counter'),
    strikesBars: document.getElementById('strikes-bars'),
    strikesWarningNote: document.getElementById('strikes-warning-note'),

    questStatusBadge: document.getElementById('quest-status-badge'),
    questAdsVal: document.getElementById('quest-ads-val'),
    questAdsFill: document.getElementById('quest-ads-fill'),
    questNewsVal: document.getElementById('quest-news-val'),
    questNewsFill: document.getElementById('quest-news-fill'),
    questExamVal: document.getElementById('quest-exam-val'),
    questExamFill: document.getElementById('quest-exam-fill'),

    btnOpenQuest: document.getElementById('btn-open-quest'),
    btnOpenGames: document.getElementById('btn-open-games'),
    btnOpenMarket: document.getElementById('btn-open-market'),
    btnAlarmDismiss: document.getElementById('btn-alarm-dismiss')
  };

  // ==================== PHASE 1: POLICE DETENTION INTRO ====================
  let introFinished = false;
  let introTimers = [];
  let introProgressInterval = null;

  function clearIntroTimers() {
    introTimers.forEach((id) => clearTimeout(id));
    introTimers = [];
    if (introProgressInterval) {
      clearInterval(introProgressInterval);
      introProgressInterval = null;
    }
  }

  function revealIndictmentSheet(immediate) {
    if (introFinished) return;
    introFinished = true;
    clearIntroTimers();

    if (dom.detentionFrame) {
      dom.detentionFrame.classList.remove('hidden');
    }

    if (dom.introOverlay) {
      if (immediate) {
        dom.introOverlay.classList.add('hidden');
      } else {
        dom.introOverlay.classList.add('fade-out');
        setTimeout(() => {
          if (dom.introOverlay) dom.introOverlay.classList.add('hidden');
        }, 360);
      }
    }
  }

  function startDetentionIntro() {
    introFinished = false;
    clearIntroTimers();

    if (dom.introOverlay) {
      dom.introOverlay.classList.remove('hidden', 'fade-out');
    }
    if (dom.detentionFrame) {
      dom.detentionFrame.classList.add('hidden');
    }
    if (dom.detentionStamp) {
      dom.detentionStamp.classList.remove('slammed');
    }
    if (dom.cameraFlashLayer) {
      dom.cameraFlashLayer.classList.remove('flash');
    }
    if (dom.introProgressFill) {
      dom.introProgressFill.style.width = '0%';
    }

    window.ZsaBridge.playSound('alarm');

    const totalMs = 1900;
    const startTs = Date.now();
    introProgressInterval = setInterval(() => {
      const pct = Math.min(100, Math.round(((Date.now() - startTs) / totalMs) * 100));
      if (dom.introProgressFill) dom.introProgressFill.style.width = `${pct}%`;
      if (pct >= 100 && introProgressInterval) {
        clearInterval(introProgressInterval);
        introProgressInterval = null;
      }
    }, 35);

    // 550ms: Camera Shutter Mugshot Flash
    introTimers.push(setTimeout(() => {
      if (dom.cameraFlashLayer) {
        dom.cameraFlashLayer.classList.remove('flash');
        void dom.cameraFlashLayer.offsetWidth;
        dom.cameraFlashLayer.classList.add('flash');
      }
      if (dom.introStatusLine) {
        dom.introStatusLine.innerHTML = `${icon('camera', 16)} <span>ZDJĘCIE ZATRZYMANEGO ZAPISANE W KARTOTECE ZSA</span>`;
      }
    }, 550));

    // 950ms: Slamming Red-Bordered Detention Stamp
    introTimers.push(setTimeout(() => {
      if (dom.detentionStamp) {
        dom.detentionStamp.classList.add('slammed');
      }
      window.ZsaBridge.playSound('stamp');
    }, 950));

    // 1900ms: Reveal Archival Legal Indictment Sheet
    introTimers.push(setTimeout(() => {
      revealIndictmentSheet(false);
    }, totalMs));
  }

  // ==================== PHASE 2: RENDER LEGAL INDICTMENT ====================
  function formatSinTime(rawTs) {
    if (!rawTs) return 'DZIENNIK';
    const str = String(rawTs);
    if (str.length <= 16 && !str.includes('T')) return str;
    const dt = new Date(str);
    if (isNaN(dt.getTime())) return str.slice(0, 16);
    const pad = (n) => String(n).padStart(2, '0');
    return `${pad(dt.getDate())}.${pad(dt.getMonth() + 1)} ${pad(dt.getHours())}:${pad(dt.getMinutes())}`;
  }

  function renderSinsList() {
    if (!dom.sinsList) return;
    const sins = Array.isArray(state.recentSins) ? state.recentSins.filter(Boolean) : [];
    const items = [];

    sins.slice(0, 5).forEach((s) => {
      const title = s.title || s.Title || s.description || s.Description || 'Wpis dyscyplinarny ZSA Guardian';
      const ts = formatSinTime(s.timestamp || s.Timestamp || s.date || s.Date);
      const deltaNum = typeof s.deltaPoints === 'number'
        ? s.deltaPoints
        : (typeof s.DeltaPoints === 'number' ? s.DeltaPoints : null);
      const deltaStr = deltaNum !== null
        ? (deltaNum > 0 ? `+${deltaNum} PKT` : `${deltaNum} PKT`)
        : String(s.type || s.Type || 'AKTA').toUpperCase();
      items.push({ time: ts, title, delta: deltaStr, satirical: false });
    });

    if (items.length === 0) {
      SATIRICAL_FIRST_OFFENSE_SINS.forEach((fallback) => {
        items.push({
          time: fallback.time,
          title: fallback.title,
          delta: fallback.delta,
          satirical: true
        });
      });
    }

    if (dom.sinsCountBadge) {
      dom.sinsCountBadge.textContent = sins.length > 0
        ? `${sins.length} ${sins.length === 1 ? 'wpis w aktach' : 'wpisy w aktach'}`
        : 'Pierwsze zatrzymanie';
    }

    dom.sinsList.innerHTML = items.map((item) => `
      <li class="sin-item ${item.satirical ? 'satirical' : ''}">
        <span class="sin-time">${escapeHtml(item.time)}</span>
        <span class="sin-text">${escapeHtml(item.title)}</span>
        <span class="sin-delta">${escapeHtml(item.delta)}</span>
      </li>
    `).join('');
  }

  function renderAlarmView() {
    const vType = String(state.violationType || 'AI').toUpperCase();
    const charge = LEGAL_CHARGES[vType] || LEGAL_CHARGES.AI;

    if (dom.caseNumber) dom.caseNumber.textContent = state.caseNumber;
    if (dom.introCaseCode) dom.introCaseCode.textContent = `SYGN. ${state.caseNumber}`;
    if (dom.caseTimestamp) dom.caseTimestamp.textContent = state.timestamp;
    if (dom.classificationBadge) dom.classificationBadge.textContent = charge.badge;

    const shortCase = state.caseNumber.split('/').pop() || '603';
    if (dom.mugshotPlacardId) dom.mugshotPlacardId.textContent = `AKT #${shortCase}`;

    if (dom.suspectName) dom.suspectName.textContent = state.userName || 'Uczeń AT MANS';
    if (dom.suspectClass) dom.suspectClass.textContent = state.className || 'Klasa nieprzypisana';
    if (dom.targetName) {
      const fallbackTarget = vType === 'GAME'
        ? 'NieznanaGra.exe'
        : (vType === 'GAME_SITE' ? 'Poki.com' : 'ChatGPT (chatgpt.com)');
      dom.targetName.textContent = state.targetName || fallbackTarget;
    }

    if (dom.chargeArticle) dom.chargeArticle.textContent = charge.article;
    if (dom.chargeSeverity) dom.chargeSeverity.textContent = charge.severity;
    if (dom.violationHeading) dom.violationHeading.textContent = charge.heading;
    if (dom.violationSubtext) dom.violationSubtext.textContent = charge.subtext;

    renderSinsList();

    const penalty = state.penaltyPoints > 0 ? state.penaltyPoints : 50;
    if (dom.penaltyVal) dom.penaltyVal.textContent = `-${penalty} PKT`;

    const strikes = Math.max(0, state.strikes);
    const maxStrikes = Math.max(1, state.maxStrikes);
    if (dom.strikesCounter) dom.strikesCounter.textContent = `${strikes} / ${maxStrikes} Ostrzeżenia`;

    if (dom.strikesBars) {
      dom.strikesBars.innerHTML = '';
      for (let i = 1; i <= maxStrikes; i++) {
        const bar = document.createElement('div');
        bar.className = 'strike-bar';
        if (i <= strikes) {
          bar.classList.add('active');
          if (strikes >= maxStrikes) bar.classList.add('danger');
        }
        dom.strikesBars.appendChild(bar);
      }
    }

    const remaining = maxStrikes - strikes;
    if (dom.strikesWarningNote) {
      if (remaining <= 0) {
        dom.strikesWarningNote.innerHTML = `${icon('alert', 14)} <span><strong>PRZEKROCZONO LIMIT!</strong> Wymagane podpisanie Kontraktu ZSA.</span>`;
        dom.strikesWarningNote.style.color = '#B91C1C';
      } else if (remaining === 1) {
        dom.strikesWarningNote.innerHTML = `${icon('alert', 14)} <span><strong>UWAGA: Jeszcze 1 naruszenie</strong> i wymagany będzie Kontrakt ZSA.</span>`;
        dom.strikesWarningNote.style.color = '#92400E';
      } else {
        dom.strikesWarningNote.innerHTML = `${icon('alert', 14)} <span>Pozostało ${remaining} ostrzeżeń do podpisania Kontraktu ZSA.</span>`;
        dom.strikesWarningNote.style.color = '#92400E';
      }
    }

    const rq = state.redemptionQuest || {};
    const adsWatched = rq.adsWatched || 0;
    const adsRequired = rq.adsRequired || 3;
    const adsPercent = Math.min(100, Math.floor((adsWatched / adsRequired) * 100));
    if (dom.questAdsVal) dom.questAdsVal.textContent = `${adsWatched} / ${adsRequired}`;
    if (dom.questAdsFill) dom.questAdsFill.style.width = `${adsPercent}%`;

    const newsViewed = rq.newsViewed || 0;
    const newsRequired = rq.newsRequired || 3;
    const newsPercent = Math.min(100, Math.floor((newsViewed / newsRequired) * 100));
    if (dom.questNewsVal) dom.questNewsVal.textContent = `${newsViewed} / ${newsRequired}`;
    if (dom.questNewsFill) dom.questNewsFill.style.width = `${newsPercent}%`;

    const examPassed = Boolean(rq.examPassed);
    if (dom.questExamVal && dom.questExamFill) {
      if (examPassed) {
        dom.questExamVal.textContent = 'Zdany';
        dom.questExamVal.className = 'exam-status passed';
        dom.questExamFill.className = 'vq-fill exam passed';
        dom.questExamFill.style.width = '100%';
      } else {
        dom.questExamVal.textContent = 'Niezdany';
        dom.questExamVal.className = 'exam-status';
        dom.questExamFill.className = 'vq-fill exam';
        dom.questExamFill.style.width = '18%';
      }
    }

    if (dom.questStatusBadge) {
      if (adsWatched >= adsRequired && newsViewed >= newsRequired && examPassed) {
        dom.questStatusBadge.textContent = 'Ukończony';
        dom.questStatusBadge.style.background = 'rgba(21, 128, 61, 0.14)';
        dom.questStatusBadge.style.color = '#15803D';
        dom.questStatusBadge.style.borderColor = 'rgba(21, 128, 61, 0.35)';
      } else {
        dom.questStatusBadge.textContent = 'W toku';
        dom.questStatusBadge.style.background = 'rgba(180, 83, 9, 0.14)';
        dom.questStatusBadge.style.color = '#92400E';
        dom.questStatusBadge.style.borderColor = 'rgba(180, 83, 9, 0.35)';
      }
    }
  }

  window.ZsaBridge.on('alarm_init', (payload) => {
    if (!payload) return;
    if (payload.violationType) state.violationType = payload.violationType;
    if (payload.targetName) state.targetName = payload.targetName;
    if (typeof payload.penaltyPoints === 'number') state.penaltyPoints = Math.abs(payload.penaltyPoints);
    if (typeof payload.strikes === 'number') state.strikes = payload.strikes;
    if (typeof payload.maxStrikes === 'number') state.maxStrikes = payload.maxStrikes;
    if (payload.redemptionQuest) state.redemptionQuest = payload.redemptionQuest;

    if (payload.userName) state.userName = payload.userName;
    if (typeof payload.className === 'string') state.className = payload.className;
    if (payload.caseNumber) state.caseNumber = payload.caseNumber;
    if (payload.timestamp) state.timestamp = payload.timestamp;
    if (Array.isArray(payload.recentSins)) state.recentSins = payload.recentSins;

    renderAlarmView();
  });

  function initActions() {
    if (dom.introOverlay) {
      dom.introOverlay.addEventListener('click', () => revealIndictmentSheet(true));
    }

    if (dom.btnOpenQuest) {
      dom.btnOpenQuest.addEventListener('click', () => {
        window.ZsaBridge.send('open_app', { app: 'quest' });
        window.ZsaBridge.send('close_window', {});
      });
    }

    if (dom.btnOpenGames) {
      dom.btnOpenGames.addEventListener('click', () => {
        window.ZsaBridge.send('open_app', { app: 'games' });
        window.ZsaBridge.send('close_window', {});
      });
    }

    if (dom.btnOpenMarket) {
      dom.btnOpenMarket.addEventListener('click', () => {
        window.ZsaBridge.send('open_app', { app: 'market' });
        window.ZsaBridge.send('close_window', {});
      });
    }

    if (dom.btnAlarmDismiss) {
      dom.btnAlarmDismiss.addEventListener('click', () => {
        window.ZsaBridge.send('alarm_dismiss', {});
        window.ZsaBridge.send('close_window', {});
      });
    }
  }

  document.addEventListener('DOMContentLoaded', () => {
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
    renderAlarmView();
    initActions();
    startDetentionIntro();
  });
})();
