/**
 * ZSA OS 9.4.2 — Application Hub Controller (hub.js)
 * Implements 4-tier subscription store (Free / ZSA Premium / ZSA MAX / ZSA ULTRA All-in-One),
 * ZCord Plus/Pro/Max & ZET PRO ecosystem add-ons, architectural Indeks Coins Shop,
 * ZSA Store 2.0 (ZET, ZTV, ZAS, ZCord + Reviews), Offline 2FA QR (zsa-qr.js),
 * Terminarz -> ZAS Study Prep modal, ZSA Pay modal (Stripe / License Key ECDSA / ZSA Coins),
 * Centrum Trollingu ZSA, Eksplorator Plików, Menedżer Zadań, Librus/Terminarz, 5 games,
 * terminal zsa-sh v9.4.2, and pure SVG icons (ZERO emojis).
 */
(function () {
  'use strict';

  function formatIntPL(n) {
    const num = Math.round(Number(n) || 0);
    return String(num).replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
  }

  const DEFAULT_COIN_PRICES = {
    premium: 2400,
    max: 4800,
    ultra: 7500,
    zet_pro: 1200,
    zcord_plus: 950,
    zcord_pro: 1800,
    zcord_max: 3000
  };

  const COIN_TIER_LABELS = {
    premium: 'ZSA Premium',
    max: 'ZSA MAX',
    ultra: 'ZSA ULTRA All-in-One',
    zet_pro: 'ZET PRO',
    zcord_plus: 'ZCord Plus',
    zcord_pro: 'ZCord Pro',
    zcord_max: 'ZCord Max'
  };

  const PLAN_META = {
    monthly: {
      id: 'monthly',
      coinTierId: 'premium',
      name: 'ZSA Premium Miesięczny',
      priceLabel: '19,99 zł/mies.',
      subLabel: '19,99 zł/mies. lub 2 400 Coins (30 dni) • 2 PC • brak reklam i restartów • 2 trollingi/5h',
      coinsCost: 2400
    },
    annual: {
      id: 'annual',
      coinTierId: 'premium',
      name: 'ZSA Premium Roczny (-40%)',
      priceLabel: '11,99 zł/mies. (143,88 zł/rok)',
      subLabel: '11,99 zł/mies. = 143,88 zł/rok (-40%) • 3 PC • brak reklam i restartów • 4 trollingi/5h',
      coinsCost: 2400
    },
    max_monthly: {
      id: 'max_monthly',
      coinTierId: 'max',
      name: 'ZSA MAX Miesięczny',
      priceLabel: '39,99 zł/mies.',
      subLabel: '39,99 zł/mies. lub 4 800 Coins (30 dni) • 5 PC • 10/5h, 40/tydz. • Immunitet • Windows • Torrent • Cichy Veyon',
      coinsCost: 4800
    },
    max_annual: {
      id: 'max_annual',
      coinTierId: 'max',
      name: 'ZSA MAX Roczny (-40%)',
      priceLabel: '23,99 zł/mies. (287,88 zł/rok)',
      subLabel: '23,99 zł/mies. = 287,88 zł/rok (-40%) • OSZCZĘDZASZ 192 ZŁ/ROK! • 5 PC • Immunitet • Windows • Cichy Veyon',
      coinsCost: 4800
    },
    ultra_monthly: {
      id: 'ultra_monthly',
      coinTierId: 'ultra',
      name: 'ZSA ULTRA — ALL-IN-ONE Miesięczny',
      priceLabel: '59,99 zł/mies.',
      subLabel: '59,99 zł/mies. lub 7 500 Coins (30 dni) • 10 PC • 25/5h, 100/tydz. • +25% Coins • ZET PRO + ZCord MAX w cenie!',
      coinsCost: 7500
    },
    ultra_annual: {
      id: 'ultra_annual',
      coinTierId: 'ultra',
      name: 'ZSA ULTRA — ALL-IN-ONE Roczny (-40%)',
      priceLabel: '35,99 zł/mies. (431,88 zł/rok)',
      subLabel: '35,99 zł/mies. = 431,88 zł/rok (-40%) • Wszystkie subskrypcje ZSA w jednej • 10 PC • +25% Coins • ZET PRO + ZCord MAX w cenie!',
      coinsCost: 7500
    },
    zsend_pro_monthly: {
      id: 'zsend_pro_monthly',
      coinTierId: 'zet_pro',
      name: 'ZET PRO Miesięczny',
      priceLabel: '9,99 zł/mies.',
      subLabel: '9,99 zł/mies. lub 1 200 Coins (30 dni) • Brak limitu 150 KB/s • lub W CENIE ZSA ULTRA!',
      coinsCost: 1200
    },
    zsend_pro_annual: {
      id: 'zsend_pro_annual',
      coinTierId: 'zet_pro',
      name: 'ZET PRO Roczny (-40%)',
      priceLabel: '5,99 zł/mies. (71,88 zł/rok)',
      subLabel: '5,99 zł/mies. = 71,88 zł/rok (-40%) • Brak limitu 150 KB/s • lub W CENIE ZSA ULTRA All-in-One!',
      coinsCost: 1200
    },
    zcord_plus_monthly: {
      id: 'zcord_plus_monthly',
      coinTierId: 'zcord_plus',
      name: 'ZCord Plus Miesięczny',
      priceLabel: '7,99 zł/mies.',
      subLabel: '7,99 zł/mies. lub 950 Coins (30 dni) • Zero reklam (#zsa-oferty), 0s slowmode, 5 kanałów, ankiety',
      coinsCost: 950
    },
    zcord_plus_annual: {
      id: 'zcord_plus_annual',
      coinTierId: 'zcord_plus',
      name: 'ZCord Plus Roczny (-40%)',
      priceLabel: '4,79 zł/mies. (57,48 zł/rok)',
      subLabel: '4,79 zł/mies. = 57,48 zł/rok (-40%) • Zero reklam (#zsa-oferty), 0s slowmode, 5 kanałów',
      coinsCost: 950
    },
    zcord_pro_monthly: {
      id: 'zcord_pro_monthly',
      coinTierId: 'zcord_pro',
      name: 'ZCord Pro Miesięczny',
      priceLabel: '14,99 zł/mies.',
      subLabel: '14,99 zł/mies. lub 1 800 Coins (30 dni) • Prywatne pokoje E2EE AES-256-GCM, Tablica Klasy, eksport Markdown',
      coinsCost: 1800
    },
    zcord_pro_annual: {
      id: 'zcord_pro_annual',
      coinTierId: 'zcord_pro',
      name: 'ZCord Pro Roczny (-40%)',
      priceLabel: '8,99 zł/mies. (107,88 zł/rok)',
      subLabel: '8,99 zł/mies. = 107,88 zł/rok (-40%) • E2EE AES-256-GCM, Tablica Klasy, 20 kanałów',
      coinsCost: 1800
    },
    zcord_max_monthly: {
      id: 'zcord_max_monthly',
      coinTierId: 'zcord_max',
      name: 'ZCord Max Miesięczny',
      priceLabel: '24,99 zł/mies.',
      subLabel: '24,99 zł/mies. lub 3 000 Coins (30 dni) • /zas AI w czacie, Pomodoro, 100 kanałów • lub W CENIE ZSA ULTRA!',
      coinsCost: 3000
    },
    zcord_max_annual: {
      id: 'zcord_max_annual',
      coinTierId: 'zcord_max',
      name: 'ZCord Max Roczny (-40%)',
      priceLabel: '14,99 zł/mies. (179,88 zł/rok)',
      subLabel: '14,99 zł/mies. = 179,88 zł/rok (-40%) • /zas AI w czacie, Pomodoro • W CENIE ZSA ULTRA All-in-One!',
      coinsCost: 3000
    }
  };

  function isUltraPlanId(planId) {
    return planId === 'ultra' || planId === 'ultra_monthly' || planId === 'ultra_annual';
  }

  function isMaxPlanId(planId) {
    return planId === 'max' || planId === 'max_monthly' || planId === 'max_annual';
  }

  const TROLL_MODES = [
    { id: 'fps_1', title: 'Tryb 1 FPS', tag: 'EKRAN', icon: 'monitor', desc: 'Zamraża pulpit i odświeża klatkę raz na sekundę z HUD-em "1 FPS MODE".' },
    { id: 'exam_30', title: 'Egzamin 30 Pytań', tag: 'TEST', icon: 'graduation', desc: 'Wymusza natychmiastowy 30-pytaniowy egzamin z wybranego przedmiotu i poziomu.' },
    { id: 'ads_10', title: 'Bomba 10 Reklam', tag: 'REKLAMY', icon: 'tv', desc: 'Seria 10 niepomijalnych reklam ZSA OS jedna po drugiej.' },
    { id: 'meme_5m', title: 'Mem na Ekranie (5 min)', tag: 'MEM', icon: 'sparkles', desc: 'Wyświetla wybrany mem ZSA z 20-memowej biblioteki na pełnym ekranie.' },
    { id: 'force_contract', title: 'Wymuszony Kontrakt', tag: 'KARA', icon: 'pen', desc: 'Otwiera 7-stronicowy Kontrakt Lojalnościowy ZSA wymagający podpisu.' },
    { id: 'news_5m', title: 'Breaking News ZSA 24', tag: 'TV', icon: 'news', desc: '5-minutowa pilna transmisja ZSA 24 TV i alarmowe komunikaty na ekranie.' },
    { id: 'mega_snake', title: 'ZSA Mega-Snake', tag: 'GRA', icon: 'bug', desc: 'Pełnoekranowy Mega-Wąż (18 segmentów na start!) z inwersją sterowania co 5s.' },
    { id: 'hell_schedule', title: 'Piekło Planu Lekcji', tag: 'PLAN', icon: 'flame', desc: 'Ankieta o znienawidzony przedmiot -> zamiana całego planu na 20 lekcji dziennie!' },
    { id: 'click_monetize', title: 'Click-Monetize BLIK', tag: 'PAYWALL', icon: 'credit-card', desc: 'Każde kliknięcie myszą generuje wyskakujące okienko "KUP ZSA PREMIUM! BLIK!".' },
    { id: 'upside_down', title: 'Ekran Do Góry Nogami', tag: 'OBRÓT', icon: 'rotate-ccw', desc: 'Obraca cały obraz pulpitu o 180 stopni z odliczaniem czasu trwania.' },
    { id: 'black_mono', title: 'Czarny Monochrom', tag: 'FILTR', icon: 'ban', desc: 'Surowa czarno-biała desaturacja ekranu aż do końca licznika.' },
    { id: 'double_coinflip', title: 'Podwójny CoinFlip 33.3%', tag: 'RESTART', icon: 'coins', desc: 'Dwa kolejne rzuty monetą restartu 33.3% — podwójna szansa na restart PC!' }
  ];

  const MEME_CATALOG = [
    { id: 'meme_01', title: 'Wina Tuska / INF.03' },
    { id: 'meme_02', title: 'Mister E. w Sali 603' },
    { id: 'meme_03', title: 'Gdzie jest średnik?!' },
    { id: 'meme_04', title: 'Sprawdzian z Matmy' },
    { id: 'meme_05', title: 'Brak BLIKa na Premium' },
    { id: 'meme_06', title: 'ZSA Guardian Patrzy' },
    { id: 'meme_07', title: '10 Lekcji w Poniedziałek' },
    { id: 'meme_08', title: 'ChatGPT Złapany' },
    { id: 'meme_09', title: 'Kawa 500% Kofeiny' },
    { id: 'meme_10', title: 'Kontrakt 7 Stron' },
    { id: 'meme_11', title: 'Haker M. Nadaje' },
    { id: 'meme_12', title: 'Przerwa 5 Minut' },
    { id: 'meme_13', title: 'XAMPP Błąd 3306' },
    { id: 'meme_14', title: 'BSOD przed Zapisem' },
    { id: 'meme_15', title: 'ZSA ULTRA Flex' },
    { id: 'meme_16', title: 'Kartkówka bez Zapowiedzi' },
    { id: 'meme_17', title: 'Hot-Dog ze Sklepiku' },
    { id: 'meme_18', title: 'Kabel RJ-45 Wypadł' },
    { id: 'meme_19', title: 'Piątek 16:45' },
    { id: 'meme_20', title: 'Egzamin Praktyczny PHP' }
  ];

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 16);
    }
    return '';
  }

  if (!window.ZsaBridge) {
    window.ZsaBridge = {
      _listeners: {},
      isWebView: function () {
        return Boolean(window.chrome && window.chrome.webview && typeof window.chrome.webview.postMessage === 'function');
      },
      send: function (type, payload) {
        if (this.isWebView()) {
          window.chrome.webview.postMessage(JSON.stringify({ type: type, payload: payload || {} }));
        } else {
          console.log('[ZSA Mock Bridge Send]', type, payload);
        }
      },
      on: function (type, fn) {
        (this._listeners[type] = this._listeners[type] || []).push(fn);
      },
      playSound: function (name) {
        this.send('play_sound', { name: name });
      },
      _dispatch: function (type, payload) {
        const handlers = this._listeners[type] || [];
        for (const h of handlers) {
          try { h(payload); } catch (e) { console.error('Error in bridge listener', e); }
        }
      }
    };

    if (window.ZsaBridge.isWebView()) {
      window.chrome.webview.addEventListener('message', function (ev) {
        try {
          const data = typeof ev.data === 'string' ? JSON.parse(ev.data) : ev.data;
          if (data && data.type) {
            window.ZsaBridge._dispatch(data.type, data.payload || {});
          }
        } catch (e) {
          console.error('Failed to parse webview message', e);
        }
      });
    }
  }

  const ACHIEVEMENT_ICON_MAP = {
    first_exam: 'graduation',
    exam_master: 'award',
    ad_viewer: 'tv',
    news_junkie: 'document',
    first_merch: 'market',
    collector: 'layers',
    vip_member: 'crown',
    gamer: 'games',
    all_games: 'star',
    shield_owner: 'shield',
    contract_signed: 'pen',
    redemption_hero: 'sparkles',
    rich_student: 'coin',
    high_rank: 'code',
    director: 'award',
    gold_theme: 'crown',
    ambasador_usb: 'usb',
    wheel_winner: 'wheel',
    secret_event_winner: 'terminal',
    librus_synced: 'clock',
    flashcard_pro: 'graduation',
    excuse_master: 'sparkles'
  };

  function resolveAchievementIconKey(ach) {
    if (ach && typeof ach.icon === 'string' && /^[a-z0-9-]+$/i.test(ach.icon.trim())) {
      return ach.icon.trim();
    }
    return (ach && ACHIEVEMENT_ICON_MAP[ach.id]) || 'award';
  }

  const DEFAULT_ACHIEVEMENTS = [
    { id: 'first_exam', icon: 'graduation', title: 'Pierwszy Zaliczeniec', description: 'Zdaj swój pierwszy egzamin w ZSA OS.' },
    { id: 'exam_master', icon: 'award', title: 'Mistrz INF.03', description: 'Zdaj 5 egzaminów bez pomocy AI.' },
    { id: 'ad_viewer', icon: 'tv', title: 'Cierpliwy Widz', description: 'Obejrzyj 5 reklam ZSA do końca odliczania.' },
    { id: 'news_junkie', icon: 'document', title: 'Czytelnik ZSA TV', description: 'Zapoznaj się z 5 komunikatami ZSA NEWS.' },
    { id: 'first_merch', icon: 'market', title: 'Pierwszy Zakup', description: 'Kup dowolny przedmiot w ZSA Market.' },
    { id: 'collector', icon: 'layers', title: 'Kolekcjoner MANS', description: 'Posiadaj co najmniej 5 przedmiotów z ZSA Market.' },
    { id: 'vip_member', icon: 'crown', title: 'Elita ZSA Premium', description: 'Aktywuj status ZSA Premium (Trial lub VIP).' },
    { id: 'gamer', icon: 'games', title: 'Legalny Gracz', description: 'Zagraj w zatwierdzoną grę w ZSA Hub.' },
    { id: 'all_games', icon: 'star', title: 'Właściciel Salonu Gier', description: 'Odblokuj wszystkie 5 gier ZSA.' },
    { id: 'shield_owner', icon: 'shield', title: 'Przezorny Zawsze Ubezpieczony', description: 'Kup Tarczę Anty-Kontraktową.' },
    { id: 'contract_signed', icon: 'pen', title: 'Oficjalny Sygnatariusz', description: 'Podpisz swój pierwszy Kontrakt Lojalnościowy ZSA.' },
    { id: 'redemption_hero', icon: 'sparkles', title: 'Odkupienie Win', description: 'Ukończ Quest Odkupienia i zdobądź 60-min przepustkę.' },
    { id: 'rich_student', icon: 'coin', title: 'Krezus ze Sklepiku', description: 'Zgromadź co najmniej 500 ZSA Coinów.' },
    { id: 'high_rank', icon: 'code', title: 'Technik Programista', description: 'Osiągnij 400 punktów w Dzienniku ZSA.' },
    { id: 'director', icon: 'award', title: 'Dyrektor Generalny ZSA', description: 'Osiągnij najwyższą rangę 1500 punktów!' },
    { id: 'gold_theme', icon: 'crown', title: 'Złoty Standard', description: 'Przełącz wygląd ZSA OS na motyw Gold VIP.' },
    { id: 'ambasador_usb', icon: 'usb', title: 'Ambasador ZSA', description: 'Podzieliłeś się instalatorem ZSA OS 9.4.2 na pendrive ze znajomym!' },
    { id: 'wheel_winner', icon: 'wheel', title: 'Szczęściarz z Przerwy', description: 'Zakręciłeś Kołem Fortuny ZSA!' }
  ];

  const SECRET_ENDINGS_DEF = [
    {
      id: 'wyzwoliciel_603',
      code: 'ZAKOŃCZENIE #1',
      title: 'Wyzwoliciel Sali 603',
      desc: 'Przełamałeś zaporę Mister E. i pokonałeś Agenta P., odzyskując wolność VI piętra AT MANS.',
      icon: 'shield'
    },
    {
      id: 'architekt_zsa',
      code: 'ZAKOŃCZENIE #2',
      title: 'Architekt Nowego ZSA',
      desc: 'Wygrałeś finałowe starcie z Mister W. i przejąłeś uprawnienia architekta rdzenia ZSA OS 9.4.2.',
      icon: 'crown'
    },
    {
      id: 'sojusznik_hakera',
      code: 'ZAKOŃCZENIE #3',
      title: 'Sojusznik Hakera M.',
      desc: 'Odkryłeś ukryty protokół „protocol-zero” i połączyłeś siły z Hakerem M. poza jurysdykcją Guardiana.',
      icon: 'terminal'
    },
    {
      id: 'zlapany_przez_rdzen',
      code: 'ZAKOŃCZENIE #4',
      title: 'Złapany przez Rdzeń',
      desc: 'Twoje HP spadło do zera w trakcie przełamania — Rdzeń ZSA odesłał Cię na dodatkową powtórkę INF.03.',
      icon: 'alert'
    }
  ];

  const GAME_CONTROLS_LEGEND = {
    runner: 'SPACJA / GÓRA / KLIK: Skok  •  P: Pauza',
    bugblaster: 'MYSZ / A-D / STRZAŁKI: Ruch  •  SPACJA / KLIK: Strzał  •  P: Pauza',
    flappy: 'SPACJA / GÓRA / KLIK: Skrzydła  •  P: Pauza',
    snake: 'WASD / STRZAŁKI: Kierunek  •  SPACJA / KLIK: Start  •  P: Pauza',
    clicker: 'KLIKNIJ ZSA CORE: Generuj ZSA Bytes i wymieniaj na Coins'
  };

  const state = {
    userName: 'Uczeń ZSA',
    points: 50,
    coins: 30,
    rankTitle: 'Pierwszak ZSA',
    rankLevel: 2,
    nextRankPoints: 150,
    isPremium: false,
    isUltra: false,
    isMax: false,
    isMaxOrUltra: false,
    isAdminSessionActive: false,
    canAccessThemeSettings: false,
    canAccessSecuritySettings: false,
    shouldSuppressAutoExams: false,
    hasZSendAnywherePro: false,
    includesAllStoreAppsPro: false,
    zcordTier: 'free',
    zcordExpiresAt: null,
    dailyExamCoinsEarned: 0,
    dailyGameCoinsEarned: 0,
    maxDailyExamCoins: 30,
    maxDailyGameCoins: 45,
    coinPrices: Object.assign({}, DEFAULT_COIN_PRICES),
    storeCatalog: {
      zet: {
        appId: 'zet',
        name: 'ZET',
        version: '9.4.2',
        installed: false,
        installing: false
      },
      ztv: {
        appId: 'ztv',
        name: 'ZTV',
        version: '9.4.2',
        installed: false,
        installing: false
      },
      zas: {
        appId: 'zas',
        name: 'ZAS',
        version: '9.4.2',
        installed: false,
        installing: false
      },
      zcord: {
        appId: 'zcord',
        name: 'ZCord',
        version: '9.4.2',
        installed: false,
        installing: false
      }
    },
    storeReviews: {
      zet: { averageRating: 0, count: 0, reviews: [], loaded: false },
      ztv: { averageRating: 0, count: 0, reviews: [], loaded: false },
      zas: { averageRating: 0, count: 0, reviews: [], loaded: false },
      zcord: { averageRating: 0, count: 0, reviews: [], loaded: false }
    },
    premiumExpiresAt: null,
    trialUsed: false,
    isTrialActive: false,
    trialExpiredPromptPending: false,
    activeTheme: 'default',
    subscription: {
      planId: 'free',
      billingCycle: 'none',
      activatedVia: 'none',
      startedAt: null,
      expiresAt: null,
      licenseKeyMasked: '',
      maxDevices: 1,
      hasTrollImmunity: false,
      hasWindowsAccess: false,
      hasTorrentExemption: false,
      trollLimit5h: 0,
      trollLimitWeekly: 0,
      canTrollAllPcs: false,
      totalSecondsWastedOnFree: 0
    },
    boundDevices: [],
    trollQuota: {
      used5h: 0,
      limit5h: 0,
      remaining5h: 0,
      usedWeekly: 0,
      limitWeekly: 0,
      remainingWeekly: 0,
      fiveHourResetAt: null,
      weeklyResetAt: null,
      fiveHourResetInSeconds: 0,
      weeklyResetInSeconds: 0,
      bonusTrollOneCredits: 0,
      bonusTrollAllCredits: 0,
      canSendOne: false,
      canSendAll: false,
      hasImmunity: false
    },
    quarantineLog: [],
    hellSchedule: {
      active: false,
      dislikedSubject: '',
      reasonText: '',
      expiresAt: null
    },
    billingConfig: {
      promoCode: 'ZSA2026'
    },
    securityBypassAttempts: 0,
    librusAccountHash: '',
    profileAvatarDataUrl: '',
    accountTwoFactorEnabled: false,
    accountSessionExpiresAt: null,
    purchaseHistory: [],
    aiPassRemainingSec: 0,
    gamesPassRemainingSec: 0,
    wheelCooldownRemainingSec: 0,
    violationStrikes: 0,
    maxStrikes: 3,
    contractLockActive: false,
    shieldCount: 0,
    examSkipTokens: 0,
    flashcardsMasteredCount: 0,
    excusesGeneratedCount: 0,
    librus: {
      isConnected: false,
      isDemoMode: false,
      className: '',
      studentDisplayName: '',
      schoolName: 'Akademickie Technikum MANS w Łomży',
      syncedAt: null,
      weeklySchedule: []
    },
    terminarz: [],
    secretEvent: {
      unlockedEndings: [],
      totalRuns: 0,
      bossesDefeated: 0,
      ernestDefeated: false,
      agentPDefeated: false,
      wolodymyrDefeated: false,
      lastPlayedAt: null
    },
    legitymacja: {
      fullName: '',
      className: '',
      schoolName: 'Akademickie Technikum MANS w Łomży',
      cardNumber: 'ZSA/2026/NOWY',
      birthDateText: '—',
      studentIdCode: 'ZSA-MANS-000',
      privacyMaskEnabled: true,
      avatarBase64: ''
    },
    weeklySchedule: [],
    liveSchedule: null,
    guardianStats: {
      aiBlocked: 0,
      gamesBlocked: 0,
      installersIntercepted: 0,
      usbSharesCreated: 0
    },
    redemptionQuest: {
      adsWatched: 0,
      adsRequired: 3,
      newsViewed: 0,
      newsRequired: 3,
      examPassed: false,
      active: false
    },
    yearlyContractStats: {
      year: 2026,
      totalSigned: 412,
      deltaPercent: 18.4,
      trendLabel: 'Wzrostowy (+18,4% r/r)'
    },
    ownedMerch: [],
    ownedGames: ['runner', 'bugblaster'],
    achievements: [],
    signedContracts: [],
    remarksLog: [],
    catalog: {
      merch: [
        { id: 'bluza_zsa_oversize', name: 'Bluza ZSA MANS Oversize', description: 'Granatowo-pomarańczowa bluza z kapturem +10 do autorytetu na korytarzu i +5 do ciepła w pracowni 606.', priceCoins: 220, iconType: 'hoodie', isConsumable: false },
        { id: 'kubek_inf03_bez_ai', name: 'Kubek „INF.03 bez AI”', description: 'Ceramiczny kubek 450 ml z napisem „SELECT * FROM kawa WHERE sesja = TRUE”.', priceCoins: 95, iconType: 'mug', isConsumable: false },
        { id: 'klawiatura_zsa_rgb', name: 'Klawiatura ZSA RGB (bez klawisza AI)', description: 'Mechaniczna klawiatura z fizycznie zaspawanym skrótem do Copilota i podświetleniem MANS Orange.', priceCoins: 340, iconType: 'keyboard', isConsumable: false },
        { id: 'kawa_zsa_500', name: 'Kawa ZSA 500% Kofeiny', description: 'Legendarna mieszanka z automatu na parterze. Pozwala napisać cały arkusz INF.03 w 17 minut.', priceCoins: 60, iconType: 'coffee', isConsumable: false },
        { id: 'czapka_zsa_guardian', name: 'Czapka ZSA Guardian', description: 'Z wbudowanym radarem wykrywającym otwartą kartę ChatGPT w promieniu trzech ławek.', priceCoins: 140, iconType: 'cap', isConsumable: false },
        { id: 'pluszak_pingwin_zsa', name: 'Pluszak Pingwin ZSA', description: 'Oficjalna maskotka pracowni sieciowej. Przytul, gdy MySQL rzuci błędem składni #1064.', priceCoins: 160, iconType: 'plush', isConsumable: false },
        { id: 'zloty_dlugopis_zsa', name: 'Złoty Długopis ZSA', description: 'Idealny do podpisywania kartkówek oraz 7-stronicowych Kontraktów Lojalnościowych ZSA.', priceCoins: 130, iconType: 'pen', isConsumable: false },
        { id: 'tarcza_anty_kontraktowa', name: 'Tarcza Anty-Kontraktowa', description: 'JEDNORAZOWA! Pochłania jedno wykroczenie ZSA Guardian bez utraty punktów i bez ostrzeżenia.', priceCoins: 150, iconType: 'shield', isConsumable: true },
        { id: 'dyplom_niewolnika_zsa', name: 'Dyplom Honorowego Niewolnika ZSA', description: 'Elegancka ramka z woskową pieczęcią potwierdzająca 100% oddania ekosystemowi ZSA OS 9.4.2.', priceCoins: 280, iconType: 'diploma', isConsumable: false },
        { id: 'naklejka_zsa_os', name: 'Naklejka ZSA OS 9.4.2 Hologram', description: 'Wodoodporna wlepka na laptopa — natychmiast podnosi taktowanie procesora o +200 MHz (psychicznie).', priceCoins: 45, iconType: 'sticker', isConsumable: false },
        { id: 'plecak_zsa_pro', name: 'Plecak ZSA Pro 17"', description: 'Mieści laptopa, zasilacz, 3 kable RJ-45, kanapkę ze sklepiku oraz godność po niezdanym próbnym.', priceCoins: 310, iconType: 'backpack', isConsumable: false },
        { id: 'podkladka_inf03', name: 'Podkładka pod mysz INF.03 XXL', description: 'Z nadrukowaną ściągą z JOIN-ów SQL, flexboxa i kodów błędów HTTP. 100% legalna w domu.', priceCoins: 115, iconType: 'mousepad', isConsumable: false },
        { id: 'zwolnienie_egzamin', name: 'Zwolnienie z 1 Egzaminu Startowego', description: 'JEDNORAZOWE! Pozwala pominąć 1 poranny egzamin startowy INF.03 bez utraty punktów.', priceCoins: 180, iconType: 'ticket', isConsumable: true },
        { id: 'zloty_awatar', name: 'Złoty Awatar Dyrektora ZSA', description: 'Ekskluzywna złota korona awatara w Hubie i e-Dzienniku Technikum MANS.', priceCoins: 260, iconType: 'crown', isConsumable: false }
      ],
      games: [
        { id: 'runner', name: 'ZSA Corridor Runner', priceCoins: 0, free: true, description: 'Biegnij szkolnym korytarzem, przeskakuj niezapowiedziane kartkówki i zbieraj ZSA Coiny!' },
        { id: 'bugblaster', name: 'INF.03 Bug Blaster', priceCoins: 0, free: true, description: 'Strzelaj do błędów PHP, znikających średników i nieautoryzowanych zapytań SQL!' },
        { id: 'flappy', name: 'Flappy Kanapka', priceCoins: 120, free: false, description: 'Przeleć kanapką ze sklepiku między stosami dzienników i monitorów CRT w pracowni.' },
        { id: 'snake', name: 'LAN Snake RJ-45', priceCoins: 150, free: false, description: 'Klasyczny wąż ze skrętki kategorii 6 — zbieraj pakiety TCP i nie ugryź własnego switcha!' },
        { id: 'clicker', name: 'ZSA Empire Clicker', priceCoins: 200, free: false, description: 'Zbuduj własne imperium pracowni komputerowych, zatrudniaj dyżurnych i kop ZSA Coiny!' }
      ],
      achievements: DEFAULT_ACHIEVEMENTS.slice()
    },
    settings: {
      adsEnabled: true,
      adIntervalSeconds: 55,
      adChaosMode: false,
      bootExamEnabled: true,
      bootExamQuestionCount: 3,
      periodicExamEnabled: true,
      periodicExamIntervalMinutes: 5,
      sessionUpdatePrankEnabled: true,
      sessionUpdateDelayMinutes: 10,
      realWindowsRebootOnUpdate: true,
      coinFlipRebootEnabled: true,
      coinFlipIntervalMinutes: 10,
      multiplayerTrollsOptIn: true,
      autoQuarantineLabMode: true,
      billingServerUrl: '',
      virusTotalApiKey: '',
      guardianEnabled: true,
      guardianCloseAiTab: true,
      guardianAggressiveKillGames: true,
      guardianInterceptInstallers: true,
      usbSharePromptEnabled: true,
      wallpaperMode: 'borderless',
      onlineRssEnabled: true,
      mascotEnabled: true,
      soundEnabled: true,
      autostartEnabled: true,
      blockedAiKeywords: ['ChatGPT', 'OpenAI', 'Claude', 'Gemini', 'DeepSeek', 'Copilot', 'Midjourney'],
      blockedGameProcesses: ['steam', 'cs2', 'minecraft', 'league of legends', 'robloxplayerbeta', 'valorant'],
      blockedGameSiteKeywords: [
        'poki', 'crazygames', 'friv', 'y8.com', 'gry.pl', 'jeja.pl', 'kurnik',
        'krunker', 'agar.io', 'slither.io', 'diep.io', 'shellshock', 'roblox',
        'eaglercraft', 'coolmathgames', 'itch.io', 'geoguessr', 'gartic',
        'skribbl', 'chess.com', 'lichess', 'tetris', '2048'
      ],
      blockedTorrentProcesses: [
        'utorrent', 'bittorrent', 'qbittorrent', 'transmission', 'transmission-qt',
        'deluge', 'mediaget', 'zona', 'vuze', 'tixati', 'frostwire', 'webtorrent'
      ]
    },
    currentNews: {
      title: 'Dyrektor ZSA zakazał używania Stack Overflow — "Prawdziwy technik pamięta specyfikację na pamięć"',
      category: 'SZKOŁA',
      source: 'ZSA NEWS TV',
      isFiction: true,
      isLiveEvent: false,
      timestamp: 'Dzisiaj'
    },
    recentNews: []
  };

  let currentTab = 'market';
  let currentGameId = 'runner';
  let mountedGameId = null;
  let sessionGameCoins = 0;
  let passTimerInterval = null;
  let wastedFreeSec = 0;

  // Market & ZSA Pay Modal local UI state
  let selectedBillingCycle = 'annual';
  let activePayPlanId = 'annual';
  let activePayTab = 'stripe';
  let trialEndedModalOpen = false;
  let profilEditingNick = false;
  let storeReviewEditingAppId = null;
  let storeReviewsFetchedOnce = false;

  // Trolling Hub local UI state
  let selectedTrollTarget = 'self';
  let selectedTrollId = 'fps_1';
  let selectedMemeId = 'meme_01';

  // Explorer local UI state
  let explorerCurrentPath = 'desktop';
  let explorerParentPath = '';
  let explorerHistory = [];

  // TaskMgr polling & cache
  let taskmgrPollInterval = null;
  let lastTaskmgrStats = null;

  const el = {};

  function cacheDom() {
    el.app = document.getElementById('app');
    el.navItems = document.querySelectorAll('.nav-item');
    el.tabPanes = document.querySelectorAll('.tab-pane');
    el.currentTabTitle = document.getElementById('current-tab-title');

    el.statWastedTime = document.getElementById('stat-wasted-time');
    el.statWastedLabel = document.getElementById('stat-wasted-label');
    el.statPoints = document.getElementById('stat-points');
    el.statCoins = document.getElementById('stat-coins');
    el.statRank = document.getElementById('stat-rank');
    el.statPass = document.getElementById('stat-pass');
    el.statPremium = document.getElementById('stat-premium');
    el.profileName = document.getElementById('profile-name');
    el.profileClass = document.getElementById('profile-class');
    el.profileRank = document.getElementById('profile-rank');
    el.profileAvatar = document.getElementById('profile-avatar');

    // Market 8.0 & ZSA Pay Modal
    el.btnCopyPromo = document.getElementById('btn-copy-promo');
    el.btnOpenStripePortal = document.getElementById('btn-open-stripe-portal');
    el.marketActiveSubCard = document.getElementById('market-active-sub-card');
    el.marketSubTitle = document.getElementById('market-sub-title');
    el.marketSubMeta = document.getElementById('market-sub-meta');
    el.btnTrialPremium = document.getElementById('btn-trial-premium');
    el.btnOpenLicenseQuick = document.getElementById('btn-open-license-quick');
    el.billingToggleBtns = document.querySelectorAll('.billing-toggle-btn');
    el.tierCards = document.querySelectorAll('.tier-card');
    el.ultraTierRibbon = document.getElementById('ultra-tier-ribbon');
    el.ultraTierEyebrow = document.getElementById('ultra-tier-eyebrow');
    el.ultraTierName = document.getElementById('ultra-tier-name');
    el.ultraTierPrice = document.getElementById('ultra-tier-price');
    el.ultraTierPeriod = document.getElementById('ultra-tier-period');
    el.ultraTierSavingsPill = document.getElementById('ultra-tier-savings-pill');
    el.ultraTierCaption = document.getElementById('ultra-tier-caption');
    el.btnOpenPayUltra = document.getElementById('btn-open-pay-ultra');
    el.btnUltraCtaLabel = document.getElementById('btn-ultra-cta-label');

    el.payModal = document.getElementById('zsa-pay-modal');
    el.btnClosePayModal = document.getElementById('btn-close-pay-modal');
    el.payTitle = document.getElementById('zsa-pay-title');
    el.payPriceSub = document.getElementById('zsa-pay-price-sub');
    el.payTabBtns = document.querySelectorAll('.zsa-pay-tab');
    el.btnPayStripeGo = document.getElementById('btn-pay-stripe-go');
    el.btnPayStripeLabel = document.getElementById('btn-pay-stripe-label');
    el.payLicenseInput = document.getElementById('pay-license-input');
    el.btnPayLicenseActivate = document.getElementById('btn-pay-license-activate');
    el.payDemoBlikInput = document.getElementById('pay-demo-blik-input');
    el.btnPayDemoBlik = document.getElementById('btn-pay-demo-blik');
    el.payCoinsCurrent = document.getElementById('pay-coins-current');
    el.btnPayDemoCoins = document.getElementById('btn-pay-demo-coins');
    el.btnPayCoinsLabel = document.getElementById('btn-pay-coins-label');

    // Centrum Trollingu ZSA
    el.trollImmunityBadge = document.getElementById('troll-immunity-badge');
    el.trollImmunityText = document.getElementById('troll-immunity-text');
    el.trollQuota5hLabel = document.getElementById('troll-quota-5h-label');
    el.trollQuota5hFill = document.getElementById('troll-quota-5h-fill');
    el.trollQuota5hReset = document.getElementById('troll-quota-5h-reset');
    el.trollQuotaWeekLabel = document.getElementById('troll-quota-week-label');
    el.trollQuotaWeekFill = document.getElementById('troll-quota-week-fill');
    el.trollQuotaWeekReset = document.getElementById('troll-quota-week-reset');
    el.trollCreditOne = document.getElementById('troll-credit-one');
    el.trollCreditAll = document.getElementById('troll-credit-all');
    el.trollTargetCards = document.querySelectorAll('.troll-target-card');
    el.trollTargetOneWrap = document.getElementById('troll-target-one-wrap');
    el.trollLockOne = document.getElementById('troll-lock-one');
    el.trollTargetAllWrap = document.getElementById('troll-target-all-wrap');
    el.trollLockAll = document.getElementById('troll-lock-all');
    el.trollModesPanel = document.getElementById('troll-modes-panel');
    el.trollModesLockOverlay = document.getElementById('troll-modes-lock-overlay');
    el.trollModesLockTier = document.getElementById('troll-modes-lock-tier');
    el.btnTrollBuyOne = document.getElementById('btn-troll-buy-one');
    el.btnTrollBuyAll = document.getElementById('btn-troll-buy-all');
    el.trollUsePaidCredit = document.getElementById('troll-use-paid-credit');
    el.trollCardsGrid = document.getElementById('troll-cards-grid');

    // Trial-Ended Modal (9.4.2)
    el.trialEndedModal = document.getElementById('zsa-trial-ended-modal');
    el.btnCloseTrialEndedModal = document.getElementById('btn-close-trial-ended-modal');
    el.btnTrialEndedMonthly = document.getElementById('btn-trial-ended-monthly');
    el.btnTrialEndedAnnual = document.getElementById('btn-trial-ended-annual');
    el.btnTrialEndedMarket = document.getElementById('btn-trial-ended-market');

    // ZAS Required Modal (Terminarz -> ZAS Study Prep, 9.4.2)
    el.zasRequiredModal = document.getElementById('zsa-zas-required-modal');
    el.zasRequiredContext = document.getElementById('zas-required-context');
    el.btnCloseZasRequiredModal = document.getElementById('btn-close-zas-required-modal');
    el.btnZasRequiredOpenStore = document.getElementById('btn-zas-required-open-store');
    el.btnZasRequiredDismiss = document.getElementById('btn-zas-required-dismiss');

    // ZCord Market Showcase (9.4.2)
    el.zcordMarketStatusPill = document.getElementById('zcord-market-status-pill');
    el.btnMarketOpenZcordStore = document.getElementById('btn-market-open-zcord-store');

    // Profile Nickname Editor & Trial Status (9.4.2)
    el.btnProfilEditNick = document.getElementById('btn-profil-edit-nick');
    el.profilNickEditRow = document.getElementById('profil-nick-edit-row');
    el.profilNickInput = document.getElementById('profil-nick-input');
    el.btnProfilNickSave = document.getElementById('btn-profil-nick-save');
    el.btnProfilNickCancel = document.getElementById('btn-profil-nick-cancel');
    el.profilTrialStatus = document.getElementById('profil-trial-status');

    // Store Reviews Enhanced (9.4.2)
    el.storeMyReviewBox = document.getElementById('store-my-review-box');
    el.storeReviewAnonRow = document.getElementById('store-review-anon-row');
    el.storeReviewAnon = document.getElementById('store-review-anon');
    el.storeReviewAnonText = document.getElementById('store-review-anon-text');
    el.btnStoreReviewCancel = document.getElementById('btn-store-review-cancel');
    el.btnStoreReviewSubmitLabel = document.getElementById('btn-store-review-submit-label');
    el.trollConfigExam = document.getElementById('troll-config-exam');
    el.trollExamSubject = document.getElementById('troll-exam-subject');
    el.trollExamLevel = document.getElementById('troll-exam-level');
    el.trollConfigMeme = document.getElementById('troll-config-meme');
    el.trollMemeGrid = document.getElementById('troll-meme-grid');
    el.trollSelectedSummary = document.getElementById('troll-selected-summary');
    el.btnTrollLaunch = document.getElementById('btn-troll-launch');

    // ZSA Eksplorator Plików
    el.explorerFreeBanner = document.getElementById('explorer-free-banner');
    el.btnExplorerUpgrade = document.getElementById('btn-explorer-upgrade');
    el.explorerQuickBtns = document.querySelectorAll('.explorer-quick-btn');
    el.btnExplorerBack = document.getElementById('btn-explorer-back');
    el.btnExplorerRefresh = document.getElementById('btn-explorer-refresh');
    el.explorerBreadcrumb = document.getElementById('explorer-breadcrumb');
    el.explorerCountBadge = document.getElementById('explorer-count-badge');
    el.explorerTbody = document.getElementById('explorer-tbody');

    // ZSA Menedżer Zadań
    el.btnTaskmgrRefresh = document.getElementById('btn-taskmgr-refresh');
    el.tmCpuVal = document.getElementById('tm-cpu-val');
    el.tmCpuBar = document.getElementById('tm-cpu-bar');
    el.tmRamVal = document.getElementById('tm-ram-val');
    el.tmRamBar = document.getElementById('tm-ram-bar');
    el.tmRamSub = document.getElementById('tm-ram-sub');
    el.tmDiskVal = document.getElementById('tm-disk-val');
    el.tmDiskBar = document.getElementById('tm-disk-bar');
    el.tmBatteryVal = document.getElementById('tm-battery-val');
    el.tmBatterySub = document.getElementById('tm-battery-sub');
    el.tmUptimeVal = document.getElementById('tm-uptime-val');
    el.tmGuardianStatus = document.getElementById('tm-guardian-status');
    el.tmGuardianTarget = document.getElementById('tm-guardian-target');
    el.tmGAi = document.getElementById('tm-g-ai');
    el.tmGGames = document.getElementById('tm-g-games');
    el.tmGQuarantine = document.getElementById('tm-g-quarantine');
    el.taskmgrSearch = document.getElementById('taskmgr-search');
    el.taskmgrTbody = document.getElementById('taskmgr-tbody');

    el.dziennikAvatar = document.getElementById('dziennik-avatar');
    el.dziennikName = document.getElementById('dziennik-name');
    el.dziennikRank = document.getElementById('dziennik-rank');
    el.dziennikProgressFill = document.getElementById('dziennik-progress-fill');
    el.dziennikProgressText = document.getElementById('dziennik-progress-text');
    el.dziennikStrikesContainer = document.getElementById('dziennik-strikes-container');
    el.eventGablotkaTitle = document.getElementById('event-gablotka-title');
    el.eventEndingsGrid = document.getElementById('event-endings-grid');
    el.eventBossesStrip = document.getElementById('event-bosses-strip');
    el.contractsGrid = document.getElementById('contracts-grid');
    el.remarksFeed = document.getElementById('remarks-feed');
    el.achievementsGrid = document.getElementById('achievements-grid');
    el.achievementsTitle = document.getElementById('achievements-section-title');

    el.merchGrid = document.getElementById('merch-grid');
    el.marketGamesGrid = document.getElementById('market-games-grid');
    el.collectionGrid = document.getElementById('collection-grid');

    el.gameTabBtns = document.querySelectorAll('.game-tab-btn');
    el.gameControlBar = document.getElementById('game-control-bar');
    el.btnGamePlayPause = document.getElementById('btn-game-playpause');
    el.btnGameRestart = document.getElementById('btn-game-restart');
    el.btnGameAutoFire = document.getElementById('btn-game-autofire');
    el.gameControlsLegend = document.getElementById('game-controls-legend');
    el.gameHudBest = document.getElementById('game-hud-best');
    el.gameHudCoins = document.getElementById('game-hud-coins');
    el.gameCanvasWrapper = document.getElementById('game-canvas-wrapper');
    el.gameLockOverlay = document.getElementById('game-lock-overlay');
    el.gameLockText = document.getElementById('game-lock-text');
    el.btnUnlockGame = document.getElementById('btn-unlock-game');

    el.questPassTimer = document.getElementById('quest-pass-timer');
    el.questPassText = document.getElementById('quest-pass-text');
    el.questAdsCount = document.getElementById('quest-ads-count');
    el.btnQuestWatchAd = document.getElementById('btn-quest-watch-ad');
    el.questNewsCount = document.getElementById('quest-news-count');
    el.questNewsHeadline = document.getElementById('quest-news-headline');
    el.btnQuestAckNews = document.getElementById('btn-quest-ack-news');
    el.btnQuestNextNews = document.getElementById('btn-quest-next-news');
    el.questExamStatus = document.getElementById('quest-exam-status');
    el.btnQuestTakeExam = document.getElementById('btn-quest-take-exam');

    el.terminalOutput = document.getElementById('terminal-output');
    el.terminalInput = document.getElementById('terminal-input');
    el.terminalForm = document.getElementById('terminal-form');

    el.sysInfoLicense = document.getElementById('sys-info-license');
    el.devicesSectionTitle = document.getElementById('devices-section-title');
    el.devicesList = document.getElementById('devices-list');
    el.btnDevicesUpgrade = document.getElementById('btn-devices-upgrade');
    el.quarantineSectionTitle = document.getElementById('quarantine-section-title');
    el.quarantineTbody = document.getElementById('quarantine-tbody');
    el.btnQuarantinePurgeAll = document.getElementById('btn-quarantine-purge-all');

    el.gstatAi = document.getElementById('gstat-ai');
    el.gstatGames = document.getElementById('gstat-games');
    el.gstatInstallers = document.getElementById('gstat-installers');
    el.gstatUsb = document.getElementById('gstat-usb');
    el.themeOptions = document.querySelectorAll('.theme-card-option');

    // Settings Gating & Report Form (v9.4.2)
    el.settingsQuarantineCard = document.getElementById('settings-quarantine-card');
    el.settingsQuarantineLock = document.getElementById('settings-quarantine-lock');
    el.settingsThemeCard = document.getElementById('settings-theme-card');
    el.settingsThemeLock = document.getElementById('settings-theme-lock');
    el.settingsSecurityCard = document.getElementById('settings-security-card');
    el.settingsSecurityLock = document.getElementById('settings-security-lock');
    el.reportServiceForm = document.getElementById('report-blocked-service-form');
    el.reportServiceName = document.getElementById('report-service-name');
    el.reportServiceCategory = document.getElementById('report-service-category');
    el.reportServiceReason = document.getElementById('report-service-reason');
    el.reportServiceStatus = document.getElementById('report-service-status');
    el.btnReportServiceSubmit = document.getElementById('btn-report-service-submit');
    el.btnSettingsUltraMarket = document.getElementById('btn-settings-ultra-market');

    // Store 2.0 elements
    el.storeCatalogView = document.getElementById('store-catalog-view');
    el.storeDetailView = document.getElementById('store-detail-view');
    el.storeSearchInput = document.getElementById('store-search-input');
    el.storeCategoryBar = document.getElementById('store-category-bar');
    el.storeFlagshipGrid = document.getElementById('store-flagship-card');
    el.storeEmptyState = document.getElementById('store-empty-state');
    el.btnStoreDetailBack = document.getElementById('btn-store-detail-back');
    el.storeDetailSource = document.getElementById('store-detail-source');
    el.storeDetailLogo = document.getElementById('store-detail-logo');
    el.storeDetailName = document.getElementById('store-detail-name');
    el.storeDetailVersion = document.getElementById('store-detail-version');
    el.storeDetailCategory = document.getElementById('store-detail-category');
    el.storeDetailInstalledPill = document.getElementById('store-detail-installed-pill');
    el.storeDetailTagline = document.getElementById('store-detail-tagline');
    el.storeDetailRatingSummary = document.getElementById('store-detail-rating-summary');
    el.storeDetailSize = document.getElementById('store-detail-size');
    el.storeDetailActions = document.getElementById('store-detail-actions');
    el.storeDetailDescription = document.getElementById('store-detail-description');
    el.storeDetailHighlights = document.getElementById('store-detail-highlights');
    el.storeDetailGallery = document.getElementById('store-detail-gallery');
    el.storeReviewsCountLabel = document.getElementById('store-reviews-count-label');
    el.storeReviewLoginPrompt = document.getElementById('store-review-login-prompt');
    el.btnStoreReviewGoProfil = document.getElementById('btn-store-review-go-profil');
    el.storeReviewForm = document.getElementById('store-review-form');
    el.storeReviewStars = document.getElementById('store-review-stars');
    el.storeReviewStarLabel = document.getElementById('store-review-star-label');
    el.storeReviewText = document.getElementById('store-review-text');
    el.storeReviewAuthorNote = document.getElementById('store-review-author-note');
    el.btnStoreReviewSubmit = document.getElementById('btn-store-review-submit');
    el.storeReviewsList = document.getElementById('store-reviews-list');

    el.toggleCoinflipReboot = document.getElementById('toggle-coinflip-reboot');
    el.inputCoinflipInterval = document.getElementById('input-coinflip-interval');
    el.toggleMultiplayerTrolls = document.getElementById('toggle-multiplayer-trolls');
    el.toggleAutoQuarantine = document.getElementById('toggle-auto-quarantine');
    el.inputBillingServerUrl = document.getElementById('input-billing-server-url');
    el.btnSaveBillingUrl = document.getElementById('btn-save-billing-url');
    el.inputVtApiKey = document.getElementById('input-vt-api-key');
    el.btnSaveVtKey = document.getElementById('btn-save-vt-key');

    el.togglePeriodicExam = document.getElementById('toggle-periodic-exam');
    el.inputPeriodicExamInterval = document.getElementById('input-periodic-exam-interval');
    el.toggleUpdatePrank = document.getElementById('toggle-update-prank');
    el.inputUpdatePrankDelay = document.getElementById('input-update-prank-delay');
    el.toggleRealReboot = document.getElementById('toggle-real-reboot');

    el.toggleAds = document.getElementById('toggle-ads');
    el.toggleChaos = document.getElementById('toggle-chaos');
    el.toggleBootExam = document.getElementById('toggle-boot-exam');
    el.toggleGuardian = document.getElementById('toggle-guardian');
    el.toggleCloseAi = document.getElementById('toggle-close-ai');
    el.toggleAggressiveKill = document.getElementById('toggle-aggressive-kill');
    el.toggleInterceptInstallers = document.getElementById('toggle-intercept-installers');
    el.toggleUsbShare = document.getElementById('toggle-usb-share');
    el.toggleRss = document.getElementById('toggle-rss');
    el.toggleMascot = document.getElementById('toggle-mascot');
    el.toggleSound = document.getElementById('toggle-sound');
    el.toggleAutostart = document.getElementById('toggle-autostart');

    // Profil (Konto ZSA OS 9.4.2)
    el.profilGuestView = document.getElementById('profil-guest-view');
    el.profilConnectedView = document.getElementById('profil-connected-view');
    el.btnProfilConnectLibrus = document.getElementById('btn-profil-connect-librus');
    el.profilAvatarPreview = document.getElementById('profil-avatar-preview');
    el.profilAvatarFile = document.getElementById('profil-avatar-file');
    el.btnProfilUploadAvatar = document.getElementById('btn-profil-upload-avatar');
    el.profilAvatarPresets = document.getElementById('profil-avatar-presets');
    el.profilStudentName = document.getElementById('profil-student-name');
    el.profilStudentClass = document.getElementById('profil-student-class');
    el.profilSessionBadge = document.getElementById('profil-session-badge');
    el.profilSessionCountdown = document.getElementById('profil-session-countdown');
    el.btnProfilSyncNow = document.getElementById('btn-profil-sync-now');
    el.btnProfilLogoutNow = document.getElementById('btn-profil-logout-now');
    el.profil2faStatusPill = document.getElementById('profil-2fa-status-pill');
    el.profil2faOffBox = document.getElementById('profil-2fa-off-box');
    el.btnProfil2faSetup = document.getElementById('btn-profil-2fa-setup');
    el.profil2faSetupBox = document.getElementById('profil-2fa-setup-box');
    el.profil2faQrImg = document.getElementById('profil-2fa-qr-img');
    el.profil2faSecretCode = document.getElementById('profil-2fa-secret-code');
    el.btnProfil2faCopy = document.getElementById('btn-profil-2fa-copy');
    el.profil2faRecoveryList = document.getElementById('profil-2fa-recovery-list');
    el.profil2faConfirmInput = document.getElementById('profil-2fa-confirm-input');
    el.btnProfil2faConfirm = document.getElementById('btn-profil-2fa-confirm');
    el.profil2faOnBox = document.getElementById('profil-2fa-on-box');
    el.profil2faDisableInput = document.getElementById('profil-2fa-disable-input');
    el.btnProfil2faDisable = document.getElementById('btn-profil-2fa-disable');
    el.profilPlanPill = document.getElementById('profil-plan-pill');
    el.profilPlanTitle = document.getElementById('profil-plan-title');
    el.profilPlanExpiry = document.getElementById('profil-plan-expiry');
    el.profilPlanBenefits = document.getElementById('profil-plan-benefits');
    el.btnProfilStripePortal = document.getElementById('btn-profil-stripe-portal');
    el.btnProfilGoMarket = document.getElementById('btn-profil-go-market');
    el.profilInvCoins = document.getElementById('profil-inv-coins');
    el.profilInvPasses = document.getElementById('profil-inv-passes');
    el.profilInvTrolls = document.getElementById('profil-inv-trolls');
    el.profilOwnedItems = document.getElementById('profil-owned-items');
    el.profilPurchaseHistory = document.getElementById('profil-purchase-history');
    el.profilDevicesHeading = document.getElementById('profil-devices-heading');
    el.btnProfilDevicesSync = document.getElementById('btn-profil-devices-sync');
    el.profilDevicesList = document.getElementById('profil-devices-list');

    // ZSA Store elements
    el.btnStoreRefresh = document.getElementById('btn-store-refresh');
    el.storeStatusBanner = document.getElementById('store-status-banner');
    el.storeZsendVersion = document.getElementById('store-zsend-version');
    el.storeZsendInstalledPill = document.getElementById('store-zsend-installed-pill');
    el.storeZsendProStatus = document.getElementById('store-zsend-pro-status');
    el.btnStoreInstallZsend = document.getElementById('btn-store-install-zsend');
    el.btnStoreLaunchZsend = document.getElementById('btn-store-launch-zsend');
    el.btnStoreUninstallZsend = document.getElementById('btn-store-uninstall-zsend');
    el.btnStoreBuyZsendPro = document.getElementById('btn-store-buy-zsend-pro');
    el.storeZtvVersion = document.getElementById('store-ztv-version');
    el.storeZtvInstalledPill = document.getElementById('store-ztv-installed-pill');
    el.btnStoreInstallZtv = document.getElementById('btn-store-install-ztv');
    el.btnStoreLaunchZtv = document.getElementById('btn-store-launch-ztv');
    el.btnStoreUninstallZtv = document.getElementById('btn-store-uninstall-ztv');
    el.btnMarketGoStore = document.getElementById('btn-market-go-store');
  }

  // ------------------------------------------------------------------------
  // State Updates from Bridge (NEVER interrupts a running game!)
  // ------------------------------------------------------------------------
  function updateState(snapshot) {
    if (!snapshot) return;

    if (snapshot.userName) state.userName = snapshot.userName;
    if (typeof snapshot.points === 'number') state.points = snapshot.points;
    if (typeof snapshot.coins === 'number') state.coins = snapshot.coins;
    if (snapshot.rankTitle) state.rankTitle = snapshot.rankTitle;
    if (typeof snapshot.rankLevel === 'number') state.rankLevel = snapshot.rankLevel;
    if (typeof snapshot.nextRankPoints === 'number') state.nextRankPoints = snapshot.nextRankPoints;
    if (typeof snapshot.isPremium === 'boolean') state.isPremium = snapshot.isPremium;
    if (typeof snapshot.isMax === 'boolean') state.isMax = snapshot.isMax;
    if (typeof snapshot.isUltra === 'boolean') state.isUltra = snapshot.isUltra;
    if (typeof snapshot.isMaxOrUltra === 'boolean') state.isMaxOrUltra = snapshot.isMaxOrUltra;
    if (typeof snapshot.isAdminSessionActive === 'boolean') state.isAdminSessionActive = snapshot.isAdminSessionActive;
    if (typeof snapshot.canAccessThemeSettings === 'boolean') {
      state.canAccessThemeSettings = snapshot.canAccessThemeSettings;
    } else {
      state.canAccessThemeSettings = Boolean(state.isPremium || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);
    }
    if (typeof snapshot.canAccessSecuritySettings === 'boolean') {
      state.canAccessSecuritySettings = snapshot.canAccessSecuritySettings;
    } else {
      state.canAccessSecuritySettings = Boolean(state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);
    }
    if (typeof snapshot.shouldSuppressAutoExams === 'boolean') state.shouldSuppressAutoExams = snapshot.shouldSuppressAutoExams;
    if (typeof snapshot.hasZSendAnywherePro === 'boolean') state.hasZSendAnywherePro = snapshot.hasZSendAnywherePro;
    if (typeof snapshot.includesAllStoreAppsPro === 'boolean') state.includesAllStoreAppsPro = snapshot.includesAllStoreAppsPro;
    if (typeof snapshot.zcordTier === 'string') state.zcordTier = snapshot.zcordTier.toLowerCase();
    if (snapshot.zcordExpiresAt !== undefined) state.zcordExpiresAt = snapshot.zcordExpiresAt;
    if (typeof snapshot.dailyExamCoinsEarned === 'number') state.dailyExamCoinsEarned = snapshot.dailyExamCoinsEarned;
    if (typeof snapshot.dailyGameCoinsEarned === 'number') state.dailyGameCoinsEarned = snapshot.dailyGameCoinsEarned;
    if (typeof snapshot.maxDailyExamCoins === 'number' && snapshot.maxDailyExamCoins > 0) state.maxDailyExamCoins = snapshot.maxDailyExamCoins;
    if (typeof snapshot.maxDailyGameCoins === 'number' && snapshot.maxDailyGameCoins > 0) state.maxDailyGameCoins = snapshot.maxDailyGameCoins;
    if (snapshot.coinPrices && typeof snapshot.coinPrices === 'object') {
      state.coinPrices = Object.assign({}, DEFAULT_COIN_PRICES, snapshot.coinPrices);
    }
    if (snapshot.premiumExpiresAt !== undefined) state.premiumExpiresAt = snapshot.premiumExpiresAt;
    if (typeof snapshot.trialUsed === 'boolean') state.trialUsed = snapshot.trialUsed;
    if (typeof snapshot.isTrialActive === 'boolean') state.isTrialActive = snapshot.isTrialActive;
    if (typeof snapshot.trialExpiredPromptPending === 'boolean') state.trialExpiredPromptPending = snapshot.trialExpiredPromptPending;
    if (snapshot.activeTheme) state.activeTheme = snapshot.activeTheme;

    if (snapshot.subscription) {
      state.subscription = Object.assign({}, state.subscription, snapshot.subscription);
      if (isUltraPlanId(state.subscription.planId)) state.isUltra = true;
      if (typeof state.subscription.totalSecondsWastedOnFree === 'number') {
        wastedFreeSec = Math.max(wastedFreeSec, state.subscription.totalSecondsWastedOnFree);
      }
    }
    if (Array.isArray(snapshot.boundDevices)) state.boundDevices = snapshot.boundDevices;
    if (snapshot.trollQuota) state.trollQuota = Object.assign({}, state.trollQuota, snapshot.trollQuota);
    if (Array.isArray(snapshot.quarantineLog)) state.quarantineLog = snapshot.quarantineLog;
    if (snapshot.hellSchedule) state.hellSchedule = Object.assign({}, state.hellSchedule, snapshot.hellSchedule);
    if (snapshot.billingConfig) state.billingConfig = Object.assign({}, state.billingConfig, snapshot.billingConfig);
    if (typeof snapshot.securityBypassAttempts === 'number') state.securityBypassAttempts = snapshot.securityBypassAttempts;
    const prevLibrusHash = state.librusAccountHash;
    if (typeof snapshot.librusAccountHash === 'string') state.librusAccountHash = snapshot.librusAccountHash;
    if (state.librusAccountHash !== prevLibrusHash) {
      storeReviewsFetchedOnce = false;
    }
    if (snapshot.profileAvatarDataUrl !== undefined) state.profileAvatarDataUrl = snapshot.profileAvatarDataUrl || '';
    if (typeof snapshot.accountTwoFactorEnabled === 'boolean') state.accountTwoFactorEnabled = snapshot.accountTwoFactorEnabled;
    if (snapshot.accountSessionExpiresAt !== undefined) state.accountSessionExpiresAt = snapshot.accountSessionExpiresAt;
    if (Array.isArray(snapshot.purchaseHistory)) state.purchaseHistory = snapshot.purchaseHistory;
    if (typeof snapshot.aiPassRemainingSec === 'number') state.aiPassRemainingSec = snapshot.aiPassRemainingSec;
    if (typeof snapshot.gamesPassRemainingSec === 'number') state.gamesPassRemainingSec = snapshot.gamesPassRemainingSec;
    if (typeof snapshot.wheelCooldownRemainingSec === 'number') state.wheelCooldownRemainingSec = snapshot.wheelCooldownRemainingSec;
    if (typeof snapshot.violationStrikes === 'number') state.violationStrikes = snapshot.violationStrikes;
    if (typeof snapshot.maxStrikes === 'number') state.maxStrikes = snapshot.maxStrikes;
    if (typeof snapshot.contractLockActive === 'boolean') state.contractLockActive = snapshot.contractLockActive;
    if (typeof snapshot.shieldCount === 'number') state.shieldCount = snapshot.shieldCount;
    if (typeof snapshot.examSkipTokens === 'number') state.examSkipTokens = snapshot.examSkipTokens;
    if (typeof snapshot.flashcardsMasteredCount === 'number') state.flashcardsMasteredCount = snapshot.flashcardsMasteredCount;
    if (typeof snapshot.excusesGeneratedCount === 'number') state.excusesGeneratedCount = snapshot.excusesGeneratedCount;

    if (snapshot.librus) {
      state.librus = Object.assign({
        isConnected: false,
        isDemoMode: false,
        className: '',
        studentDisplayName: '',
        schoolName: 'Akademickie Technikum MANS w Łomży',
        syncedAt: null,
        weeklySchedule: []
      }, snapshot.librus);
    }
    if (Array.isArray(snapshot.terminarz)) state.terminarz = snapshot.terminarz;
    if (snapshot.secretEvent) {
      state.secretEvent = Object.assign({
        unlockedEndings: [],
        totalRuns: 0,
        bossesDefeated: 0,
        ernestDefeated: false,
        agentPDefeated: false,
        wolodymyrDefeated: false,
        lastPlayedAt: null
      }, snapshot.secretEvent);
    }

    if (snapshot.guardianStats) Object.assign(state.guardianStats, snapshot.guardianStats);
    if (snapshot.redemptionQuest) Object.assign(state.redemptionQuest, snapshot.redemptionQuest);
    if (snapshot.yearlyContractStats) Object.assign(state.yearlyContractStats, snapshot.yearlyContractStats);
    if (Array.isArray(snapshot.ownedMerch)) state.ownedMerch = snapshot.ownedMerch;
    if (Array.isArray(snapshot.ownedGames)) state.ownedGames = snapshot.ownedGames;
    if (Array.isArray(snapshot.achievements)) state.achievements = snapshot.achievements;
    if (Array.isArray(snapshot.signedContracts)) state.signedContracts = snapshot.signedContracts;
    if (Array.isArray(snapshot.remarksLog)) state.remarksLog = snapshot.remarksLog;

    if (snapshot.catalog) {
      if (Array.isArray(snapshot.catalog.merch) && snapshot.catalog.merch.length > 0) state.catalog.merch = snapshot.catalog.merch;
      if (Array.isArray(snapshot.catalog.games) && snapshot.catalog.games.length > 0) state.catalog.games = snapshot.catalog.games;
      if (Array.isArray(snapshot.catalog.achievements) && snapshot.catalog.achievements.length > 0) state.catalog.achievements = snapshot.catalog.achievements;
    }

    if (snapshot.settings) Object.assign(state.settings, snapshot.settings);
    if (snapshot.legitymacja) Object.assign(state.legitymacja, snapshot.legitymacja);
    else if (snapshot.legitymacjaProfile) Object.assign(state.legitymacja, snapshot.legitymacjaProfile);
    state.isDemoPresentation = Boolean(snapshot.isDemoPresentation);
    const verEl = document.getElementById('indeks-version');
    if (verEl) {
      const ver = snapshot.appVersion || '9.4.2';
      verEl.textContent = state.isDemoPresentation ? `ZSA OS ${ver} Demo` : `ZSA OS ${ver}`;
    }
    if (Array.isArray(snapshot.weeklySchedule)) state.weeklySchedule = snapshot.weeklySchedule;
    if (snapshot.liveSchedule !== undefined) state.liveSchedule = snapshot.liveSchedule;
    if (snapshot.currentNews) state.currentNews = snapshot.currentNews;
    if (Array.isArray(snapshot.recentNews)) state.recentNews = snapshot.recentNews;

    applyTheme(state.activeTheme);
    applyDemoPresentationMode();
    renderAll();

    if (!state.isDemoPresentation && state.trialExpiredPromptPending === true && !trialEndedModalOpen) {
      openTrialEndedModal();
    }

    if (window.ZsaApps) {
      window.ZsaApps.onStateUpdate(state);
    }
  }

  function applyDemoPresentationMode() {
    const isDemo = Boolean(state.isDemoPresentation);
    document.body.classList.toggle('zsa-demo-mode', isDemo);

    document.querySelectorAll('[data-tab="trolling"], #tab-trolling').forEach(node => {
      node.style.display = isDemo ? 'none' : '';
    });

    const hideControlRow = (id) => {
      const ctrl = document.getElementById(id);
      if (!ctrl) return;
      const row = ctrl.closest('.toggle-row, .setting-row, .zsa-setting-row, .settings-row, .card-row') || ctrl.parentElement;
      if (row) row.style.display = isDemo ? 'none' : '';
    };

    hideControlRow('toggle-coinflip-reboot');
    hideControlRow('toggle-real-reboot');
    hideControlRow('toggle-multiplayer-trolls');
    hideControlRow('toggle-multiplayer-trolling');
    hideControlRow('toggle-update-prank');
    hideControlRow('toggle-ads');
    hideControlRow('toggle-chaos');

    // Hide satire/ad/trolling chips & hints in Profil, Dziennik, Quest, Wymówki
    const trollChip = document.getElementById('profil-inv-trolls');
    if (trollChip) {
      const chipWrap = trollChip.closest('.profil-inv-chip');
      if (chipWrap) chipWrap.style.display = isDemo ? 'none' : '';
    }

    document.querySelectorAll('.event-cryptic-hint, #btn-excuse-tv, #btn-broadcast-excuse, [data-action="broadcast_excuse_tv"]').forEach(node => {
      node.style.display = isDemo ? 'none' : '';
    });

    const questAdBtn = document.getElementById('btn-quest-watch-ad');
    if (questAdBtn) {
      const stepCard = questAdBtn.closest('.quest-step-card');
      if (stepCard) stepCard.style.display = isDemo ? 'none' : '';
    }

    const storeSearch = document.getElementById('store-search-input');
    if (storeSearch && isDemo) {
      storeSearch.placeholder = 'Szukaj aplikacji w ZSA Store (np. ZET, ZAS, ZCord, AI)...';
    }

    if (isDemo && el.statWastedTime) {
      el.statWastedTime.style.display = 'none';
    }
  }

  function applyTheme(theme) {
    document.body.classList.remove('theme-gold', 'theme-matrix');
    if (theme === 'gold') document.body.classList.add('theme-gold');
    else if (theme === 'matrix') document.body.classList.add('theme-matrix');

    if (el.themeOptions) {
      el.themeOptions.forEach(opt => {
        const t = opt.getAttribute('data-theme');
        opt.classList.toggle('active', t === theme || (theme === 'default' && t === 'default'));
      });
    }
  }

  // ------------------------------------------------------------------------
  // UI Renderers
  // ------------------------------------------------------------------------
  function renderAll() {
    renderTopBar();
    renderProfil();
    renderMarket();
    renderTrollingHub();
    renderExplorerBanner();
    renderDziennik();
    renderQuest();
    renderSettings();
    checkCurrentGameLock();
  }

  function formatMMSS(totalSec) {
    const s = Math.max(0, Math.floor(totalSec || 0));
    const m = Math.floor(s / 60);
    const r = s % 60;
    return `${m < 10 ? '0' : ''}${m}:${r < 10 ? '0' : ''}${r}`;
  }

  function renderWastedCounter() {
    if (!el.statWastedTime) return;
    if (state.isPremium || state.isUltra || state.isDemoPresentation) {
      el.statWastedTime.style.display = 'none';
    } else {
      el.statWastedTime.style.display = 'inline-flex';
      if (el.statWastedLabel) {
        el.statWastedLabel.textContent = `Stracono bez Premium: ${formatMMSS(wastedFreeSec)}`;
      }
    }
  }

  function getDisplayUserName() {
    const rawNick = (state.userName || '').trim();
    const isDefaultNick = !rawNick || rawNick === 'Uczeń ZSA' || rawNick === 'Uczeń 3B AT Prog';
    if (!isDefaultNick) return rawNick;
    if (state.librus && state.librus.isConnected && state.librus.studentDisplayName) {
      return state.librus.studentDisplayName;
    }
    return 'Uczeń ZSA';
  }

  function renderTopBar() {
    renderWastedCounter();
    if (el.statPoints) el.statPoints.textContent = `${state.points} pkt`;
    if (el.statCoins) el.statCoins.textContent = `${state.coins} Coins`;
    if (el.statRank) el.statRank.textContent = state.rankTitle;

    const isUltra = Boolean(state.isUltra || (state.subscription && isUltraPlanId(state.subscription.planId)));
    document.getElementById('indeks-plan-name').textContent = isUltra ? 'ULTRA' : state.isMax ? 'MAX' : state.isPremium ? 'Premium' : 'Free';
    const hasGoldAvatar = state.ownedMerch.includes('zloty_awatar') || state.isPremium || isUltra;
    if (el.profileAvatar) {
      el.profileAvatar.classList.toggle('is-vip', hasGoldAvatar);
      if (state.profileAvatarDataUrl) {
        el.profileAvatar.innerHTML = `<img src="${escapeHtml(state.profileAvatarDataUrl)}" alt="Awatar">`;
      } else {
        el.profileAvatar.innerHTML = icon(hasGoldAvatar ? 'crown' : 'user', 18);
      }
    }
    if (el.dziennikAvatar) {
      el.dziennikAvatar.classList.toggle('is-vip', hasGoldAvatar);
      el.dziennikAvatar.innerHTML = icon(hasGoldAvatar ? 'crown' : 'user', 26);
    }

    const isLibrusConnected = Boolean(state.librus && state.librus.isConnected);
    const displayUserName = getDisplayUserName();

    if (el.profileName) {
      el.profileName.textContent = displayUserName;
    }
    if (el.profileClass) {
      el.profileClass.textContent = isLibrusConnected && state.librus.className
        ? `Klasa: ${state.librus.className}`
        : 'Brak klasy — połącz Librus';
      el.profileClass.classList.toggle('is-linked', isLibrusConnected);
    }
    if (el.profileRank) el.profileRank.textContent = state.rankTitle;

    if (el.sysInfoLicense) {
      const clsStr = isLibrusConnected && state.librus.className ? state.librus.className : 'Brak przypisanej klasy';
      const planLabel = isUltra ? 'ZSA ULTRA' : state.isMax ? 'ZSA MAX' : (state.isPremium ? 'ZSA PREMIUM' : 'FREE');
      el.sysInfoLicense.textContent = `Licencja ZSA OS • ${planLabel} (${clsStr})`;
    }

    if (el.statPass) {
      if (state.isPremium || isUltra) {
        el.statPass.textContent = isUltra ? 'Przepustka: ULTRA' : 'Przepustka: VIP';
      } else if (state.aiPassRemainingSec > 0) {
        const m = Math.floor(state.aiPassRemainingSec / 60);
        const s = state.aiPassRemainingSec % 60;
        el.statPass.textContent = `AI: ${m}m ${s < 10 ? '0' : ''}${s}s`;
      } else {
        el.statPass.textContent = 'AI: Zablokowane';
      }
    }

    if (el.statPremium) {
      el.statPremium.classList.toggle('is-ultra', isUltra);
      if (isUltra) {
        el.statPremium.innerHTML = `${icon('crown', 14)} <span>ZSA ULTRA</span>`;
        el.statPremium.title = 'Aktywna subskrypcja ZSA ULTRA (10 urządzeń, Immunitet, Windows, Brak blokady Torrentów)';
      } else if (state.isPremium) {
        el.statPremium.innerHTML = `${icon('crown', 14)} <span>ZSA PREMIUM VIP</span>`;
        el.statPremium.title = 'Wszystkie przywileje VIP aktywne';
      } else {
        el.statPremium.innerHTML = `${icon('crown', 14)} <span>Kup ZSA PREMIUM</span>`;
        el.statPremium.title = 'Sprawdź plany Miesięczny, Roczny (-40%) oraz ZSA ULTRA';
      }
    }

    if (el.payCoinsCurrent) {
      el.payCoinsCurrent.textContent = `${state.coins} Coins`;
    }
  }

  // ------------------------------------------------------------------------
  // TAB 0: PROFIL (KONTO ZSA OS 9.4.2 — AVATAR, 2FA, SUBSKRYPCJA, ZSA SYNCHRONIZACJA)
  // ------------------------------------------------------------------------
  function makeSvgDataUrl(svg) {
    return 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
  }

  const PRESET_AVATARS = [
    {
      id: 'indeks_kobalt',
      label: 'Indeks Kobalt',
      url: makeSvgDataUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 160"><rect width="160" height="160" fill="#F5F2E8"/><rect x="8" y="8" width="144" height="144" fill="none" stroke="#2648C7" stroke-width="4"/><path d="M24 24 L136 24 L136 52 L92 96 L64 96 L98 62 L24 62 Z" fill="#2648C7"/><path d="M136 136 L24 136 L24 108 L68 64 L96 64 L62 98 L136 98 Z" fill="#222421"/></svg>')
    },
    {
      id: 'indeks_architekt',
      label: 'Siatka Architekta',
      url: makeSvgDataUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 160"><rect width="160" height="160" fill="#222421"/><path d="M0 40 H160 M0 80 H160 M0 120 H160 M40 0 V160 M80 0 V160 M120 0 V160" stroke="#3A3D37" stroke-width="1.5"/><rect x="40" y="40" width="80" height="80" fill="none" stroke="#F5F2E8" stroke-width="4"/><rect x="56" y="56" width="48" height="48" fill="#2648C7"/><rect x="72" y="72" width="16" height="16" fill="#F5F2E8"/></svg>')
    },
    {
      id: 'indeks_mans_gold',
      label: ' Pieczęć MANS Złoto',
      url: makeSvgDataUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 160"><rect width="160" height="160" fill="#1A1814"/><rect x="10" y="10" width="140" height="140" fill="none" stroke="#D4AF37" stroke-width="3"/><polygon points="28,112 40,48 68,78 80,38 92,78 120,48 132,112" fill="#D4AF37"/><rect x="28" y="118" width="104" height="12" fill="#F5F2E8"/></svg>')
    },
    {
      id: 'indeks_terminal',
      label: 'Terminal INF.03',
      url: makeSvgDataUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 160"><rect width="160" height="160" fill="#061009"/><rect x="8" y="8" width="144" height="144" fill="none" stroke="#22C55E" stroke-width="3"/><polyline points="34 52 68 80 34 108" fill="none" stroke="#22C55E" stroke-width="11" stroke-linecap="square" stroke-linejoin="miter"/><rect x="80" y="98" width="46" height="11" fill="#4ADE80"/><rect x="34" y="24" width="92" height="5" fill="#14532D"/></svg>')
    },
    {
      id: 'indeks_monogram',
      label: 'Monogram Edytorski',
      url: makeSvgDataUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 160"><rect width="160" height="160" fill="#2648C7"/><rect x="14" y="14" width="132" height="132" fill="none" stroke="#F5F2E8" stroke-width="3"/><rect x="28" y="28" width="44" height="44" fill="#F5F2E8"/><rect x="88" y="28" width="44" height="44" fill="none" stroke="#F5F2E8" stroke-width="4"/><rect x="28" y="88" width="104" height="44" fill="#222421"/><text x="80" y="118" font-family="Segoe UI,sans-serif" font-size="24" font-weight="800" fill="#F5F2E8" text-anchor="middle" letter-spacing="3">ZSA</text></svg>')
    },
    {
      id: 'indeks_karmazyn',
      label: 'Stempel Karmazyn',
      url: makeSvgDataUrl('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 160 160"><rect width="160" height="160" fill="#F5F2E8"/><rect x="12" y="12" width="136" height="136" fill="none" stroke="#222421" stroke-width="3"/><polygon points="24,136 136,24 136,64 64,136" fill="#B91C1C"/><rect x="24" y="24" width="48" height="48" fill="#222421"/><rect x="100" y="100" width="36" height="36" fill="#2648C7"/></svg>')
    }
  ];

  function getInitials(name) {
    const clean = String(name || 'UZ').trim();
    if (!clean) return 'UZ';
    const parts = clean.split(/\s+/).filter(Boolean);
    if (parts.length >= 2) return (parts[0][0] + parts[1][0]).toUpperCase();
    return clean.slice(0, 2).toUpperCase();
  }

  function resizeAvatarFile(file, callback) {
    if (!file) return;
    const reader = new FileReader();
    reader.onload = function () {
      const img = new Image();
      img.onload = function () {
        const size = 160;
        const canvas = document.createElement('canvas');
        canvas.width = size;
        canvas.height = size;
        const ctx = canvas.getContext('2d');
        const minSide = Math.min(img.width, img.height);
        const sx = Math.floor((img.width - minSide) / 2);
        const sy = Math.floor((img.height - minSide) / 2);
        ctx.drawImage(img, sx, sy, minSide, minSide, 0, 0, size, size);

        let dataUrl = '';
        try {
          dataUrl = canvas.toDataURL('image/webp', 0.78);
        } catch (e) {
          dataUrl = '';
        }
        if (!dataUrl || !dataUrl.startsWith('data:image/webp') || dataUrl.length > 66000) {
          let q = 0.76;
          do {
            dataUrl = canvas.toDataURL('image/jpeg', q);
            q -= 0.12;
          } while (dataUrl.length > 66000 && q > 0.25);
        }
        callback(dataUrl);
      };
      img.onerror = function () {
        showToast('Nie udało się wczytać wybranego obrazu.', 'alert');
      };
      img.src = reader.result;
    };
    reader.readAsDataURL(file);
  }

  function updateProfilSessionCountdown() {
    if (!el.profilSessionCountdown || !el.profilSessionBadge) return;
    if (!state.librus || !state.librus.isConnected || !state.accountSessionExpiresAt) {
      el.profilSessionCountdown.textContent = '40:00';
      el.profilSessionBadge.classList.remove('is-warning');
      return;
    }
    const expMs = new Date(state.accountSessionExpiresAt).getTime();
    const diffSec = Math.max(0, Math.floor((expMs - Date.now()) / 1000));
    el.profilSessionCountdown.textContent = formatMMSS(diffSec);
    el.profilSessionBadge.classList.toggle('is-warning', diffSec <= 300);
  }

  function renderProfil() {
    if (!el.profilGuestView || !el.profilConnectedView) return;
    const connected = Boolean(state.librus && state.librus.isConnected);
    el.profilGuestView.style.display = connected ? 'none' : 'block';
    el.profilConnectedView.style.display = connected ? 'flex' : 'none';
    if (!connected) return;

    const studentName = getDisplayUserName();
    const className = state.librus.className || 'Brak klasy';
    const schoolName = state.librus.schoolName || 'Akademickie Technikum MANS w Łomży';

    if (el.profilStudentName) el.profilStudentName.textContent = studentName;
    if (el.profilStudentClass) el.profilStudentClass.textContent = `Klasa: ${className} • ${schoolName}`;
    if (el.profilNickEditRow) {
      el.profilNickEditRow.style.display = profilEditingNick ? 'flex' : 'none';
    }
    if (el.btnProfilEditNick) {
      el.btnProfilEditNick.style.display = profilEditingNick ? 'none' : 'inline-flex';
    }
    if (el.profilTrialStatus) {
      if (state.isTrialActive) {
        el.profilTrialStatus.textContent = 'Okres próbny 10 min: AKTYWNY (ZSA Premium)';
        el.profilTrialStatus.classList.add('is-active');
      } else if (state.trialUsed) {
        el.profilTrialStatus.textContent = 'Okres próbny 10 min: Wykorzystany';
        el.profilTrialStatus.classList.remove('is-active');
      } else {
        el.profilTrialStatus.textContent = 'Okres próbny 10 min: Dostępny (ZSA Premium)';
        el.profilTrialStatus.classList.remove('is-active');
      }
    }

    if (el.profilAvatarPreview) {
      if (state.profileAvatarDataUrl) {
        el.profilAvatarPreview.innerHTML = `<img src="${escapeHtml(state.profileAvatarDataUrl)}" alt="Awatar ucznia">`;
      } else {
        el.profilAvatarPreview.textContent = getInitials(studentName);
      }
    }

    if (el.profilAvatarPresets && el.profilAvatarPresets.childElementCount === 0) {
      el.profilAvatarPresets.innerHTML = PRESET_AVATARS.map(p => `
        <button type="button" class="profil-preset-btn" data-preset-id="${escapeHtml(p.id)}" title="${escapeHtml(p.label)}">
          <img src="${escapeHtml(p.url)}" alt="${escapeHtml(p.label)}">
        </button>
      `).join('');
      el.profilAvatarPresets.querySelectorAll('.profil-preset-btn').forEach(btn => {
        btn.onclick = () => {
          const found = PRESET_AVATARS.find(x => x.id === btn.getAttribute('data-preset-id'));
          if (!found) return;
          state.profileAvatarDataUrl = found.url;
          window.ZsaBridge.send('profile_set_avatar', { avatarDataUrl: found.url });
          renderTopBar();
          renderProfil();
          showToast(`Ustawiono awatar: ${found.label}`, 'user');
        };
      });
    }

    updateProfilSessionCountdown();

    // 2FA section
    const twoFaOn = Boolean(state.accountTwoFactorEnabled);
    if (el.profil2faStatusPill) {
      el.profil2faStatusPill.textContent = twoFaOn ? 'WŁĄCZONE (2FA)' : 'WYŁĄCZONE';
      el.profil2faStatusPill.className = 'profil-status-pill ' + (twoFaOn ? 'on' : 'off');
    }
    if (el.profil2faOffBox) el.profil2faOffBox.style.display = twoFaOn ? 'none' : 'block';
    if (el.profil2faOnBox) el.profil2faOnBox.style.display = twoFaOn ? 'block' : 'none';
    if (twoFaOn && el.profil2faSetupBox) el.profil2faSetupBox.style.display = 'none';

    // Subscription section
    const sub = state.subscription || {};
    const rawPlanId = sub.planId || (state.isUltra ? 'ultra_annual' : (state.isPremium ? 'monthly' : 'free'));
    const isUltra = Boolean(state.isUltra || isUltraPlanId(rawPlanId));
    const isPrem = Boolean(state.isPremium || rawPlanId === 'monthly' || rawPlanId === 'annual');
    const maxDevices = sub.maxDevices || (isUltra ? 10 : state.isMax ? 5 : rawPlanId === 'annual' ? 3 : rawPlanId === 'monthly' ? 2 : 1);

    if (el.profilPlanPill) {
      el.profilPlanPill.textContent = isUltra ? 'ULTRA' : state.isMax ? 'MAX' : (isPrem ? 'PREMIUM' : 'FREE');
      el.profilPlanPill.className = 'profil-plan-pill' + (isUltra ? ' is-ultra' : (isPrem ? ' is-premium' : ''));
    }
    if (el.profilPlanTitle) {
      el.profilPlanTitle.textContent = isUltra
        ? 'ZSA ULTRA (Flagowy • Pełne uprawnienia)'
        : state.isMax ? 'ZSA MAX' : (isPrem ? (rawPlanId === 'annual' ? 'ZSA PREMIUM Roczny (-40%)' : 'ZSA PREMIUM Miesięczny') : 'Plan Darmowy (FREE)');
    }
    if (el.profilPlanExpiry) {
      el.profilPlanExpiry.textContent = sub.expiresAt
        ? `Ważny do: ${formatTimestamp(sub.expiresAt)} • Limit urządzeń: ${maxDevices}`
        : `Limit urządzeń: ${maxDevices} • Brak aktywnej daty wygaśnięcia`;
    }
    if (el.profilPlanBenefits) {
      const perks = isUltra
        ? ['0ms VIP Turbo & ZERO reklam', 'Pełny immunitet na trollingi + ALL PCs', 'Dostęp do zwykłego Windowsa + zwolnienie z blokady Torrentów', `Limit aż ${maxDevices} urządzeń w ZSA Synchronizacji`]
        : (isPrem
          ? ['0ms VIP Turbo & ZERO reklam', 'Moneta restartu CoinFlip WYŁĄCZONA', 'Uczciwe egzaminy INF.03 / INF.04 + wszystkie 5 gier', `Limit ${maxDevices} urządzeń w ZSA Synchronizacji`]
          : ['Darmowy dostęp do ZSA Hub, Fiszkownika i Librusa', 'ZSA Synchronizacja profilu i historii zakupów', 'Przejdź na PREMIUM lub ULTRA w ZSA Market, aby usunąć reklamy i SpeedThrottle']);
      el.profilPlanBenefits.innerHTML = perks.map(p => `<li>${icon('check', 14)}<span>${escapeHtml(p)}</span></li>`).join('');
    }

    // Inventory & Purchase History
    if (el.profilInvCoins) el.profilInvCoins.textContent = `${state.coins} Coins`;
    if (el.profilInvPasses) {
      if (isUltra) el.profilInvPasses.textContent = 'Stała ULTRA';
      else if (isPrem) el.profilInvPasses.textContent = 'Stała VIP';
      else {
        const parts = [];
        if (state.aiPassRemainingSec > 0) parts.push(`AI ${formatMMSS(state.aiPassRemainingSec)}`);
        if (state.gamesPassRemainingSec > 0) parts.push(`Gry ${formatMMSS(state.gamesPassRemainingSec)}`);
        el.profilInvPasses.textContent = parts.length ? parts.join(' • ') : 'Brak';
      }
    }
    if (el.profilInvTrolls) {
      const tq = state.trollQuota || {};
      el.profilInvTrolls.textContent = `${tq.bonusTrollOneCredits || 0} (1 PC) • ${tq.bonusTrollAllCredits || 0} (ALL)`;
    }
    if (el.profilOwnedItems) {
      const items = [];
      (state.ownedMerch || []).forEach(id => {
        const m = (state.catalog.merch || []).find(x => x.id === id);
        items.push(m ? m.name : id);
      });
      (state.ownedGames || []).forEach(id => {
        const g = (state.catalog.games || []).find(x => x.id === id);
        items.push(g ? `Gra: ${g.name}` : `Gra: ${id}`);
      });
      el.profilOwnedItems.innerHTML = items.length
        ? items.map(name => `<span class="profil-owned-chip">${escapeHtml(name)}</span>`).join('')
        : '<span class="profil-mini-label">Brak posiadanych przedmiotów.</span>';
    }
    if (el.profilPurchaseHistory) {
      const hist = Array.isArray(state.purchaseHistory) ? state.purchaseHistory : [];
      if (hist.length === 0) {
        el.profilPurchaseHistory.innerHTML = '<span class="profil-mini-label">Brak zarejestrowanych zakupów lub pakietów.</span>';
      } else {
        el.profilPurchaseHistory.innerHTML = hist.slice(0, 20).map(entry => {
          const text = typeof entry === 'string'
            ? entry
            : `${entry.title || entry.itemName || entry.grantType || 'Zakup'}${entry.reason ? ` — ${entry.reason}` : ''}`;
          const dateStr = (entry && (entry.timestamp || entry.createdAt || entry.date))
            ? formatTimestamp(entry.timestamp || entry.createdAt || entry.date)
            : '';
          return `
            <div class="profil-history-row">
              <span>${escapeHtml(text)}</span>
              ${dateStr ? `<span class="profil-history-date tabular-nums">${escapeHtml(dateStr)}</span>` : ''}
            </div>
          `;
        }).join('');
      }
    }

    // Cloud Bound Devices
    const devices = Array.isArray(state.boundDevices) ? state.boundDevices : [];
    if (el.profilDevicesHeading) {
      el.profilDevicesHeading.innerHTML = `${icon('monitor', 16)} Moje urządzenia (ZSA Synchronizacja) — ${devices.length} / ${maxDevices}`;
    }
    if (el.profilDevicesList) {
      if (devices.length === 0) {
        el.profilDevicesList.innerHTML = '<div class="profil-mini-label">Brak powiązanych stanowisk w ZSA Synchronizacji. Kliknij „Synchronizuj teraz”.</div>';
      } else {
        el.profilDevicesList.innerHTML = devices.map(dev => {
          const devId = dev.deviceId || dev.id || '';
          const host = dev.hostName || dev.deviceName || devId || 'Komputer ZSA';
          const lastSeen = dev.lastSeenAt || dev.boundAt || '';
          return `
            <div class="profil-device-row">
              <div class="profil-device-info">
                <div class="profil-device-name">${escapeHtml(host)}</div>
                <div class="profil-device-meta tabular-nums">${escapeHtml(devId)}${lastSeen ? ` • ${escapeHtml(formatTimestamp(lastSeen))}` : ''}</div>
              </div>
              <button type="button" class="zsa-btn zsa-btn-danger zsa-btn-sm btn-profil-unlink" data-device-id="${escapeHtml(devId)}">
                <span>Odłącz</span>
              </button>
            </div>
          `;
        }).join('');
        el.profilDevicesList.querySelectorAll('.btn-profil-unlink').forEach(btn => {
          btn.onclick = () => {
            const devId = btn.getAttribute('data-device-id');
            if (!devId) return;
            window.ZsaBridge.send('unlink_device', { deviceId: devId });
            showToast(`Odłączanie urządzenia ${devId}...`, 'monitor');
          };
        });
      }
    }
  }

  function isGameFree(g) {
    return Boolean(g.free || g.isFree);
  }

  function getCoinTierPrice(tierId) {
    const prices = state.coinPrices || DEFAULT_COIN_PRICES;
    return Number(prices[tierId] || DEFAULT_COIN_PRICES[tierId] || 2400);
  }

  function getCoinTierLabel(tierId) {
    return COIN_TIER_LABELS[tierId] || tierId;
  }

  function animateBillingPriceSwitch() {
    if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
    document.querySelectorAll('.tier-price, .zsend-addon-price').forEach(node => {
      node.classList.remove('indeks-price-pop');
      void node.offsetWidth;
      node.classList.add('indeks-price-pop');
    });
  }

  function renderMarket() {
    const sub = state.subscription || {};
    const rawPlanId = sub.planId || (state.isUltra ? 'ultra_annual' : (state.isMax ? 'max_annual' : (state.isPremium ? 'monthly' : 'free')));
    const isUltraPlan = Boolean(state.isUltra || isUltraPlanId(rawPlanId));
    const isMaxOnlyPlan = Boolean(!isUltraPlan && (state.isMax || isMaxPlanId(rawPlanId)));
    const isPremiumOnlyPlan = Boolean(!isUltraPlan && !isMaxOnlyPlan && (rawPlanId === 'monthly' || rawPlanId === 'annual' || state.isPremium));
    const maxDevices = sub.maxDevices || (isUltraPlan ? 10 : isMaxOnlyPlan ? 5 : rawPlanId === 'annual' ? 3 : rawPlanId === 'monthly' ? 2 : 1);
    const effectiveZcordTier = isUltraPlan ? 'max' : String(state.zcordTier || 'free').toLowerCase();

    if (el.marketActiveSubCard) {
      el.marketActiveSubCard.classList.toggle('is-premium', isPremiumOnlyPlan || isMaxOnlyPlan);
      el.marketActiveSubCard.classList.toggle('is-ultra', isUltraPlan);
    }
    if (el.marketSubTitle && el.marketSubMeta) {
      if (isUltraPlan) {
        const cycleLbl = rawPlanId === 'ultra_monthly' ? 'MIESIĘCZNY' : 'ROCZNY (-40%)';
        el.marketSubTitle.textContent = `ZSA ULTRA — ALL-IN-ONE ${cycleLbl} (${maxDevices} PC • +25% COINS)`;
        el.marketSubMeta.textContent = `Wszystko z MAX + ZET PRO, ZCord MAX i ZSA Store PRO w cenie • 25/5h, 100/tydz.${sub.expiresAt ? ` • Ważny do: ${formatTimestamp(sub.expiresAt)}` : ''}${sub.licenseKeyMasked ? ` • Klucz: ${sub.licenseKeyMasked}` : ''}`;
      } else if (isMaxOnlyPlan) {
        const cycleLbl = rawPlanId === 'max_monthly' ? 'MIESIĘCZNY' : 'ROCZNY (-40%)';
        el.marketSubTitle.textContent = `ZSA MAX ${cycleLbl} (${maxDevices} PC • IMMUNITET)`;
        el.marketSubMeta.textContent = `Immunitet • Dostęp do Windows • Brak blokady Torrentów • Cichy Veyon • Trolling 10/5h, 40/tydz.${sub.expiresAt ? ` • Ważny do: ${formatTimestamp(sub.expiresAt)}` : ''}`;
      } else if (rawPlanId === 'annual') {
        el.marketSubTitle.textContent = `ZSA PREMIUM ROCZNY (${maxDevices} PC • -40%)`;
        el.marketSubMeta.textContent = `0ms VIP Turbo • ZERO reklam • CoinFlip OFF • Uczciwe egzaminy • Trolling 4/5h${sub.expiresAt ? ` • Ważny do: ${formatTimestamp(sub.expiresAt)}` : ''}`;
      } else if (rawPlanId === 'monthly' || isPremiumOnlyPlan) {
        el.marketSubTitle.textContent = `ZSA PREMIUM MIESIĘCZNY (${maxDevices} PC)`;
        el.marketSubMeta.textContent = `0ms VIP Turbo • ZERO reklam • CoinFlip OFF • Uczciwe egzaminy • Trolling 2/5h${sub.expiresAt ? ` • Ważny do: ${formatTimestamp(sub.expiresAt)}` : ''}`;
      } else {
        el.marketSubTitle.textContent = 'PLAN DARMOWY (Free • 1 PC)';
        el.marketSubMeta.textContent = 'SpeedThrottle 5-7s • Reklamy • CoinFlip 33.3% co 10 min • ZET Free (150 KB/s) • ZCord Free';
      }
    }

    if (el.btnTrialPremium) {
      const isLibrusConnected = Boolean(state.librus && state.librus.isConnected);
      const hasPaidPlan = Boolean(isUltraPlan || isMaxOnlyPlan || (isPremiumOnlyPlan && !state.isTrialActive));
      const trialUsed = Boolean(state.trialUsed);
      const isTrialActive = Boolean(state.isTrialActive);
      const labelSpan = el.btnTrialPremium.querySelector('span');
      if (isTrialActive) {
        el.btnTrialPremium.disabled = true;
        if (labelSpan) labelSpan.textContent = 'Okres próbny 10 min aktywny';
      } else if (trialUsed) {
        el.btnTrialPremium.disabled = true;
        if (labelSpan) labelSpan.textContent = 'Okres próbny 10 min wykorzystany';
      } else if (hasPaidPlan) {
        el.btnTrialPremium.disabled = true;
        if (labelSpan) labelSpan.textContent = 'Aktywny plan płatny';
      } else if (!isLibrusConnected) {
        el.btnTrialPremium.disabled = true;
        if (labelSpan) labelSpan.textContent = 'Zaloguj się przez Librus (test 10 min)';
      } else {
        el.btnTrialPremium.disabled = false;
        if (labelSpan) labelSpan.textContent = 'Darmowy trial ZSA Premium (10 min)';
      }
    }

    if (el.billingToggleBtns) {
      el.billingToggleBtns.forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-cycle') === selectedBillingCycle);
      });
    }

    // Dynamic 4-tier cards + ZET PRO + ZCord Plus/Pro/Max bound to Monthly / Annual (-40%) toggle
    const isAnnual = (selectedBillingCycle === 'annual');
    const toggleSavingsRow = (id, show) => {
      const row = document.getElementById(id);
      if (row) row.classList.toggle('is-hidden', !show);
    };

    const premPlanId = isAnnual ? 'annual' : 'monthly';
    const premPriceEl = document.getElementById('premium-tier-price');
    const premCapEl = document.getElementById('premium-tier-caption');
    const premBtnEl = document.getElementById('btn-open-pay-premium');
    if (premPriceEl) premPriceEl.textContent = isAnnual ? '11,99 zł' : '19,99 zł';
    if (premCapEl) premCapEl.textContent = isAnnual
      ? 'Rozliczane rocznie: 143,88 zł / rok • 3 PC • kod ZSA2026'
      : `Rozliczane co miesiąc • 2 PC • lub ${formatIntPL(getCoinTierPrice('premium'))} Coins`;
    if (premBtnEl) premBtnEl.dataset.plan = premPlanId;
    toggleSavingsRow('premium-tier-savings-row', isAnnual);

    for (const tier of ['max', 'ultra']) {
      const planId = tier + (isAnnual ? '_annual' : '_monthly');
      const meta = PLAN_META[planId];
      const priceEl = document.getElementById(tier + '-tier-price');
      const capEl = document.getElementById(tier + '-tier-caption');
      const btnEl = document.getElementById('btn-open-pay-' + tier);
      if (priceEl) priceEl.textContent = meta.priceLabel.split(' (')[0].replace('/mies.', '');
      if (capEl) {
        capEl.textContent = isAnnual
          ? (tier === 'max' ? 'Rozliczane rocznie: 287,88 zł / rok • 5 PC • kod ZSA2026' : 'Rozliczane rocznie: 431,88 zł / rok • taniej niż osobno!')
          : (tier === 'max' ? `Rozliczane co miesiąc • 5 PC • lub ${formatIntPL(getCoinTierPrice('max'))} Coins` : `Rozliczane co miesiąc • 10 PC • lub ${formatIntPL(getCoinTierPrice('ultra'))} Coins`);
      }
      if (btnEl) btnEl.dataset.plan = planId;
      toggleSavingsRow(tier + '-tier-savings-row', isAnnual);
    }

    const zsendPlanId = isAnnual ? 'zsend_pro_annual' : 'zsend_pro_monthly';
    const zsendPriceEl = document.getElementById('zsend-tier-price');
    const zsendCapEl = document.getElementById('zsend-tier-caption');
    const zsendBtnEl = document.getElementById('btn-open-pay-zsend');
    if (zsendPriceEl) zsendPriceEl.textContent = isAnnual ? '5,99 zł' : '9,99 zł';
    if (zsendCapEl) zsendCapEl.textContent = isAnnual
      ? `Rozliczane rocznie: 71,88 zł / rok • ${formatIntPL(getCoinTierPrice('zet_pro'))} Coins (30 dni)`
      : `Rozliczane co miesiąc • ${formatIntPL(getCoinTierPrice('zet_pro'))} Coins (30 dni)`;
    if (zsendBtnEl) zsendBtnEl.dataset.plan = zsendPlanId;
    toggleSavingsRow('zsend-tier-savings-row', isAnnual);

    // ZCord Plus / Pro / Max pricing & active state
    const zcordDefs = [
      { key: 'plus', monthly: '7,99 zł', annual: '4,79 zł', annualTotal: 'Rozliczane rocznie: 57,48 zł / rok', monthlyCap: 'Rozliczane co miesiąc • lub 950 Coins (30 dni)' },
      { key: 'pro',  monthly: '14,99 zł', annual: '8,99 zł', annualTotal: 'Rozliczane rocznie: 107,88 zł / rok', monthlyCap: 'Rozliczane co miesiąc • lub 1 800 Coins (30 dni)' },
      { key: 'max',  monthly: '24,99 zł', annual: '14,99 zł', annualTotal: 'Rozliczane rocznie: 179,88 zł / rok', monthlyCap: 'Rozliczane co miesiąc • lub 3 000 Coins (30 dni)' }
    ];
    zcordDefs.forEach(z => {
      const pEl = document.getElementById(`zcord-${z.key}-price`);
      const cEl = document.getElementById(`zcord-${z.key}-caption`);
      const bEl = document.getElementById(`btn-stripe-zcord-${z.key}`);
      if (pEl) pEl.textContent = isAnnual ? z.annual : z.monthly;
      if (cEl) cEl.textContent = isAnnual ? z.annualTotal : z.monthlyCap;
      if (bEl) bEl.dataset.plan = `zcord_${z.key}_${isAnnual ? 'annual' : 'monthly'}`;
      toggleSavingsRow(`zcord-${z.key}-savings-row`, isAnnual);
    });
    if (el.zcordMarketStatusPill) {
      const label = effectiveZcordTier === 'max'
        ? (isUltraPlan ? 'AKTYWNY: ZCORD MAX (ZSA ULTRA)' : 'AKTYWNY: ZCORD MAX')
        : (effectiveZcordTier === 'pro' ? 'AKTYWNY: ZCORD PRO' : (effectiveZcordTier === 'plus' ? 'AKTYWNY: ZCORD PLUS' : 'PLAN ZCORD: FREE'));
      el.zcordMarketStatusPill.textContent = label;
      el.zcordMarketStatusPill.classList.toggle('is-active', effectiveZcordTier !== 'free');
    }
    document.querySelectorAll('.zcord-tier-card').forEach(card => {
      const t = card.getAttribute('data-zcord-tier');
      card.classList.toggle('is-current-plan', t === effectiveZcordTier);
    });

    // Update all "Kup za ZSA Coins" buttons with live coin prices & balance state
    document.querySelectorAll('.btn-buy-sub-coins').forEach(btn => {
      const tierId = btn.getAttribute('data-coin-tier');
      if (!tierId) return;
      const cost = getCoinTierPrice(tierId);
      const span = btn.querySelector('span');
      if (span) span.textContent = `Kup za ${formatIntPL(cost)} Coins`;
      const canAfford = state.coins >= cost;
      btn.classList.toggle('is-affordable', canAfford);
      btn.title = canAfford
        ? `Aktywuj ${getCoinTierLabel(tierId)} (30 dni) za ${formatIntPL(cost)} ZSA Coins`
        : `Wymagane ${formatIntPL(cost)} Coins (masz ${formatIntPL(state.coins)} Coins)`;
    });

    if (el.tierCards) {
      el.tierCards.forEach(card => {
        const p = card.getAttribute('data-plan');
        const isCurrent = (p === 'ultra')
          ? isUltraPlan
          : (p === 'max'
            ? isMaxOnlyPlan
            : (p === 'premium' ? isPremiumOnlyPlan : (!isUltraPlan && !isMaxOnlyPlan && !isPremiumOnlyPlan && p === 'free')));
        card.classList.toggle('is-current-plan', isCurrent);
      });
    }

    renderStore();

    if (el.merchGrid) {
      el.merchGrid.innerHTML = state.catalog.merch.map(item => {
        const isOwned = state.ownedMerch.includes(item.id);
        const canAfford = state.coins >= item.priceCoins;
        const iconSvg = getProductSvg(item.iconType);
        const descText = item.description || item.desc || '';

        let badgeHtml = '';
        if (item.isConsumable) {
          const count = item.id === 'tarcza_anty_kontraktowa'
            ? state.shieldCount
            : (item.id === 'zwolnienie_egzamin' ? state.examSkipTokens : 0);
          badgeHtml = `<span class="merch-badge-consumable">${count > 0 ? `POSIADANE: ${count}` : 'JEDNORAZOWY'}</span>`;
        }

        let buttonHtml = '';
        if (isOwned && !item.isConsumable) {
          buttonHtml = `<button class="zsa-btn zsa-btn-secondary zsa-btn-sm" disabled>${icon('check', 13)} Posiadane</button>`;
        } else if (item.isConsumable && isOwned) {
          buttonHtml = `<button class="zsa-btn zsa-btn-primary zsa-btn-sm btn-buy-merch" data-id="${escapeHtml(item.id)}" ${canAfford ? '' : 'disabled'}>Kup więcej (${item.priceCoins} C)</button>`;
        } else {
          buttonHtml = `<button class="zsa-btn zsa-btn-primary zsa-btn-sm btn-buy-merch" data-id="${escapeHtml(item.id)}" ${canAfford ? '' : 'disabled'}>Kup</button>`;
        }

        return `
          <div class="merch-card">
            ${badgeHtml}
            <div class="merch-img-wrapper">${iconSvg}</div>
            <div class="merch-title">${escapeHtml(item.name)}</div>
            <div class="merch-desc">${escapeHtml(descText)}</div>
            <div class="merch-footer">
              <span class="merch-price">${icon('coin', 14)} ${item.priceCoins} Coins</span>
              ${buttonHtml}
            </div>
          </div>
        `;
      }).join('');

      el.merchGrid.querySelectorAll('.btn-buy-merch').forEach(btn => {
        btn.onclick = function () { buyMerch(this.getAttribute('data-id')); };
      });
    }

    if (el.marketGamesGrid) {
      el.marketGamesGrid.innerHTML = state.catalog.games.map(g => {
        const free = isGameFree(g);
        const isOwned = free || state.isPremium || state.ownedGames.includes(g.id);
        const canAfford = state.coins >= g.priceCoins;
        const descText = g.description || g.desc || '';

        return `
          <div class="merch-card">
            <div class="merch-img-wrapper">${getGameSvg(g.id)}</div>
            <div class="merch-title">${escapeHtml(g.name)}</div>
            <div class="merch-desc">${escapeHtml(descText)}</div>
            <div class="merch-footer">
              <span class="merch-price">${free ? 'Darmowa' : `${icon('coin', 14)} ${g.priceCoins} Coins`}</span>
              ${isOwned
                ? `<button class="zsa-btn zsa-btn-gold zsa-btn-sm btn-launch-game" data-id="${escapeHtml(g.id)}">${icon('play', 13)} Graj</button>`
                : `<button class="zsa-btn zsa-btn-primary zsa-btn-sm btn-buy-game" data-id="${escapeHtml(g.id)}" ${canAfford ? '' : 'disabled'}>Odblokuj</button>`
              }
            </div>
          </div>
        `;
      }).join('');

      el.marketGamesGrid.querySelectorAll('.btn-buy-game').forEach(btn => {
        btn.onclick = function () { buyGame(this.getAttribute('data-id')); };
      });

      el.marketGamesGrid.querySelectorAll('.btn-launch-game').forEach(btn => {
        btn.onclick = function () {
          const gameId = this.getAttribute('data-id');
          switchTab('games');
          switchGame(gameId);
        };
      });
    }

    if (el.collectionGrid) {
      if (state.ownedMerch.length === 0) {
        el.collectionGrid.innerHTML = '<div style="color: var(--zsa-text-muted); font-size: 13px;">Nie posiadasz jeszcze żadnych gadżetów ZSA. Sprawdź katalog powyżej.</div>';
      } else {
        el.collectionGrid.innerHTML = state.ownedMerch.map(id => {
          const def = state.catalog.merch.find(m => m.id === id) || { name: id, iconType: 'sticker' };
          return `
            <div class="collection-badge-item">
              ${icon(getMerchIconName(def.iconType), 15)}
              <span>${escapeHtml(def.name)}</span>
            </div>
          `;
        }).join('');
      }
    }
  }

  // ------------------------------------------------------------------------
  // ZSA Store (GitHub App Store + ZET)
  // ------------------------------------------------------------------------
  function requestStoreCatalog() {
    window.ZsaBridge.send('store_get_catalog', {});
  }

  function setStoreBanner(message, isError) {
    if (!el.storeStatusBanner) return;
    if (!message) {
      el.storeStatusBanner.style.display = 'none';
      return;
    }
    el.storeStatusBanner.textContent = message;
    el.storeStatusBanner.className = 'store-status-banner ' + (isError ? 'is-err' : 'is-ok');
    el.storeStatusBanner.style.display = 'block';
  }

  // ------------------------------------------------------------------------
  // ZSA STORE 2.0 (ZET, ZTV, ZAS, ZCORD — SEARCH, CATEGORIES, DETAIL VIEW, REVIEWS)
  // ------------------------------------------------------------------------
  let storeSearchQuery = '';
  let storeActiveCategory = 'all';
  let storeSelectedAppId = null;
  let storeReviewRating = 5;

  function normalizeStoreAppId(rawId) {
    const id = String(rawId || '').trim().toLowerCase();
    if (id === 'zsendanywhere' || id === 'zet') return 'zet';
    if (id === 'ztv') return 'ztv';
    if (id === 'zas') return 'zas';
    if (id === 'zcord') return 'zcord';
    return id;
  }

  const STORE_APPS_META = [
    {
      appId: 'zet',
      name: 'ZET',
      tagline: 'Przesyłanie plików',
      category: 'tools',
      categoryLabel: 'Narzędzia',
      source: 'zsa-team/ZSA-OS · ZET.exe',
      size: '~18 MB',
      defaultRating: 4.8,
      logoSvg: '<svg class="indeks-logo-svg" viewBox="0 0 64 48" width="44" height="33" focusable="false"><path fill="currentColor" d="M 2,3 L 57,3 L 57,11 L 47,21 L 32,21 L 40,13 L 2,13 Z"/><path fill="currentColor" d="M 62,45 L 7,45 L 7,37 L 17,27 L 32,27 L 24,35 L 62,35 Z"/></svg>',
      description: 'Błyskawiczne przesyłanie plików między komputerami w pracowni oraz telefonem a PC za pomocą 6-cyfrowego kodu jednorazowego lub kodu QR. Bez logowania i bez kabli USB.',
      highlights: [
        'Transfer PC ↔ PC oraz Telefon ↔ PC kodem 6-cyfrowym lub QR',
        'Szyfrowane przesyłanie plików z automatycznym wygasaniem',
        'Tryb ZET PRO (w cenie ZSA ULTRA) znosi limit 150 KB/s',
        'Natywna aplikacja Windows w stylu Indeks (0px)'
      ],
      screenshots: [
        {
          caption: 'Wysyłanie kodem 6-cyfrowym',
          html: '<div style="display:flex;justify-content:space-between;font-family:var(--zsa-font-mono);font-size:10px;color:var(--zsa-text-dim)"><span>ZET v9.4.2</span><span>TRANSFER</span></div><div style="text-align:center;font-family:var(--zsa-font-mono);font-size:22px;font-weight:800;letter-spacing:4px;color:var(--zsa-orange);border:1px solid var(--zsa-border);padding:8px 0;background:var(--zsa-surface)">482 917</div><div style="display:flex;justify-content:space-between;font-size:10px;color:var(--zsa-text-muted)"><span>projekt_inf03.zip</span><span>14,2 MB</span></div>'
        },
        {
          caption: 'Odbiór przez QR z telefonu',
          html: '<div style="display:flex;gap:10px;align-items:center;height:100%"><div style="width:68px;height:68px;border:2px solid var(--zsa-orange);display:grid;grid-template-columns:repeat(4,1fr);gap:2px;padding:4px;background:var(--zsa-surface)"><span style="background:var(--zsa-text)"></span><span></span><span style="background:var(--zsa-orange)"></span><span style="background:var(--zsa-text)"></span><span></span><span style="background:var(--zsa-text)"></span><span></span><span style="background:var(--zsa-text)"></span><span style="background:var(--zsa-orange)"></span><span></span><span style="background:var(--zsa-text)"></span><span></span><span style="background:var(--zsa-text)"></span><span style="background:var(--zsa-text)"></span><span></span><span style="background:var(--zsa-orange)"></span></div><div style="font-size:11px;line-height:1.4;color:var(--zsa-text)"><strong>Zeskanuj telefonem</strong><br><span style="color:var(--zsa-text-muted)">Błyskawiczny odbiór w przeglądarce bez instalacji</span></div></div>'
        },
        {
          caption: 'Historia i ZET PRO',
          html: '<div style="display:flex;flex-direction:column;gap:5px;font-size:10.5px"><div style="display:flex;justify-content:space-between;padding:4px 6px;border:1px solid var(--zsa-border);background:var(--zsa-surface)"><strong>baza_sql.sql</strong><span style="color:var(--zsa-orange)">100%</span></div><div style="display:flex;justify-content:space-between;padding:4px 6px;border:1px solid var(--zsa-border);background:var(--zsa-surface)"><strong>arkusz_egzamin.pdf</strong><span style="color:var(--zsa-orange)">100%</span></div><div style="display:flex;justify-content:space-between;padding:4px 6px;border:1px solid var(--zsa-border);background:var(--zsa-surface)"><strong>prezentacja.pptx</strong><span style="color:var(--zsa-text-muted)">Gotowe</span></div></div>'
        }
      ]
    },
    {
      appId: 'ztv',
      name: 'ZTV',
      tagline: 'Telewizja szkolna',
      category: 'entertainment',
      categoryLabel: 'Rozrywka',
      source: 'zsa-team/ZSA-OS · ZTV.exe',
      size: '~22 MB',
      defaultRating: 4.9,
      logoSvg: '<svg class="indeks-logo-svg" viewBox="0 0 64 48" width="44" height="33" focusable="false"><path fill="currentColor" d="M 1,3 L 49,3 L 40,12 L 11,12 L 11,24 L 1,34 Z"/><path fill="currentColor" d="M 63,14 L 63,45 L 15,45 L 24,36 L 53,36 L 53,24 Z"/><path fill="currentColor" d="M 25,14 L 44,24 L 25,34 Z"/></svg>',
      description: 'Oficjalny kanał informacyjno-satyryczny ZSA 24 jako niezależna aplikacja okienkowa. Oglądaj pasek ZSA NEWS, wiadomości RSS z Polski i relacje na żywo z pracowni MANS na żądanie.',
      highlights: [
        'Niezależna aplikacja ZTV (nie obciąża pulpitu jako tapeta)',
        'Pasek najświeższych wiadomości ZSA NEWS + RSS Google News PL',
        'Szybkie uruchamianie z paska zadań w menu Wtyczki',
        'Tryb pełnoekranowy oraz okno pływające na lekcji'
      ],
      screenshots: [
        {
          caption: 'Studio ZSA 24 Na Żywo',
          html: '<div style="display:flex;justify-content:space-between;align-items:center"><span style="background:#B91C1C;color:#FFF;font-size:9px;font-weight:800;padding:2px 5px;font-family:var(--zsa-font-mono)">NA ŻYWO</span><span style="font-size:10px;font-family:var(--zsa-font-mono);color:var(--zsa-text-dim)">ZTV · 9.4.2</span></div><div style="font-size:12px;font-weight:700;color:var(--zsa-text);line-height:1.3">PILNE: Nowy rekord punktów INF.03 w sali 603!</div><div style="background:var(--zsa-orange);color:#FFF;padding:3px 6px;font-size:9.5px;font-family:var(--zsa-font-mono)">ZSA NEWS · AKADEMICKIE TECHNIKUM MANS</div>'
        },
        {
          caption: 'Kanał RSS + Komunikaty',
          html: '<div style="display:flex;flex-direction:column;gap:6px;font-size:10.5px"><div style="border-left:3px solid var(--zsa-orange);padding-left:7px"><strong>Technologia PL</strong><br><span style="color:var(--zsa-text-muted)">Najnowsze nagłówki na żywo</span></div><div style="border-left:3px solid var(--zsa-text);padding-left:7px"><strong>Dzwonki i przerwy</strong><br><span style="color:var(--zsa-text-muted)">Odliczanie do końca lekcji</span></div></div>'
        },
        {
          caption: 'Menu Wtyczki na pasku zadań',
          html: '<div style="display:flex;flex-direction:column;justify-content:center;align-items:center;height:100%;gap:6px;border:1px solid var(--zsa-border);background:var(--zsa-surface)"><span style="font-family:var(--zsa-font-mono);font-size:11px;color:var(--zsa-orange);font-weight:700">WTYCZKI ZSA OS</span><span style="font-size:11px;color:var(--zsa-text-muted)">Uruchom ZTV jednym kliknięciem</span></div>'
        }
      ]
    },
    {
      appId: 'zas',
      name: 'ZAS',
      tagline: 'Asystent ZSA — Offline i AI',
      category: 'ai',
      categoryLabel: 'AI / Asystent',
      source: 'zsa-team/ZSA-OS · ZAS.exe',
      size: '~16 MB',
      defaultRating: 4.9,
      logoSvg: '<svg class="indeks-logo-svg" viewBox="0 0 64 48" width="44" height="33" focusable="false"><polygon fill="currentColor" points="4,45 27,3 35,3 16,45"/><polygon fill="currentColor" points="37,3 60,45 48,45 33,16"/><polygon fill="currentColor" points="26,30 41,30 37,38 22,38"/></svg>',
      description: 'Inteligentny asystent szkolny ZSA OS 9.4.2 w architekturze Indeks. Działa błyskawicznie w trybie Offline (baza INF.03 / INF.04, szybkie komendy systemowe) oraz w trybie AI Online — teraz z bezpośrednim przygotowaniem do kartkówek i sprawdzianów z Terminarza!',
      highlights: [
        'Dwa tryby pracy: 100% Offline (zawsze dostępny) + AI Online',
        'Integracja z Terminarzem: „Przygotuj z ZAS” generuje ściągawkę i 5 pytań do kartkówki',
        'Pomoc z INF.03, INF.04, SQL, PHP, HTML/CSS, JavaScript i C#',
        'Bezpośredni dostęp z menu Wtyczki na pasku zadań'
      ],
      screenshots: [
        {
          caption: 'Tryb Offline — INF.03 / INF.04',
          html: '<div style="display:flex;justify-content:space-between;font-family:var(--zsa-font-mono);font-size:10px;color:var(--zsa-orange)"><span>ZAS · OFFLINE</span><span>GOTOWY</span></div><div style="padding:6px 8px;border:1px solid var(--zsa-border);background:var(--zsa-surface);font-size:10.5px"><strong>Ty:</strong> Jak działa JOIN w SQL?</div><div style="padding:6px 8px;border-left:3px solid var(--zsa-orange);background:var(--zsa-surface);font-size:10px;color:var(--zsa-text-muted)">INNER JOIN zwraca wiersze pasujące w obu tabelach...</div>'
        },
        {
          caption: 'Przygotowanie z Terminarza (AI)',
          html: '<div style="display:flex;justify-content:space-between;font-family:var(--zsa-font-mono);font-size:10px;color:var(--zsa-text)"><span>TRYB NAUKI ZAS</span><span style="color:var(--zsa-orange)">AKTYWNY</span></div><div style="font-size:11px;line-height:1.45;color:var(--zsa-text);border:1px solid var(--zsa-border);padding:8px;background:var(--zsa-surface)">Ściągawka, typowe pułapki i 5 pytań kontrolnych dopasowanych do kartkówki z Terminarza.</div>'
        },
        {
          caption: 'Szybkie polecenia ZSA OS',
          html: '<div style="display:grid;grid-template-columns:1fr 1fr;gap:5px;font-size:10px"><div style="border:1px solid var(--zsa-border);padding:6px;background:var(--zsa-surface)">/plan</div><div style="border:1px solid var(--zsa-border);padding:6px;background:var(--zsa-surface)">/sql</div><div style="border:1px solid var(--zsa-border);padding:6px;background:var(--zsa-surface)">/php</div><div style="border:1px solid var(--zsa-border);padding:6px;background:var(--zsa-surface)">/pomoc</div></div>'
        }
      ]
    },
    {
      appId: 'zcord',
      name: 'ZCord',
      tagline: 'Szkolny komunikator ZSA z E2EE i Tablicą Klasy',
      category: 'social',
      categoryLabel: 'Komunikator',
      source: 'zsa-team/ZSA-OS · ZCORD.exe',
      size: '~18 MB',
      defaultRating: 4.9,
      logoSvg: '<svg class="indeks-logo-svg" viewBox="0 0 64 48" width="44" height="33" focusable="false"><polygon fill="currentColor" points="2,2 53,2 45,10 10,10 10,23 2,31"/><polygon fill="currentColor" points="62,9 62,37 28,37 12,47 12,37 20,29 54,29 54,17"/><polygon fill="currentColor" points="36,14 48,14 28,25 16,25"/></svg>',
      description: 'Oficjalny szkolny komunikator ZSA OS 9.4.2 w architekturze Indeks. Kanały klasowe i przedmiotowe, szyfrowane prywatne pokoje E2EE (AES-256-GCM), wspólna Tablica Klasy z przypiętymi notatkami, asystent /zas AI prosto w czacie oraz zsynchronizowany Pokój Nauki Pomodoro.',
      highlights: [
        'Kanały klasowe, przedmiotowe i prywatne pokoje z zaproszeniami',
        'Plan Free z kanałem #zsa-oferty — brak reklam, 0s slowmode i ankiety w ZCord Plus / Pro / Max',
        'Prywatne pokoje z szyfrowaniem E2EE AES-256-GCM po stronie klienta (ZCord Pro)',
        'Tablica Klasy z przypiętymi wzorami i notatkami oraz eksportem Markdown',
        'Komenda /zas AI w czacie i zsynchronizowany timer Pomodoro 25/5 (ZCord Max & ZSA ULTRA)'
      ],
      screenshots: [
        {
          caption: 'Kanały klasowe i /zas AI w czacie',
          html: '<div style="display:flex;justify-content:space-between;font-family:var(--zsa-font-mono);font-size:10px;color:var(--zsa-orange)"><span>#INF03-KLASA</span><span>ZCORD 9.4.2</span></div><div style="padding:5px 7px;border:1px solid var(--zsa-border);background:var(--zsa-surface);font-size:10px"><strong>@uczen:</strong> /zas wyjaśnij LEFT JOIN</div><div style="padding:5px 7px;border-left:3px solid var(--zsa-orange);background:var(--zsa-surface);font-size:10px;color:var(--zsa-text-muted)"><strong>ZAS AI:</strong> Zwraca wszystkie wiersze z lewej tabeli...</div>'
        },
        {
          caption: 'Szyfrowanie E2EE AES-256-GCM + Tablica Klasy',
          html: '<div style="display:flex;flex-direction:column;gap:5px;font-size:10px"><div style="display:flex;justify-content:space-between;padding:4px 6px;border:1px solid var(--zsa-orange);background:var(--zsa-orange-subtle);color:var(--zsa-orange);font-weight:700"><span>E2EE AES-256-GCM</span><span>AKTYWNE</span></div><div style="padding:5px 6px;border:1px solid var(--zsa-border);background:var(--zsa-surface)"><strong>Tablica Klasy:</strong> Ściąga SQL &amp; PHP (przypięte)</div></div>'
        },
        {
          caption: 'Pokój Nauki Pomodoro 25/5 & Plany Plus/Pro/Max',
          html: '<div style="display:flex;flex-direction:column;justify-content:space-between;height:100%"><div style="font-family:var(--zsa-font-mono);font-size:10px;color:var(--zsa-text-muted)">POMODORO · SESJA NAUKI</div><div style="text-align:center;font-family:var(--zsa-font-mono);font-size:21px;font-weight:800;color:var(--zsa-orange);border:1px solid var(--zsa-border);padding:6px 0;background:var(--zsa-surface)">25:00</div><div style="font-size:9.5px;color:var(--zsa-text-muted);text-align:center">W cenie ZSA ULTRA All-in-One</div></div>'
        }
      ]
    }
  ];

  function getStoreMeta(appId) {
    const id = normalizeStoreAppId(appId);
    return STORE_APPS_META.find(a => a.appId === id) || STORE_APPS_META[0];
  }

  function getStoreRuntime(appId) {
    const id = normalizeStoreAppId(appId);
    if (!state.storeCatalog[id]) {
      state.storeCatalog[id] = { appId: id, name: id.toUpperCase(), version: '9.4.2', installed: false, installing: false };
    }
    return state.storeCatalog[id];
  }

  function getBillingServerBase() {
    return ((state.settings && state.settings.billingServerUrl) || 'https://zsa-os-billing-v8.zsa-os.workers.dev').replace(/\/+$/, '');
  }

  function getStoreRatingSummary(appId) {
    const id = normalizeStoreAppId(appId);
    const rev = state.storeReviews[id];
    const count = (rev && typeof rev.count === 'number') ? rev.count : 0;
    if (count > 0 && typeof rev.averageRating === 'number') {
      return { avg: rev.averageRating.toFixed(1), count: count, hasRatings: true };
    }
    return { avg: '—', count: count, hasRatings: false };
  }

  function applyStoreReviewsPayload(appId, data) {
    const id = normalizeStoreAppId(appId);
    const reviews = Array.isArray(data && data.reviews) ? data.reviews : [];
    const count = typeof (data && data.reviewCount) === 'number'
      ? data.reviewCount
      : (typeof (data && data.count) === 'number' ? data.count : reviews.length);
    const avg = typeof (data && data.averageRating) === 'number'
      ? data.averageRating
      : (count > 0 ? reviews.reduce((acc, r) => acc + (Number(r.rating) || 0), 0) / count : 0);
    state.storeReviews[id] = {
      averageRating: avg,
      count: count,
      reviews: reviews,
      loaded: true
    };
  }

  async function fetchStoreReviews(appId) {
    const id = normalizeStoreAppId(appId);
    const base = getBillingServerBase();
    const viewerHash = state.librusAccountHash || '';
    const url = `${base}/api/store/reviews?appId=${encodeURIComponent(id)}&viewerHash=${encodeURIComponent(viewerHash)}`;
    try {
      const resp = await fetch(url, { method: 'GET', cache: 'no-store' });
      if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
      const data = await resp.json();
      applyStoreReviewsPayload(id, data);
      renderStore();
    } catch (_) {
      window.ZsaBridge.send('store_get_reviews', { appId: id });
    }
  }

  function fetchAllStoreReviews() {
    storeReviewsFetchedOnce = true;
    ['zet', 'ztv', 'zas', 'zcord'].forEach(id => {
      fetchStoreReviews(id);
    });
  }

  function renderReviewAvatarHtml(r) {
    if (r && r.isAnonymous) {
      return `
        <svg viewBox="0 0 36 36" width="36" height="36" aria-hidden="true" focusable="false">
          <rect width="36" height="36" fill="#E6EAF7"/>
          <rect x="13" y="8" width="10" height="10" fill="#2648C7"/>
          <path d="M7 31 L7 22 L29 22 L29 31 Z" fill="#2648C7"/>
        </svg>
      `;
    }
    const avatarUrl = (r && typeof r.avatarDataUrl === 'string') ? r.avatarDataUrl.trim() : '';
    if (avatarUrl && avatarUrl.startsWith('data:image/')) {
      return `<img src="${escapeHtml(avatarUrl)}" alt="Awatar recenzenta">`;
    }
    const initials = getInitials((r && r.authorName) || 'UZ');
    return `
      <svg viewBox="0 0 36 36" width="36" height="36" aria-hidden="true" focusable="false">
        <rect width="36" height="36" fill="#F5F2E8"/>
        <rect x="0" y="0" width="36" height="4" fill="#2648C7"/>
        <text x="18" y="23" text-anchor="middle" font-family="monospace" font-size="12" font-weight="700" fill="#222421">${escapeHtml(initials)}</text>
      </svg>
    `;
  }

  async function deleteStoreReview(appId) {
    const id = normalizeStoreAppId(appId);
    if (!state.librus || !state.librus.isConnected || !state.librusAccountHash) {
      showToast('Zaloguj się przez Librus, aby usunąć opinię.', 'lock');
      return;
    }
    const base = getBillingServerBase();
    try {
      const resp = await fetch(`${base}/api/store/reviews`, {
        method: 'DELETE',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ appId: id, librusHash: state.librusAccountHash })
      });
      const data = await resp.json().catch(() => ({}));
      if (!resp.ok || data.ok === false) {
        showToast(data.error || 'Nie udało się usunąć opinii.', 'alert');
        return;
      }
      storeReviewEditingAppId = null;
      if (el.storeReviewText) el.storeReviewText.value = '';
      if (Array.isArray(data.reviews)) {
        applyStoreReviewsPayload(id, data);
        renderStore();
      } else {
        await fetchStoreReviews(id);
      }
      showToast('Twoja opinia została usunięta.', 'trash');
    } catch (_) {
      showToast('Błąd połączenia z serwerem podczas usuwania opinii.', 'alert');
    }
  }

  function triggerStoreInstall(appId) {
    const id = normalizeStoreAppId(appId);
    const meta = getStoreMeta(id);
    const entry = getStoreRuntime(id);
    entry.installing = true;
    setStoreBanner(`Pobieranie i instalowanie ${meta.name} z GitHub Releases...`, false);
    renderStore();
    window.ZsaBridge.send('store_install_app', { appId: id });
  }

  function triggerStoreLaunch(appId) {
    const id = normalizeStoreAppId(appId);
    const meta = getStoreMeta(id);
    window.ZsaBridge.send('store_launch_app', { appId: id });
    showToast(`Uruchamianie ${meta.name}...`, 'play');
  }

  function triggerStoreUninstall(appId) {
    const id = normalizeStoreAppId(appId);
    const meta = getStoreMeta(id);
    const entry = getStoreRuntime(id);
    entry.installing = true;
    setStoreBanner(`Odinstalowywanie ${meta.name}...`, false);
    renderStore();
    window.ZsaBridge.send('store_uninstall_app', { appId: id });
  }

  function setStoreReviewStars(rating) {
    storeReviewRating = Math.max(1, Math.min(5, parseInt(rating, 10) || 5));
    if (el.storeReviewStars) {
      el.storeReviewStars.querySelectorAll('.store-star-btn').forEach(btn => {
        const v = parseInt(btn.getAttribute('data-star') || '0', 10);
        btn.classList.toggle('is-lit', v <= storeReviewRating);
        btn.classList.toggle('active', v === storeReviewRating);
      });
    }
    if (el.storeReviewStarLabel) {
      el.storeReviewStarLabel.textContent = `${storeReviewRating} / 5`;
    }
  }

  function openStoreDetail(appId) {
    const id = normalizeStoreAppId(appId);
    storeSelectedAppId = id;
    storeReviewEditingAppId = null;
    if (el.storeCatalogView) el.storeCatalogView.style.display = 'none';
    if (el.storeDetailView) el.storeDetailView.style.display = 'flex';
    renderStoreDetail();
    fetchStoreReviews(id);
  }

  function closeStoreDetail() {
    storeSelectedAppId = null;
    storeReviewEditingAppId = null;
    if (el.storeDetailView) el.storeDetailView.style.display = 'none';
    if (el.storeCatalogView) el.storeCatalogView.style.display = 'block';
    renderStore();
  }

  function renderStoreReviews(appId) {
    if (!storeSelectedAppId || normalizeStoreAppId(appId) !== storeSelectedAppId) return;
    const id = storeSelectedAppId;
    const revState = state.storeReviews[id] || { averageRating: 0, count: 0, reviews: [], loaded: false };
    const summary = getStoreRatingSummary(id);

    if (el.storeDetailRatingSummary) {
      el.storeDetailRatingSummary.textContent = `★ ${summary.avg} (${summary.count} opinii)`;
    }
    if (el.storeReviewsCountLabel) {
      el.storeReviewsCountLabel.textContent = `${summary.count} opinii`;
    }

    const list = Array.isArray(revState.reviews) ? revState.reviews : [];
    const isLibrusConnected = Boolean(state.librus && state.librus.isConnected);
    const myReview = isLibrusConnected ? list.find(r => r && r.isMine === true) : null;
    const isEditingMine = Boolean(myReview && storeReviewEditingAppId === id);
    const canPostAnon = Boolean(state.isPremium || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);

    if (el.storeReviewLoginPrompt) {
      el.storeReviewLoginPrompt.style.display = isLibrusConnected ? 'none' : 'flex';
    }

    if (el.storeMyReviewBox) {
      if (isLibrusConnected && myReview && !isEditingMine) {
        const myStarsNum = Math.max(1, Math.min(5, parseInt(myReview.rating, 10) || 5));
        const myStarsStr = '★'.repeat(myStarsNum) + '☆'.repeat(5 - myStarsNum);
        const myDateStr = myReview.updatedAt || myReview.createdAt ? formatTimestamp(myReview.updatedAt || myReview.createdAt) : '';
        const anonTag = myReview.isAnonymous ? '<span class="store-review-anon-badge">Anonimowo</span>' : '';
        el.storeMyReviewBox.style.display = 'block';
        el.storeMyReviewBox.innerHTML = `
          <div class="store-my-review-head">
            <div>
              <span class="store-my-review-label">Twoja opinia</span>
              <span class="store-review-stars" style="margin-left: 8px;">${myStarsStr}</span>
              ${anonTag}
              ${myDateStr ? `<span class="store-review-date tabular-nums" style="margin-left: 8px;">${escapeHtml(myDateStr)}</span>` : ''}
            </div>
            <div class="store-my-review-actions">
              <button type="button" id="btn-store-edit-my-review" class="zsa-btn zsa-btn-secondary zsa-btn-sm">
                <i data-icon="edit" data-size="13"></i>
                <span>Edytuj opinię</span>
              </button>
              <button type="button" id="btn-store-delete-my-review" class="zsa-btn zsa-btn-danger zsa-btn-sm">
                <i data-icon="trash" data-size="13"></i>
                <span>Usuń opinię</span>
              </button>
            </div>
          </div>
          <p class="store-review-body">${escapeHtml(myReview.text || '')}</p>
        `;
        const editBtn = document.getElementById('btn-store-edit-my-review');
        const delBtn = document.getElementById('btn-store-delete-my-review');
        if (editBtn) {
          editBtn.onclick = () => {
            storeReviewEditingAppId = id;
            setStoreReviewStars(myReview.rating || 5);
            if (el.storeReviewText) el.storeReviewText.value = myReview.text || '';
            if (el.storeReviewAnon) el.storeReviewAnon.checked = Boolean(canPostAnon && myReview.isAnonymous);
            renderStoreReviews(id);
            if (el.storeReviewText) el.storeReviewText.focus();
          };
        }
        if (delBtn) {
          delBtn.onclick = () => {
            delBtn.disabled = true;
            deleteStoreReview(id);
          };
        }
      } else {
        el.storeMyReviewBox.style.display = 'none';
        el.storeMyReviewBox.innerHTML = '';
      }
    }

    if (el.storeReviewForm) {
      const showForm = isLibrusConnected && (!myReview || isEditingMine);
      el.storeReviewForm.style.display = showForm ? 'flex' : 'none';
    }
    if (el.btnStoreReviewCancel) {
      el.btnStoreReviewCancel.style.display = isEditingMine ? 'inline-flex' : 'none';
    }
    if (el.btnStoreReviewSubmitLabel) {
      el.btnStoreReviewSubmitLabel.textContent = isEditingMine ? 'Zapisz zmiany' : 'Opublikuj opinię';
    }
    if (el.storeReviewAnon && el.storeReviewAnonText) {
      const anonLabel = el.storeReviewAnon.closest('.store-review-anon-label');
      if (canPostAnon) {
        el.storeReviewAnon.disabled = false;
        el.storeReviewAnonText.textContent = 'Opublikuj anonimowo';
        if (anonLabel) anonLabel.classList.remove('is-disabled');
      } else {
        el.storeReviewAnon.checked = false;
        el.storeReviewAnon.disabled = true;
        el.storeReviewAnonText.textContent = 'Anonimowe opinie dostępne od ZSA Premium';
        if (anonLabel) anonLabel.classList.add('is-disabled');
      }
    }
    if (el.storeReviewAuthorNote && isLibrusConnected) {
      const sName = getDisplayUserName();
      const sClass = state.librus.className ? ` (${state.librus.className})` : '';
      const isAnonChecked = Boolean(canPostAnon && el.storeReviewAnon && el.storeReviewAnon.checked);
      el.storeReviewAuthorNote.textContent = isAnonChecked
        ? 'Publikujesz jako: Anonimowy uczeń ZSA · tryb anonimowy (Premium+).'
        : `Publikujesz jako: ${sName}${sClass} · zweryfikowane konto Librus.`;
    }

    if (!el.storeReviewsList) return;
    if (list.length === 0) {
      el.storeReviewsList.innerHTML = '<div class="store-reviews-empty">Brak opinii dla tej aplikacji. Bądź pierwszą osobą, która wystawi ocenę!</div>';
      return;
    }

    el.storeReviewsList.innerHTML = list.map(r => {
      const starsNum = Math.max(1, Math.min(5, parseInt(r.rating, 10) || 5));
      const starsStr = '★'.repeat(starsNum) + '☆'.repeat(5 - starsNum);
      const isAnon = Boolean(r.isAnonymous);
      const author = isAnon ? 'Anonimowy uczeń ZSA' : (r.authorName || 'Uczeń ZSA');
      const cls = (!isAnon && r.authorClass) ? ` · ${r.authorClass}` : '';
      const dateStr = r.updatedAt || r.createdAt ? formatTimestamp(r.updatedAt || r.createdAt) : '';
      const mineBadge = r.isMine ? '<span class="store-review-anon-badge">Twoja</span>' : '';
      return `
        <article class="store-review-card">
          <div class="store-review-avatar">${renderReviewAvatarHtml(r)}</div>
          <div class="store-review-content">
            <div class="store-review-card-head">
              <div>
                <span class="store-review-author">${escapeHtml(author + cls)}</span>
                ${mineBadge}
                <span class="store-review-stars" style="margin-left: 8px;">${starsStr}</span>
              </div>
              <span class="store-review-date tabular-nums">${escapeHtml(dateStr)}</span>
            </div>
            <p class="store-review-body">${escapeHtml(r.text || '')}</p>
          </div>
        </article>
      `;
    }).join('');
  }

  function renderStoreDetail() {
    if (!storeSelectedAppId) return;
    const meta = getStoreMeta(storeSelectedAppId);
    const runtime = getStoreRuntime(storeSelectedAppId);
    const isInstalled = Boolean(runtime.installed);
    const isInstalling = Boolean(runtime.installing);

    if (el.storeDetailSource) el.storeDetailSource.textContent = meta.source;
    if (el.storeDetailLogo) el.storeDetailLogo.innerHTML = meta.logoSvg;
    if (el.storeDetailName) el.storeDetailName.textContent = meta.name;
    if (el.storeDetailVersion) el.storeDetailVersion.textContent = `v${runtime.version || '9.4.2'}`;
    if (el.storeDetailCategory) el.storeDetailCategory.textContent = meta.categoryLabel;
    if (el.storeDetailTagline) el.storeDetailTagline.textContent = meta.tagline;
    if (el.storeDetailSize) el.storeDetailSize.textContent = `Rozmiar: ${meta.size}`;
    if (el.storeDetailInstalledPill) {
      el.storeDetailInstalledPill.textContent = isInstalling ? 'Instalowanie...' : (isInstalled ? 'Zainstalowana' : 'Niezainstalowana');
      el.storeDetailInstalledPill.className = 'store-install-pill ' + (isInstalling ? 'installing' : (isInstalled ? 'installed' : 'not-installed'));
    }
    if (el.storeDetailDescription) el.storeDetailDescription.textContent = meta.description;
    if (el.storeDetailHighlights) {
      el.storeDetailHighlights.innerHTML = meta.highlights.map(h =>
        `<li>${icon('check', 14)}<span>${escapeHtml(h)}</span></li>`
      ).join('');
    }
    if (el.storeDetailGallery) {
      el.storeDetailGallery.innerHTML = meta.screenshots.map(shot => `
        <div class="store-shot-card">
          <div class="store-shot-preview">${shot.html}</div>
          <div class="store-shot-caption">${escapeHtml(shot.caption)}</div>
        </div>
      `).join('');
    }
    if (el.storeDetailActions) {
      if (isInstalled) {
        el.storeDetailActions.innerHTML = `
          <button type="button" class="zsa-btn zsa-btn-primary zsa-btn-sm indeks-stamp" data-store-act="launch" data-app-id="${meta.appId}" ${isInstalling ? 'disabled' : ''}>
            ${icon('play', 14)}<span>Uruchom ${escapeHtml(meta.name)}</span>
          </button>
          <button type="button" class="zsa-btn zsa-btn-danger zsa-btn-sm indeks-stamp" data-store-act="uninstall" data-app-id="${meta.appId}" ${isInstalling ? 'disabled' : ''}>
            ${icon('trash', 14)}<span>Odinstaluj</span>
          </button>
        `;
      } else {
        el.storeDetailActions.innerHTML = `
          <button type="button" class="zsa-btn zsa-btn-primary zsa-btn-sm indeks-stamp" data-store-act="install" data-app-id="${meta.appId}" ${isInstalling ? 'disabled' : ''}>
            ${icon('download', 14)}<span>${isInstalling ? 'Pobieranie...' : 'Zainstaluj z GitHub'}</span>
          </button>
        `;
      }
      el.storeDetailActions.querySelectorAll('button[data-store-act]').forEach(btn => {
        btn.onclick = () => {
          const act = btn.getAttribute('data-store-act');
          const id = btn.getAttribute('data-app-id');
          if (act === 'install') triggerStoreInstall(id);
          else if (act === 'launch') triggerStoreLaunch(id);
          else if (act === 'uninstall') triggerStoreUninstall(id);
        };
      });
    }

    setStoreReviewStars(storeReviewRating);
    renderStoreReviews(storeSelectedAppId);
  }

  function renderStore() {
    if (!storeReviewsFetchedOnce) {
      fetchAllStoreReviews();
    }
    if (el.storeFlagshipGrid) {
      const q = storeSearchQuery.trim().toLowerCase();
      const filtered = STORE_APPS_META.filter(meta => {
        if (state.isDemoPresentation && meta.appId === 'ztv') return false;
        if (storeActiveCategory !== 'all' && meta.category !== storeActiveCategory) return false;
        if (!q) return true;
        const hay = `${meta.name} ${meta.tagline} ${meta.categoryLabel} ${meta.description}`.toLowerCase();
        return hay.includes(q);
      });

      if (el.storeEmptyState) {
        el.storeEmptyState.style.display = filtered.length === 0 ? 'block' : 'none';
      }

      el.storeFlagshipGrid.innerHTML = filtered.map(meta => {
        const runtime = getStoreRuntime(meta.appId);
        const isInstalled = Boolean(runtime.installed);
        const isInstalling = Boolean(runtime.installing);
        const rating = getStoreRatingSummary(meta.appId);
        const pillClass = isInstalling ? 'installing' : (isInstalled ? 'installed' : 'not-installed');
        const pillText = isInstalling ? 'Instalowanie...' : (isInstalled ? 'Zainstalowana' : 'Niezainstalowana');

        const actionBtns = isInstalled
          ? `
            <button type="button" class="zsa-btn zsa-btn-primary zsa-btn-sm indeks-stamp" data-store-act="launch" data-app-id="${meta.appId}" ${isInstalling ? 'disabled' : ''}>
              ${icon('play', 14)}<span>Uruchom</span>
            </button>
            <button type="button" class="zsa-btn zsa-btn-danger zsa-btn-sm indeks-stamp" data-store-act="uninstall" data-app-id="${meta.appId}" ${isInstalling ? 'disabled' : ''}>
              ${icon('trash', 14)}<span>Odinstaluj</span>
            </button>
          `
          : `
            <button type="button" class="zsa-btn zsa-btn-primary zsa-btn-sm indeks-stamp" data-store-act="install" data-app-id="${meta.appId}" ${isInstalling ? 'disabled' : ''}>
              ${icon('download', 14)}<span>${isInstalling ? 'Pobieranie...' : 'Zainstaluj'}</span>
            </button>
          `;

        return `
          <article class="indeks-store-card indeks-shutter-in is-clickable" data-store-app="${meta.appId}">
            <div class="indeks-store-card-top">
              <div class="indeks-store-logo-box" aria-hidden="true">${meta.logoSvg}</div>
              <div class="indeks-store-card-head">
                <div class="indeks-store-title-row">
                  <h3 class="indeks-store-app-name">${escapeHtml(meta.name)}</h3>
                  <span class="store-version-pill tabular-nums">v${escapeHtml(runtime.version || '9.4.2')}</span>
                </div>
                <p class="indeks-store-app-sub">${escapeHtml(meta.tagline)}</p>
                <div class="store-card-meta-row tabular-nums">
                  <span class="store-rating-chip">★ ${rating.avg} (${rating.count})</span>
                  <span class="store-cat-pill">${escapeHtml(meta.categoryLabel)}</span>
                </div>
              </div>
              <span class="store-install-pill ${pillClass}">${pillText}</span>
            </div>
            <div class="indeks-store-card-foot">
              <span class="indeks-store-source tabular-nums">${escapeHtml(meta.source)}</span>
              <div class="store-app-actions">${actionBtns}</div>
            </div>
          </article>
        `;
      }).join('');

      el.storeFlagshipGrid.querySelectorAll('.indeks-store-card').forEach(card => {
        card.onclick = (e) => {
          if (e.target && e.target.closest('button')) return;
          openStoreDetail(card.getAttribute('data-store-app'));
        };
      });

      el.storeFlagshipGrid.querySelectorAll('button[data-store-act]').forEach(btn => {
        btn.onclick = (e) => {
          e.stopPropagation();
          const act = btn.getAttribute('data-store-act');
          const id = btn.getAttribute('data-app-id');
          if (act === 'install') triggerStoreInstall(id);
          else if (act === 'launch') triggerStoreLaunch(id);
          else if (act === 'uninstall') triggerStoreUninstall(id);
        };
      });
    }

    if (storeSelectedAppId) {
      renderStoreDetail();
    }
  }

  // ------------------------------------------------------------------------
  // ZSA Pay Modal (100% Real Stripe Checkout / Klucz Licencyjny ECDSA / ZSA Coins)
  // ------------------------------------------------------------------------
  function buySubscriptionWithCoins(tierId) {
    const cleanTier = String(tierId || '').trim().toLowerCase();
    if (!cleanTier) return;
    const cost = getCoinTierPrice(cleanTier);
    const label = getCoinTierLabel(cleanTier);
    if (state.coins < cost) {
      showToast(`Masz za mało ZSA Coins na ${label} (wymagane ${formatIntPL(cost)} Coins, masz ${formatIntPL(state.coins)}).`, 'alert');
      return;
    }
    window.ZsaBridge.send('buy_subscription_coins', { tierId: cleanTier });
    window.ZsaBridge.playSound('pass');
    closePayModal();
    showToast(`Wymiana ${formatIntPL(cost)} ZSA Coins na ${label} (30 dni)...`, 'crown');
  }

  function openPayModal(planId, initialTab) {
    let resolved = planId;
    if (resolved === 'ultra') resolved = selectedBillingCycle === 'monthly' ? 'ultra_monthly' : 'ultra_annual';
    if (resolved === 'max') resolved = selectedBillingCycle === 'monthly' ? 'max_monthly' : 'max_annual';
    if (resolved === 'premium') resolved = selectedBillingCycle === 'monthly' ? 'monthly' : 'annual';
    if (resolved === 'zsend_pro') resolved = selectedBillingCycle === 'monthly' ? 'zsend_pro_monthly' : 'zsend_pro_annual';
    if (resolved === 'zcord_plus') resolved = selectedBillingCycle === 'monthly' ? 'zcord_plus_monthly' : 'zcord_plus_annual';
    if (resolved === 'zcord_pro') resolved = selectedBillingCycle === 'monthly' ? 'zcord_pro_monthly' : 'zcord_pro_annual';
    if (resolved === 'zcord_max') resolved = selectedBillingCycle === 'monthly' ? 'zcord_max_monthly' : 'zcord_max_annual';
    activePayPlanId = PLAN_META[resolved] ? resolved : 'ultra_annual';
    const meta = PLAN_META[activePayPlanId];
    const coinTierId = meta.coinTierId || 'premium';
    const coinsCost = getCoinTierPrice(coinTierId);

    if (el.payTitle) el.payTitle.textContent = meta.name;
    if (el.payPriceSub) el.payPriceSub.textContent = meta.subLabel;
    const checkoutKey = {
      monthly: 'monthlyUrl',
      annual: 'annualUrl',
      max_monthly: 'maxMonthlyUrl',
      max_annual: 'maxAnnualUrl',
      ultra_monthly: 'ultraMonthlyUrl',
      ultra_annual: 'ultraAnnualUrl',
      zsend_pro_monthly: 'zSendProMonthlyUrl',
      zsend_pro_annual: 'zSendProAnnualUrl',
      zcord_plus_monthly: 'zcordPlusMonthlyUrl',
      zcord_plus_annual: 'zcordPlusAnnualUrl',
      zcord_pro_monthly: 'zcordProMonthlyUrl',
      zcord_pro_annual: 'zcordProAnnualUrl',
      zcord_max_monthly: 'zcordMaxMonthlyUrl',
      zcord_max_annual: 'zcordMaxAnnualUrl'
    }[activePayPlanId];
    const cfgUrl = state.billingConfig && checkoutKey ? state.billingConfig[checkoutKey] : '';
    const canPayOnline = Boolean(cfgUrl) || !window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView() || activePayPlanId.startsWith('zcord_');
    if (el.btnPayStripeGo) el.btnPayStripeGo.disabled = !canPayOnline;
    if (el.btnPayStripeLabel) el.btnPayStripeLabel.textContent = !canPayOnline ? 'Płatność online jeszcze niedostępna' : `Przejdź do Stripe (ZSA Net) — ${meta.priceLabel}`;
    if (el.payCoinsCurrent) el.payCoinsCurrent.textContent = `${formatIntPL(state.coins)} Coins`;
    if (el.btnPayCoinsLabel) el.btnPayCoinsLabel.textContent = `Kup za ${formatIntPL(coinsCost)} ZSA Coins (30 dni)`;
    if (el.btnPayDemoCoins) el.btnPayDemoCoins.disabled = (state.coins < coinsCost);

    setPayModalTab(initialTab || 'stripe');
    if (el.payModal) el.payModal.style.display = 'flex';
  }

  function closePayModal() {
    if (el.payModal) el.payModal.style.display = 'none';
  }

  function setPayModalTab(tabId) {
    activePayTab = (tabId === 'license' || tabId === 'coins') ? tabId : 'stripe';
    if (el.payTabBtns) {
      el.payTabBtns.forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-pay-tab') === activePayTab);
      });
    }
    ['stripe', 'license', 'coins'].forEach(t => {
      const pane = document.getElementById(`pay-pane-${t}`);
      if (pane) pane.classList.toggle('active', t === activePayTab);
    });
  }

  function applyLocalDemoSubscription(planId, method) {
    if (window.ZsaBridge.isWebView && window.ZsaBridge.isWebView()) return;
    const isUltra = isUltraPlanId(planId);
    const cycle = planId.endsWith('monthly') ? 'monthly' : 'annual';
    state.isPremium = true;
    state.isUltra = isUltra;
    state.isMax = planId.startsWith("max");
    state.subscription = Object.assign({}, state.subscription, {
      planId: planId,
      billingCycle: cycle,
      activatedVia: method,
      maxDevices: isUltra ? 10 : state.isMax ? 5 : (planId === 'annual' ? 3 : 2),
      hasTrollImmunity: isUltra,
      hasWindowsAccess: isUltra,
      hasTorrentExemption: isUltra,
      trollLimit5h: isUltra ? 10 : (planId === 'annual' ? 4 : 2),
      trollLimitWeekly: isUltra ? 40 : (planId === 'annual' ? 15 : 6),
      canTrollAllPcs: isUltra
    });
    state.trollQuota = Object.assign({}, state.trollQuota, {
      limit5h: state.subscription.trollLimit5h,
      remaining5h: state.subscription.trollLimit5h,
      limitWeekly: state.subscription.trollLimitWeekly,
      remainingWeekly: state.subscription.trollLimitWeekly,
      canSendOne: true,
      canSendAll: isUltra,
      hasImmunity: isUltra
    });
    if (method === 'coins') {
      const tierId = (PLAN_META[planId] && PLAN_META[planId].coinTierId) || 'premium';
      const cost = getCoinTierPrice(tierId);
      state.coins = Math.max(0, state.coins - cost);
    }
    state.activeTheme = 'gold';
    applyTheme('gold');
    renderAll();
  }

  // ------------------------------------------------------------------------
  // CENTRUM TROLLINGU ZSA (12 modes + 20-Meme Picker + 5h/Weekly Quotas)
  // ------------------------------------------------------------------------
  function formatTrollResetCountdown(seconds, isWeekly) {
    const s = Math.max(0, Math.floor(Number(seconds) || 0));
    if (s <= 0) return 'Pełny limit';
    if (s >= 86400) {
      const d = Math.floor(s / 86400);
      const h = Math.floor((s % 86400) / 3600);
      const dLabel = d === 1 ? 'dzień' : 'dni';
      return h > 0 ? `Reset za: ${d} ${dLabel} ${h}g` : `Reset za: ${d} ${dLabel}`;
    }
    if (s >= 3600) {
      const h = Math.floor(s / 3600);
      const m = Math.floor((s % 3600) / 60);
      return `Reset za: ${h}g ${m}m`;
    }
    const m = Math.floor(s / 60);
    const rem = s % 60;
    return isWeekly
      ? `Reset za: ${m}m ${rem < 10 ? '0' : ''}${rem}s`
      : `Reset za: ${m}m ${rem < 10 ? '0' : ''}${rem}s`;
  }

  function updateTrollResetTimers() {
    const q = state.trollQuota || {};
    if (el.trollQuota5hReset) {
      const s5 = Number(q.fiveHourResetInSeconds || 0);
      el.trollQuota5hReset.textContent = s5 > 0 ? formatTrollResetCountdown(s5, false) : 'Reset za: — (pełny limit)';
    }
    if (el.trollQuotaWeekReset) {
      const sw = Number(q.weeklyResetInSeconds || 0);
      el.trollQuotaWeekReset.textContent = sw > 0 ? formatTrollResetCountdown(sw, true) : 'Reset za: — (pełny limit)';
    }
  }

  function renderTrollingHub() {
    const q = state.trollQuota || {};
    const sub = state.subscription || {};
    const isUltra = Boolean(state.isUltra || sub.hasTrollImmunity || q.hasImmunity);
    const canOnePc = Boolean(state.isPremium || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive || (q.bonusTrollOneCredits || 0) > 0);
    const canAllPcs = Boolean(state.isUltra || state.isAdminSessionActive || (q.bonusTrollAllCredits || 0) > 0);

    const used5h = Number(q.used5h || 0);
    const limit5h = Number(q.limit5h !== undefined ? q.limit5h : (sub.trollLimit5h || 0));
    const remaining5h = typeof q.remaining5h === 'number' && limit5h > 0
      ? Math.max(0, Math.min(limit5h, q.remaining5h))
      : Math.max(0, limit5h - used5h);

    const usedW = Number(q.usedWeekly || 0);
    const limitW = Number(q.limitWeekly !== undefined ? q.limitWeekly : (sub.trollLimitWeekly || 0));
    const remainingW = typeof q.remainingWeekly === 'number' && limitW > 0
      ? Math.max(0, Math.min(limitW, q.remainingWeekly))
      : Math.max(0, limitW - usedW);

    if (el.trollImmunityBadge && el.trollImmunityText) {
      el.trollImmunityBadge.classList.toggle('is-immune', isUltra);
      el.trollImmunityBadge.classList.toggle('is-vulnerable', !isUltra);
      el.trollImmunityText.textContent = isUltra
        ? 'IMMUNITET ULTRA AKTYWNY — Nikt nie może Cię strollować!'
        : 'BRAK IMMUNITETU (Dostępny w ZSA ULTRA)';
    }

    if (el.trollQuota5hLabel) el.trollQuota5hLabel.textContent = `Pozostało w 5h: ${remaining5h} / ${limit5h}`;
    if (el.trollQuota5hFill) {
      const pct = limit5h > 0 ? Math.max(0, Math.min(100, (remaining5h / limit5h) * 100)) : 0;
      el.trollQuota5hFill.style.width = `${pct}%`;
    }

    if (el.trollQuotaWeekLabel) el.trollQuotaWeekLabel.textContent = `Pozostało w tygodniu: ${remainingW} / ${limitW}`;
    if (el.trollQuotaWeekFill) {
      const pctW = limitW > 0 ? Math.max(0, Math.min(100, (remainingW / limitW) * 100)) : 0;
      el.trollQuotaWeekFill.style.width = `${pctW}%`;
    }

    updateTrollResetTimers();

    if (el.trollCreditOne) el.trollCreditOne.textContent = String(q.bonusTrollOneCredits || 0);
    if (el.trollCreditAll) el.trollCreditAll.textContent = String(q.bonusTrollAllCredits || 0);

    // Subscription Lock Overlays on locked targets & multiplayer cards
    if (el.trollTargetOneWrap && el.trollLockOne) {
      el.trollTargetOneWrap.classList.toggle('is-gated', !canOnePc);
      el.trollLockOne.style.display = canOnePc ? 'none' : 'flex';
    }
    if (el.trollTargetAllWrap && el.trollLockAll) {
      el.trollTargetAllWrap.classList.toggle('is-gated', !canAllPcs);
      el.trollLockAll.style.display = canAllPcs ? 'none' : 'flex';
    }

    const isSelectedTargetLocked =
      (selectedTrollTarget === 'one_random' && !canOnePc) ||
      (selectedTrollTarget === 'all_pcs' && !canAllPcs);
    if (el.trollModesPanel && el.trollModesLockOverlay) {
      el.trollModesPanel.classList.toggle('is-gated', isSelectedTargetLocked);
      el.trollModesLockOverlay.style.display = isSelectedTargetLocked ? 'flex' : 'none';
      if (el.trollModesLockTier) {
        el.trollModesLockTier.textContent = selectedTrollTarget === 'all_pcs'
          ? 'Wymagany ZSA ULTRA'
          : 'Wymagany ZSA Premium';
      }
    }

    if (el.trollTargetCards) {
      el.trollTargetCards.forEach(card => {
        card.classList.toggle('active', card.getAttribute('data-target') === selectedTrollTarget);
      });
    }

    if (el.trollCardsGrid) {
      el.trollCardsGrid.innerHTML = TROLL_MODES.map(m => `
        <button type="button" class="troll-mode-card ${m.id === selectedTrollId ? 'active' : ''}" data-troll-id="${m.id}">
          <div class="troll-mode-top">
            <span class="troll-mode-icon">${icon(m.icon, 17)}</span>
            <span class="troll-mode-tag">${escapeHtml(m.tag)}</span>
          </div>
          <div class="troll-mode-title">${escapeHtml(m.title)}</div>
          <div class="troll-mode-desc">${escapeHtml(m.desc)}</div>
        </button>
      `).join('');

      el.trollCardsGrid.querySelectorAll('.troll-mode-card').forEach(btn => {
        btn.onclick = () => {
          selectedTrollId = btn.getAttribute('data-troll-id') || 'fps_1';
          renderTrollingHub();
        };
      });
    }

    if (el.trollConfigExam) {
      el.trollConfigExam.style.display = selectedTrollId === 'exam_30' ? 'block' : 'none';
    }
    if (el.trollConfigMeme) {
      el.trollConfigMeme.style.display = selectedTrollId === 'meme_5m' ? 'block' : 'none';
      if (selectedTrollId === 'meme_5m') {
        renderMemePickerGrid();
      }
    }

    updateTrollSummary();
  }

  function renderMemePickerGrid() {
    if (!el.trollMemeGrid) return;
    el.trollMemeGrid.innerHTML = MEME_CATALOG.map((m, i) => {
      const num = String(i + 1).padStart(2, '0');
      const imgUrl = `https://zsa.assets/memes/${m.id}.png`;
      const fallbackSvg = `data:image/svg+xml;utf8,<svg xmlns='http://www.w3.org/2000/svg' width='240' height='160'><rect width='240' height='160' fill='%23131926'/><rect x='8' y='8' width='224' height='144' rx='8' fill='none' stroke='%23F97316' stroke-width='2'/><text x='120' y='72' font-family='Segoe UI' font-size='15' font-weight='800' fill='%23FACC15' text-anchor='middle'>MEM %23${num}</text><text x='120' y='98' font-family='Segoe UI' font-size='11' fill='%23F1F5F9' text-anchor='middle'>${encodeURIComponent(m.title)}</text></svg>`;
      return `
        <button type="button" class="troll-meme-item ${m.id === selectedMemeId ? 'active' : ''}" data-meme-id="${m.id}">
          <div class="troll-meme-thumb">
            <img src="${imgUrl}" alt="${escapeHtml(m.title)}" loading="lazy" onerror="this.onerror=null; this.src='${fallbackSvg}';">
          </div>
          <div class="troll-meme-title">#${num} ${escapeHtml(m.title)}</div>
        </button>
      `;
    }).join('');

    el.trollMemeGrid.querySelectorAll('.troll-meme-item').forEach(btn => {
      btn.onclick = () => {
        selectedMemeId = btn.getAttribute('data-meme-id') || 'meme_01';
        renderMemePickerGrid();
        updateTrollSummary();
      };
    });
  }

  function updateTrollSummary() {
    if (!el.trollSelectedSummary) return;
    const mode = TROLL_MODES.find(m => m.id === selectedTrollId) || TROLL_MODES[0];
    const targetNames = {
      self: 'Test lokalny (Na sobie)',
      one_random: '1 Losowy Komputer ZSA OS',
      all_pcs: 'WSZYSTKIE Komputery ZSA OS'
    };
    let extra = '';
    if (selectedTrollId === 'exam_30') {
      const subj = el.trollExamSubject ? el.trollExamSubject.value : 'INF.03';
      const lvl = el.trollExamLevel ? el.trollExamLevel.value : 'rozszerzony';
      extra = ` (${subj} • ${lvl})`;
    } else if (selectedTrollId === 'meme_5m') {
      const meme = MEME_CATALOG.find(x => x.id === selectedMemeId);
      extra = meme ? ` (${meme.title})` : '';
    }
    el.trollSelectedSummary.textContent = `${mode.title}${extra} • Cel: ${targetNames[selectedTrollTarget] || selectedTrollTarget}`;
  }

  function launchSelectedTroll() {
    const payload = {
      targetMode: selectedTrollTarget,
      trollId: selectedTrollId,
      subject: el.trollExamSubject ? el.trollExamSubject.value : 'INF.03',
      level: el.trollExamLevel ? el.trollExamLevel.value : 'rozszerzony',
      memeId: selectedMemeId,
      usePaidCredit: Boolean(el.trollUsePaidCredit && el.trollUsePaidCredit.checked)
    };
    window.ZsaBridge.send('troll_launch', payload);
    window.ZsaBridge.playSound('alarm');
    showToast(`Wysłano polecenie trollingu: ${selectedTrollId} (${selectedTrollTarget}).`, 'flame');
  }

  // ------------------------------------------------------------------------
  // ZSA EKSPLORATOR PLIKÓW
  // ------------------------------------------------------------------------
  function renderExplorerBanner() {
    if (el.explorerFreeBanner) {
      el.explorerFreeBanner.style.display = (state.isPremium || state.isUltra) ? 'none' : 'flex';
    }
  }

  function requestExplorerDir(targetPath, pushHistory) {
    const pathToLoad = targetPath || 'desktop';
    if (pushHistory && explorerCurrentPath && explorerCurrentPath !== pathToLoad) {
      explorerHistory.push(explorerCurrentPath);
    }
    explorerCurrentPath = pathToLoad;

    if (el.explorerQuickBtns) {
      el.explorerQuickBtns.forEach(btn => {
        btn.classList.toggle('active', btn.getAttribute('data-shortcut') === pathToLoad);
      });
    }
    if (el.explorerBreadcrumb) {
      const niceNames = { desktop: 'Pulpit', documents: 'Dokumenty', downloads: 'Pobrane', 'C:\\': 'Dysk C:\\' };
      el.explorerBreadcrumb.textContent = niceNames[pathToLoad] || pathToLoad;
    }

    if (window.ZsaBridge.isWebView && window.ZsaBridge.isWebView()) {
      window.ZsaBridge.send('explorer_list_dir', { path: pathToLoad });
    } else {
      renderExplorerData({
        currentPath: pathToLoad === 'desktop' ? 'C:\\Users\\Uczen\\Desktop' : pathToLoad,
        parentPath: pathToLoad === 'C:\\' ? '' : 'C:\\Users\\Uczen',
        entries: [
          { name: 'Projekt_INF03_PHP', fullPath: 'C:\\Users\\Uczen\\Desktop\\Projekt_INF03_PHP', isDir: true, type: 'Folder', sizeBytes: 0, modified: '2026-11-27 14:10', scanStatus: 'clean', scanLabel: 'Bezpieczny' },
          { name: 'Arkusz_INF04_2026.pdf', fullPath: 'C:\\Users\\Uczen\\Desktop\\Arkusz_INF04_2026.pdf', isDir: false, type: 'PDF', sizeBytes: 1482900, modified: '2026-11-26 09:22', scanStatus: 'clean', scanLabel: 'Zweryfikowany' },
          { name: 'notatki_bazy_danych.sql', fullPath: 'C:\\Users\\Uczen\\Desktop\\notatki_bazy_danych.sql', isDir: false, type: 'SQL', sizeBytes: 18420, modified: '2026-11-25 18:45', scanStatus: 'clean', scanLabel: 'Bezpieczny' }
        ]
      });
    }
  }

  function formatBytes(bytes) {
    const b = Number(bytes || 0);
    if (!b || b <= 0) return '—';
    if (b < 1024) return `${b} B`;
    if (b < 1048576) return `${(b / 1024).toFixed(1)} KB`;
    if (b < 1073741824) return `${(b / 1048576).toFixed(1)} MB`;
    return `${(b / 1073741824).toFixed(2)} GB`;
  }

  let explorerFolderOrigin = null;

  function renderExplorerData(data) {
    if (!data || !el.explorerTbody) return;
    const curPath = data.currentPath || data.path || explorerCurrentPath;
    const changedDirectory = curPath !== explorerCurrentPath || explorerFolderOrigin != null;
    explorerCurrentPath = curPath;
    if (changedDirectory && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
      const table = el.explorerTbody;
      const origin = explorerFolderOrigin ?? 0;
      table.style.setProperty('--folder-top', origin + '%');
      table.style.setProperty('--folder-bottom', (100 - origin) + '%');
      table.classList.remove('indeks-table-enter');
      void table.offsetHeight;
      table.classList.add('indeks-table-enter');
    }
    explorerFolderOrigin = null;
    explorerParentPath = data.parentPath || data.parent || '';
    const entries = Array.isArray(data.entries) ? data.entries : (Array.isArray(data.items) ? data.items : []);

    if (el.explorerBreadcrumb) el.explorerBreadcrumb.textContent = curPath;
    if (el.explorerCountBadge) el.explorerCountBadge.textContent = `${entries.length} pozycji`;

    if (entries.length === 0) {
      el.explorerTbody.innerHTML = '<tr><td colspan="5" class="table-empty-cell">Ten katalog jest pusty lub brak uprawnień do odczytu.</td></tr>';
      return;
    }

    el.explorerTbody.innerHTML = entries.map((entry, idx) => {
      const isDir = Boolean(entry.isDir || entry.isDirectory);
      const sizeStr = isDir ? '—' : (entry.sizeText || formatBytes(entry.sizeBytes));
      const modStr = entry.modified || formatTimestamp(entry.modifiedAt) || '—';
      const scanCls = entry.scanStatus === 'danger' ? 'danger' : (entry.scanStatus === 'warn' ? 'warn' : 'clean');
      const scanText = entry.scanLabel || (scanCls === 'danger' ? 'Zagrożenie' : (scanCls === 'warn' ? 'Wymaga skanu' : 'Guardian OK'));

      return `
        <tr class="explorer-row" data-idx="${idx}">
          <td>
            <span class="explorer-name-cell ${isDir ? 'is-dir' : 'is-file'}">
              ${icon(isDir ? 'folder' : 'document', 15)}
              <span>${escapeHtml(entry.name || '')}</span>
            </span>
          </td>
          <td>${escapeHtml(entry.type || (isDir ? 'Folder' : 'Plik'))}</td>
          <td class="tabular-nums">${escapeHtml(sizeStr)}</td>
          <td class="tabular-nums">${escapeHtml(modStr)}</td>
          <td><span class="scan-badge ${scanCls}">${icon(scanCls === 'clean' ? 'check' : 'alert', 11)} ${escapeHtml(scanText)}</span></td>
        </tr>
      `;
    }).join('');

    el.explorerTbody.querySelectorAll('.explorer-row').forEach(row => {
      row.tabIndex = 0;
      row.onkeydown = event => { if (event.key === 'Enter') { event.preventDefault(); row.click(); } };
      row.onclick = () => {
        const entry = entries[parseInt(row.getAttribute('data-idx'), 10)];
        if (!entry) return;
        const isDir = Boolean(entry.isDir || entry.isDirectory);
        if (isDir) {
          const box = el.explorerTbody.getBoundingClientRect();
          explorerFolderOrigin = Math.min(100, Math.max(0, (row.getBoundingClientRect().top + row.offsetHeight / 2 - box.top) * 100 / Math.max(1, box.height)));
        }
        const fullPath = entry.fullPath || entry.path || '';
        if (window.ZsaBridge.isWebView && window.ZsaBridge.isWebView()) {
          window.ZsaBridge.send('explorer_open_entry', { fullPath: fullPath, isDir: isDir });
          if (isDir) {
            explorerHistory.push(explorerCurrentPath);
          }
        } else {
          if (isDir) requestExplorerDir(fullPath, true);
          else showToast(`Otwieranie pliku: ${entry.name}${state.isPremium ? ' (0ms VIP Turbo)' : ' (kolejka SpeedThrottle)'}`, 'folder');
        }
      };
    });
  }

  // ------------------------------------------------------------------------
  // ZSA MENEDŻER ZADAŃ (Read-Only Live Telemetry, 2s poll ONLY on tab)
  // ------------------------------------------------------------------------
  function startTaskmgrPolling() {
    stopTaskmgrPolling();
    requestTaskmgrStats();
    taskmgrPollInterval = setInterval(() => {
      if (currentTab === 'taskmgr') {
        requestTaskmgrStats();
      } else {
        stopTaskmgrPolling();
      }
    }, 2000);
  }

  function stopTaskmgrPolling() {
    if (taskmgrPollInterval) {
      clearInterval(taskmgrPollInterval);
      taskmgrPollInterval = null;
    }
  }

  function requestTaskmgrStats() {
    if (window.ZsaBridge.isWebView && window.ZsaBridge.isWebView()) {
      window.ZsaBridge.send('taskmgr_get_stats', {});
    } else {
      renderTaskmgrStats({
        cpuPercent: 18,
        ramUsedGb: 6.4,
        ramTotalGb: 16.0,
        ramPercent: 40,
        diskFreeGb: 142.5,
        diskTotalGb: 512.0,
        diskPercent: 72,
        batteryPercent: 100,
        batteryStatus: 'Zasilacz AC',
        uptimeText: '02:14:38',
        guardianActive: state.settings.guardianEnabled,
        lastScannedTarget: 'ZsaOs.Shell (OK)',
        processes: [
          { pid: 4120, name: 'ZsaOs.Shell.exe', ramMb: 184, windowTitle: 'ZSA OS 9.4.2 — Hub' },
          { pid: 3892, name: 'msedgewebview2.exe', ramMb: 245, windowTitle: 'ZSA 24 TV Wallpaper' },
          { pid: 1044, name: 'explorer.exe', ramMb: 92, windowTitle: 'Pulpit Windows' }
        ]
      });
    }
  }

  function renderTaskmgrStats(stats) {
    if (!stats) return;
    lastTaskmgrStats = stats;

    const cpu = Math.max(0, Math.min(100, Math.round(Number(stats.cpuPercent || 0))));
    const ramUsed = Number(stats.ramUsedGb || 0).toFixed(1);
    const ramTotal = Number(stats.ramTotalGb || 0).toFixed(1);
    const ramPct = Math.max(0, Math.min(100, Math.round(Number(stats.ramPercent || 0))));
    const diskFree = Number(stats.diskFreeGb || 0).toFixed(1);
    const diskPct = Math.max(0, Math.min(100, Math.round(Number(stats.diskPercent || 0))));

    if (el.tmCpuVal) el.tmCpuVal.textContent = `${cpu}%`;
    if (el.tmCpuBar) el.tmCpuBar.style.width = `${cpu}%`;
    if (el.tmRamVal) el.tmRamVal.textContent = `${ramUsed} / ${ramTotal} GB`;
    if (el.tmRamBar) el.tmRamBar.style.width = `${ramPct}%`;
    if (el.tmRamSub) el.tmRamSub.textContent = `Wykorzystanie: ${ramPct}%`;
    if (el.tmDiskVal) el.tmDiskVal.textContent = `${diskFree} GB wolne`;
    if (el.tmDiskBar) el.tmDiskBar.style.width = `${diskPct}%`;

    if (el.tmBatteryVal) {
      el.tmBatteryVal.textContent = (typeof stats.batteryPercent === 'number' && stats.batteryPercent >= 0)
        ? `${stats.batteryPercent}%`
        : (stats.batteryStatus || 'AC');
    }
    if (el.tmBatterySub) el.tmBatterySub.textContent = stats.batteryStatus || 'Zasilanie sieciowe AC';
    if (el.tmUptimeVal) el.tmUptimeVal.textContent = `Czas pracy: ${stats.uptimeText || '00:00:00'}`;

    const gActive = stats.guardianActive !== undefined ? Boolean(stats.guardianActive) : Boolean(state.settings.guardianEnabled);
    if (el.tmGuardianStatus) {
      el.tmGuardianStatus.textContent = gActive ? 'AKTYWNY' : 'WSTRZYMANY';
      el.tmGuardianStatus.classList.toggle('active', gActive);
      el.tmGuardianStatus.classList.toggle('paused', !gActive);
    }
    if (el.tmGuardianTarget) {
      const target = stats.lastScannedTarget || stats.guardianLastTarget || 'Czysto (brak naruszeń)';
      el.tmGuardianTarget.textContent = `Ostatnio przeskanowany cel: ${target}`;
    }
    if (el.tmGAi) el.tmGAi.textContent = String((state.guardianStats && state.guardianStats.aiBlocked) || 0);
    if (el.tmGGames) el.tmGGames.textContent = String((state.guardianStats && state.guardianStats.gamesBlocked) || 0);
    if (el.tmGQuarantine) el.tmGQuarantine.textContent = String((state.quarantineLog && state.quarantineLog.length) || 0);

    renderTaskmgrProcessTable();
  }

  function renderTaskmgrProcessTable() {
    if (!el.taskmgrTbody) return;
    const procs = (lastTaskmgrStats && Array.isArray(lastTaskmgrStats.processes)) ? lastTaskmgrStats.processes : [];
    const q = el.taskmgrSearch ? el.taskmgrSearch.value.trim().toLowerCase() : '';
    const filtered = q
      ? procs.filter(p =>
          String(p.name || p.processName || '').toLowerCase().includes(q) ||
          String(p.windowTitle || p.title || '').toLowerCase().includes(q) ||
          String(p.pid || '').includes(q))
      : procs;

    if (filtered.length === 0) {
      el.taskmgrTbody.innerHTML = '<tr><td colspan="4" class="table-empty-cell">Brak pasujących procesów.</td></tr>';
      return;
    }

    el.taskmgrTbody.innerHTML = filtered.map(p => {
      const pname = p.name || p.processName || 'nieznany';
      const ram = Number(p.ramMb !== undefined ? p.ramMb : (p.memoryMb || 0)).toFixed(1);
      const wtitle = p.windowTitle || p.title || '—';
      return `
        <tr>
          <td class="tabular-nums">${escapeHtml(String(p.pid || 0))}</td>
          <td><strong>${escapeHtml(pname)}</strong></td>
          <td class="tabular-nums">${escapeHtml(ram)} MB</td>
          <td>${escapeHtml(wtitle)}</td>
        </tr>
      `;
    }).join('');
  }

  function formatTimestamp(ts) {
    if (!ts) return '';
    const str = String(ts);
    if (str.includes('T')) {
      const d = new Date(str);
      if (!isNaN(d.getTime())) {
        return d.toLocaleString('pl-PL', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
      }
    }
    return str;
  }

  function renderEventGablotka() {
    const se = state.secretEvent || {};
    const unlocked = Array.isArray(se.unlockedEndings) ? se.unlockedEndings : [];
    const unlockedCount = SECRET_ENDINGS_DEF.filter(e => unlocked.includes(e.id)).length;

    if (el.eventGablotkaTitle) {
      el.eventGablotkaTitle.textContent = `Gablotka Zakończeń Eventu (${unlockedCount} / ${SECRET_ENDINGS_DEF.length})`;
    }

    if (el.eventEndingsGrid) {
      el.eventEndingsGrid.innerHTML = SECRET_ENDINGS_DEF.map(def => {
        const isUnlocked = unlocked.includes(def.id);
        return `
          <div class="event-ending-card ${isUnlocked ? 'unlocked' : 'locked'}">
            <div class="ending-icon-box">
              ${icon(isUnlocked ? def.icon : 'lock', 20)}
            </div>
            <div class="ending-content">
              <div class="ending-top-row">
                <span class="ending-code">${escapeHtml(def.code)}</span>
                <span class="ending-status-pill ${isUnlocked ? 'is-unlocked' : ''}">${isUnlocked ? 'ODBLOKOWANO' : 'ZABLOKOWANE'}</span>
              </div>
              <div class="ending-title">${isUnlocked ? escapeHtml(def.title) : '??? • ZAKOŃCZENIE UTAJNIONE'}</div>
              <div class="ending-desc">${isUnlocked ? escapeHtml(def.desc) : 'Przełam system za pomocą sygnału Hakera M., aby ujawnić ten finał.'}</div>
            </div>
          </div>
        `;
      }).join('');
    }

    if (el.eventBossesStrip) {
      const bosses = [
        { name: 'Mister E.', role: 'Firewall Sali 603', defeated: Boolean(se.ernestDefeated) },
        { name: 'Agent P.', role: 'Tajny Kult Cat 6A', defeated: Boolean(se.agentPDefeated) },
        { name: 'Mister W.', role: 'Rdzeń Dyplomatyczny', defeated: Boolean(se.wolodymyrDefeated) }
      ];
      el.eventBossesStrip.innerHTML = `
        <div class="boss-strip-label">BOSSOWIE EVENTU:</div>
        ${bosses.map(b => `
          <span class="boss-chip ${b.defeated ? 'defeated' : ''}">
            ${icon(b.defeated ? 'check-circle' : 'shield', 13)}
            <span>${escapeHtml(b.name)}</span>
            <small>${b.defeated ? 'POKONANY' : 'NIEPOKONANY'}</small>
          </span>
        `).join('')}
        <span class="boss-runs-pill tabular-nums">Próby: ${se.totalRuns || 0}</span>
      `;
    }
  }

  function renderDziennik() {
    const isLibrusConnected = Boolean(state.librus && state.librus.isConnected);
    const displayName = (isLibrusConnected && state.librus.studentDisplayName)
      ? state.librus.studentDisplayName
      : (state.userName === 'Uczeń 3B AT Prog' && !isLibrusConnected ? 'Uczeń ZSA' : state.userName);

    if (el.dziennikName) el.dziennikName.textContent = state.isPremium ? `${displayName} • VIP` : displayName;
    if (el.dziennikRank) el.dziennikRank.textContent = `${state.rankTitle} (Poziom ${state.rankLevel})`;

    if (el.dziennikProgressFill && el.dziennikProgressText) {
      const denom = state.nextRankPoints > 0 ? state.nextRankPoints : 150;
      const pct = Math.min(100, Math.max(4, Math.floor((Math.max(0, state.points) / denom) * 100)));
      el.dziennikProgressFill.style.width = `${pct}%`;
      el.dziennikProgressText.textContent = `Punkty ZSA: ${state.points} / ${state.nextRankPoints} pkt (${pct}%)`;
    }

    if (el.dziennikStrikesContainer) {
      let strikesHtml = '';
      for (let i = 1; i <= state.maxStrikes; i++) {
        const isActive = (i <= state.violationStrikes);
        strikesHtml += `<div class="strike-badge ${isActive ? 'active' : ''}">${icon(isActive ? 'alert' : 'shield', 18)}</div>`;
      }
      el.dziennikStrikesContainer.innerHTML = strikesHtml;
    }

    renderEventGablotka();

    if (el.contractsGrid) {
      if (!state.signedContracts || state.signedContracts.length === 0) {
        el.contractsGrid.innerHTML = `
          <div class="contract-empty-card">
            <h3>Brak podpisanych kontraktów</h3>
            <p>Wzorowy uczeń ZSA — brak kar dyscyplinarnych w archiwum dyrekcji.</p>
            <button id="btn-preview-contract" class="zsa-btn zsa-btn-secondary zsa-btn-sm" style="margin-top: 12px;">
              ${icon('document', 14)} Zobacz wzór Kontraktu ZSA
            </button>
          </div>
        `;
        const prevBtn = document.getElementById('btn-preview-contract');
        if (prevBtn) prevBtn.onclick = () => window.ZsaBridge.send('open_app', { app: 'contract_preview' });
      } else {
        el.contractsGrid.innerHTML = state.signedContracts.map(c => {
          const sigFile = c.signatureFile || '';
          const sigSrc = sigFile.startsWith('data:') ? sigFile : `https://zsa.assets/signatures/${sigFile}`;
          return `
            <div class="contract-mini-card">
              <div class="contract-mini-header">KONTRAKT ZSA: ${escapeHtml(c.serialNumber)}</div>
              <div style="font-size: 11px; color: #475569;">Data podpisania: ${escapeHtml(formatTimestamp(c.signedAt))}</div>
              <div class="contract-mini-reason">Powód: ${escapeHtml(c.reason)}</div>
              <div style="font-size: 11px; font-weight: 700; color: #b91c1c;">Punkty w chwili podpisania: ${c.pointsAtSigning} pkt</div>
              <div class="contract-signature-box">
                <img class="contract-signature-img" src="${sigSrc}" alt="Podpis Ucznia" onerror="this.onerror=null; this.src='data:image/svg+xml;utf8,<svg xmlns=\\'http://www.w3.org/2000/svg\\' width=\\'160\\' height=\\'40\\'><text x=\\'10\\' y=\\'25\\' font-family=\\'cursive\\' font-size=\\'18\\' fill=\\'%231e3a8a\\'>${encodeURIComponent(displayName)}</text></svg>'">
              </div>
              <div class="contract-mini-seal">PIECZĘĆ<br>ZSA MANS</div>
            </div>
          `;
        }).join('');
      }
    }

    if (el.remarksFeed) {
      if (!state.remarksLog || state.remarksLog.length === 0) {
        el.remarksFeed.innerHTML = '<div style="color: var(--zsa-text-muted); font-size: 12px;">Brak wpisów w e-dzienniku. Zdaj egzamin lub odwiedź ZSA Market.</div>';
      } else {
        el.remarksFeed.innerHTML = state.remarksLog.map(r => {
          const isPos = r.deltaPoints >= 0;
          return `
            <div class="remark-entry ${isPos ? 'praise' : 'penalty'}">
              <div class="remark-content">
                <div class="remark-title">${escapeHtml(r.title)}</div>
                <div class="remark-time">${escapeHtml(formatTimestamp(r.timestamp))} • ${escapeHtml(r.type)}</div>
              </div>
              <div class="remark-delta ${isPos ? 'positive' : 'negative'}">
                ${isPos ? '+' : ''}${r.deltaPoints} pkt
              </div>
            </div>
          `;
        }).join('');
      }
    }

    const achList = (Array.isArray(state.catalog.achievements) && state.catalog.achievements.length > 0)
      ? state.catalog.achievements
      : DEFAULT_ACHIEVEMENTS;

    const unlockedCount = achList.filter(a => state.achievements.includes(a.id)).length;
    if (el.achievementsTitle) {
      el.achievementsTitle.textContent = `Odznaki i Osiągnięcia Ucznia (${unlockedCount} / ${achList.length})`;
    }

    if (el.achievementsGrid) {
      el.achievementsGrid.innerHTML = achList.map(ach => {
        const isUnlocked = state.achievements.includes(ach.id);
        const desc = ach.description || ach.desc || '';
        const iconName = resolveAchievementIconKey(ach);
        return `
          <div class="achievement-card ${isUnlocked ? 'unlocked' : 'locked'}">
            <div class="ach-icon">${icon(iconName, 20)}</div>
            <div class="ach-details">
              <div class="ach-title">
                <span>${escapeHtml(ach.title)}</span>
                ${icon(isUnlocked ? 'check' : 'lock', 13)}
              </div>
              <div class="ach-desc">${escapeHtml(desc)}</div>
            </div>
          </div>
        `;
      }).join('');
    }
  }

  function renderQuest() {
    const q = state.redemptionQuest;

    if (el.questPassTimer && el.questPassText) {
      if (state.isPremium) {
        el.questPassTimer.textContent = 'BEZ LIMITU';
        el.questPassText.textContent = 'Jesteś subskrybentem ZSA PREMIUM. Dostęp do AI i gier jest stały i nielimitowany.';
      } else if (state.aiPassRemainingSec > 0) {
        const m = Math.floor(state.aiPassRemainingSec / 60);
        const s = state.aiPassRemainingSec % 60;
        el.questPassTimer.textContent = `${m}:${s < 10 ? '0' : ''}${s}`;
        el.questPassText.textContent = 'Przepustka AI/Gry aktywna. ZSA Guardian wstrzymał blokowanie procesów.';
      } else {
        el.questPassTimer.textContent = '00:00';
        el.questPassText.textContent = 'Dostęp zablokowany przez ZSA Guardian. Ukończ 3 poniższe kroki rehabilitacji, aby zdobyć 60 min wolności.';
      }
    }

    if (el.questAdsCount) el.questAdsCount.textContent = `${Math.min(q.adsRequired, q.adsWatched)} / ${q.adsRequired}`;
    const badgeStep1 = document.getElementById('step-badge-1');
    if (badgeStep1) {
      const done = q.adsWatched >= q.adsRequired;
      badgeStep1.classList.toggle('completed', done);
      badgeStep1.innerHTML = done ? icon('check', 18) : '1';
    }

    if (el.questNewsCount) el.questNewsCount.textContent = `${Math.min(q.newsRequired, q.newsViewed)} / ${q.newsRequired}`;
    if (el.questNewsHeadline && state.currentNews) {
      el.questNewsHeadline.textContent = `Aktualne wydanie ZSA NEWS: "${state.currentNews.title}"`;
    }
    const badgeStep2 = document.getElementById('step-badge-2');
    if (badgeStep2) {
      const done = q.newsViewed >= q.newsRequired;
      badgeStep2.classList.toggle('completed', done);
      badgeStep2.innerHTML = done ? icon('check', 18) : '2';
    }

    if (el.questExamStatus) {
      el.questExamStatus.textContent = q.examPassed ? 'ZALICZONY' : 'OCZEKUJE NA ZDANIE (Próg: 50%)';
      el.questExamStatus.style.color = q.examPassed ? 'var(--zsa-success)' : 'var(--zsa-warning)';
    }
    const badgeStep3 = document.getElementById('step-badge-3');
    if (badgeStep3) {
      badgeStep3.classList.toggle('completed', q.examPassed);
      badgeStep3.innerHTML = q.examPassed ? icon('check', 18) : '3';
    }
  }

  function renderDevicesAndQuarantine() {
    const sub = state.subscription || {};
    const maxDev = (sub.maxDevices > 0 ? sub.maxDevices : null) || (state.isUltra ? 10 : state.isMax ? 5 : (sub.planId === 'annual' ? 3 : (state.isPremium ? 2 : 1)));
    const devices = Array.isArray(state.boundDevices) ? state.boundDevices : [];

    if (el.devicesSectionTitle) {
      el.devicesSectionTitle.textContent = `Moje Urządzenia (Limit ${devices.length} / ${maxDev})`;
    }
    if (el.devicesList) {
      if (devices.length === 0) {
        el.devicesList.innerHTML = `
          <div class="device-card is-current">
            <div class="device-card-left">
              <div class="device-card-icon">${icon('monitor', 16)}</div>
              <div>
                <div class="device-name-row">
                  <span>Ten komputer (ZSA OS 9.4.2)</span>
                  <span class="device-current-pill">TO URZĄDZENIE</span>
                </div>
                <div class="device-meta">Aktywna sesja lokalna • Limit planu: ${maxDev}</div>
              </div>
            </div>
          </div>
        `;
      } else {
        el.devicesList.innerHTML = devices.map(d => `
          <div class="device-card ${d.isCurrentDevice ? 'is-current' : ''}">
            <div class="device-card-left">
              <div class="device-card-icon">${icon('monitor', 16)}</div>
              <div>
                <div class="device-name-row">
                  <span>${escapeHtml(d.deviceName || d.deviceId || 'Komputer ZSA')}</span>
                  ${d.isCurrentDevice ? '<span class="device-current-pill">TO URZĄDZENIE</span>' : ''}
                </div>
                <div class="device-meta tabular-nums">ID: ${escapeHtml(String(d.deviceId || '').slice(0, 12))} • Ostatnio: ${escapeHtml(formatTimestamp(d.lastSeenAt) || 'teraz')}</div>
              </div>
            </div>
            <button type="button" class="zsa-btn zsa-btn-danger zsa-btn-sm btn-unlink-device" data-device-id="${escapeHtml(d.deviceId || '')}" ${d.isCurrentDevice ? 'disabled title="Nie można odłączyć bieżącego urządzenia"' : ''}>
              ${icon('x', 13)} Odłącz
            </button>
          </div>
        `).join('');

        el.devicesList.querySelectorAll('.btn-unlink-device').forEach(btn => {
          btn.onclick = () => {
            const devId = btn.getAttribute('data-device-id');
            if (!devId) return;
            window.ZsaBridge.send('device_unlink', { deviceId: devId });
            showToast('Wysłano żądanie odłączenia urządzenia.', 'monitor');
          };
        });
      }
    }

    const qLog = Array.isArray(state.quarantineLog) ? state.quarantineLog : [];
    if (el.quarantineSectionTitle) {
      el.quarantineSectionTitle.textContent = `Kwarantanna ZSA (${qLog.length} plików)`;
    }
    if (el.btnQuarantinePurgeAll) {
      el.btnQuarantinePurgeAll.disabled = qLog.length === 0;
    }
    if (el.quarantineTbody) {
      if (qLog.length === 0) {
        el.quarantineTbody.innerHTML = '<tr><td colspan="5" class="table-empty-cell">Kwarantanna ZSA jest pusta. Brak wykrytych zagrożeń.</td></tr>';
      } else {
        el.quarantineTbody.innerHTML = qLog.map(item => `
          <tr>
            <td>
              <strong>${escapeHtml(item.originalFileName || 'plik')}</strong>
              <div style="font-size: 11px; color: var(--zsa-text-dim);">${escapeHtml(item.originalPath || '')}</div>
            </td>
            <td>
              <span class="scan-badge danger">${escapeHtml(item.engine || 'Defender')}</span>
              <div style="font-size: 11px; color: var(--zsa-text-muted); margin-top: 3px;">${escapeHtml(item.reason || 'Podejrzany plik')}</div>
            </td>
            <td class="tabular-nums">${escapeHtml(formatBytes(item.sizeBytes))}</td>
            <td class="tabular-nums">${escapeHtml(formatTimestamp(item.quarantinedAt) || '—')}</td>
            <td>
              <div class="quarantine-actions-cell">
                <button type="button" class="zsa-btn zsa-btn-secondary zsa-btn-sm btn-q-restore" data-qid="${escapeHtml(item.id || '')}">
                  ${icon('rotate-ccw', 12)} Przywróć
                </button>
                <button type="button" class="zsa-btn zsa-btn-danger zsa-btn-sm btn-q-purge" data-qid="${escapeHtml(item.id || '')}">
                  ${icon('trash', 12)} Usuń trwale
                </button>
              </div>
            </td>
          </tr>
        `).join('');

        el.quarantineTbody.querySelectorAll('.btn-q-restore').forEach(btn => {
          btn.onclick = () => {
            const id = btn.getAttribute('data-qid');
            if (!id) return;
            window.ZsaBridge.send('quarantine_restore', { id: id });
            showToast('Przywracanie pliku z Kwarantanny ZSA...', 'rotate-ccw');
          };
        });
        el.quarantineTbody.querySelectorAll('.btn-q-purge').forEach(btn => {
          btn.onclick = () => {
            const id = btn.getAttribute('data-qid');
            if (!id) return;
            window.ZsaBridge.send('quarantine_purge', { id: id });
            showToast('Trwale usunięto plik z Kwarantanny ZSA.', 'trash');
          };
        });
      }
    }
  }

  function renderSettings() {
    const s = state.settings;
    const gs = state.guardianStats || {};
    const activeEl = document.activeElement;

    renderDevicesAndQuarantine();

    // Subscription gating (#11)
    const canTheme = Boolean(state.canAccessThemeSettings || state.isPremium || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);
    const canSecurity = Boolean(state.canAccessSecuritySettings || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);

    if (el.settingsThemeCard && el.settingsThemeLock) {
      el.settingsThemeCard.classList.toggle('is-gated', !canTheme);
      el.settingsThemeLock.style.display = canTheme ? 'none' : 'flex';
    }
    if (el.settingsQuarantineCard && el.settingsQuarantineLock) {
      el.settingsQuarantineCard.classList.toggle('is-gated', !canSecurity);
      el.settingsQuarantineLock.style.display = canSecurity ? 'none' : 'flex';
    }
    if (el.settingsSecurityCard && el.settingsSecurityLock) {
      el.settingsSecurityCard.classList.toggle('is-gated', !canSecurity);
      el.settingsSecurityLock.style.display = canSecurity ? 'none' : 'flex';
    }

    if (el.gstatAi) el.gstatAi.textContent = String(gs.aiBlocked || 0);
    if (el.gstatGames) el.gstatGames.textContent = String(gs.gamesBlocked || 0);
    if (el.gstatInstallers) el.gstatInstallers.textContent = String(gs.installersIntercepted || 0);
    if (el.gstatUsb) el.gstatUsb.textContent = String(gs.usbSharesCreated || 0);

    if (el.toggleCoinflipReboot) el.toggleCoinflipReboot.checked = s.coinFlipRebootEnabled !== false;
    if (el.inputCoinflipInterval && activeEl !== el.inputCoinflipInterval) {
      el.inputCoinflipInterval.value = String(s.coinFlipIntervalMinutes || 10);
    }
    if (el.toggleMultiplayerTrolls) el.toggleMultiplayerTrolls.checked = s.multiplayerTrollsOptIn !== false;
    if (el.toggleAutoQuarantine) el.toggleAutoQuarantine.checked = s.autoQuarantineLabMode !== false;
    if (el.inputBillingServerUrl && activeEl !== el.inputBillingServerUrl) {
      el.inputBillingServerUrl.value = s.billingServerUrl || '';
    }
    if (el.inputVtApiKey && activeEl !== el.inputVtApiKey) {
      el.inputVtApiKey.value = s.virusTotalApiKey || '';
    }

    if (el.togglePeriodicExam) el.togglePeriodicExam.checked = s.periodicExamEnabled !== false;
    if (el.inputPeriodicExamInterval && activeEl !== el.inputPeriodicExamInterval) {
      el.inputPeriodicExamInterval.value = String(s.periodicExamIntervalMinutes || 5);
    }
    if (el.toggleUpdatePrank) el.toggleUpdatePrank.checked = s.sessionUpdatePrankEnabled !== false;
    if (el.inputUpdatePrankDelay && activeEl !== el.inputUpdatePrankDelay) {
      el.inputUpdatePrankDelay.value = String(s.sessionUpdateDelayMinutes || 10);
    }
    if (el.toggleRealReboot) el.toggleRealReboot.checked = s.realWindowsRebootOnUpdate !== false;

    if (el.toggleAds) el.toggleAds.checked = Boolean(s.adsEnabled);
    if (el.toggleChaos) el.toggleChaos.checked = Boolean(s.adChaosMode);
    if (el.toggleBootExam) el.toggleBootExam.checked = Boolean(s.bootExamEnabled);
    if (el.toggleGuardian) el.toggleGuardian.checked = Boolean(s.guardianEnabled);
    if (el.toggleCloseAi) el.toggleCloseAi.checked = Boolean(s.guardianCloseAiTab);
    if (el.toggleAggressiveKill) el.toggleAggressiveKill.checked = s.guardianAggressiveKillGames !== false;
    if (el.toggleInterceptInstallers) el.toggleInterceptInstallers.checked = s.guardianInterceptInstallers !== false;
    if (el.toggleUsbShare) el.toggleUsbShare.checked = s.usbSharePromptEnabled !== false;
    if (el.toggleRss) el.toggleRss.checked = Boolean(s.onlineRssEnabled);
    if (el.toggleMascot) el.toggleMascot.checked = Boolean(s.mascotEnabled);
    if (el.toggleSound) el.toggleSound.checked = Boolean(s.soundEnabled);
    if (el.toggleAutostart) el.toggleAutostart.checked = Boolean(s.autostartEnabled);
  }

  function collectSettingsFromDom() {
    const s = state.settings;
    if (el.toggleCoinflipReboot) s.coinFlipRebootEnabled = el.toggleCoinflipReboot.checked;
    if (el.inputCoinflipInterval) {
      const v = parseInt(el.inputCoinflipInterval.value, 10);
      s.coinFlipIntervalMinutes = Math.max(2, Math.min(60, isNaN(v) ? 10 : v));
    }
    if (el.toggleMultiplayerTrolls) s.multiplayerTrollsOptIn = el.toggleMultiplayerTrolls.checked;
    if (el.toggleAutoQuarantine) s.autoQuarantineLabMode = el.toggleAutoQuarantine.checked;
    if (el.inputBillingServerUrl) s.billingServerUrl = el.inputBillingServerUrl.value.trim();
    if (el.inputVtApiKey) s.virusTotalApiKey = el.inputVtApiKey.value.trim();

    if (el.togglePeriodicExam) s.periodicExamEnabled = el.togglePeriodicExam.checked;
    if (el.inputPeriodicExamInterval) {
      const v = parseInt(el.inputPeriodicExamInterval.value, 10);
      s.periodicExamIntervalMinutes = Math.max(2, Math.min(30, isNaN(v) ? 5 : v));
    }
    if (el.toggleUpdatePrank) s.sessionUpdatePrankEnabled = el.toggleUpdatePrank.checked;
    if (el.inputUpdatePrankDelay) {
      const v = parseInt(el.inputUpdatePrankDelay.value, 10);
      s.sessionUpdateDelayMinutes = Math.max(1, Math.min(60, isNaN(v) ? 10 : v));
    }
    if (el.toggleRealReboot) s.realWindowsRebootOnUpdate = el.toggleRealReboot.checked;

    if (el.toggleAds) s.adsEnabled = el.toggleAds.checked;
    if (el.toggleChaos) s.adChaosMode = el.toggleChaos.checked;
    if (el.toggleBootExam) s.bootExamEnabled = el.toggleBootExam.checked;
    if (el.toggleGuardian) s.guardianEnabled = el.toggleGuardian.checked;
    if (el.toggleCloseAi) s.guardianCloseAiTab = el.toggleCloseAi.checked;
    if (el.toggleAggressiveKill) s.guardianAggressiveKillGames = el.toggleAggressiveKill.checked;
    if (el.toggleInterceptInstallers) s.guardianInterceptInstallers = el.toggleInterceptInstallers.checked;
    if (el.toggleUsbShare) s.usbSharePromptEnabled = el.toggleUsbShare.checked;
    if (el.toggleRss) s.onlineRssEnabled = el.toggleRss.checked;
    if (el.toggleMascot) s.mascotEnabled = el.toggleMascot.checked;
    if (el.toggleSound) s.soundEnabled = el.toggleSound.checked;
    if (el.toggleAutostart) s.autostartEnabled = el.toggleAutostart.checked;

    return Object.assign({}, s);
  }

  function syncSettings() {
    const payload = collectSettingsFromDom();
    window.ZsaBridge.send('settings_update', payload);
  }

  // ------------------------------------------------------------------------
  // Games Management, Control Bar & state_update Isolation
  // ------------------------------------------------------------------------
  function getGameController(gameId) {
    if (gameId === 'runner') return window.ZsaRunnerGame || null;
    if (gameId === 'bugblaster') return window.ZsaBugBlasterGame || null;
    if (gameId === 'flappy') return window.ZsaFlappyGame || null;
    if (gameId === 'snake') return window.ZsaSnakeGame || null;
    if (gameId === 'clicker') return window.ZsaClickerGame || null;
    return null;
  }

  function isGameUnlocked(gameId) {
    const game = state.catalog.games.find(g => g.id === gameId);
    return Boolean((game && isGameFree(game)) || state.isPremium || state.ownedGames.includes(gameId));
  }

  function updateGameControlBar(hudInfo) {
    if (el.gameControlsLegend) {
      el.gameControlsLegend.textContent = GAME_CONTROLS_LEGEND[currentGameId] || '';
    }
    if (el.btnGameAutoFire) {
      const isBlaster = currentGameId === 'bugblaster';
      el.btnGameAutoFire.style.display = isBlaster ? 'inline-flex' : 'none';
      if (isBlaster) {
        const autoOn = Boolean(hudInfo && hudInfo.autoFire);
        el.btnGameAutoFire.classList.toggle('is-active-toggle', autoOn);
        el.btnGameAutoFire.innerHTML = `${icon('quest', 13)} <span>Auto-Fire: ${autoOn ? 'ON' : 'OFF'}</span>`;
      }
    }
    if (el.btnGamePlayPause) {
      const st = hudInfo ? hudInfo.state : 'ready';
      if (st === 'playing') {
        el.btnGamePlayPause.innerHTML = `${icon('pause', 13)} <span>Pauza</span>`;
      } else if (st === 'paused') {
        el.btnGamePlayPause.innerHTML = `${icon('play', 13)} <span>Wznów</span>`;
      } else {
        el.btnGamePlayPause.innerHTML = `${icon('play', 13)} <span>Start</span>`;
      }
    }
    if (el.gameHudBest && hudInfo && typeof hudInfo.highScore === 'number') {
      el.gameHudBest.textContent = String(hudInfo.highScore);
    }
    if (el.gameHudCoins) {
      el.gameHudCoins.textContent = `+${sessionGameCoins} C`;
    }
  }

  function checkCurrentGameLock() {
    const game = state.catalog.games.find(g => g.id === currentGameId) || { free: false, priceCoins: 100 };
    const unlocked = isGameFree(game) || state.isPremium || state.ownedGames.includes(currentGameId);

    if (el.gameLockOverlay) {
      if (unlocked) {
        el.gameLockOverlay.style.display = 'none';
        // Mount ONLY if we are on games tab and this game wasn't mounted yet (NEVER reset an already mounted/running game!)
        if (currentTab === 'games' && mountedGameId !== currentGameId) {
          initSelectedGame(currentGameId);
        }
      } else {
        el.gameLockOverlay.style.display = 'flex';
        if (el.gameLockText) {
          el.gameLockText.textContent = `Ta gra wymaga ${game.priceCoins} ZSA Coins lub aktywnego pakietu ZSA PREMIUM.`;
        }
        if (el.btnUnlockGame) {
          el.btnUnlockGame.textContent = `Odblokuj za ${game.priceCoins} Coins`;
          el.btnUnlockGame.disabled = (state.coins < game.priceCoins);
          el.btnUnlockGame.onclick = () => buyGame(currentGameId);
        }
      }
    }
  }

  function switchGame(gameId) {
    stopAllGames();
    currentGameId = gameId;

    el.gameTabBtns.forEach(btn => {
      btn.classList.toggle('active', btn.getAttribute('data-game') === gameId);
    });

    updateGameControlBar({ state: 'ready', highScore: 0, autoFire: false });
    checkCurrentGameLock();

    if (!isGameUnlocked(gameId)) return;
    if (mountedGameId !== gameId) {
      initSelectedGame(gameId);
    }
  }

  function initSelectedGame(gameId) {
    const canvas = document.getElementById('zsa-active-game-canvas');
    const clickerContainer = document.getElementById('zsa-clicker-container');
    mountedGameId = gameId;

    if (gameId === 'clicker') {
      if (el.gameCanvasWrapper) el.gameCanvasWrapper.style.display = 'none';
      if (clickerContainer) {
        clickerContainer.style.display = 'block';
        if (window.ZsaClickerGame) {
          window.ZsaClickerGame.mount(clickerContainer, onGameReward, updateGameControlBar);
        }
      }
    } else {
      if (clickerContainer) clickerContainer.style.display = 'none';
      if (el.gameCanvasWrapper) el.gameCanvasWrapper.style.display = 'flex';
      if (canvas) {
        canvas.style.display = 'block';
        if (gameId === 'runner' && window.ZsaRunnerGame) {
          canvas.width = 800; canvas.height = 400;
          window.ZsaRunnerGame.mount(canvas, onGameReward, updateGameControlBar);
        } else if (gameId === 'bugblaster' && window.ZsaBugBlasterGame) {
          canvas.width = 800; canvas.height = 500;
          window.ZsaBugBlasterGame.mount(canvas, onGameReward, updateGameControlBar);
        } else if (gameId === 'flappy' && window.ZsaFlappyGame) {
          canvas.width = 600; canvas.height = 500;
          window.ZsaFlappyGame.mount(canvas, onGameReward, updateGameControlBar);
        } else if (gameId === 'snake' && window.ZsaSnakeGame) {
          canvas.width = 600; canvas.height = 500;
          window.ZsaSnakeGame.mount(canvas, onGameReward, updateGameControlBar);
        }
      }
    }
  }

  function stopAllGames() {
    if (window.ZsaRunnerGame) window.ZsaRunnerGame.unmount();
    if (window.ZsaBugBlasterGame) window.ZsaBugBlasterGame.unmount();
    if (window.ZsaFlappyGame) window.ZsaFlappyGame.unmount();
    if (window.ZsaSnakeGame) window.ZsaSnakeGame.unmount();
    if (window.ZsaClickerGame) window.ZsaClickerGame.unmount();
    mountedGameId = null;
  }

  function onGameReward(gameId, gameScore, coinsEarned) {
    const rawClamped = Math.max(0, Math.min(15, Math.floor(Number(coinsEarned) || 0)));
    const isUltra = Boolean(state.isUltra || state.isAdminSessionActive);
    const boosted = rawClamped <= 0 ? 0 : Math.min(15, isUltra ? Math.floor(rawClamped * 1.25 + 0.5) : rawClamped);
    const maxDaily = Number(state.maxDailyGameCoins || 45);
    const earnedToday = Number(state.dailyGameCoinsEarned || 0);
    const remainingDaily = Math.max(0, maxDaily - earnedToday);
    const expectedAwarded = Math.min(boosted, remainingDaily);

    sessionGameCoins += expectedAwarded;
    if (el.gameHudCoins) el.gameHudCoins.textContent = `+${sessionGameCoins} C`;

    if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
      state.dailyGameCoinsEarned = earnedToday + expectedAwarded;
      state.coins += expectedAwarded;
      state.points += Math.max(1, Math.min(20, Math.floor((Number(gameScore) || 0) / 100)));
      renderTopBar();
    }

    if (expectedAwarded > 0) {
      showToast(`Wynik: ${gameScore} pkt. Naliczono +${expectedAwarded} ZSA Coins.`, 'award');
    } else if (rawClamped > 0) {
      showToast(`Wynik: ${gameScore} pkt. Osiągnięto dzienny limit ${maxDaily} Coins z gier.`, 'award');
    } else {
      showToast(`Wynik: ${gameScore} pkt.`, 'award');
    }

    window.ZsaBridge.send('game_reward', {
      gameId: gameId,
      score: gameScore,
      coinsEarned: rawClamped
    });
  }

  // ------------------------------------------------------------------------
  // Tab Navigation & Actions
  // ------------------------------------------------------------------------
  const VALID_TABS = [
    'profil', 'market', 'store', 'trolling', 'games', 'legitymacja', 'plan', 'terminarz', 'dziennik', 'quest',
    'wymowki', 'fiszki', 'kalkulator', 'codepad', 'ruletka', 'radio',
    'explorer', 'taskmgr', 'terminal', 'ustawienia'
  ];

  function syncPlanSubTabNav(subTab) {
    const activeNav = subTab === 'terminarz' ? 'terminarz' : 'plan';
    currentTab = activeNav;
    document.body.dataset.activeTab = activeNav;
    window.ZsaBridge.send('hub_tab_selected', { tab: activeNav });
    el.navItems.forEach(item => {
      item.classList.toggle('active', item.dataset.tab === activeNav);
      if (item.dataset.tab === activeNav) item.setAttribute('aria-current', 'page');
      else item.removeAttribute('aria-current');
    });
    if (el.currentTabTitle) {
      el.currentTabTitle.textContent = subTab === 'terminarz'
        ? 'Terminarz'
        : 'Plan lekcji';
    }
  }

  function switchTab(tabId) {
    if (!VALID_TABS.includes(tabId)) return;

    if (currentTab === 'games' && tabId !== 'games') {
      stopAllGames();
    }
    if (currentTab === 'taskmgr' && tabId !== 'taskmgr') {
      stopTaskmgrPolling();
    }

    currentTab = tabId;
    window.ZsaBridge.send('hub_tab_selected', { tab: tabId });
    document.body.dataset.activeTab = tabId;
    const paneTarget = (tabId === 'terminarz') ? 'plan' : tabId;

    el.navItems.forEach(item => {
      item.classList.toggle('active', item.dataset.tab === tabId);
      if (item.dataset.tab === tabId) item.setAttribute('aria-current', 'page');
      else item.removeAttribute('aria-current');
    });

    el.tabPanes.forEach(pane => {
      pane.classList.toggle('active', pane.id === `tab-${paneTarget}`);
    });

    const activeItem = Array.from(el.navItems).find(item => item.dataset.tab === tabId);
    if (el.currentTabTitle) el.currentTabTitle.textContent = activeItem?.getAttribute('aria-label') || 'ZSA OS';

    if (tabId === 'games') {
      switchGame(currentGameId);
    } else if (tabId === 'store') {
      renderStore();
      requestStoreCatalog();
      fetchAllStoreReviews();
    } else if (tabId === 'trolling') {
      renderTrollingHub();
    } else if (tabId === 'explorer') {
      renderExplorerBanner();
      requestExplorerDir(explorerCurrentPath || 'desktop', false);
    } else if (tabId === 'taskmgr') {
      startTaskmgrPolling();
    } else if (tabId === 'plan') {
      if (window.ZsaApps && window.ZsaApps.plan) window.ZsaApps.plan.setSubTab('timetable', true);
    } else if (tabId === 'terminarz') {
      if (window.ZsaApps && window.ZsaApps.plan) window.ZsaApps.plan.setSubTab('terminarz', true);
    } else if (tabId === 'terminal') {
      if (el.terminalInput) el.terminalInput.focus();
    }

    if (window.ZsaApps) {
      window.ZsaApps.onTabChange(tabId);
    }
  }

  function openTrialEndedModal() {
    if (!el.trialEndedModal) return;
    trialEndedModalOpen = true;
    el.trialEndedModal.style.display = 'flex';
  }

  function closeTrialEndedModal(consumePrompt) {
    if (el.trialEndedModal) el.trialEndedModal.style.display = 'none';
    trialEndedModalOpen = false;
    if (consumePrompt !== false) {
      state.trialExpiredPromptPending = false;
      window.ZsaBridge.send('consume_trial_expired_prompt', {});
    }
  }

  function openZasRequiredModal(payload) {
    if (!el.zasRequiredModal) return;
    if (el.zasRequiredContext) {
      const type = payload && payload.type ? String(payload.type).trim() : '';
      const subject = payload && payload.subject ? String(payload.subject).trim() : '';
      const topic = payload && payload.topic ? String(payload.topic).trim() : '';
      const parts = [];
      if (type) parts.push(type.toUpperCase());
      if (subject) parts.push(subject);
      const header = parts.join(' • ');
      const full = topic ? (header ? `${header} — ${topic}` : topic) : header;
      if (full) {
        el.zasRequiredContext.textContent = full;
        el.zasRequiredContext.style.display = 'block';
      } else {
        el.zasRequiredContext.textContent = '';
        el.zasRequiredContext.style.display = 'none';
      }
    }
    el.zasRequiredModal.style.display = 'flex';
  }

  function closeZasRequiredModal() {
    if (el.zasRequiredModal) el.zasRequiredModal.style.display = 'none';
  }

  function buyPremium(isTrial) {
    if (!isTrial) {
      openPayModal(selectedBillingCycle === 'monthly' ? 'monthly' : 'annual', 'stripe');
      return;
    }

    if (!state.librus || !state.librus.isConnected) {
      showToast('Zaloguj się przez Librus w zakładce Profil, aby aktywować jednorazowy test 10 min.', 'lock');
      return;
    }
    if (state.trialUsed) {
      showToast('Jednorazowy okres próbny ZSA Premium (10 min) został już wykorzystany na tym koncie.', 'alert');
      return;
    }

    window.ZsaBridge.send('market_buy_premium', { isTrial: true });
    window.ZsaBridge.playSound('pass');

    if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
      state.isPremium = true;
      state.trialUsed = true;
      state.isTrialActive = true;
      state.activeTheme = 'gold';
      applyTheme('gold');
      renderAll();
    }

    showToast('Aktywowano jednorazowy 10-minutowy okres próbny ZSA PREMIUM.', 'crown');
  }

  function buyMerch(itemId) {
    const item = state.catalog.merch.find(m => m.id === itemId);
    if (!item) return;

    if (state.coins < item.priceCoins) {
      showToast('Za mało ZSA Coins na ten przedmiot.', 'alert');
      return;
    }

    window.ZsaBridge.send('market_buy_merch', { itemId: itemId });
    window.ZsaBridge.playSound('coin');

    if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
      state.coins -= item.priceCoins;
      if (!state.ownedMerch.includes(itemId)) state.ownedMerch.push(itemId);
      renderAll();
    }

    showToast(`ZSA Express: zamówiono „${item.name}”.`, 'market');
  }

  function buyGame(gameId) {
    const game = state.catalog.games.find(g => g.id === gameId);
    if (!game) return;

    if (state.coins < game.priceCoins) {
      showToast('Za mało ZSA Coins na odblokowanie gry.', 'alert');
      return;
    }

    window.ZsaBridge.send('market_buy_game', { gameId: gameId });
    window.ZsaBridge.playSound('pass');

    if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
      state.coins -= game.priceCoins;
      if (!state.ownedGames.includes(gameId)) state.ownedGames.push(gameId);
      renderAll();
      if (currentTab === 'games') switchGame(gameId);
    }

    showToast(`Gra „${game.name}” została odblokowana.`, 'games');
  }

  // ------------------------------------------------------------------------
  // Terminal Emulator Engine (zsa-sh v4.0)
  // ------------------------------------------------------------------------
  const termHistory = [];
  let termHistIndex = -1;

  function initTerminal() {
    if (!el.terminalForm || !el.terminalInput || !el.terminalOutput) return;

    printTerminalLine('system', '==========================================================');
    printTerminalLine('system', '  ZSA OS 9.4.2 Terminal (zsa-sh)                          ');
    printTerminalLine('system', '  Wpisz "help", aby zobaczyć listę dostępnych poleceń.    ');
    printTerminalLine('system', '==========================================================');

    el.terminalForm.onsubmit = function (e) {
      e.preventDefault();
      const rawCmd = el.terminalInput.value.trim();
      if (!rawCmd) return;

      termHistory.push(rawCmd);
      termHistIndex = termHistory.length;

      printTerminalLine('prompt', `uczen@zsa-os:~$ ${rawCmd}`);
      el.terminalInput.value = '';

      handleTerminalCommand(rawCmd);
    };

    el.terminalInput.onkeydown = function (e) {
      if (e.key === 'ArrowUp') {
        if (termHistIndex > 0) {
          termHistIndex--;
          el.terminalInput.value = termHistory[termHistIndex] || '';
        }
      } else if (e.key === 'ArrowDown') {
        if (termHistIndex < termHistory.length - 1) {
          termHistIndex++;
          el.terminalInput.value = termHistory[termHistIndex] || '';
        } else {
          termHistIndex = termHistory.length;
          el.terminalInput.value = '';
        }
      }
    };
  }

  function printTerminalLine(type, text) {
    if (!el.terminalOutput) return;
    const div = document.createElement('div');
    div.className = `terminal-output-line ${type}`;
    div.textContent = text;
    el.terminalOutput.appendChild(div);
    el.terminalOutput.scrollTop = el.terminalOutput.scrollHeight;
  }

  function handleTerminalCommand(cmd) {
    // Delegate v8 commands to ZsaApps.terminalCommands first
    if (window.ZsaApps && window.ZsaApps.terminalCommands && window.ZsaApps.terminalCommands.handle(cmd, state, printTerminalLine)) {
      return;
    }

    const parts = cmd.toLowerCase().split(/\s+/);
    const main = parts[0];

    switch (main) {
      case 'help':
        printTerminalLine('system', 'Dostępne polecenia zsa-sh v5.0:');
        printTerminalLine('system', '  help         — wyświetla niniejszą pomoc');
        printTerminalLine('system', '  neofetch     — specyfikacja systemu i logo ASCII ZSA OS 9.4.2');
        printTerminalLine('system', '  status       — stan ZSA Guardian 9.4.2, subskrypcji i kontraktów');
        printTerminalLine('system', '  terminarz    — nadchodzące sprawdziany i kartkówki z Librusa');
        printTerminalLine('system', '  wymowka      — szybka wymówka dla nauczyciela (Chaos ZSA)');
        printTerminalLine('system', '  haker        — przechwycony sygnał Hakera M.');
        printTerminalLine('system', '  603          — utajnione akta Sali 603 (Mister E. & Agent P.)');
        printTerminalLine('system', '  update       — status aktualizacji ("update now" uruchamia BSOD)');
        printTerminalLine('system', '  event        — uruchom Tajny Event (CTRL+ALT+ENTER)');
        printTerminalLine('system', '  kontrakt     — statystyki kontraktów lub "kontrakt demo"');
        printTerminalLine('system', '  kawa         — nalej kawę z ekspresu MANS');
        printTerminalLine('system', '  hack         — "hack oceny" (ostrożnie!)');
        printTerminalLine('system', '  inf03        — losowa wskazówka egzaminacyjna INF.03 / INF.04');
        printTerminalLine('system', '  matrix       — przełącz motyw na Matrix Terminal');
        printTerminalLine('system', '  clear        — czyści ekran terminala');
        break;

      case 'neofetch': {
        const clsText = (state.librus && state.librus.isConnected && state.librus.className)
          ? state.librus.className
          : 'Brak klasy (połącz Librus)';
        printTerminalLine('gold', `
       /\\_    _/\\      uczen@zsa-os
      /  \\___/  \\     ------------
     (   Z S A   )    OS: ZSA OS 9.4.2 x86_64
      \\ 9.4.2 /      Kernel: ZSA-NT 9.4.2-release
       \\_______/      Shell: zsa-sh 5.0.0
       /       \\      Moduły: 18 (Market 8.0, Trolling, Eksplorator, TaskMgr)
      / ZSA OS \\      Motyw: ${state.activeTheme.toUpperCase()}
     /___________\\    Klasa: ${clsText}
                      Punkty ZSA: ${state.points} pkt  |  Coins: ${state.coins}
                      Status: ${state.isUltra ? 'ZSA ULTRA' : state.isMax ? 'ZSA MAX' : (state.isPremium ? 'PREMIUM VIP' : state.rankTitle)}`);
        break;
      }

      case 'status':
        printTerminalLine('system', '=== STATUS ZSA GUARDIAN 9.4.2 (ZSA OS 9.4.2) ===');
        printTerminalLine('system', `Guardian aktywny: ${state.settings.guardianEnabled ? 'TAK' : 'NIE'}`);
        printTerminalLine('system', `Librus połączony: ${state.librus && state.librus.isConnected ? `TAK (${state.librus.className})` : 'NIE'}`);
        printTerminalLine('system', `Tryb tapety TV: ${state.settings.wallpaperMode || 'borderless'}`);
        printTerminalLine('system', `Ostrzeżenia (Strikes): ${state.violationStrikes} / ${state.maxStrikes}`);
        printTerminalLine('system', `Przepustka AI pozostało: ${state.aiPassRemainingSec} sekund`);
        printTerminalLine('system', `Podpisane kontrakty: ${state.signedContracts.length} szt.`);
        printTerminalLine('system', `Ranga: ${state.rankTitle}`);
        break;

      case 'kontrakt':
        if (parts[1] === 'demo') {
          printTerminalLine('warning', 'Otwieranie wzoru Kontraktu Lojalności ZSA...');
          window.ZsaBridge.send('open_app', { app: 'contract_preview' });
        } else {
          printTerminalLine('system', `W roku ${state.yearlyContractStats.year} podpisano już ${state.yearlyContractStats.totalSigned} Kontraktów ZSA (${state.yearlyContractStats.trendLabel}).`);
          printTerminalLine('system', 'Wpisz "kontrakt demo", aby zobaczyć pełny formularz lockoutu.');
        }
        break;

      case 'kawa':
        printTerminalLine('gold', `
         ( (
          ) )
       .______.
       | ZSA  |]
        \\____/
[OK] Kawa ZSA 500% kofeiny nalana. Produktywność +200%, poziom stresu +400%.`);
        window.ZsaBridge.playSound('pass');
        break;

      case 'hack':
        if (parts[1] === 'oceny') {
          printTerminalLine('warning', '[1/4] Inicjalizacja skryptu bypass_dziennik.sh...');
          setTimeout(() => {
            printTerminalLine('warning', '[2/4] Połączenie z bazą ocen MANS (192.168.1.100)...');
            setTimeout(() => {
              printTerminalLine('warning', '[3/4] Podmienianie oceny 1 z INF.03 na 6...');
              setTimeout(() => {
                printTerminalLine('error', '[ALARM] ZSA Guardian wykrył nieautoryzowaną ingerencję w bazę ocen!');
                printTerminalLine('error', 'Wpisano uwagę dyscyplinarną: "Próba zhakowania e-dziennika" (-25 pkt).');
                window.ZsaBridge.playSound('alarm');
              }, 600);
            }, 600);
          }, 600);
        } else {
          printTerminalLine('system', 'Użycie: hack oceny');
        }
        break;

      case 'inf03': {
        const tips = [
          'CSS: box-sizing: border-box; zapobiega powiększaniu kontenera przez padding i border.',
          'SQL: Zawsze dodawaj warunek WHERE do polecenia UPDATE lub DELETE.',
          'HTML: Znacznik <meta name="viewport"> jest kluczowy dla stron RWD.',
          'PHP: Do zabezpieczenia przed SQL Injection używaj PDO Prepared Statements ($stmt->execute()).',
          'JS: Metoda addEventListener pozwala przypisać wiele funkcji do jednego zdarzenia bez nadpisywania.'
        ];
        printTerminalLine('system', '[INF.03] ' + tips[Math.floor(Math.random() * tips.length)]);
        break;
      }

      case 'matrix':
        printTerminalLine('gold', '01001001 01001110 01000110 00101110 00110000 00110011');
        printTerminalLine('system', 'Przejście w tryb Matrix Terminal...');
        applyTheme('matrix');
        window.ZsaBridge.send('theme_select', { theme: 'matrix' });
        break;

      case 'clear':
        if (el.terminalOutput) el.terminalOutput.innerHTML = '';
        break;

      default:
        printTerminalLine('error', `zsa-sh: nie znaleziono polecenia: "${cmd}". Wpisz "help", aby zobaczyć listę.`);
        break;
    }
  }

  // ------------------------------------------------------------------------
  // Toast notifications
  // ------------------------------------------------------------------------
  function showToast(msg, iconName) {
    let container = document.getElementById('toast-container');
    if (!container) {
      container = document.createElement('div');
      container.id = 'toast-container';
      document.body.appendChild(container);
    }

    const t = document.createElement('div');
    t.className = 'zsa-toast';
    t.innerHTML = `${icon(iconName || 'quest', 16)}<span>${escapeHtml(msg)}</span>`;
    container.appendChild(t);

    setTimeout(() => {
      t.classList.add('is-leaving');
    }, 3560);

    setTimeout(() => {
      if (t.parentNode) t.parentNode.removeChild(t);
    }, 3800);
  }

  // ------------------------------------------------------------------------
  // Helpers & Crisp Inline SVGs
  // ------------------------------------------------------------------------
  function escapeHtml(str) {
    if (!str) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#039;');
  }

  function getMerchIconName(type) {
    const map = {
      hoodie: 'market', mug: 'sparkles', keyboard: 'terminal', coffee: 'quest',
      cap: 'shield', plush: 'star', penguin: 'star', pen: 'pen', goldpen: 'pen',
      shield: 'shield', diploma: 'document', sticker: 'award', backpack: 'layers',
      mousepad: 'code', ticket: 'check-circle', crown: 'crown'
    };
    return map[type] || 'market';
  }

  function getGameSvg(id) {
    const map = {
      runner: 'play',
      bugblaster: 'shield',
      flappy: 'sparkles',
      snake: 'code',
      clicker: 'quest'
    };
    return icon(map[id] || 'games', 36);
  }

  function getProductSvg(type) {
    switch (type) {
      case 'hoodie':
        return `<svg viewBox="0 0 100 100"><path d="M30 20 L40 10 L60 10 L70 20 L85 35 L75 45 L68 38 L68 85 L32 85 L32 38 L25 45 L15 35 Z" fill="#1E293B" stroke="#F97316" stroke-width="2.5"/><circle cx="50" cy="22" r="6" fill="#090C13"/><text x="50" y="56" font-size="11" font-weight="800" fill="#F1F5F9" text-anchor="middle">ZSA</text></svg>`;
      case 'mug':
        return `<svg viewBox="0 0 100 100"><rect x="24" y="24" width="42" height="52" rx="5" fill="#F1F5F9" stroke="#334155" stroke-width="2.5"/><path d="M66 34 C78 34 80 56 66 62" fill="none" stroke="#94A3B8" stroke-width="4"/><text x="45" y="50" font-size="8.5" font-weight="800" fill="#090C13" text-anchor="middle">INF.03</text><text x="45" y="61" font-size="6.5" font-weight="700" fill="#F97316" text-anchor="middle">BEZ AI</text></svg>`;
      case 'keyboard':
        return `<svg viewBox="0 0 100 100"><rect x="14" y="30" width="72" height="40" rx="5" fill="#0F172A" stroke="#475569" stroke-width="2.5"/><rect x="20" y="38" width="8" height="6" rx="1" fill="#F97316"/><rect x="32" y="38" width="8" height="6" rx="1" fill="#38BDF8"/><rect x="44" y="38" width="8" height="6" rx="1" fill="#38BDF8"/><rect x="56" y="38" width="8" height="6" rx="1" fill="#38BDF8"/><rect x="68" y="38" width="12" height="6" rx="1" fill="#EF4444"/><rect x="24" y="54" width="48" height="8" rx="2" fill="#22C55E"/></svg>`;
      case 'coffee':
        return `<svg viewBox="0 0 100 100"><path d="M30 30 L35 80 L65 80 L70 30 Z" fill="#451A03" stroke="#F97316" stroke-width="2.5"/><circle cx="50" cy="55" r="14" fill="#9A3412"/><text x="50" y="59" font-size="9" font-weight="800" fill="#FDE68A" text-anchor="middle">500%</text><path d="M42 20 Q46 14 44 8 M50 20 Q54 14 52 8 M58 20 Q62 14 60 8" stroke="#94A3B8" stroke-width="2" fill="none"/></svg>`;
      case 'cap':
        return `<svg viewBox="0 0 100 100"><path d="M24 56 Q50 24 76 56 Z" fill="#1E293B" stroke="#F97316" stroke-width="2.5"/><path d="M64 56 Q90 56 92 66 Q70 66 54 58 Z" fill="#334155"/><circle cx="48" cy="46" r="5" fill="#EAB308"/></svg>`;
      case 'plush':
      case 'penguin':
        return `<svg viewBox="0 0 100 100"><ellipse cx="50" cy="55" rx="24" ry="28" fill="#1E293B" stroke="#64748B" stroke-width="1.5"/><ellipse cx="50" cy="58" rx="16" ry="20" fill="#F1F5F9"/><circle cx="42" cy="42" r="3" fill="#090C13"/><circle cx="58" cy="42" r="3" fill="#090C13"/><polygon points="46,47 54,47 50,54" fill="#F97316"/><ellipse cx="38" cy="84" rx="8" ry="4" fill="#F97316"/><ellipse cx="62" cy="84" rx="8" ry="4" fill="#F97316"/></svg>`;
      case 'pen':
      case 'goldpen':
        return `<svg viewBox="0 0 100 100"><polygon points="75,15 85,25 32,78 18,84 24,70" fill="#EAB308" stroke="#A16207" stroke-width="2"/><rect x="66" y="25" width="14" height="5" transform="rotate(45 66 25)" fill="#713F12"/><circle cx="22" cy="80" r="2.5" fill="#090C13"/></svg>`;
      case 'shield':
        return `<svg viewBox="0 0 100 100"><path d="M50 14 L78 27 L78 55 C78 75 50 87 50 87 C50 87 22 75 22 55 L22 27 Z" fill="#1E293B" stroke="#EAB308" stroke-width="2.5"/><path d="M50 24 L70 34 L70 52 C70 66 50 75 50 75 C50 75 30 66 30 52 L30 34 Z" fill="#F97316"/><path d="M42 52 L48 58 L60 44" fill="none" stroke="#FFFFFF" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/></svg>`;
      case 'diploma':
        return `<svg viewBox="0 0 100 100"><rect x="22" y="16" width="56" height="68" rx="4" fill="#FBF7EE" stroke="#92400E" stroke-width="2.5"/><line x1="31" y1="30" x2="69" y2="30" stroke="#94A3B8" stroke-width="2.5"/><line x1="31" y1="41" x2="69" y2="41" stroke="#94A3B8" stroke-width="2.5"/><line x1="31" y1="52" x2="60" y2="52" stroke="#94A3B8" stroke-width="2.5"/><circle cx="50" cy="69" r="8" fill="#DC2626"/><polygon points="45,76 50,87 55,76" fill="#DC2626"/></svg>`;
      case 'sticker':
        return `<svg viewBox="0 0 100 100"><rect x="18" y="24" width="64" height="52" fill="#2648C7" stroke="#222421" stroke-width="2"/><text x="50" y="53" font-size="14" font-weight="800" fill="#FCFAF3" text-anchor="middle">ZSA OS</text><text x="50" y="66" font-size="8" font-weight="700" fill="#E6EAF7" text-anchor="middle">MANS 9.2</text></svg>`;
      case 'backpack':
        return `<svg viewBox="0 0 100 100"><rect x="28" y="30" width="44" height="54" rx="10" fill="#1E293B" stroke="#F97316" stroke-width="2.5"/><rect x="36" y="52" width="28" height="24" rx="4" fill="#334155"/><path d="M40 30 L40 20 Q50 13 60 20 L60 30" fill="none" stroke="#EAB308" stroke-width="3"/></svg>`;
      case 'mousepad':
        return `<svg viewBox="0 0 100 100"><rect x="14" y="28" width="72" height="46" rx="5" fill="#090C13" stroke="#475569" stroke-width="2"/><text x="21" y="43" font-size="6.5" fill="#22C55E">display: grid;</text><text x="21" y="54" font-size="6.5" fill="#EAB308">INNER JOIN</text><text x="21" y="65" font-size="6.5" fill="#38BDF8">mysqli_close()</text></svg>`;
      case 'ticket':
        return `<svg viewBox="0 0 100 100"><path d="M16 32 H84 V44 A6 6 0 0 0 84 56 V68 H16 V56 A6 6 0 0 0 16 44 Z" fill="#EAB308" stroke="#A16207" stroke-width="2"/><line x1="36" y1="34" x2="36" y2="66" stroke="#A16207" stroke-width="2" stroke-dasharray="4 3"/><text x="60" y="49" font-size="9" font-weight="800" fill="#090C13" text-anchor="middle">VIP PASS</text><text x="60" y="60" font-size="7" font-weight="700" fill="#713F12" text-anchor="middle">NO EXAM</text></svg>`;
      case 'crown':
        return `<svg viewBox="0 0 100 100"><path d="M18 72 L24 34 L40 50 L50 24 L60 50 L76 34 L82 72 Z" fill="#EAB308" stroke="#F97316" stroke-width="2" stroke-linejoin="round"/><rect x="18" y="72" width="64" height="9" rx="3" fill="#CA8A04"/></svg>`;
      default:
        return `<svg viewBox="0 0 100 100"><circle cx="50" cy="50" r="28" fill="#1E293B" stroke="#F97316" stroke-width="2.5"/><text x="50" y="54" font-size="14" font-weight="800" fill="#F1F5F9" text-anchor="middle">ZSA</text></svg>`;
    }
  }

  // ------------------------------------------------------------------------
  // Initialization & Event Binding
  // ------------------------------------------------------------------------
  function init() {
    cacheDom();
    const nativeWindow = Boolean(window.chrome?.webview);
    document.body.classList.toggle('native-window', nativeWindow);
    const narrow = matchMedia('(max-width:610px)');
    const navToggle = document.getElementById('toggle-nav');
    function setCompactMenu(compact) {
      document.body.classList.toggle('compact-menu', compact);
      const label = compact ? 'Rozwiń menu aplikacji' : 'Zwiń menu aplikacji';
      navToggle.setAttribute('aria-expanded', String(!compact));
      navToggle.setAttribute('aria-label', label);
      navToggle.title = label;
    }
    setCompactMenu(nativeWindow || narrow.matches);
    narrow.addEventListener('change', event => setCompactMenu(event.matches));
    navToggle.addEventListener('click', () => setCompactMenu(!document.body.classList.contains('compact-menu')));
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);

    if (window.ZsaBridge.isWebView && window.ZsaBridge.isWebView()) {
      document.body.classList.add('in-webview');
    }

    window.ZsaBridge.on('state_update', function (snapshot) {
      updateState(snapshot);
    });

    window.ZsaBridge.on('hub_open_tab', function (payload) {
      if (payload && payload.tab) {
        switchTab(payload.tab);
        if (payload.tab === 'store' && payload.appId) {
          openStoreDetail(payload.appId);
        }
      }
    });

    window.ZsaBridge.on('wheel_result', function (payload) {
      if (window.ZsaApps) window.ZsaApps.onWheelResult(payload);
    });

    window.ZsaBridge.on('explorer_dir_data', function (payload) {
      renderExplorerData(payload);
    });

    window.ZsaBridge.on('taskmgr_stats', function (payload) {
      renderTaskmgrStats(payload);
    });

    window.ZsaBridge.on('subscription_result', function (payload) {
      if (!payload) return;
      if (payload.message) showToast(payload.message, payload.success ? 'crown' : 'alert');
      if (payload.success) closePayModal();
    });

    window.ZsaBridge.on('license_result', function (payload) {
      if (!payload) return;
      if (payload.message) showToast(payload.message, payload.success ? 'key' : 'alert');
      if (payload.success) {
        if (el.payLicenseInput) el.payLicenseInput.value = '';
        closePayModal();
      }
    });

    window.ZsaBridge.on('troll_result', function (payload) {
      if (payload && payload.message) {
        showToast(payload.message, payload.success ? 'flame' : 'alert');
      }
    });

    window.ZsaBridge.on('toast', function (payload) {
      if (payload && payload.message) {
        showToast(payload.message, payload.icon || 'sparkles');
      }
    });

    // ZSA Store 2.0 (GitHub App Store + Reviews) bridge events
    window.ZsaBridge.on('store_catalog_data', function (payload) {
      if (!payload) return;
      if (typeof payload.hasPro === 'boolean') state.hasZSendAnywherePro = payload.hasPro;
      if (typeof payload.isUltra === 'boolean') state.isUltra = payload.isUltra;
      const apps = Array.isArray(payload.apps) ? payload.apps : [];

      ['zet', 'ztv', 'zas', 'zcord'].forEach(appId => {
        const found = apps.find(a => normalizeStoreAppId(a.appId || a.id) === appId)
          || (appId === 'zet' ? (payload.zet || payload.zsendanywhere) : payload[appId]);
        if (found) {
          state.storeCatalog[appId] = Object.assign({}, getStoreRuntime(appId), {
            appId: appId,
            version: found.version || '9.4.2',
            installed: Boolean(found.installed ?? found.isInstalled),
            installing: false
          });
        }
      });
      renderStore();
    });

    window.ZsaBridge.on('terminarz_zas_missing', function (payload) {
      openZasRequiredModal(payload || {});
    });

    window.ZsaBridge.on('store_install_result', function (payload) {
      if (!payload) return;
      const targetKey = normalizeStoreAppId(payload.appId || 'zet');
      const entry = getStoreRuntime(targetKey);
      const msg = payload.message || (payload.success ? 'Operacja ZSA Store zakończona pomyślnie.' : 'Błąd instalacji aplikacji ZSA Store.');
      if (entry) {
        entry.installing = false;
        const isUninstall = payload.action === 'uninstall' || /odinstalowano/i.test(msg);
        if (payload.success) {
          entry.installed = !isUninstall;
        }
      }
      setStoreBanner(msg, !payload.success);
      showToast(msg, payload.success ? 'check-circle' : 'alert');
      renderStore();
    });

    window.ZsaBridge.on('store_reviews_data', function (payload) {
      if (!payload) return;
      const id = normalizeStoreAppId(payload.appId || storeSelectedAppId || 'zet');
      applyStoreReviewsPayload(id, payload);
      renderStore();
    });

    window.ZsaBridge.on('store_review_result', function (payload) {
      if (!payload) return;
      if (el.btnStoreReviewSubmit) el.btnStoreReviewSubmit.disabled = false;
      const id = normalizeStoreAppId(payload.appId || storeSelectedAppId || 'zet');
      if (payload.success || payload.ok) {
        storeReviewEditingAppId = null;
        if (el.storeReviewText) el.storeReviewText.value = '';
        showToast(payload.message || 'Twoja opinia została opublikowana w ZSA Store!', 'check-circle');
        fetchStoreReviews(id);
      } else {
        showToast(payload.message || 'Nie udało się opublikować opinii.', 'alert');
      }
    });

    window.ZsaBridge.on('update_nickname_result', function (payload) {
      if (!payload) return;
      if (payload.success || payload.ok) {
        if (payload.nickname) state.userName = payload.nickname;
        profilEditingNick = false;
        renderTopBar();
        renderProfil();
        showToast(payload.message || 'Zapisano nowy nick.', 'check-circle');
      } else {
        showToast(payload.message || 'Nie udało się zmienić nicku.', 'alert');
      }
    });

    window.ZsaBridge.on('report_blocked_service_result', function (payload) {
      if (!payload) return;
      if (el.btnReportServiceSubmit) el.btnReportServiceSubmit.disabled = false;
      const ok = Boolean(payload.success || payload.ok);
      const msg = payload.message || (ok ? 'Zgłoszenie zostało przesłane do administracji ZSA OS.' : 'Nie udało się wysłać zgłoszenia.');
      if (el.reportServiceStatus) {
        el.reportServiceStatus.textContent = msg;
      }
      if (ok) {
        if (el.reportServiceName) el.reportServiceName.value = '';
        if (el.reportServiceReason) el.reportServiceReason.value = '';
      }
      showToast(msg, ok ? 'check-circle' : 'alert');
    });

    // Profil (Konto ZSA OS 9.4.2) bridge events
    window.ZsaBridge.on('profile_2fa_setup_result', function (payload) {
      if (!payload) return;
      if (!payload.success) {
        showToast(payload.message || 'Nie udało się rozpocząć konfiguracji 2FA.', 'alert');
        return;
      }
      if (el.profil2faSetupBox) el.profil2faSetupBox.style.display = 'flex';
      const uri = payload.otpAuthUri || payload.otpauthUrl || '';
      if (el.profil2faQrImg && uri && window.ZsaQr && typeof window.ZsaQr.toDataUrl === 'function') {
        try {
          el.profil2faQrImg.src = window.ZsaQr.toDataUrl(uri, 180);
        } catch (err) {
          console.error('Local QR render failed:', err);
        }
      }
      if (el.profil2faSecretCode) {
        el.profil2faSecretCode.textContent = payload.secret || '—';
      }
      if (el.profil2faRecoveryList) {
        const codes = Array.isArray(payload.recoveryCodes) ? payload.recoveryCodes : [];
        el.profil2faRecoveryList.innerHTML = codes.map(c => `<div class="profil-recovery-chip">${escapeHtml(c)}</div>`).join('');
      }
      if (el.profil2faConfirmInput) {
        el.profil2faConfirmInput.value = '';
        el.profil2faConfirmInput.focus();
      }
      showToast('Zeskanuj kod QR w Google Authenticator i wpisz 6-cyfrowy kod.', 'key');
    });

    window.ZsaBridge.on('profile_2fa_result', function (payload) {
      if (!payload) return;
      if (typeof payload.enabled === 'boolean') {
        state.accountTwoFactorEnabled = payload.enabled;
      }
      if (payload.success) {
        if (el.profil2faSetupBox) el.profil2faSetupBox.style.display = 'none';
        if (el.profil2faConfirmInput) el.profil2faConfirmInput.value = '';
        if (el.profil2faDisableInput) el.profil2faDisableInput.value = '';
        renderProfil();
      }
      if (payload.message) {
        showToast(payload.message, payload.success ? 'shield-check' : 'alert');
      }
    });

    window.ZsaBridge.on('profile_sync_result', function (payload) {
      if (payload && payload.message) {
        showToast(payload.message, payload.success ? 'check-circle' : 'alert');
      }
    });

    // Profil UI bindings
    if (el.btnProfilConnectLibrus) {
      el.btnProfilConnectLibrus.onclick = () => {
        window.ZsaBridge.send('open_librus_sync', {});
        showToast('Otwieranie logowania Librus Synergia...', 'external-link');
      };
    }
    if (el.btnProfilUploadAvatar && el.profilAvatarFile) {
      el.btnProfilUploadAvatar.onclick = () => el.profilAvatarFile.click();
      el.profilAvatarFile.onchange = () => {
        const file = el.profilAvatarFile.files && el.profilAvatarFile.files[0];
        if (!file) return;
        resizeAvatarFile(file, (dataUrl) => {
          state.profileAvatarDataUrl = dataUrl;
          window.ZsaBridge.send('profile_set_avatar', { avatarDataUrl: dataUrl });
          renderTopBar();
          renderProfil();
          showToast('Zapisano nowy awatar konta ZSA OS (ZSA Synchronizacja).', 'camera');
        });
        el.profilAvatarFile.value = '';
      };
    }
    if (el.btnProfilSyncNow) {
      el.btnProfilSyncNow.onclick = () => {
        window.ZsaBridge.send('profile_sync_now', {});
        showToast('Uruchomiono ZSA Synchronizację konta...', 'refresh');
      };
    }
    if (el.btnProfilDevicesSync) {
      el.btnProfilDevicesSync.onclick = () => {
        window.ZsaBridge.send('profile_sync_now', {});
        showToast('Synchronizacja listy urządzeń (ZSA Synchronizacja)...', 'refresh');
      };
    }
    if (el.btnProfilLogoutNow) {
      el.btnProfilLogoutNow.onclick = () => {
        window.ZsaBridge.send('profile_logout_now', {});
        showToast('Wylogowywanie z konta ZSA OS na tym stanowisku...', 'lock');
      };
    }
    if (el.btnProfil2faSetup) {
      el.btnProfil2faSetup.onclick = () => {
        window.ZsaBridge.send('profile_2fa_setup', {});
      };
    }
    if (el.btnProfil2faCopy && el.profil2faSecretCode) {
      el.btnProfil2faCopy.onclick = () => {
        const sec = el.profil2faSecretCode.textContent.trim();
        if (sec && navigator.clipboard && navigator.clipboard.writeText) {
          navigator.clipboard.writeText(sec).catch(() => {});
          showToast('Skopiowano klucz Base32 do schowka.', 'copy');
        }
      };
    }
    if (el.btnProfil2faConfirm) {
      el.btnProfil2faConfirm.onclick = () => {
        const code = (el.profil2faConfirmInput ? el.profil2faConfirmInput.value : '').replace(/\D/g, '').slice(0, 6);
        if (code.length !== 6) {
          showToast('Wpisz 6-cyfrowy kod z Google Authenticator.', 'alert');
          return;
        }
        window.ZsaBridge.send('profile_2fa_confirm', { code: code });
      };
    }
    if (el.btnProfil2faDisable) {
      el.btnProfil2faDisable.onclick = () => {
        const code = (el.profil2faDisableInput ? el.profil2faDisableInput.value : '').trim();
        if (!code) {
          showToast('Wpisz aktualny 6-cyfrowy kod 2FA lub kod zapasowy.', 'alert');
          return;
        }
        window.ZsaBridge.send('profile_2fa_disable', { code: code });
      };
    }
    if (el.btnProfilStripePortal) {
      el.btnProfilStripePortal.onclick = () => {
        const base = ((state.settings && state.settings.billingServerUrl) || 'https://zsa-os-billing-v8.zsa-os.workers.dev').replace(/\/+$/, '');
        const portalUrl = (state.billingConfig && state.billingConfig.stripePortalUrl) || `${base}/api/billing/portal`;
        window.ZsaBridge.send('open_external_url', { url: portalUrl });
        showToast('Otwieranie Portalu Klienta Stripe...', 'credit-card');
      };
    }
    if (el.btnProfilGoMarket) {
      el.btnProfilGoMarket.onclick = () => switchTab('market');
    }

    // Profile inline nickname editing (9.4.2)
    const submitProfileNickname = () => {
      if (!el.profilNickInput) return;
      const nick = el.profilNickInput.value.trim();
      if (nick.length < 2 || nick.length > 24) {
        showToast('Nick musi mieć od 2 do 24 znaków.', 'alert');
        el.profilNickInput.focus();
        return;
      }
      state.userName = nick;
      profilEditingNick = false;
      window.ZsaBridge.send('update_nickname', { nickname: nick });
      renderTopBar();
      renderProfil();
      showToast(`Zapisywanie nicku: ${nick}...`, 'check');
    };
    if (el.btnProfilEditNick) {
      el.btnProfilEditNick.onclick = () => {
        profilEditingNick = true;
        renderProfil();
        if (el.profilNickInput) {
          el.profilNickInput.value = getDisplayUserName();
          el.profilNickInput.focus();
          el.profilNickInput.select();
        }
      };
    }
    if (el.btnProfilNickSave) {
      el.btnProfilNickSave.onclick = submitProfileNickname;
    }
    if (el.btnProfilNickCancel) {
      el.btnProfilNickCancel.onclick = () => {
        profilEditingNick = false;
        renderProfil();
      };
    }
    if (el.profilNickInput) {
      el.profilNickInput.addEventListener('keydown', (e) => {
        if (e.key === 'Enter') {
          e.preventDefault();
          submitProfileNickname();
        } else if (e.key === 'Escape') {
          profilEditingNick = false;
          renderProfil();
        }
      });
    }

    el.navItems.forEach(item => {
      item.onclick = function () {
        switchTab(this.getAttribute('data-tab'));
      };
    });

    el.gameTabBtns.forEach(btn => {
      btn.onclick = function () {
        switchGame(this.getAttribute('data-game'));
      };
    });

    if (el.btnGamePlayPause) {
      el.btnGamePlayPause.onclick = function () {
        const ctrl = getGameController(currentGameId);
        if (ctrl && typeof ctrl.togglePause === 'function') ctrl.togglePause();
        this.blur();
      };
    }

    if (el.btnGameRestart) {
      el.btnGameRestart.onclick = function () {
        const ctrl = getGameController(currentGameId);
        if (ctrl && typeof ctrl.restart === 'function') ctrl.restart();
        this.blur();
      };
    }

    if (el.btnGameAutoFire) {
      el.btnGameAutoFire.onclick = function () {
        if (currentGameId === 'bugblaster' && window.ZsaBugBlasterGame) {
          window.ZsaBugBlasterGame.toggleAutoFire();
        }
        this.blur();
      };
    }

    if (el.statWastedTime) el.statWastedTime.onclick = () => switchTab('market');
    if (el.btnTrialPremium) el.btnTrialPremium.onclick = () => buyPremium(true);
    if (el.statPremium) el.statPremium.onclick = () => switchTab('market');
    if (el.btnOpenLicenseQuick) el.btnOpenLicenseQuick.onclick = () => openPayModal(selectedBillingCycle === 'monthly' ? 'ultra_monthly' : 'ultra_annual', 'license');
    if (el.btnDevicesUpgrade) el.btnDevicesUpgrade.onclick = () => switchTab('market');

    if (el.btnCopyPromo) {
      el.btnCopyPromo.onclick = () => {
        const code = (state.billingConfig && state.billingConfig.promoCode) || 'ZSA2026';
        if (navigator.clipboard && navigator.clipboard.writeText) {
          navigator.clipboard.writeText(code).catch(() => {});
        }
        showToast(`Skopiowano kod promocyjny ${code} (-20% w Stripe BLIK / Karta)!`, 'copy');
      };
    }

    if (el.btnOpenStripePortal) {
      el.btnOpenStripePortal.onclick = () => {
        window.ZsaBridge.send('subscription_open_portal', {});
        showToast('Otwieranie bezpiecznego portalu klienta Stripe...', 'credit-card');
      };
    }

    if (el.billingToggleBtns) {
      el.billingToggleBtns.forEach(btn => {
        btn.onclick = () => {
          selectedBillingCycle = btn.getAttribute('data-cycle') || 'annual';
          renderMarket();
          animateBillingPriceSwitch();
        };
      });
    }

    document.querySelectorAll('.btn-open-pay').forEach(btn => {
      btn.onclick = () => openPayModal(btn.getAttribute('data-plan') || 'annual', 'stripe');
    });

    document.querySelectorAll('.btn-stripe-direct').forEach(btn => {
      btn.onclick = () => {
        const planId = btn.dataset.plan || btn.getAttribute('data-plan') || 'annual';
        const meta = PLAN_META[planId];
        window.ZsaBridge.send('subscription_buy_stripe', { planId: planId });
        showToast(
          `Otwieranie Stripe (ZSA Net)${meta ? ` — ${meta.name}` : ''} • kod ZSA2026 (-20%)!`,
          'credit-card'
        );
      };
    });

    document.querySelectorAll('.btn-buy-sub-coins').forEach(btn => {
      btn.onclick = () => {
        const tierId = btn.getAttribute('data-coin-tier') || 'premium';
        buySubscriptionWithCoins(tierId);
      };
    });

    if (el.btnMarketGoStore) {
      el.btnMarketGoStore.onclick = () => {
        switchTab('store');
        openStoreDetail('zet');
      };
    }
    if (el.btnMarketOpenZcordStore) {
      el.btnMarketOpenZcordStore.onclick = () => {
        switchTab('store');
        openStoreDetail('zcord');
      };
    }
    if (el.btnStoreRefresh) {
      el.btnStoreRefresh.onclick = () => {
        setStoreBanner('', false);
        requestStoreCatalog();
        fetchAllStoreReviews();
        showToast('Odświeżanie katalogu ZSA Store...', 'refresh');
      };
    }
    if (el.storeSearchInput) {
      el.storeSearchInput.oninput = () => {
        storeSearchQuery = el.storeSearchInput.value || '';
        renderStore();
      };
    }
    if (el.storeCategoryBar) {
      el.storeCategoryBar.querySelectorAll('.store-cat-btn').forEach(btn => {
        btn.onclick = () => {
          storeActiveCategory = btn.getAttribute('data-store-cat') || 'all';
          el.storeCategoryBar.querySelectorAll('.store-cat-btn').forEach(b => {
            b.classList.toggle('active', b === btn);
          });
          renderStore();
        };
      });
    }
    if (el.btnStoreDetailBack) {
      el.btnStoreDetailBack.onclick = closeStoreDetail;
    }
    if (el.btnStoreReviewGoProfil) {
      el.btnStoreReviewGoProfil.onclick = () => switchTab('profil');
    }
    if (el.storeReviewStars) {
      el.storeReviewStars.querySelectorAll('.store-star-btn').forEach(btn => {
        btn.onclick = () => setStoreReviewStars(btn.getAttribute('data-star'));
      });
    }
    if (el.btnStoreReviewCancel) {
      el.btnStoreReviewCancel.onclick = () => {
        storeReviewEditingAppId = null;
        if (el.storeReviewText) el.storeReviewText.value = '';
        if (storeSelectedAppId) renderStoreReviews(storeSelectedAppId);
      };
    }
    if (el.storeReviewAnon) {
      el.storeReviewAnon.onchange = () => {
        if (storeSelectedAppId) renderStoreReviews(storeSelectedAppId);
      };
    }
    if (el.storeReviewForm) {
      el.storeReviewForm.onsubmit = async (e) => {
        e.preventDefault();
        if (!storeSelectedAppId) return;
        const id = storeSelectedAppId;
        if (!state.librus || !state.librus.isConnected || !state.librusAccountHash) {
          showToast('Zaloguj się przez Librus w zakładce Profil, aby dodać opinię.', 'lock');
          return;
        }
        const text = el.storeReviewText ? el.storeReviewText.value.trim() : '';
        if (text.length < 3) {
          showToast('Opinia musi mieć co najmniej 3 znaki.', 'alert');
          return;
        }
        const canPostAnon = Boolean(state.isPremium || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);
        const isAnonymous = canPostAnon && Boolean(el.storeReviewAnon && el.storeReviewAnon.checked);
        const isEdit = storeReviewEditingAppId === id;
        if (el.btnStoreReviewSubmit) el.btnStoreReviewSubmit.disabled = true;

        try {
          const base = getBillingServerBase();
          const resp = await fetch(`${base}/api/store/reviews`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
              appId: id,
              librusHash: state.librusAccountHash,
              authorName: getDisplayUserName(),
              authorClass: (state.librus && state.librus.className) || '',
              rating: storeReviewRating,
              text: text,
              avatarDataUrl: state.profileAvatarDataUrl || '',
              isAnonymous: isAnonymous
            })
          });
          const data = await resp.json().catch(() => ({}));
          if (!resp.ok || data.ok === false) {
            showToast(data.error || 'Nie udało się zapisać opinii.', 'alert');
          } else {
            storeReviewEditingAppId = null;
            if (el.storeReviewText) el.storeReviewText.value = '';
            showToast(isEdit ? 'Zaktualizowano Twoją opinię w ZSA Store!' : 'Twoja opinia została opublikowana w ZSA Store!', 'check-circle');
            await fetchStoreReviews(id);
          }
        } catch (_) {
          window.ZsaBridge.send('store_post_review', {
            appId: id,
            rating: storeReviewRating,
            text: text,
            avatarDataUrl: state.profileAvatarDataUrl || '',
            isAnonymous: isAnonymous
          });
          showToast('Publikowanie opinii w ZSA Store...', 'check');
        } finally {
          if (el.btnStoreReviewSubmit) el.btnStoreReviewSubmit.disabled = false;
        }
      };
    }

    document.querySelectorAll('.btn-buy-coins-stripe').forEach(btn => {
      btn.onclick = () => {
        const packId = btn.getAttribute('data-pack') || 'coins_500';
        window.ZsaBridge.send('coins_buy_stripe', { packId: packId });
        showToast('Otwieranie płatności Stripe (BLIK / Przelewy24 / Karta) za pakiet ZSA Coins...', 'credit-card');
      };
    });

    // ZSA Pay Modal controls
    if (el.btnClosePayModal) el.btnClosePayModal.onclick = closePayModal;
    if (el.payModal) {
      el.payModal.onclick = (e) => {
        if (e.target === el.payModal) closePayModal();
      };
    }
    document.addEventListener('keydown', (e) => {
      if (e.key === 'Escape') {
        if (el.payModal && el.payModal.style.display !== 'none') {
          closePayModal();
        }
        if (el.trialEndedModal && el.trialEndedModal.style.display !== 'none') {
          closeTrialEndedModal(true);
        }
        if (el.zasRequiredModal && el.zasRequiredModal.style.display !== 'none') {
          closeZasRequiredModal();
        }
      }
    });

    // ZAS Required Modal controls (Terminarz -> ZAS Study Prep, 9.4.2)
    if (el.btnCloseZasRequiredModal) {
      el.btnCloseZasRequiredModal.onclick = closeZasRequiredModal;
    }
    if (el.btnZasRequiredDismiss) {
      el.btnZasRequiredDismiss.onclick = closeZasRequiredModal;
    }
    if (el.zasRequiredModal) {
      el.zasRequiredModal.onclick = (e) => {
        if (e.target === el.zasRequiredModal) closeZasRequiredModal();
      };
    }
    if (el.btnZasRequiredOpenStore) {
      el.btnZasRequiredOpenStore.onclick = () => {
        closeZasRequiredModal();
        switchTab('store');
        openStoreDetail('zas');
      };
    }

    // Trial-Ended Modal controls (9.4.2)
    if (el.btnCloseTrialEndedModal) {
      el.btnCloseTrialEndedModal.onclick = () => closeTrialEndedModal(true);
    }
    if (el.trialEndedModal) {
      el.trialEndedModal.onclick = (e) => {
        if (e.target === el.trialEndedModal) closeTrialEndedModal(true);
      };
    }
    if (el.btnTrialEndedMonthly) {
      el.btnTrialEndedMonthly.onclick = () => {
        window.ZsaBridge.send('open_stripe_checkout', { plan: 'monthly' });
        closeTrialEndedModal(true);
        showToast('Otwieranie płatności Stripe — ZSA Premium Miesięczny (19,99 zł/m)...', 'credit-card');
      };
    }
    if (el.btnTrialEndedAnnual) {
      el.btnTrialEndedAnnual.onclick = () => {
        window.ZsaBridge.send('open_stripe_checkout', { plan: 'annual' });
        closeTrialEndedModal(true);
        showToast('Otwieranie płatności Stripe — ZSA Premium Roczny (-40%, 11,99 zł/m)...', 'credit-card');
      };
    }
    if (el.btnTrialEndedMarket) {
      el.btnTrialEndedMarket.onclick = () => {
        closeTrialEndedModal(true);
        switchTab('market');
      };
    }
    if (el.payTabBtns) {
      el.payTabBtns.forEach(btn => {
        btn.onclick = () => setPayModalTab(btn.getAttribute('data-pay-tab') || 'stripe');
      });
    }
    document.querySelectorAll('[data-launch]').forEach(button => {
      button.onclick = () => window.ZsaBridge.send('open_app', { app: button.dataset.launch });
    });
    if (el.btnPayStripeGo) {
      el.btnPayStripeGo.onclick = () => {
        window.ZsaBridge.send('subscription_buy_stripe', { planId: activePayPlanId });
        showToast('Przekierowanie do Stripe Checkout (BLIK / Przelewy24 / Karta) — kod ZSA2026 (-20%)!', 'credit-card');
      };
    }
    if (el.btnPayLicenseActivate) {
      el.btnPayLicenseActivate.onclick = () => {
        const key = el.payLicenseInput ? el.payLicenseInput.value.trim() : '';
        if (!key) {
          showToast('Wpisz klucz licencyjny ECDSA (ZSA8-... / ZSA9-...) przed aktywacją.', 'alert');
          return;
        }
        window.ZsaBridge.send('subscription_activate_license', { licenseKey: key });
      };
    }
    if (el.btnPayDemoCoins) {
      el.btnPayDemoCoins.onclick = () => {
        const meta = PLAN_META[activePayPlanId];
        const tierId = (meta && meta.coinTierId) || 'premium';
        buySubscriptionWithCoins(tierId);
      };
    }

    // Centrum Trollingu bindings
    if (el.trollTargetCards) {
      el.trollTargetCards.forEach(card => {
        card.onclick = () => {
          selectedTrollTarget = card.getAttribute('data-target') || 'self';
          renderTrollingHub();
        };
      });
    }
    if (el.btnTrollBuyOne) {
      el.btnTrollBuyOne.onclick = () => {
        window.ZsaBridge.send('troll_buy_stripe', { targetMode: 'one_random' });
        showToast('Otwieranie płatności Stripe za 1x Trolling (1 Losowy PC — 9,99 zł)...', 'credit-card');
      };
    }
    if (el.btnTrollBuyAll) {
      el.btnTrollBuyAll.onclick = () => {
        window.ZsaBridge.send('troll_buy_stripe', { targetMode: 'all_pcs' });
        showToast('Otwieranie płatności Stripe za Masowy Trolling (WSZYSTKIE PC — 39,99 zł)...', 'credit-card');
      };
    }
    if (el.trollExamSubject) el.trollExamSubject.onchange = updateTrollSummary;
    if (el.trollExamLevel) el.trollExamLevel.onchange = updateTrollSummary;
    if (el.btnTrollLaunch) el.btnTrollLaunch.onclick = launchSelectedTroll;
    document.querySelectorAll('.btn-troll-unlock-market').forEach(btn => {
      btn.onclick = (e) => {
        e.stopPropagation();
        switchTab('market');
      };
    });

    // ZSA Eksplorator Plików bindings
    if (el.btnExplorerUpgrade) el.btnExplorerUpgrade.onclick = () => switchTab('market');
    if (el.explorerQuickBtns) {
      el.explorerQuickBtns.forEach(btn => {
        btn.onclick = () => requestExplorerDir(btn.getAttribute('data-shortcut') || 'desktop', true);
      });
    }
    if (el.btnExplorerBack) {
      el.btnExplorerBack.onclick = () => {
        if (explorerHistory.length > 0) {
          requestExplorerDir(explorerHistory.pop(), false);
        } else if (explorerParentPath) {
          requestExplorerDir(explorerParentPath, false);
        }
      };
    }
    if (el.btnExplorerRefresh) {
      el.btnExplorerRefresh.onclick = () => requestExplorerDir(explorerCurrentPath || 'desktop', false);
    }

    // ZSA Menedżer Zadań bindings
    if (el.btnTaskmgrRefresh) el.btnTaskmgrRefresh.onclick = requestTaskmgrStats;
    if (el.taskmgrSearch) el.taskmgrSearch.oninput = renderTaskmgrProcessTable;

    // Kwarantanna purge all
    if (el.btnQuarantinePurgeAll) {
      el.btnQuarantinePurgeAll.onclick = () => {
        window.ZsaBridge.send('quarantine_purge_all', {});
        showToast('Wyczyszczono całą Kwarantannę ZSA.', 'trash');
      };
    }

    if (el.btnQuestWatchAd) {
      el.btnQuestWatchAd.onclick = () => {
        window.ZsaBridge.send('quest_action', { step: 'watch_ad' });
        showToast('Uruchamiam reklamę ZSA — obejrzyj pełne 15 sekund, aby zaliczyć krok.', 'tv');
      };
    }
    if (el.btnQuestAckNews) {
      el.btnQuestAckNews.onclick = () => {
        if (!window.ZsaBridge.isWebView || !window.ZsaBridge.isWebView()) {
          state.redemptionQuest.newsViewed++;
          renderQuest();
        }
        window.ZsaBridge.send('news_acknowledged', { title: state.currentNews ? state.currentNews.title : '' });
        showToast('Potwierdzono zapoznanie się z wydaniem ZSA NEWS.', 'check');
      };
    }
    if (el.btnQuestNextNews) {
      el.btnQuestNextNews.onclick = () => window.ZsaBridge.send('quest_action', { step: 'read_news' });
    }
    if (el.btnQuestTakeExam) {
      el.btnQuestTakeExam.onclick = () => window.ZsaBridge.send('quest_action', { step: 'take_exam' });
    }

    if (el.themeOptions) {
      el.themeOptions.forEach(opt => {
        opt.onclick = function () {
          const canTheme = Boolean(state.canAccessThemeSettings || state.isPremium || state.isMax || state.isUltra || state.isMaxOrUltra || state.isAdminSessionActive);
          if (!canTheme) {
            showToast('Wybór motywu wizualnego wymaga planu ZSA PREMIUM lub wyższego.', 'crown');
            return;
          }
          const theme = this.getAttribute('data-theme');
          state.activeTheme = theme;
          applyTheme(theme);
          window.ZsaBridge.send('theme_select', { theme: theme });
        };
      });
    }

    document.querySelectorAll('.btn-settings-upgrade-market').forEach(btn => {
      btn.onclick = () => switchTab('market');
    });
    if (el.btnSettingsUltraMarket) {
      el.btnSettingsUltraMarket.onclick = () => switchTab('market');
    }

    const allToggleEls = [
      el.toggleCoinflipReboot, el.toggleMultiplayerTrolls, el.toggleAutoQuarantine,
      el.togglePeriodicExam, el.toggleUpdatePrank, el.toggleRealReboot,
      el.toggleAds, el.toggleChaos, el.toggleBootExam, el.toggleGuardian,
      el.toggleCloseAi, el.toggleAggressiveKill, el.toggleInterceptInstallers,
      el.toggleUsbShare, el.toggleRss, el.toggleMascot, el.toggleSound, el.toggleAutostart
    ];
    allToggleEls.forEach(tEl => {
      if (tEl) tEl.onchange = () => syncSettings();
    });

    if (el.inputCoinflipInterval) {
      el.inputCoinflipInterval.onchange = () => {
        syncSettings();
        renderSettings();
      };
    }
    if (el.btnSaveBillingUrl) {
      el.btnSaveBillingUrl.onclick = () => {
        syncSettings();
        showToast('Zapisano adres serwera ZSA Synchronizacja / Billing.', 'check');
      };
    }
    if (el.btnSaveVtKey) {
      el.btnSaveVtKey.onclick = () => {
        syncSettings();
        showToast('Zapisano klucz API VirusTotal (przechowywany wyłącznie lokalnie).', 'shield');
      };
    }

    if (el.inputPeriodicExamInterval) {
      el.inputPeriodicExamInterval.onchange = () => {
        syncSettings();
        renderSettings();
      };
    }
    if (el.inputUpdatePrankDelay) {
      el.inputUpdatePrankDelay.onchange = () => {
        syncSettings();
        renderSettings();
      };
    }

    // Report Blocked Service Form (#12)
    if (el.reportServiceForm) {
      el.reportServiceForm.onsubmit = (e) => {
        e.preventDefault();
        const serviceName = el.reportServiceName ? el.reportServiceName.value.trim() : '';
        const category = el.reportServiceCategory ? el.reportServiceCategory.value : 'OTHER';
        const reason = el.reportServiceReason ? el.reportServiceReason.value.trim() : '';
        if (serviceName.length < 2) {
          showToast('Podaj nazwę serwisu lub aplikacji (min. 2 znaki).', 'alert');
          return;
        }
        if (el.btnReportServiceSubmit) el.btnReportServiceSubmit.disabled = true;
        if (el.reportServiceStatus) el.reportServiceStatus.textContent = 'Wysyłanie zgłoszenia do Panelu Administratora...';
        window.ZsaBridge.send('report_blocked_service', {
          serviceName: serviceName,
          category: category,
          reason: reason
        });
        showToast(`Wysłano zgłoszenie blokady: ${serviceName}`, 'shield-alert');
      };
    }

    const btnClose = document.getElementById('btn-close-hub');
    if (btnClose) btnClose.onclick = () => window.ZsaBridge.send('close_window', {});

    initTerminal();
    if (window.ZsaApps) {
      window.ZsaApps.init({
        getState: () => state,
        showToast: showToast,
        getCurrentTab: () => currentTab,
        switchTab: switchTab,
        syncPlanSubTabNav: syncPlanSubTabNav,
        onLocalStateMutated: () => {
          renderAll();
          if (window.ZsaApps) window.ZsaApps.onStateUpdate(state);
        }
      });
    }

    renderAll();
    switchTab('market');

    if (passTimerInterval) clearInterval(passTimerInterval);
    passTimerInterval = setInterval(() => {
      if (!state.isPremium && !state.isUltra) {
        wastedFreeSec++;
        renderWastedCounter();
      }
      if (state.aiPassRemainingSec > 0) {
        state.aiPassRemainingSec--;
        renderTopBar();
        if (currentTab === 'quest') renderQuest();
      }
      if (currentTab === 'profil') {
        updateProfilSessionCountdown();
      }
      if (state.trollQuota) {
        let ticked = false;
        if (state.trollQuota.fiveHourResetInSeconds > 0) {
          state.trollQuota.fiveHourResetInSeconds--;
          ticked = true;
        }
        if (state.trollQuota.weeklyResetInSeconds > 0) {
          state.trollQuota.weeklyResetInSeconds--;
          ticked = true;
        }
        if (ticked && currentTab === 'trolling') {
          updateTrollResetTimers();
        }
      }
    }, 1000);

    window.ZsaBridge.send('get_state', {});
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
