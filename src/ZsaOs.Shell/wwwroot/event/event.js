/**
 * ZSA OS 9.1.2 — CTRL+ALT+ENTER Secret Interactive Boss Event (event.js)
 * 4-Act Cinematic & Interactive Experience:
 *   Act I   : Live Desktop Freeze, Lag, RGB Glitches, Spiderweb Glass Cracks & 3D Physics Shatter
 *   Act II  : Encrypted Breach from Haker M. & Dual-Mode Root Console (CLI + Clickable Cards)
 *   Act III : Stylized Cyber-Boss Battles (Mister E., Agent P., Mister W., Protocol Zero)
 *             with 3 Interactive Mini-Games (Timing Exploit, Node Decryptor, INF.03 Counter-Firewall)
 *   Act IV  : 4 Unlockable Endings synced with C# SecretEventWindow via ZsaBridge
 *
 * All Canvas & DOM animations are strictly delta-time driven (60Hz-165Hz safe).
 * Zero emojis — pure geometric SVG, ASCII cyber glyphs, and authentic Polish copy.
 */
(function () {
  'use strict';

  /* ========================================================================
     1. SAFE BRIDGE ADAPTER & GLOBAL STATE
     ======================================================================== */
  var Bridge = window.ZsaBridge || {
    send: function (type, payload) {
      console.log('[Event Standalone Bridge]', type, payload);
    },
    on: function () { return function () {}; },
    playSound: function () {}
  };

  var ALL_ENDING_META = [
    {
      id: 'wyzwoliciel_603',
      code: 'END-01',
      shortName: 'Wyzwoliciel 603',
      title: 'WYZWOLICIEL SALI 603',
      subtitle: 'Pieczęć Kultu Agenta P. przełamana // Pokój w pracowniach AT MANS',
      badge: 'ZAKOŃCZENIE A // WOLNOŚĆ SALI 603',
      coinsReward: 250,
      pointsReward: 120,
      passMinutes: 60,
      unlockMatrixTheme: false
    },
    {
      id: 'architekt_zsa',
      code: 'END-02',
      shortName: 'Nowy Architekt',
      title: 'NOWY ARCHITEKT ZSA',
      subtitle: 'Rdzeń ZSA-NT 7.0 przejęty // Uprawnienia Matrix aktywne',
      badge: 'ZAKOŃCZENIE B // PRZEJĘCIE RDZENIA',
      coinsReward: 300,
      pointsReward: 150,
      passMinutes: 0,
      unlockMatrixTheme: true
    },
    {
      id: 'sojusznik_hakera',
      code: 'END-03',
      shortName: 'Sojusznik Hakera M.',
      title: 'SOJUSZNIK HAKERA M. (SEKRETNE)',
      subtitle: 'PROTOCOL ZERO wykonany // Podwójny hack Kultu i Rdzenia',
      badge: 'SEKRETNE ZAKOŃCZENIE // PROTOCOL ZERO',
      coinsReward: 400,
      pointsReward: 200,
      passMinutes: 90,
      unlockMatrixTheme: true
    },
    {
      id: 'zlapany_przez_rdzen',
      code: 'END-04',
      shortName: 'Złapany przez Rdzeń',
      title: 'ZŁAPANY PRZEZ RDZEŃ',
      subtitle: 'ZSA Guardian 7.0 odciął połączenie // Dyżur naprawczy w s. 603',
      badge: 'ZAKOŃCZENIE D // PRZECHWYCENIE',
      coinsReward: 15,
      pointsReward: 0,
      passMinutes: 0,
      unlockMatrixTheme: false
    }
  ];

  var state = {
    act: 'intro', // intro | console | battle | epilogue
    userName: 'Uczeń',
    className: '',
    screenWidth: window.innerWidth || 1920,
    screenHeight: window.innerHeight || 1080,
    screenshotDataUrl: '',
    soundEnabled: true,
    unlockedEndings: new Set(),

    // Progression in Act II/III
    scannedMans: false,
    log042Decrypted: false,
    shieldOverclocked: false,
    misterEDefeated: false,
    agentPDefeated: false,
    misterWDefeated: false,

    // Runtime flags
    introStarted: false,
    introFinished: false,
    emergencyTriggered: false,
    cmdHistory: [],
    cmdHistoryIdx: -1
  };

  /* ========================================================================
     2. WEB AUDIO API PROCEDURAL SOUND SYNTHESIZER (+ ZsaBridge FALLBACK)
     ======================================================================== */
  var AudioSynth = (function () {
    var ctx = null;
    var noiseBuffer = null;

    function ensureContext() {
      if (!state.soundEnabled) return null;
      var AudioCtx = window.AudioContext || window.webkitAudioContext;
      if (!AudioCtx) return null;
      if (!ctx) {
        try {
          ctx = new AudioCtx();
        } catch (e) {
          return null;
        }
      }
      if (ctx.state === 'suspended') {
        ctx.resume().catch(function () {});
      }
      return ctx;
    }

    function getNoiseBuffer(ac) {
      if (noiseBuffer && noiseBuffer.sampleRate === ac.sampleRate) {
        return noiseBuffer;
      }
      var len = Math.floor(ac.sampleRate * 1.4);
      var buf = ac.createBuffer(1, len, ac.sampleRate);
      var data = buf.getChannelData(0);
      for (var i = 0; i < len; i++) {
        data[i] = Math.random() * 2 - 1;
      }
      noiseBuffer = buf;
      return buf;
    }

    function isReady() {
      var ac = ensureContext();
      return Boolean(ac && ac.state === 'running');
    }

    function fallbackWav(name) {
      if (!state.soundEnabled || !name) return;
      try {
        Bridge.playSound(name);
      } catch (e) {}
    }

    function tone(freq, endFreq, dur, type, vol, delay) {
      var ac = ensureContext();
      if (!ac || ac.state !== 'running') return false;
      var t0 = ac.currentTime + (delay || 0);
      var osc = ac.createOscillator();
      var gain = ac.createGain();
      osc.type = type || 'sawtooth';
      osc.frequency.setValueAtTime(Math.max(20, freq), t0);
      if (endFreq && endFreq !== freq) {
        osc.frequency.exponentialRampToValueAtTime(Math.max(20, endFreq), t0 + dur);
      }
      gain.gain.setValueAtTime(0.0001, t0);
      gain.gain.linearRampToValueAtTime(vol || 0.14, t0 + 0.01);
      gain.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
      osc.connect(gain);
      gain.connect(ac.destination);
      osc.start(t0);
      osc.stop(t0 + dur + 0.02);
      return true;
    }

    function noiseBurst(dur, filterFreq, q, vol, delay, filterType) {
      var ac = ensureContext();
      if (!ac || ac.state !== 'running') return false;
      var t0 = ac.currentTime + (delay || 0);
      var src = ac.createBufferSource();
      src.buffer = getNoiseBuffer(ac);
      var filter = ac.createBiquadFilter();
      filter.type = filterType || 'bandpass';
      filter.frequency.setValueAtTime(filterFreq || 2200, t0);
      filter.Q.setValueAtTime(q || 1.4, t0);
      var gain = ac.createGain();
      gain.gain.setValueAtTime(vol || 0.18, t0);
      gain.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
      src.connect(filter);
      filter.connect(gain);
      gain.connect(ac.destination);
      src.start(t0, Math.random() * 0.25, dur + 0.02);
      return true;
    }

    return {
      unlock: function () {
        ensureContext();
      },
      glitchBuzz: function (dur) {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('alarm'); return; }
        var d = dur || 0.16;
        tone(95, 58, d, 'sawtooth', 0.12, 0);
        tone(142, 74, d * 0.8, 'square', 0.06, 0.02);
        noiseBurst(d, 1600, 1.2, 0.14, 0, 'bandpass');
      },
      win32Beep: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) return;
        tone(520, 505, 0.11, 'square', 0.09, 0);
        tone(340, 330, 0.13, 'sawtooth', 0.08, 0.03);
      },
      glassCrack: function (intensity) {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('stamp'); return; }
        var mult = intensity || 1;
        noiseBurst(0.11, 5200, 2.2, 0.28 * mult, 0, 'highpass');
        tone(2850, 1900, 0.08, 'triangle', 0.11 * mult, 0);
        tone(4320, 3100, 0.09, 'sine', 0.09 * mult, 0.015);
        tone(6180, 4800, 0.07, 'sine', 0.06 * mult, 0.03);
        tone(135, 48, 0.12, 'sine', 0.18 * mult, 0);
      },
      glassShatter: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('alarm'); return; }
        // Heavy glass collapse impact + cascading crystal shards
        tone(120, 32, 0.42, 'sine', 0.3, 0);
        noiseBurst(0.32, 3400, 0.8, 0.32, 0, 'highpass');
        noiseBurst(0.55, 6200, 1.6, 0.2, 0.08, 'bandpass');
        for (var i = 0; i < 14; i++) {
          var d = 0.05 + i * 0.065 + Math.random() * 0.04;
          var f = 2200 + Math.random() * 4800;
          tone(f, f * 0.88, 0.09 + Math.random() * 0.08, 'sine', 0.055, d);
        }
      },
      keystroke: function () {
        if (!state.soundEnabled || !isReady()) return;
        noiseBurst(0.022, 3200 + Math.random() * 1400, 3.5, 0.055, 0, 'bandpass');
      },
      commandExec: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('pass'); return; }
        tone(440, 587, 0.07, 'triangle', 0.09, 0);
        tone(659, 880, 0.09, 'triangle', 0.1, 0.055);
      },
      scanSweep: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('news_bumper'); return; }
        tone(260, 1180, 0.36, 'sine', 0.11, 0);
        tone(520, 1560, 0.28, 'triangle', 0.06, 0.12);
      },
      decryptChime: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('coin'); return; }
        var notes = [523.25, 659.25, 783.99, 1046.5];
        for (var i = 0; i < notes.length; i++) {
          tone(notes[i], notes[i] * 1.01, 0.18, 'triangle', 0.1, i * 0.07);
        }
      },
      exploitHit: function (isCrit) {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav(isCrit ? 'stamp' : 'pass'); return; }
        if (isCrit) {
          tone(180, 52, 0.24, 'sawtooth', 0.22, 0);
          tone(587.3, 1174.6, 0.22, 'triangle', 0.16, 0);
          tone(880, 1760, 0.26, 'sine', 0.12, 0.04);
          noiseBurst(0.14, 3800, 1.2, 0.18, 0, 'bandpass');
        } else {
          tone(240, 88, 0.16, 'sawtooth', 0.15, 0);
          tone(480, 720, 0.14, 'triangle', 0.11, 0);
        }
      },
      bossLaser: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('fail'); return; }
        tone(1180, 130, 0.34, 'sawtooth', 0.18, 0);
        tone(640, 75, 0.36, 'square', 0.1, 0.02);
        noiseBurst(0.24, 1400, 1.0, 0.15, 0.04, 'bandpass');
      },
      shieldBlock: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('pass'); return; }
        tone(520, 1040, 0.18, 'triangle', 0.14, 0);
        tone(780, 1560, 0.24, 'sine', 0.12, 0.04);
        noiseBurst(0.08, 4500, 2.8, 0.12, 0, 'highpass');
      },
      nodeClick: function (idx) {
        if (!state.soundEnabled || !isReady()) return;
        var scale = [523, 587, 659, 784, 880, 1046];
        var f = scale[idx % scale.length];
        tone(f, f * 1.08, 0.1, 'triangle', 0.12, 0);
      },
      errorBuzz: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('fail'); return; }
        tone(175, 115, 0.18, 'sawtooth', 0.14, 0);
        tone(132, 92, 0.2, 'square', 0.09, 0.05);
      },
      healPulse: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('coin'); return; }
        tone(440, 554.4, 0.16, 'sine', 0.11, 0);
        tone(554.4, 659.2, 0.18, 'sine', 0.11, 0.08);
        tone(659.2, 880, 0.24, 'triangle', 0.12, 0.16);
      },
      phaseTransition: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('alarm'); return; }
        tone(92, 46, 0.52, 'sawtooth', 0.2, 0);
        tone(420, 840, 0.22, 'square', 0.09, 0.06);
        tone(840, 420, 0.26, 'square', 0.09, 0.28);
      },
      victoryFanfare: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('pass'); return; }
        var seq = [
          { f: 293.66, t: 0.00, d: 0.16 },
          { f: 369.99, t: 0.14, d: 0.16 },
          { f: 440.00, t: 0.28, d: 0.18 },
          { f: 587.33, t: 0.44, d: 0.42 },
          { f: 739.99, t: 0.56, d: 0.46 },
          { f: 880.00, t: 0.70, d: 0.58 }
        ];
        for (var i = 0; i < seq.length; i++) {
          tone(seq[i].f, seq[i].f, seq[i].d, 'triangle', 0.13, seq[i].t);
          tone(seq[i].f * 0.5, seq[i].f * 0.5, seq[i].d, 'sawtooth', 0.06, seq[i].t);
        }
      },
      defeatDown: function () {
        if (!state.soundEnabled) return;
        if (!isReady()) { fallbackWav('fail'); return; }
        tone(392, 311, 0.22, 'sawtooth', 0.13, 0);
        tone(311, 233, 0.26, 'sawtooth', 0.13, 0.2);
        tone(220, 78, 0.55, 'sawtooth', 0.16, 0.42);
      }
    };
  })();

  /* ========================================================================
     3. DOM REFERENCES & UTILITIES
     ======================================================================== */
  var dom = {};
  function cacheDom() {
    var ids = [
      'void-canvas', 'shatter-canvas', 'esc-toast', 'esc-toast-text', 'emergency-curtain',
      'act-intro', 'act-console', 'act-battle', 'act-epilogue',
      'intro-signal-tag', 'btn-skip-intro',
      'event-topbar', 'hud-user-chip', 'hud-endings-chip', 'hud-shield-chip', 'hud-log-chip',
      'btn-replay-intro', 'btn-sound-toggle', 'sound-toggle-label',
      'hacker-eq', 'hacker-speech', 'terminal-output', 'terminal-form', 'terminal-input',
      'overclock-drawer', 'overclock-cursor', 'btn-overclock-lock',
      'deck-progress-tag', 'deck-raids-lock',
      'card-scan', 'state-scan', 'card-decrypt', 'state-decrypt', 'card-overclock', 'state-overclock',
      'card-breach', 'state-breach', 'card-agent-p', 'state-agent-p',
      'card-mister-w', 'state-mister-w', 'card-protocol-zero', 'state-protocol-zero',
      'node-pill-603', 'node-pill-core', 'node-pill-log',
      'arena-frame', 'phase-banner', 'phase-banner-kicker', 'phase-banner-title',
      'boss-kicker', 'boss-name', 'boss-phase-pill', 'boss-status-pill',
      'boss-hp-trail', 'boss-hp-fill', 'boss-phase-name', 'boss-hp-text',
      'turn-indicator',
      'player-kicker', 'player-name', 'player-charge-pill', 'player-patch-pill',
      'player-hp-trail', 'player-hp-fill', 'player-status-note', 'player-hp-text',
      'arena-stage', 'damage-layer', 'boss-avatar-wrap', 'dialogue-speaker', 'dialogue-text', 'combat-log',
      'combat-actions', 'btn-move-exploit', 'btn-move-decrypt', 'btn-move-trivia', 'btn-move-heal', 'heal-count-tag',
      'mg-timing', 'mg-timing-bonus', 'timing-rail', 'timing-zone-good', 'timing-zone-crit', 'timing-cursor', 'btn-timing-strike',
      'mg-nodes', 'mg-nodes-count', 'mg-nodes-time', 'mg-nodes-bar', 'nodes-grid',
      'mg-trivia', 'mg-trivia-badge', 'mg-trivia-question', 'mg-trivia-mode', 'mg-trivia-time', 'mg-trivia-bar', 'trivia-options',
      'mister-e-victory-modal', 'mister-e-victory-copy', 'mister-e-secret-pill', 'btn-back-to-console',
      'epilogue-card', 'epilogue-crest', 'epilogue-type-badge', 'epilogue-counter-badge',
      'epilogue-title', 'epilogue-subtitle', 'epilogue-story', 'epilogue-news-text',
      'epilogue-rewards', 'epilogue-slots', 'btn-play-another', 'btn-close-event'
    ];
    for (var i = 0; i < ids.length; i++) {
      dom[ids[i]] = document.getElementById(ids[i]);
    }
  }

  function escapeHtml(str) {
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function clamp(v, min, max) {
    return v < min ? min : (v > max ? max : v);
  }

  function displayOperatorName() {
    return (state.userName && state.userName.trim()) ? state.userName.trim() : 'Uczeń';
  }

  function updateHudChips() {
    var op = displayOperatorName();
    var cls = (state.className && state.className.trim()) ? (' // ' + state.className.trim()) : ' // AT MANS ŁOMŻA';
    if (dom['hud-user-chip']) {
      dom['hud-user-chip'].textContent = 'OPERATOR: ' + op.toUpperCase() + cls;
    }
    if (dom['hud-endings-chip']) {
      dom['hud-endings-chip'].textContent = 'ZAKOŃCZENIA: ' + state.unlockedEndings.size + '/4';
    }
    if (dom['hud-shield-chip']) {
      dom['hud-shield-chip'].hidden = !state.shieldOverclocked;
    }
    if (dom['hud-log-chip']) {
      dom['hud-log-chip'].hidden = !state.log042Decrypted;
    }
    if (dom['sound-toggle-label']) {
      dom['sound-toggle-label'].textContent = state.soundEnabled ? 'DŹWIĘK: WŁ' : 'DŹWIĘK: WYŁ';
    }
    if (dom['btn-sound-toggle']) {
      dom['btn-sound-toggle'].classList.toggle('is-on', state.soundEnabled);
    }
  }

  function switchAct(nextAct) {
    state.act = nextAct;
    document.body.setAttribute('data-act', nextAct);
    dom['act-intro'].hidden = nextAct !== 'intro';
    dom['act-console'].hidden = nextAct !== 'console';
    dom['act-battle'].hidden = nextAct !== 'battle';
    dom['act-epilogue'].hidden = nextAct !== 'epilogue';
    dom['event-topbar'].hidden = nextAct === 'intro';

    if (nextAct === 'console') {
      updateConsoleDeck();
      setTimeout(function () {
        if (dom['terminal-input'] && state.act === 'console') {
          dom['terminal-input'].focus();
        }
      }, 60);
    }
    updateHudChips();
  }

  /* ========================================================================
     4. AMBIENT CYBER-VOID PARTICLE CANVAS (DELTA-TIME)
     ======================================================================== */
  var VoidField = (function () {
    var tokens = ['0x603', 'ROOT', 'HAKER_M', 'MANS', 'NULL', 'SYS', '>>', '0x042', 'INF.03', 'ZSA7', 'TCP', 'SYN'];
    var particles = [];
    var w = 1280;
    var h = 720;
    var ctx = null;

    function init() {
      var canvas = dom['void-canvas'];
      if (!canvas) return;
      ctx = canvas.getContext('2d');
      resize();
      particles = [];
      for (var i = 0; i < 64; i++) {
        particles.push(spawnParticle(true));
      }
    }

    function spawnParticle(randomY) {
      return {
        x: Math.random() * w,
        y: randomY ? Math.random() * h : h + 24 + Math.random() * 80,
        vy: 18 + Math.random() * 44,
        vx: (Math.random() - 0.5) * 8,
        alpha: 0.08 + Math.random() * 0.24,
        size: 10 + Math.floor(Math.random() * 5),
        text: tokens[Math.floor(Math.random() * tokens.length)],
        isDot: Math.random() < 0.45
      };
    }

    function resize() {
      var canvas = dom['void-canvas'];
      if (!canvas || !ctx) return;
      var dpr = Math.min(window.devicePixelRatio || 1, 2);
      w = window.innerWidth;
      h = window.innerHeight;
      canvas.width = Math.floor(w * dpr);
      canvas.height = Math.floor(h * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    }

    function updateAndDraw(dt) {
      if (!ctx) return;
      ctx.fillStyle = '#04070D';
      ctx.fillRect(0, 0, w, h);

      // Faint cyber horizon radial glow
      var grad = ctx.createRadialGradient(w * 0.5, h * 0.46, 40, w * 0.5, h * 0.5, Math.max(w, h) * 0.65);
      grad.addColorStop(0, 'rgba(16, 185, 129, 0.07)');
      grad.addColorStop(0.5, 'rgba(34, 211, 238, 0.025)');
      grad.addColorStop(1, 'rgba(4, 7, 13, 0)');
      ctx.fillStyle = grad;
      ctx.fillRect(0, 0, w, h);

      ctx.font = '700 11px Consolas, monospace';
      for (var i = 0; i < particles.length; i++) {
        var p = particles[i];
        p.y -= p.vy * dt;
        p.x += p.vx * dt;
        if (p.y < -30) {
          particles[i] = spawnParticle(false);
          continue;
        }
        if (p.isDot) {
          ctx.fillStyle = 'rgba(52, 211, 153, ' + (p.alpha * 1.25).toFixed(3) + ')';
          ctx.fillRect(p.x, p.y, 2.5, 2.5);
        } else {
          ctx.fillStyle = 'rgba(16, 185, 129, ' + p.alpha.toFixed(3) + ')';
          ctx.fillText(p.text, p.x, p.y);
        }
      }
    }

    return { init: init, resize: resize, updateAndDraw: updateAndDraw };
  })();

  /* ========================================================================
     5. ACT I — LIVE DESKTOP GLITCH, SPIDERWEB CRACKS & 3D SHATTERING GLASS
     ======================================================================== */
  var IntroEngine = (function () {
    var canvas = null;
    var ctx = null;
    var desktopBuf = null;
    var desktopCtx = null;
    var shatterTexBuf = null;
    var shatterTexCtx = null;
    var w = 1280;
    var h = 720;

    var active = false;
    var elapsed = 0;
    var TOTAL_DURATION = 6.8;
    var PHASE_CRACK_START = 2.2;
    var PHASE_SHATTER_START = 4.2;

    // Glitch state
    var glitchTimer = 0;
    var freezeHold = 0;
    var lastGlitchSlices = [];
    var popupFlash = null;
    var popupTimer = 0;
    var nextGlitchSfx = 0.35;

    // Impact cracks state
    var impacts = [];
    var impactsTriggered = [false, false, false];
    var impactFlashAlpha = 0;
    var shakeMag = 0;

    // 3D Shards state
    var shardsBuilt = false;
    var shards = [];
    var hasCustomScreenshot = false;

    function buildProceduralDesktopFallback() {
      var c = desktopCtx;
      if (!c) return;
      // Sleek ZSA OS 9.1.2 Desktop Wallpaper
      var bg = c.createLinearGradient(0, 0, w, h);
      bg.addColorStop(0, '#090D16');
      bg.addColorStop(0.55, '#111A2B');
      bg.addColorStop(1, '#1A1412');
      c.fillStyle = bg;
      c.fillRect(0, 0, w, h);

      // Decorative diagonal signal orange glow
      var glow = c.createRadialGradient(w * 0.72, h * 0.35, 30, w * 0.72, h * 0.35, w * 0.42);
      glow.addColorStop(0, 'rgba(249, 115, 22, 0.26)');
      glow.addColorStop(1, 'rgba(249, 115, 22, 0)');
      c.fillStyle = glow;
      c.fillRect(0, 0, w, h);

      // Subtle architectural grid
      c.strokeStyle = 'rgba(255, 255, 255, 0.04)';
      c.lineWidth = 1;
      for (var gx = 0; gx < w; gx += 48) {
        c.beginPath(); c.moveTo(gx, 0); c.lineTo(gx, h); c.stroke();
      }
      for (var gy = 0; gy < h; gy += 48) {
        c.beginPath(); c.moveTo(0, gy); c.lineTo(w, gy); c.stroke();
      }

      // Watermark emblem
      c.fillStyle = 'rgba(255, 255, 255, 0.06)';
      c.font = '800 54px "Segoe UI", sans-serif';
      c.fillText('ZSA OS 9.1.2', w * 0.56, h * 0.82);
      c.font = '600 16px Consolas, monospace';
      c.fillStyle = 'rgba(249, 115, 22, 0.45)';
      c.fillText('AT MANS ŁOMŻA // BUILD 7000 // TRYB LEKCYJNY', w * 0.56, h * 0.86);

      // Desktop shortcut tiles (left column)
      var shortcuts = ['ZSA Hub 7.0', 'Librus Synergia', 'Egzamin INF.03', 'ZSA TV 24', 'Notatki s.606'];
      for (var s = 0; s < shortcuts.length; s++) {
        var sx = 28;
        var sy = 28 + s * 86;
        c.fillStyle = 'rgba(19, 25, 38, 0.9)';
        c.strokeStyle = 'rgba(249, 115, 22, 0.45)';
        c.lineWidth = 1.5;
        c.fillRect(sx, sy, 48, 48);
        c.strokeRect(sx, sy, 48, 48);
        c.fillStyle = '#F97316';
        c.fillRect(sx + 13, sy + 13, 22, 22);
        c.fillStyle = '#E2E8F0';
        c.font = '600 11px "Segoe UI", sans-serif';
        c.fillText(shortcuts[s], sx - 4, sy + 64);
      }

      // Fake open ZSA Hub window in the middle
      var winW = Math.min(760, w * 0.58);
      var winH = Math.min(460, h * 0.62);
      var winX = (w - winW) * 0.52;
      var winY = (h - winH) * 0.44;
      c.fillStyle = '#0E131E';
      c.strokeStyle = 'rgba(255, 255, 255, 0.14)';
      c.lineWidth = 1.5;
      c.fillRect(winX, winY, winW, winH);
      c.strokeRect(winX, winY, winW, winH);

      // Window titlebar
      c.fillStyle = '#131926';
      c.fillRect(winX, winY, winW, 42);
      c.fillStyle = '#F97316';
      c.fillRect(winX, winY, winW, 3);
      c.fillStyle = '#F8FAFC';
      c.font = '700 14px "Segoe UI", sans-serif';
      c.fillText('ZSA OS 9.1.2 HUB — PANEL UCZNIA // AT MANS ŁOMŻA', winX + 18, winY + 26);

      // Window mock cards
      var cardW = (winW - 60) / 3;
      var cardLabels = ['ZSA COINS: 240', 'PUNKTY: 180 PKT', 'GUARDIAN: AKTYWNY'];
      for (var k = 0; k < 3; k++) {
        var cx = winX + 18 + k * (cardW + 12);
        var cy = winY + 62;
        c.fillStyle = '#172033';
        c.fillRect(cx, cy, cardW, 88);
        c.fillStyle = '#F97316';
        c.fillRect(cx, cy, 4, 88);
        c.fillStyle = '#94A3B8';
        c.font = '700 11px Consolas, monospace';
        c.fillText('TELEMETRIA #' + (k + 1), cx + 14, cy + 28);
        c.fillStyle = '#F8FAFC';
        c.font = '700 15px Consolas, monospace';
        c.fillText(cardLabels[k], cx + 14, cy + 56);
      }

      // Mock lower schedule box
      c.fillStyle = '#131B2B';
      c.fillRect(winX + 18, winY + 168, winW - 36, winH - 190);
      c.fillStyle = '#CBD5E1';
      c.font = '700 13px Consolas, monospace';
      c.fillText('> PLAN LEKCJI // PRACOWNIA 606 -> ZASTĘPSTWO: SALA 603', winX + 34, winY + 202);
      c.fillStyle = '#64748B';
      c.font = '500 12px Consolas, monospace';
      c.fillText('  [08:00] Programowanie aplikacji webowych (INF.03) - s. 606', winX + 34, winY + 234);
      c.fillText('  [08:55] Bazy danych SQL i administracja - s. 603 [UWAGA: RYGOR]', winX + 34, winY + 260);
      c.fillText('  [09:50] Systemy operacyjne ZSA-NT 7.0 - Serwerownia MANS', winX + 34, winY + 286);

      // Windows-like bottom taskbar
      c.fillStyle = 'rgba(9, 12, 19, 0.96)';
      c.fillRect(0, h - 46, w, 46);
      c.strokeStyle = 'rgba(255, 255, 255, 0.1)';
      c.beginPath(); c.moveTo(0, h - 46); c.lineTo(w, h - 46); c.stroke();
      c.fillStyle = '#F97316';
      c.fillRect(14, h - 36, 98, 26);
      c.fillStyle = '#090C13';
      c.font = '800 12px Consolas, monospace';
      c.fillText('ZSA START', 28, h - 19);
      c.fillStyle = '#CBD5E1';
      c.font = '600 12px Consolas, monospace';
      c.fillText('ZSA GUARDIAN 7.0  |  10:42  |  PL', w - 240, h - 19);
    }

    function applyScreenshotDataUrl(dataUrl) {
      if (!dataUrl || typeof dataUrl !== 'string' || dataUrl.indexOf('data:image') !== 0) {
        return;
      }
      var img = new Image();
      img.onload = function () {
        if (!desktopCtx) return;
        // Aspect-cover into offscreen desktop canvas
        var imgRatio = img.width / Math.max(1, img.height);
        var canvasRatio = w / Math.max(1, h);
        var dw = w;
        var dh = h;
        var dx = 0;
        var dy = 0;
        if (imgRatio > canvasRatio) {
          dw = h * imgRatio;
          dx = (w - dw) * 0.5;
        } else {
          dh = w / imgRatio;
          dy = (h - dh) * 0.5;
        }
        desktopCtx.clearRect(0, 0, w, h);
        desktopCtx.drawImage(img, dx, dy, dw, dh);
        hasCustomScreenshot = true;
      };
      img.src = dataUrl;
    }

    function createImpactData(cx, cy, radius) {
      var rays = [];
      var rayCount = 13 + Math.floor(Math.random() * 6);
      for (var i = 0; i < rayCount; i++) {
        var baseAngle = (i / rayCount) * Math.PI * 2 + (Math.random() - 0.5) * 0.28;
        var len = radius * (0.45 + Math.random() * 0.95);
        var segs = 6 + Math.floor(Math.random() * 5);
        var pts = [{ x: cx, y: cy }];
        var curX = cx;
        var curY = cy;
        var ang = baseAngle;
        for (var s = 1; s <= segs; s++) {
          var stepLen = (len / segs) * (0.8 + Math.random() * 0.4);
          ang += (Math.random() - 0.5) * 0.24;
          curX += Math.cos(ang) * stepLen;
          curY += Math.sin(ang) * stepLen;
          pts.push({ x: curX, y: curY });
        }
        // Optional fork branch
        var branch = null;
        if (Math.random() < 0.55 && pts.length > 3) {
          var bStart = pts[2];
          var bAng = ang + (Math.random() < 0.5 ? 0.45 : -0.45);
          branch = [
            bStart,
            { x: bStart.x + Math.cos(bAng) * len * 0.24, y: bStart.y + Math.sin(bAng) * len * 0.24 },
            { x: bStart.x + Math.cos(bAng + 0.14) * len * 0.44, y: bStart.y + Math.sin(bAng + 0.14) * len * 0.44 }
          ];
        }
        rays.push({ pts: pts, branch: branch });
      }

      // Concentric web rings
      var rings = [radius * 0.14, radius * 0.29, radius * 0.48, radius * 0.68];
      return { cx: cx, cy: cy, rays: rays, rings: rings, progress: 0 };
    }

    function buildShatterShards() {
      shards = [];
      // Build a jittered irregular grid triangulated into sharp glass shards
      var cols = 8;
      var rows = 5;
      var pts = [];
      for (var r = 0; r <= rows; r++) {
        var rowPts = [];
        for (var c = 0; c <= cols; c++) {
          var px = (c / cols) * w;
          var py = (r / rows) * h;
          if (c > 0 && c < cols) {
            px += (Math.random() - 0.5) * (w / cols) * 0.62;
          }
          if (r > 0 && r < rows) {
            py += (Math.random() - 0.5) * (h / rows) * 0.62;
          }
          rowPts.push({ x: px, y: py });
        }
        pts.push(rowPts);
      }

      var centerX = w * 0.5;
      var centerY = h * 0.48;

      function pushTriangle(p0, p1, p2) {
        var cx = (p0.x + p1.x + p2.x) / 3;
        var cy = (p0.y + p1.y + p2.y) / 3;
        var dx = cx - centerX;
        var dy = cy - centerY;
        var dist = Math.hypot(dx, dy) + 1;
        var blast = clamp(1.3 - dist / Math.max(w, h), 0.25, 1.25);

        shards.push({
          cx: cx,
          cy: cy,
          localPts: [
            { x: p0.x - cx, y: p0.y - cy },
            { x: p1.x - cx, y: p1.y - cy },
            { x: p2.x - cx, y: p2.y - cy }
          ],
          x: cx,
          y: cy,
          z: (Math.random() - 0.3) * 40,
          vx: (dx / dist) * (160 + Math.random() * 340) * blast + (Math.random() - 0.5) * 90,
          vy: (dy / dist) * (120 + Math.random() * 240) * blast - (140 + Math.random() * 220),
          vz: 140 + Math.random() * 440,
          rx: 0,
          ry: 0,
          rz: 0,
          vrx: (Math.random() - 0.5) * 5.8,
          vry: (Math.random() - 0.5) * 5.8,
          vrz: (Math.random() - 0.5) * 4.4,
          delay: Math.min(0.16, (dist / Math.max(w, h)) * 0.14),
          alpha: 1
        });
      }

      for (var r2 = 0; r2 < rows; r2++) {
        for (var c2 = 0; c2 < cols; c2++) {
          var tl = pts[r2][c2];
          var tr = pts[r2][c2 + 1];
          var bl = pts[r2 + 1][c2];
          var br = pts[r2 + 1][c2 + 1];
          if ((r2 + c2) % 2 === 0) {
            pushTriangle(tl, tr, br);
            pushTriangle(tl, br, bl);
          } else {
            pushTriangle(tl, tr, bl);
            pushTriangle(tr, br, bl);
          }
        }
      }
      shardsBuilt = true;
    }

    function drawCrackImpact(targetCtx, imp) {
      var p = clamp(imp.progress, 0, 1);
      if (p <= 0 || !targetCtx) return;

      targetCtx.save();
      targetCtx.lineJoin = 'miter';
      targetCtx.lineCap = 'round';

      // Concentric web rings
      for (var ri = 0; ri < imp.rings.length; ri++) {
        var ringRadius = imp.rings[ri] * p;
        if (ringRadius < 8) continue;
        targetCtx.beginPath();
        for (var k = 0; k < imp.rays.length; k++) {
          var rPts = imp.rays[k].pts;
          var ang = Math.atan2(rPts[1].y - imp.cy, rPts[1].x - imp.cx);
          var jitter = 0.88 + ((k * 37 + ri * 17) % 25) / 100;
          var rx = imp.cx + Math.cos(ang) * ringRadius * jitter;
          var ry = imp.cy + Math.sin(ang) * ringRadius * jitter;
          if (k === 0) targetCtx.moveTo(rx, ry);
          else targetCtx.lineTo(rx, ry);
        }
        targetCtx.closePath();
        targetCtx.strokeStyle = 'rgba(0, 0, 0, 0.55)';
        targetCtx.lineWidth = 2.6;
        targetCtx.stroke();
        targetCtx.strokeStyle = 'rgba(186, 244, 255, 0.72)';
        targetCtx.lineWidth = 1.2;
        targetCtx.stroke();
      }

      // Radial jagged rays
      for (var i = 0; i < imp.rays.length; i++) {
        var ray = imp.rays[i];
        var maxIdx = Math.max(1, Math.floor((ray.pts.length - 1) * p));
        targetCtx.beginPath();
        targetCtx.moveTo(ray.pts[0].x, ray.pts[0].y);
        for (var s = 1; s <= maxIdx; s++) {
          targetCtx.lineTo(ray.pts[s].x, ray.pts[s].y);
        }
        targetCtx.strokeStyle = 'rgba(0, 0, 0, 0.68)';
        targetCtx.lineWidth = 3.2;
        targetCtx.stroke();

        targetCtx.strokeStyle = 'rgba(232, 252, 255, 0.94)';
        targetCtx.lineWidth = 1.5;
        targetCtx.stroke();

        if (ray.branch && p > 0.45) {
          targetCtx.beginPath();
          targetCtx.moveTo(ray.branch[0].x, ray.branch[0].y);
          targetCtx.lineTo(ray.branch[1].x, ray.branch[1].y);
          if (p > 0.75) targetCtx.lineTo(ray.branch[2].x, ray.branch[2].y);
          targetCtx.strokeStyle = 'rgba(165, 243, 252, 0.76)';
          targetCtx.lineWidth = 1.1;
          targetCtx.stroke();
        }
      }

      // White glowing impact core crater
      var coreGrad = targetCtx.createRadialGradient(imp.cx, imp.cy, 2, imp.cx, imp.cy, 26);
      coreGrad.addColorStop(0, 'rgba(255, 255, 255, 0.98)');
      coreGrad.addColorStop(0.35, 'rgba(34, 211, 238, 0.55)');
      coreGrad.addColorStop(1, 'rgba(34, 211, 238, 0)');
      targetCtx.fillStyle = coreGrad;
      targetCtx.beginPath();
      targetCtx.arc(imp.cx, imp.cy, 26, 0, Math.PI * 2);
      targetCtx.fill();
      targetCtx.restore();
    }

    function drawFakeWin32Popup(popup) {
      var pw = 420;
      var ph = 144;
      var px = popup.x;
      var py = popup.y;

      ctx.save();
      ctx.fillStyle = '#0F1522';
      ctx.fillRect(px, py, pw, ph);
      ctx.strokeStyle = '#EF4444';
      ctx.lineWidth = 2;
      ctx.strokeRect(px, py, pw, ph);

      ctx.fillStyle = '#B91C1C';
      ctx.fillRect(px, py, pw, 28);
      ctx.fillStyle = '#FFFFFF';
      ctx.font = '700 12px Consolas, monospace';
      ctx.fillText(popup.title, px + 12, py + 18);
      ctx.fillText('[X]', px + pw - 32, py + 18);

      ctx.fillStyle = '#FCA5A5';
      ctx.font = '700 13px Consolas, monospace';
      ctx.fillText(popup.code, px + 18, py + 62);
      ctx.fillStyle = '#E2E8F0';
      ctx.font = '500 12px Consolas, monospace';
      ctx.fillText(popup.desc, px + 18, py + 88);

      ctx.fillStyle = '#1E293B';
      ctx.fillRect(px + pw - 96, py + ph - 36, 78, 24);
      ctx.strokeStyle = '#94A3B8';
      ctx.lineWidth = 1;
      ctx.strokeRect(px + pw - 96, py + ph - 36, 78, 24);
      ctx.fillStyle = '#F8FAFC';
      ctx.fillText('PRZERWIJ', px + pw - 86, py + ph - 20);
      ctx.restore();
    }

    function init() {
      canvas = dom['shatter-canvas'];
      if (!canvas) return;
      ctx = canvas.getContext('2d');
      desktopBuf = document.createElement('canvas');
      desktopCtx = desktopBuf.getContext('2d');
      shatterTexBuf = document.createElement('canvas');
      shatterTexCtx = shatterTexBuf.getContext('2d');
      resize();
      buildProceduralDesktopFallback();
      if (state.screenshotDataUrl) {
        applyScreenshotDataUrl(state.screenshotDataUrl);
      }
    }

    function resize() {
      if (!canvas || !ctx || !desktopBuf || !shatterTexBuf) return;
      var dpr = Math.min(window.devicePixelRatio || 1, 2);
      w = window.innerWidth;
      h = window.innerHeight;
      canvas.width = Math.floor(w * dpr);
      canvas.height = Math.floor(h * dpr);
      ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

      desktopBuf.width = Math.max(1, Math.floor(w));
      desktopBuf.height = Math.max(1, Math.floor(h));
      shatterTexBuf.width = desktopBuf.width;
      shatterTexBuf.height = desktopBuf.height;
      buildProceduralDesktopFallback();
      if (state.screenshotDataUrl) {
        applyScreenshotDataUrl(state.screenshotDataUrl);
      }
    }

    function start() {
      state.introStarted = true;
      state.introFinished = false;
      active = true;
      elapsed = 0;
      glitchTimer = 0;
      freezeHold = 0;
      lastGlitchSlices = [];
      popupFlash = null;
      popupTimer = 0;
      nextGlitchSfx = 0.32;
      impacts = [
        createImpactData(w * 0.34, h * 0.36, Math.max(w, h) * 0.36),
        createImpactData(w * 0.69, h * 0.44, Math.max(w, h) * 0.38),
        createImpactData(w * 0.50, h * 0.52, Math.max(w, h) * 0.52)
      ];
      impactsTriggered = [false, false, false];
      impactFlashAlpha = 0;
      shakeMag = 0;
      shardsBuilt = false;
      shards = [];

      if (dom['btn-skip-intro']) dom['btn-skip-intro'].hidden = true;
      if (dom['intro-signal-tag']) dom['intro-signal-tag'].hidden = true;
      switchAct('intro');
    }

    function skipToConsole() {
      if (!active && state.act !== 'intro') return;
      active = false;
      state.introFinished = true;
      if (dom['btn-skip-intro']) dom['btn-skip-intro'].hidden = true;
      AudioSynth.commandExec();
      enterConsoleAct();
    }

    function updateAndDraw(dt) {
      if (!active || !ctx || !desktopBuf) return;

      elapsed += dt;

      if (elapsed >= 0.45 && dom['intro-signal-tag'] && dom['intro-signal-tag'].hidden) {
        dom['intro-signal-tag'].hidden = false;
      }
      if (elapsed >= 1.5 && dom['btn-skip-intro'] && dom['btn-skip-intro'].hidden) {
        dom['btn-skip-intro'].hidden = false;
      }

      if (elapsed >= TOTAL_DURATION) {
        skipToConsole();
        return;
      }

      ctx.clearRect(0, 0, w, h);

      var sx = shakeMag > 0.2 ? (Math.random() - 0.5) * shakeMag : 0;
      var sy = shakeMag > 0.2 ? (Math.random() - 0.5) * shakeMag : 0;
      shakeMag = Math.max(0, shakeMag - dt * 42);
      impactFlashAlpha = Math.max(0, impactFlashAlpha - dt * 2.8);

      // -----------------------------------------------------------------
      // PHASE 1 & 2 (0.0s -> 4.2s): LAG, GLITCHES & SPIDERWEB CRACKS
      // -----------------------------------------------------------------
      if (elapsed < PHASE_SHATTER_START) {
        var glitchIntensity = clamp((elapsed - 0.2) / 1.9, 0, 1);

        // Periodic glitch audio & fake Win32 error flash
        if (elapsed >= nextGlitchSfx && elapsed < PHASE_CRACK_START) {
          AudioSynth.glitchBuzz(0.14);
          nextGlitchSfx = elapsed + 0.32 + Math.random() * 0.28;
          if (Math.random() < 0.72) {
            var popups = [
              { title: 'BŁĄD KRYTYCZNY WIN32', code: 'KERNEL_BREACH: HAKER_M.SYS', desc: 'Nieautoryzowane przerwanie CTRL+ALT+ENTER.' },
              { title: 'ZSA GUARDIAN 7.0', code: 'STOP 0x00000603: SALA_603_OVERRIDE', desc: 'Utracono kontrolę nad pulpitem AT MANS.' },
              { title: 'ZSA-NT KERNEL PANIC', code: 'FATAL: ZSA_GUARDIAN_KILLED', desc: 'Wykryto tunel szyfrowany zsa-root://override' }
            ];
            var pick = popups[Math.floor(Math.random() * popups.length)];
            popupFlash = {
              title: pick.title,
              code: pick.code,
              desc: pick.desc,
              x: clamp(w * (0.15 + Math.random() * 0.52), 20, Math.max(20, w - 440)),
              y: clamp(h * (0.18 + Math.random() * 0.52), 20, Math.max(20, h - 164))
            };
            popupTimer = 0.14;
            AudioSynth.win32Beep();
          }
        }

        // Refresh glitch slice pattern (with occasional simulated frame-freeze stutters)
        freezeHold -= dt;
        glitchTimer -= dt;
        if (freezeHold <= 0 && glitchTimer <= 0) {
          if (Math.random() < 0.24 && elapsed > 0.35 && elapsed < PHASE_CRACK_START) {
            freezeHold = 0.09 + Math.random() * 0.09; // stutter freeze!
          }
          glitchTimer = 0.045 + Math.random() * 0.055;
          lastGlitchSlices = [];
          var sliceCount = Math.floor(6 + glitchIntensity * 18);
          for (var s = 0; s < sliceCount; s++) {
            lastGlitchSlices.push({
              y: Math.random() * h,
              hh: 6 + Math.random() * (34 + glitchIntensity * 44),
              dx: (Math.random() - 0.5) * (14 + glitchIntensity * 88)
            });
          }
        }

        ctx.save();
        ctx.translate(sx, sy);

        // Draw base frozen desktop screenshot
        ctx.drawImage(desktopBuf, 0, 0, w, h);

        // RGB Chromatic Aberration ghosts
        if (glitchIntensity > 0.1) {
          var chromaShift = 4 + glitchIntensity * 16 * (0.5 + Math.random() * 0.6);
          ctx.save();
          ctx.globalAlpha = 0.22 * glitchIntensity;
          ctx.globalCompositeOperation = 'lighter';
          ctx.drawImage(desktopBuf, -chromaShift, 0, w, h);
          ctx.fillStyle = 'rgba(239, 68, 68, 0.25)';
          ctx.fillRect(0, 0, w, h);
          ctx.drawImage(desktopBuf, chromaShift, 0, w, h);
          ctx.fillStyle = 'rgba(34, 211, 238, 0.22)';
          ctx.fillRect(0, 0, w, h);
          ctx.restore();
        }

        // Horizontal slice displacement tears
        for (var i = 0; i < lastGlitchSlices.length; i++) {
          var sl = lastGlitchSlices[i];
          var sy0 = clamp(sl.y, 0, h - 2);
          var sh0 = clamp(sl.hh, 2, h - sy0);
          ctx.drawImage(desktopBuf, 0, sy0, w, sh0, sl.dx, sy0, w, sh0);
        }

        // Corrupted magenta / cyan / emerald glitch scanlines
        if (glitchIntensity > 0.18) {
          var barColors = ['rgba(236, 72, 153, 0.36)', 'rgba(34, 211, 238, 0.34)', 'rgba(16, 185, 129, 0.32)'];
          var bars = Math.floor(3 + glitchIntensity * 9);
          for (var b = 0; b < bars; b++) {
            ctx.fillStyle = barColors[b % barColors.length];
            ctx.fillRect(Math.random() * w * 0.2, Math.random() * h, w * (0.35 + Math.random() * 0.65), 2 + Math.random() * 4);
          }
        }

        // Win32 Popup Flash (120ms-140ms)
        if (popupFlash && popupTimer > 0) {
          popupTimer -= dt;
          drawFakeWin32Popup(popupFlash);
        }

        // PHASE 2 (2.2s -> 4.2s): 3 DRAMATIC IMPACT GLASS CRACKS
        if (elapsed >= PHASE_CRACK_START) {
          var crackTriggers = [2.2, 2.85, 3.45];
          for (var ci = 0; ci < 3; ci++) {
            if (elapsed >= crackTriggers[ci]) {
              if (!impactsTriggered[ci]) {
                impactsTriggered[ci] = true;
                AudioSynth.glassCrack(0.85 + ci * 0.2);
                shakeMag = 14 + ci * 5;
                impactFlashAlpha = 0.38;
              }
              impacts[ci].progress = clamp((elapsed - crackTriggers[ci]) / 0.26, 0, 1);
              drawCrackImpact(ctx, impacts[ci]);
            }
          }
        }

        // Impact flash highlight
        if (impactFlashAlpha > 0.01) {
          ctx.fillStyle = 'rgba(220, 252, 255, ' + impactFlashAlpha.toFixed(3) + ')';
          ctx.fillRect(-30, -30, w + 60, h + 60);
        }

        ctx.restore();
        return;
      }

      // -----------------------------------------------------------------
      // PHASE 3 (4.2s -> 6.8s): 3D PHYSICS GLASS SHATTER INTO CYBER-VOID
      // -----------------------------------------------------------------
      if (!shardsBuilt) {
        // Copy intact desktop screenshot into shatter texture and bake all 3 crack webs
        shatterTexCtx.clearRect(0, 0, w, h);
        shatterTexCtx.drawImage(desktopBuf, 0, 0, w, h);
        for (var k = 0; k < impacts.length; k++) {
          impacts[k].progress = 1;
          drawCrackImpact(shatterTexCtx, impacts[k]);
        }
        buildShatterShards();
        AudioSynth.glassShatter();
        shakeMag = 24;
        impactFlashAlpha = 0.65;
      }

      var shatterElapsed = elapsed - PHASE_SHATTER_START;
      var gravity = 1720;

      ctx.save();
      ctx.translate(sx, sy);

      for (var si = 0; si < shards.length; si++) {
        var sh = shards[si];
        if (shatterElapsed > sh.delay) {
          sh.vy += gravity * dt;
          sh.x += sh.vx * dt;
          sh.y += sh.vy * dt;
          sh.z += sh.vz * dt;
          sh.rx += sh.vrx * dt;
          sh.ry += sh.vry * dt;
          sh.rz += sh.vrz * dt;
        }

        if (sh.y > h + 320 || sh.z < -760) continue;

        var persp = 900 / Math.max(140, 900 + sh.z);
        var fadeOut = clamp(1 - Math.max(0, shatterElapsed - 1.65) / 0.9, 0, 1);
        if (fadeOut <= 0.01) continue;

        ctx.save();
        ctx.globalAlpha = fadeOut;
        ctx.translate(w * 0.5 + (sh.x - w * 0.5) * persp, h * 0.5 + (sh.y - h * 0.5) * persp);
        ctx.scale(persp, persp);
        ctx.rotate(sh.rz);
        // Simulate 3D pitch & yaw foreshortening
        var tiltX = Math.cos(sh.ry);
        var tiltY = Math.cos(sh.rx);
        ctx.scale(Math.abs(tiltX) < 0.08 ? 0.08 : tiltX, Math.abs(tiltY) < 0.08 ? 0.08 : tiltY);

        ctx.beginPath();
        ctx.moveTo(sh.localPts[0].x, sh.localPts[0].y);
        ctx.lineTo(sh.localPts[1].x, sh.localPts[1].y);
        ctx.lineTo(sh.localPts[2].x, sh.localPts[2].y);
        ctx.closePath();

        ctx.save();
        ctx.clip();
        ctx.drawImage(shatterTexBuf, -sh.cx, -sh.cy, w, h);

        // Specular reflection glint across rotating glass surface
        var glint = Math.max(0, Math.sin(sh.rx + sh.ry));
        if (glint > 0.2) {
          ctx.fillStyle = 'rgba(207, 250, 254, ' + (glint * 0.42).toFixed(3) + ')';
          ctx.fill();
        }
        ctx.restore();

        // Crisp tempered glass bevel edge highlight
        ctx.strokeStyle = 'rgba(224, 247, 255, 0.82)';
        ctx.lineWidth = 1.4;
        ctx.stroke();
        ctx.restore();
      }

      if (impactFlashAlpha > 0.01) {
        ctx.fillStyle = 'rgba(224, 255, 250, ' + impactFlashAlpha.toFixed(3) + ')';
        ctx.fillRect(-30, -30, w + 60, h + 60);
      }

      ctx.restore();
    }

    return {
      init: init,
      resize: resize,
      start: start,
      skipToConsole: skipToConsole,
      applyScreenshotDataUrl: applyScreenshotDataUrl,
      updateAndDraw: updateAndDraw,
      isActive: function () { return active; },
      hasScreenshot: function () { return hasCustomScreenshot; }
    };
  })();

  /* ========================================================================
     6. ACT II — HAKER M. TYPEWRITER & DUAL-MODE INTERACTIVE ROOT CONSOLE
     ======================================================================== */
  var typewriterTimer = null;
  var overclockActive = false;
  var overclockPos = 0;
  var overclockDir = 1;

  var KNOWN_COMMANDS = [
    'scan --mans',
    'decrypt --log042',
    'overclock --shield',
    'breach --room603',
    'raid --agent-p',
    'raid --mister-w',
    'execute --protocol-zero',
    'help',
    'status',
    'ls',
    'whoami',
    'clear'
  ];

  function hackerSay(text, onDone) {
    if (typewriterTimer) {
      clearInterval(typewriterTimer);
      typewriterTimer = null;
    }
    var speechEl = dom['hacker-speech'];
    var eqEl = dom['hacker-eq'];
    if (!speechEl) return;

    speechEl.textContent = '';
    if (eqEl) eqEl.classList.add('is-speaking');

    var idx = 0;
    typewriterTimer = setInterval(function () {
      idx += 2;
      if (idx >= text.length) {
        speechEl.textContent = text;
        clearInterval(typewriterTimer);
        typewriterTimer = null;
        if (eqEl) eqEl.classList.remove('is-speaking');
        if (typeof onDone === 'function') onDone();
        return;
      }
      speechEl.textContent = text.slice(0, idx);
      if (idx % 6 === 0) AudioSynth.keystroke();
    }, 22);
  }

  function appendTermLine(text, cls) {
    var out = dom['terminal-output'];
    if (!out) return;
    var div = document.createElement('div');
    div.className = 'term-line ' + (cls || 't-sys');
    div.textContent = text;
    out.appendChild(div);
    out.scrollTop = out.scrollHeight;
  }

  function appendTermBox(lines, boxClass) {
    var out = dom['terminal-output'];
    if (!out) return;
    var box = document.createElement('div');
    box.className = 'term-box ' + (boxClass || '');
    for (var i = 0; i < lines.length; i++) {
      var ln = document.createElement('div');
      ln.className = 'term-line ' + (lines[i].cls || 't-sys');
      ln.textContent = lines[i].text;
      box.appendChild(ln);
    }
    out.appendChild(box);
    out.scrollTop = out.scrollHeight;
  }

  function enterConsoleAct() {
    switchAct('console');
    if (dom['terminal-output'] && dom['terminal-output'].children.length === 0) {
      appendTermLine('[SYSTEM] Tunel szyfrowany zsa-root://override ustanowiony.', 't-ok');
      appendTermLine('[HAKER M.] Witaj, ' + displayOperatorName() + '. Wyłączyłem nadzór ZSA Guardian 7.0 w tym oknie.', 't-hacker');
      appendTermLine('[WSKAZÓWKA] Wpisz polecenie poniżej (np. scan --mans) lub kliknij kartę akcji po prawej.', 't-sys');
    }
    hackerSay(
      'Tu Haker M. Udało Ci się wcisnąć CTRL+ALT+ENTER. ZSA OS 9.1.2 to tylko fasada... Pod maską rządzi Tajny Kult Sali 603 i Rdzeń Architekta. Zaczynajmy.'
    );
    updateConsoleDeck();
  }

  function updateConsoleDeck() {
    // Scan card
    dom['card-scan'].classList.toggle('is-done', state.scannedMans);
    dom['state-scan'].textContent = state.scannedMans ? 'ZESKANOWANO' : 'GOTOWE';

    // Decrypt Log 042 card
    dom['card-decrypt'].classList.toggle('is-done', state.log042Decrypted);
    dom['card-decrypt'].classList.toggle('is-glowing', state.scannedMans && !state.log042Decrypted);
    dom['state-decrypt'].textContent = state.log042Decrypted ? 'ODSZYFROWANO' : 'TAJNY TROP';

    // Overclock Shield card
    dom['card-overclock'].classList.toggle('is-done', state.shieldOverclocked);
    dom['state-overclock'].textContent = state.shieldOverclocked ? 'AKTYWNE (+25 HP)' : '+25 HP / +1 KAWA';

    // Breach Room 603 card
    dom['card-breach'].classList.toggle('is-done', state.misterEDefeated);
    dom['state-breach'].textContent = state.misterEDefeated ? 'ZŁAMANA (POWTÓRZ)' : 'MINI-BOSS';

    // Progress badge
    dom['deck-progress-tag'].textContent = state.misterEDefeated ? 'ZAPORA 603: ZŁAMANA' : 'ZAPORA 603: AKTYWNA';
    dom['deck-progress-tag'].classList.toggle('tag-unlocked', state.misterEDefeated);

    // Stage 2 Raids Lock
    var raidsOpen = state.misterEDefeated;
    dom['deck-raids-lock'].textContent = raidsOpen ? 'CELE ODBLOKOWANE' : 'WYMAGANE: BREACH 603';
    dom['deck-raids-lock'].classList.toggle('tag-unlocked', raidsOpen);
    dom['deck-raids-lock'].classList.toggle('tag-locked', !raidsOpen);

    dom['card-agent-p'].classList.toggle('is-locked', !raidsOpen);
    dom['state-agent-p'].textContent = !raidsOpen ? 'ZABLOKOWANE' : (state.agentPDefeated ? 'POKONANY' : 'FINAŁ A');

    dom['card-mister-w'].classList.toggle('is-locked', !raidsOpen);
    dom['state-mister-w'].textContent = !raidsOpen ? 'ZABLOKOWANE' : (state.misterWDefeated ? 'POKONANY' : 'FINAŁ B');

    var pZeroOpen = raidsOpen && state.log042Decrypted;
    dom['card-protocol-zero'].classList.toggle('is-locked', !pZeroOpen);
    dom['card-protocol-zero'].classList.toggle('is-glowing', pZeroOpen);
    if (!raidsOpen && !state.log042Decrypted) {
      dom['state-protocol-zero'].textContent = 'WYMAGA LOG #042';
    } else if (!raidsOpen) {
      dom['state-protocol-zero'].textContent = 'ZŁAM S. 603';
    } else if (!state.log042Decrypted) {
      dom['state-protocol-zero'].textContent = 'WYMAGA LOG #042';
    } else {
      dom['state-protocol-zero'].textContent = 'GOTOWE [SEKRET]';
    }

    // Telemetry node pills
    var p603 = dom['node-pill-603'];
    var pCore = dom['node-pill-core'];
    var pLog = dom['node-pill-log'];
    if (p603) {
      p603.className = 'node-pill ' + (state.misterEDefeated ? 'is-breached' : (state.scannedMans ? 'is-scanned' : ''));
      p603.querySelector('.node-val').textContent = state.misterEDefeated ? 'ZŁAMANA' : (state.scannedMans ? 'ANOMALIA' : 'NIEZNANY');
    }
    if (pCore) {
      pCore.className = 'node-pill ' + (state.misterWDefeated ? 'is-breached' : (state.scannedMans ? 'is-scanned' : ''));
      pCore.querySelector('.node-val').textContent = state.misterWDefeated ? 'PRZEJĘTY' : (state.scannedMans ? 'WYKRYTY' : 'NIEZNANY');
    }
    if (pLog) {
      pLog.className = 'node-pill ' + (state.log042Decrypted ? 'is-decrypted' : (state.scannedMans ? 'is-scanned' : ''));
      pLog.querySelector('.node-val').textContent = state.log042Decrypted ? 'KLUCZ ZERO' : (state.scannedMans ? 'ZASZYFR.' : 'UKRYTY');
    }
    updateHudChips();
  }

  function startShieldOverclockMini() {
    if (state.shieldOverclocked) {
      appendTermLine('[OVERCLOCK] Tarcza jest już podkręcona (+25 Max HP oraz +1 Kawa w każdej walce).', 't-ok');
      return;
    }
    overclockActive = true;
    overclockPos = 0.08;
    overclockDir = 1;
    dom['overclock-drawer'].hidden = false;
    AudioSynth.scanSweep();
    hackerSay('Kalibracja tarczy aktywna! Naciśnij SPACJĘ lub przycisk, gdy biały impuls znajdzie się w zielonym sektorze.');
  }

  function finishShieldOverclock() {
    if (!overclockActive) return;
    overclockActive = false;
    dom['overclock-drawer'].hidden = true;

    // Green target zone is [0.37, 0.63]
    if (overclockPos >= 0.37 && overclockPos <= 0.63) {
      state.shieldOverclocked = true;
      AudioSynth.healPulse();
      appendTermBox([
        { text: '[OVERCLOCK SUKCES] Rezonans tarczy zsynchronizowany w 99.4%!', cls: 't-ok' },
        { text: '  +25 MAX HP (125/125 Integralności)  |  +1 dodatkowy ładunek LECZENIE / KAWA', cls: 't-ok' }
      ]);
      hackerSay('Czyste trafienie! Twoja integralność rośnie do 125 HP, a w termosie masz dodatkową kawę z bufetu.');
      updateConsoleDeck();
    } else {
      AudioSynth.errorBuzz();
      appendTermLine('[OVERCLOCK BŁĄD] Impuls minął sektor synchronizacji. Wpisz lub kliknij overclock --shield, aby spróbować ponownie.', 't-warn');
      hackerSay('Prawie! Impuls uciekł ze strefy. Odpal overclock --shield jeszcze raz — bez stresu.');
    }
  }

  function executeCommand(rawCmd) {
    var cmd = String(rawCmd || '').trim();
    if (!cmd) return;

    if (overclockActive) {
      overclockActive = false;
      dom['overclock-drawer'].hidden = true;
    }

    state.cmdHistory.unshift(cmd);
    if (state.cmdHistory.length > 25) state.cmdHistory.pop();
    state.cmdHistoryIdx = -1;

    appendTermLine('zsa-root@mans:~$ ' + cmd, 't-cmd');
    var norm = cmd.toLowerCase().replace(/\s+/g, ' ');

    if (norm === 'scan --mans' || norm === 'scan' || norm === 'scan -m') {
      state.scannedMans = true;
      AudioSynth.scanSweep();
      appendTermBox([
        { text: '[SKANER SIECI AT MANS W ŁOMŻY // 3 AKTYWNE WĘZŁY]', cls: 't-ok' },
        { text: '  01. s. 603          :: ANOMALIA KULTU       [FIREWALL: MISTER E.]', cls: 't-err' },
        { text: '  02. Serwerownia MANS:: RDZEŃ ARCHITEKTA     [PODPIS: MISTER W.]', cls: 't-warn' },
        { text: '  03. /var/root/042   :: UKRYTY LOG #042      [SZYFR: AES-603 -> decrypt --log042]', cls: 't-secret' }
      ]);
      hackerSay('Mamy mapę sieci! Sala 603 pulsuje anomalią Kultu, w Serwerowni siedzi Rdzeń Architekta, a w tle znalazłem Ukryty Log #042.');
      updateConsoleDeck();
      return;
    }

    if (norm === 'decrypt --log042' || norm === 'decrypt' || norm === 'decrypt log042' || norm === 'decrypt --042') {
      state.log042Decrypted = true;
      AudioSynth.decryptChime();
      appendTermBox([
        { text: '[ODSZYFROWANO: TAJNY RAPORT #042 // KLASYFIKACJA: SUPER-ROOT]', cls: 't-secret' },
        { text: '  >> ANALIZA PODPISÓW KRYPTOGRAFICZNYCH:', cls: 't-sys' },
        { text: '     Kult Sali 603 (Agent P.)     : KLUCZ_GLOWNY = 0x50524F545F30 (PROTOCOL_ZERO)', cls: 't-hacker' },
        { text: '     Rdzeń ZSA-NT (Mister W.)     : KLUCZ_GLOWNY = 0x50524F545F30 (PROTOCOL_ZERO)', cls: 't-hacker' },
        { text: '  >> WNIOSEK: Oba systemy korzystają z tego samego klucza nadrzędnego!', cls: 't-ok' },
        { text: '  >> ODBLOKOWANO SEKRETNĄ ŚCIEŻKĘ: execute --protocol-zero (po złamaniu Sali 603).', cls: 't-secret' }
      ], 'box-secret');
      hackerSay('Wiedziałem! Agent P. i Mister W. działają na wspólnym kluczu PROTOCOL_ZERO! Po złamaniu zapory Mister E. możemy zhakować OBA rdzenie naraz!');
      updateConsoleDeck();
      return;
    }

    if (norm === 'overclock --shield' || norm === 'overclock' || norm === 'shield') {
      startShieldOverclockMini();
      return;
    }

    if (norm === 'breach --room603' || norm === 'breach' || norm === 'breach 603' || norm === 'mister-e') {
      AudioSynth.phaseTransition();
      appendTermLine('[WYŁOM] Inicjowanie szturmu na Zaporę Sali 603 — wykryto sygnaturę: MISTER E.!', 't-err');
      startBattle('mister_e');
      return;
    }

    if (norm === 'bypass --mister-e' || norm === 'bypass') {
      AudioSynth.errorBuzz();
      appendTermLine('[ODMOWA] Mister E. zablokował wszystkie tylne furtki i schował przedłużacz. Wymagany bezpośredni atak: breach --room603.', 't-warn');
      hackerSay('Mister E. nie uznaje dróg na skróty! Musisz wejść frontem przez breach --room603.');
      return;
    }

    if (norm === 'raid --agent-p' || norm === 'raid agent-p' || norm === 'agent-p') {
      if (!state.misterEDefeated) {
        AudioSynth.errorBuzz();
        appendTermLine('[BLOKADA] Zapora Sali 603 wciąż aktywna! Najpierw złam Mister E. komendą: breach --room603', 't-err');
        hackerSay('Nie przebijemy się do Agenta P., dopóki Mister E. pilnuje drzwi Sali 603. Użyj najpierw breach --room603!');
        return;
      }
      AudioSynth.phaseTransition();
      appendTermLine('[SZTURM FINAŁOWY A] Łączenie z Kręgiem Kultu Sali 603 — Cel: AGENT P.', 't-err');
      startBattle('agent_p');
      return;
    }

    if (norm === 'raid --mister-w' || norm === 'raid mister-w' || norm === 'mister-w') {
      if (!state.misterEDefeated) {
        AudioSynth.errorBuzz();
        appendTermLine('[BLOKADA] Trasa do Serwerowni MANS wymaga uprawnień po złamaniu Sali 603: breach --room603', 't-err');
        hackerSay('Najpierw trzeba zdjąć zaporę Sali 603 (breach --room603), inaczej Rdzeń Architekta odrzuci pakiety.');
        return;
      }
      AudioSynth.phaseTransition();
      appendTermLine('[SZTURM FINAŁOWY B] Przejmowanie magistrali Serwerowni — Cel: MISTER W.', 't-warn');
      startBattle('mister_w');
      return;
    }

    if (norm === 'execute --protocol-zero' || norm === 'protocol-zero' || norm === 'execute protocol-zero') {
      if (!state.log042Decrypted) {
        AudioSynth.errorBuzz();
        appendTermLine('[BŁĄD KLUCZA] Brak klucza PROTOCOL_ZERO! Odszyfruj najpierw Ukryty Log #042 komendą: decrypt --log042', 't-err');
        hackerSay('Bez klucza z Ukrytego Logu #042 ten skrypt nie ruszy. Odpal najpierw decrypt --log042!');
        return;
      }
      if (!state.misterEDefeated) {
        AudioSynth.errorBuzz();
        appendTermLine('[BLOKADA] Zapora Sali 603 blokuje podwójny tunel! Złam najpierw Mister E. komendą: breach --room603', 't-err');
        hackerSay('Klucz PROTOCOL_ZERO masz już w ręku, ale najpierw zdejmij zaporę Mister E. (breach --room603)!');
        return;
      }
      AudioSynth.phaseTransition();
      appendTermLine('[PROTOCOL ZERO] Podwójna synchronizacja z Hakerem M. — CEL: PIECZĘĆ 603 + RDZEŃ ZSA!', 't-secret');
      startBattle('protocol_zero');
      return;
    }

    if (norm === 'help' || norm === '?') {
      AudioSynth.commandExec();
      appendTermBox([
        { text: '[DOSTĘPNE POLECENIA POWŁOKI zsa-root://override]', cls: 't-ok' },
        { text: '  scan --mans             :: Skanuje węzły sieci AT MANS w Łomży', cls: 't-sys' },
        { text: '  decrypt --log042        :: Odszyfrowuje tajny log (odblokowuje 3. zakończenie)', cls: 't-secret' },
        { text: '  overclock --shield      :: Podkręca Tarczę (+25 Max HP i +1 Kawa)', cls: 't-sys' },
        { text: '  breach --room603        :: Szturm na mini-bossa: Mister E.', cls: 't-sys' },
        { text: '  raid --agent-p          :: Finał A: Agent P. (po pokonaniu Mister E.)', cls: 't-sys' },
        { text: '  raid --mister-w         :: Finał B: Mister W. (po pokonaniu Mister E.)', cls: 't-sys' },
        { text: '  execute --protocol-zero :: Sekretny finał (wymaga Log #042 + Mister E.)', cls: 't-secret' },
        { text: '  status | whoami | clear :: Narzędzia diagnostyczne terminala', cls: 't-sys' }
      ]);
      return;
    }

    if (norm === 'status') {
      AudioSynth.commandExec();
      appendTermLine(
        '[STATUS] Operator=' + displayOperatorName() +
        ' | Tarcza=' + (state.shieldOverclocked ? '125 HP' : '100 HP') +
        ' | Log#042=' + (state.log042Decrypted ? 'TAK' : 'NIE') +
        ' | Zapora603=' + (state.misterEDefeated ? 'ZŁAMANA' : 'AKTYWNA') +
        ' | Zakończenia=' + state.unlockedEndings.size + '/4',
        't-ok'
      );
      return;
    }

    if (norm === 'whoami') {
      AudioSynth.commandExec();
      appendTermLine('root@at-mans-lomza (' + displayOperatorName() + (state.className ? ', ' + state.className : '') + ') // UPRAWNIENIA: CTRL+ALT+ENTER', 't-ok');
      return;
    }

    if (norm === 'ls') {
      AudioSynth.commandExec();
      appendTermLine('s603_firewall.sys   log042.enc   rdzen_zsa7.bin   pal_laich_sigil.dat   kawa_bufet.patch', 't-sys');
      return;
    }

    if (norm === 'clear') {
      if (dom['terminal-output']) dom['terminal-output'].innerHTML = '';
      appendTermLine('[SYSTEM] Bufor terminala wyczyszczony.', 't-sys');
      return;
    }

    if (norm.indexOf('rm -rf') !== -1) {
      AudioSynth.errorBuzz();
      appendTermLine('[HAKER M.] Spokojnie, nie usuwaj dziennika z ocenami, bo jutro wszyscy piszą poprawę u Mister E.!', 't-warn');
      hackerSay('Haha, bez przesady! Zamiast kasować dysk, lepiej przejmijmy Rdzeń z klasą.');
      return;
    }

    if (norm === 'exit' || norm === 'quit') {
      closeEventToDesktop();
      return;
    }

    AudioSynth.errorBuzz();
    appendTermLine('[BŁĄD] Nieznana komenda: "' + cmd + '". Wpisz "help" lub kliknij gotową kartę akcji po prawej.', 't-err');
  }

  /* ========================================================================
     7. ACT III — BOSS DEFINITIONS, SVG AVATARS, INF.03 TRIVIA & COMBAT ENGINE
     ======================================================================== */
  var TRIVIA_BANK = [
    {
      q: 'Która klauzula SQL służy do filtrowania wierszy przed grupowaniem?',
      opts: ['WHERE', 'ORDER BY', 'GROUP BY', 'LIMIT'],
      a: 0
    },
    {
      q: 'Jaki kod odpowiedzi HTTP oznacza błąd „Nie znaleziono zasobu” (Not Found)?',
      opts: ['200', '301', '403', '404'],
      a: 3
    },
    {
      q: 'W języku PHP od czego zawsze zaczyna się nazwa zmiennej?',
      opts: ['Od znaku #', 'Od znaku $', 'Od słowa var', 'Od znaku @'],
      a: 1
    },
    {
      q: 'Który znacznik HTML5 jest semantycznym nagłówkiem sekcji lub strony?',
      opts: ['<head>', '<header>', '<top>', '<captionbox>'],
      a: 1
    },
    {
      q: 'Która właściwość CSS uruchamia układ elastyczny Flexbox?',
      opts: ['position: flex', 'layout: flex', 'display: flex', 'align: flex'],
      a: 2
    },
    {
      q: 'Co oznacza skrót DOM w kontekście JavaScript i przeglądarki?',
      opts: ['Document Object Model', 'Data Output Module', 'Dynamic Online Map', 'Direct Operation Memory'],
      a: 0
    },
    {
      q: 'Które polecenie SQL dodaje nowy rekord do tabeli w bazie danych?',
      opts: ['ADD ROW', 'UPDATE INTO', 'INSERT INTO', 'CREATE RECORD'],
      a: 2
    },
    {
      q: 'Który port TCP domyślnie obsługuje szyfrowany ruch HTTPS?',
      opts: ['21', '80', '443', '3306'],
      a: 2
    },
    {
      q: 'Który operator w JavaScript sprawdza równość wartości ORAZ typu danych?',
      opts: ['==', '===', '!=', ':='],
      a: 1
    },
    {
      q: 'Co gwarantuje klucz główny (PRIMARY KEY) w relacyjnej bazie danych?',
      opts: ['Unikalność i brak wartości NULL', 'Automatyczne szyfrowanie hasła', 'Sortowanie alfabetyczne tekstu', 'Brak konieczności indeksowania'],
      a: 0
    },
    {
      q: 'Która metoda JS pozwala pobrać element HTML po jego atrybucie id?',
      opts: ['document.findId()', 'document.getElementById()', 'window.selectId()', 'dom.readId()'],
      a: 1
    },
    {
      q: 'Który numer portu TCP jest domyślny dla serwera baz danych MySQL / MariaDB?',
      opts: ['5432', '8080', '3306', '22'],
      a: 2
    },
    {
      q: 'Jaką funkcję pełni złącze RJ-45 w pracowni 606 i rytuale Sali 603?',
      opts: ['Przesył obrazu HDMI', 'Zakończenie skrętki Ethernet', 'Zasilanie płyty głównej ATX', 'Magistrala dysków NVMe'],
      a: 1
    },
    {
      q: 'Która klauzula SQL filtruje wyniki PO zastosowaniu funkcji agregujących i GROUP BY?',
      opts: ['HAVING', 'WHERE', 'DISTINCT', 'JOIN'],
      a: 0
    },
    {
      q: 'Który selektor CSS odnosi się do elementu o klasie "btn-root"?',
      opts: ['#btn-root', '.btn-root', '*btn-root', '@btn-root'],
      a: 1
    },
    {
      q: 'Jaką wartość w systemie dziesiętnym ma liczba binarna 1010?',
      opts: ['8', '10', '12', '14'],
      a: 1
    },
    {
      q: 'Który atrybut formularza <form> określa metodę wysyłki (GET lub POST)?',
      opts: ['action', 'type', 'method', 'enctype'],
      a: 2
    },
    {
      q: 'Jaki kod HTTP oznacza „Brak uprawnień / Dostęp zabroniony” (Forbidden)?',
      opts: ['201', '401', '403', '500'],
      a: 2
    },
    {
      q: 'Która komenda Git zapisuje zatwierdzoną migawkę zmian w lokalnym repozytorium?',
      opts: ['git push', 'git commit', 'git clone', 'git fetch'],
      a: 1
    },
    {
      q: 'W jakiej sali w AT MANS w Łomży panuje legendarny rygor Mister E. i Kultu Agenta P.?',
      opts: ['Sala 100', 'Sala 308', 'Sala 603', 'Bufet szkolny'],
      a: 2
    },
    {
      q: 'Która funkcja w PHP bezpiecznie koduje znaki specjalne HTML przed atakiem XSS?',
      opts: ['htmlspecialchars()', 'md5()', 'explode()', 'count()'],
      a: 0
    },
    {
      q: 'Co zwraca zapytanie SQL: SELECT COUNT(*) FROM uczniowie?',
      opts: ['Listę nazwisk uczniów', 'Łączną liczbę wierszy w tabeli', 'Najwyższą ocenę w klasie', 'Rozmiar tabeli w megabajtach'],
      a: 1
    },
    {
      q: 'Która warstwa modelu OSI odpowiada za adresację IP i routing pakietów?',
      opts: ['Warstwa fizyczna (1)', 'Warstwa sieciowa (3)', 'Warstwa prezentacji (6)', 'Warstwa aplikacji (7)'],
      a: 1
    },
    {
      q: 'Jakim skrótem klawiszowym uruchamia się tajne przełamanie Hakera M. w ZSA OS 9.1.2?',
      opts: ['ALT + F4', 'CTRL + ALT + ENTER', 'CTRL + SHIFT + P', 'WIN + L'],
      a: 1
    }
  ];

  var BOSS_CATALOG = {
    mister_e: {
      id: 'mister_e',
      name: 'MISTER E.',
      kicker: 'MINI-BOSS // FIREWALL SALI 603',
      maxHp: 100,
      baseDamage: 12,
      sigDamage: 20,
      phases: [
        { threshold: 1.0, name: 'Kontrola Kieszeni i Telefonów', speed: 1.15, nodes: 4 },
        { threshold: 0.5, name: 'Pełna Blokada Zapory Sali 603', speed: 1.42, nodes: 5 }
      ],
      signatureName: 'Konfiskata Telefonu i Kartkówka z 603',
      introLine: 'Zatrzymaj się! W Sali 603 telefony na biurko, zero szeptania i zero konsoli roota!',
      hitLines: [
        'Kto tu wstrzykuje nieautoryzowane pakiety podczas lekcji?!',
        'Minus dziesięć z zachowania! Zamykam port 603!',
        'Niezły exploit, ale regulamin pracowni jest nieugięty!'
      ],
      phaseLines: [
        'Koniec żartów! Włączam Pełną Blokadę Zapory Sali 603 — żaden pakiet nie przejdzie!'
      ],
      attackLines: [
        'Skanuję kieszenie! Wykryto ukryty smartfon — otrzymujesz uderzenie dyscyplinarne!',
        'Cisza absolutna! Zapora 603 wysyła pakiet blokujący!'
      ],
      stunLine: 'Chwila... ktoś wyciągnął wtyczkę od rzutnika! Tracę turę!'
    },
    agent_p: {
      id: 'agent_p',
      name: 'AGENT P.',
      kicker: 'FINAŁ A // WIELKI MISTRZ KULTU SALI 603',
      maxHp: 180,
      baseDamage: 14,
      sigDamage: 24,
      phases: [
        { threshold: 1.0, name: 'Krąg Rygoru Sali 603', speed: 1.25, nodes: 4 },
        { threshold: 0.66, name: 'Rytuał Niezapowiedzianej Kartkówki', speed: 1.52, nodes: 5 },
        { threshold: 0.33, name: 'Przełamanie Pieczęci Kultu', speed: 1.78, nodes: 6 }
      ],
      signatureName: 'Rytuał Pieczęci Kultu i Niezapowiedziana Kartkówka',
      introLine: 'Witaj w loży Sali 603. Nawet Pal Laich podziwiał precyzję naszego Kręgu Rygoru. Wyjmij kartkę!',
      hitLines: [
        'Twoje pakiety naruszają świętą geometrię Sali 603!',
        'Imponujące, ale Pieczęć Kultu odradza się z każdego średnika w SQL!',
        'Haker M. przysłał kolejnego ucznia na poprawę? Zobaczymy!'
      ],
      phaseLines: [
        'FAZA DRUGA! Wyjmujemy podwójne kartki — Rytuał Niezapowiedzianej Kartkówki rozpoczęty!',
        'NIEMOŻLIWE! Pieczęć Kultu pęka! Aktywuję absolutny rygor Sali 603!'
      ],
      attackLines: [
        'Krąg RJ-45 wysyła falę czystego rygoru prosto w Twoją konsolę!',
        'Błąd składni w klauzuli WHERE! Kara natychmiastowa!'
      ],
      stunLine: 'Moja pieczęć utraciła synchronizację! Muszę przekalibrować kapelusz i sigil!'
    },
    mister_w: {
      id: 'mister_w',
      name: 'MISTER W.',
      kicker: 'FINAŁ B // NAJWYŻSZY ARCHITEKT SYSTEMU ZSA',
      maxHp: 200,
      baseDamage: 15,
      sigDamage: 26,
      phases: [
        { threshold: 1.0, name: 'Protokół Nieskończonych Reklam', speed: 1.3, nodes: 4 },
        { threshold: 0.66, name: 'Tarcza Kontraktu Lojalnościowego', speed: 1.56, nodes: 5 },
        { threshold: 0.33, name: 'Przejęcie Rdzenia ZSA-NT 7.0', speed: 1.84, nodes: 6 }
      ],
      signatureName: 'Fala 99 Reklam ZSA i Kontrakt Lojalnościowy',
      introLine: 'Odwiedzasz Serwerownię bez podpisanej zgody? Jestem Architektem ZSA-NT 7.0. Podpisz Kontrakt albo wyloguj się!',
      hitLines: [
        'Tylko zadrapałeś pancerz reklamowy wersji 7.0!',
        'Uruchamiam trzy dodatkowe popupy z promocją na ZSA Market!',
        'Nikt jeszcze nie przejął mojego Rdzenia bez przepustki VIP!'
      ],
      phaseLines: [
        'AKTYWACJA FALI 2! Tarcza Kontraktu Lojalnościowego — klauzula pisana czcionką 4px!',
        'RDZEŃ W STANIE KRYTYCZNYM! ZSA-NT 7.0 wchodzi na pełną moc obliczeniową!'
      ],
      attackLines: [
        'Salwa banerów ZSA Premium trafia prosto w Twój port szeregowy!',
        'System wykrył brak zgody na aktualizację — wymuszam przeciążenie!'
      ],
      stunLine: 'Błąd certyfikatu reklamowego! Okna popup zawiesiły mi rdzeń na jedną turę!'
    },
    protocol_zero: {
      id: 'protocol_zero',
      name: 'PIECZĘĆ 603 + RDZEŃ ZSA',
      kicker: 'SEKRETNY FINAŁ // PROTOCOL ZERO (Z HAKEREM M.)',
      maxHp: 220,
      baseDamage: 15,
      sigDamage: 26,
      phases: [
        { threshold: 1.0, name: 'Desynchronizacja Pieczęci Agenta P.', speed: 1.38, nodes: 5 },
        { threshold: 0.66, name: 'Przejęcie Rdzenia Mister W.', speed: 1.62, nodes: 5 },
        { threshold: 0.33, name: 'Fuzja PROTOCOL ZERO z Hakerem M.', speed: 1.88, nodes: 6 }
      ],
      signatureName: 'Podwójna Blokada Rdzenia i Rytuał 99 Kartkówek',
      introLine: '[AGENT P. & MISTER W.] Skąd masz klucz PROTOCOL_ZERO?! Haker M. złamał naszą wspólną tajemnicę!',
      hitLines: [
        '[MISTER W.] Nasz wspólny klucz traci integralność! Zamykać bramę!',
        '[AGENT P.] Podwójny atak z konsoli roota! Utrzymać szyk w Sali 603!',
        '[HAKER M.] Świetna robota! Jeszcze trochę i oba rdzenie będą nasze!'
      ],
      phaseLines: [
        'PIECZĘĆ 603 PRZEŁAMANA! Haker M. przerzuca moc na Rdzeń Mister W. (+12 DMG wsparcia)!',
        'OSTATNIA FAZA: FUZJA PROTOCOL ZERO! Haker M. wzmacnia Twoje uderzenia (+15 DMG wsparcia)!'
      ],
      attackLines: [
        'Zsynchronizowany promień Kartkówki i Reklam ZSA uderza w Twoje połączenie!',
        'Oba rdzenie strzelają jednocześnie — trzymaj tarczę!'
      ],
      stunLine: '[HAKER M.] Mam ich! Zrobiłem zwarcie między Pieczęcią 603 a Rdzeniem — są ogłuszeni!'
    }
  };

  function getBossAvatarSvg(bossId) {
    if (bossId === 'mister_e') {
      return '' +
        '<svg viewBox="0 0 240 200" aria-hidden="true">' +
          '<defs><linearGradient id="ernG" x1="0" y1="0" x2="0" y2="1">' +
            '<stop offset="0%" stop-color="#EF4444"/><stop offset="100%" stop-color="#7F1D1D"/>' +
          '</linearGradient></defs>' +
          '<g class="spin-slow" style="transform-origin:120px 100px">' +
            '<polygon points="120,12 204,54 204,146 120,188 36,146 36,54" fill="none" stroke="#EF4444" stroke-opacity="0.35" stroke-width="1.6" stroke-dasharray="10 6"/>' +
          '</g>' +
          '<path d="M120 22 L188 50 L188 116 C188 154 156 176 120 186 C84 176 52 154 52 116 L52 50 Z" fill="#0B111E" stroke="url(#ernG)" stroke-width="3"/>' +
          '<path d="M120 36 L172 58 L172 112 C172 142 148 160 120 169 C92 160 68 142 68 112 L68 58 Z" fill="#131928" stroke="#F87171" stroke-opacity="0.45" stroke-width="1.2"/>' +
          '<rect x="78" y="84" width="84" height="16" rx="3" fill="#2A0A0E" stroke="#EF4444" stroke-width="1.8"/>' +
          '<rect x="86" y="89" width="68" height="6" rx="2" fill="#EF4444"/>' +
          '<text x="120" y="68" text-anchor="middle" fill="#FCA5A5" font-family="Consolas,monospace" font-size="11" font-weight="700">FIREWALL // 603</text>' +
          '<text x="120" y="132" text-anchor="middle" fill="#F87171" font-family="Consolas,monospace" font-size="10" font-weight="700">NO PHONES ZONE</text>' +
        '</svg>';
    }
    if (bossId === 'agent_p') {
      return '' +
        '<svg viewBox="0 0 240 200" aria-hidden="true">' +
          '<defs><linearGradient id="apG" x1="0" y1="0" x2="1" y2="1">' +
            '<stop offset="0%" stop-color="#C084FC"/><stop offset="100%" stop-color="#EF4444"/>' +
          '</linearGradient></defs>' +
          '<g class="spin-slow" style="transform-origin:120px 104px">' +
            '<circle cx="120" cy="104" r="82" fill="none" stroke="#A855F7" stroke-opacity="0.4" stroke-width="1.5" stroke-dasharray="14 6"/>' +
          '</g>' +
          '<g class="spin-rev" style="transform-origin:120px 104px">' +
            '<circle cx="120" cy="104" r="66" fill="none" stroke="#EF4444" stroke-opacity="0.45" stroke-width="1.2" stroke-dasharray="5 5"/>' +
          '</g>' +
          '<!-- Sharp geometric fedora crown silhouette -->' +
          '<path d="M74 44 L166 44 L148 34 L138 14 L120 20 L102 14 L92 34 Z" fill="#170E26" stroke="#C084FC" stroke-width="2"/>' +
          '<!-- Occult circuit triangle -->' +
          '<polygon points="120,48 188,164 52,164" fill="#0C0818" stroke="url(#apG)" stroke-width="3"/>' +
          '<polygon points="120,68 168,152 72,152" fill="none" stroke="#A855F7" stroke-opacity="0.5" stroke-width="1.2"/>' +
          '<!-- Circuit Eye -->' +
          '<path d="M88 122 Q120 94 152 122 Q120 150 88 122 Z" fill="#1A0B2E" stroke="#F87171" stroke-width="2"/>' +
          '<circle cx="120" cy="122" r="11" fill="#EF4444"/>' +
          '<circle cx="120" cy="122" r="4" fill="#FFF"/>' +
          '<text x="120" y="184" text-anchor="middle" fill="#D8B4FE" font-family="Consolas,monospace" font-size="10" font-weight="700">SIGIL 603 // AGENT P.</text>' +
        '</svg>';
    }
    if (bossId === 'mister_w') {
      return '' +
        '<svg viewBox="0 0 240 200" aria-hidden="true">' +
          '<defs><linearGradient id="wzG" x1="0" y1="0" x2="0" y2="1">' +
            '<stop offset="0%" stop-color="#FACC15"/><stop offset="100%" stop-color="#EA580C"/>' +
          '</linearGradient></defs>' +
          '<g class="spin-slow" style="transform-origin:120px 100px">' +
            '<ellipse cx="120" cy="100" rx="88" ry="34" fill="none" stroke="#F97316" stroke-opacity="0.45" stroke-width="1.6"/>' +
          '</g>' +
          '<g class="spin-rev" style="transform-origin:120px 100px">' +
            '<ellipse cx="120" cy="100" rx="34" ry="82" fill="none" stroke="#FACC15" stroke-opacity="0.38" stroke-width="1.4"/>' +
          '</g>' +
          '<!-- Neural Core Monolith -->' +
          '<polygon points="120,16 164,54 156,162 120,186 84,162 76,54" fill="#120E09" stroke="url(#wzG)" stroke-width="3"/>' +
          '<polygon points="120,38 144,64 139,144 120,162 101,144 96,64" fill="#1F160B" stroke="#FACC15" stroke-width="1.5"/>' +
          '<polygon points="120,74 134,100 120,126 106,100" fill="#F97316" stroke="#FEF08A" stroke-width="1.6"/>' +
          '<rect x="26" y="72" width="38" height="22" rx="3" fill="#1A120A" stroke="#F97316" stroke-width="1.2"/>' +
          '<text x="45" y="86" text-anchor="middle" fill="#FDBA74" font-family="Consolas,monospace" font-size="8" font-weight="700">AD#99</text>' +
          '<rect x="176" y="106" width="38" height="22" rx="3" fill="#1A120A" stroke="#FACC15" stroke-width="1.2"/>' +
          '<text x="195" y="120" text-anchor="middle" fill="#FEF08A" font-family="Consolas,monospace" font-size="8" font-weight="700">CORE7</text>' +
        '</svg>';
    }
    // protocol_zero: Dual Synchronized Core + Haker M. Tether
    return '' +
      '<svg viewBox="0 0 280 200" aria-hidden="true">' +
        '<line x1="84" y1="102" x2="196" y2="102" stroke="#34D399" stroke-width="3" stroke-dasharray="6 4"/>' +
        '<g class="spin-slow" style="transform-origin:140px 102px">' +
          '<circle cx="140" cy="102" r="34" fill="none" stroke="#22D3EE" stroke-width="1.6" stroke-dasharray="8 5"/>' +
        '</g>' +
        '<!-- Left: Agent P. Seal -->' +
        '<polygon points="74,38 124,148 24,148" fill="#110920" stroke="#C084FC" stroke-width="2.6"/>' +
        '<circle cx="74" cy="112" r="10" fill="#EF4444"/>' +
        '<text x="74" y="168" text-anchor="middle" fill="#D8B4FE" font-family="Consolas,monospace" font-size="9" font-weight="700">AGENT P.</text>' +
        '<!-- Right: Mister W. Monolith -->' +
        '<polygon points="206,36 244,68 238,148 206,164 174,148 168,68" fill="#181108" stroke="#FACC15" stroke-width="2.6"/>' +
        '<polygon points="206,76 220,102 206,128 192,102" fill="#F97316"/>' +
        '<text x="206" y="180" text-anchor="middle" fill="#FDE047" font-family="Consolas,monospace" font-size="9" font-weight="700">MISTER W.</text>' +
        '<!-- Center Zero Override Core -->' +
        '<polygon points="140,76 164,102 140,128 116,102" fill="#041914" stroke="#34D399" stroke-width="2.4"/>' +
        '<text x="140" y="106" text-anchor="middle" fill="#34D399" font-family="Consolas,monospace" font-size="10" font-weight="900">ZERO</text>' +
      '</svg>';
  }

  /* ========================================================================
     8. BATTLE STATE & MINI-GAME RUNTIME (ALL DELTA-TIME)
     ======================================================================== */
  var battle = null;
  var battleTimers = [];
  var triviaDeck = [];

  function scheduleBattle(fn, ms) {
    var id = setTimeout(function () {
      var idx = battleTimers.indexOf(id);
      if (idx !== -1) battleTimers.splice(idx, 1);
      fn();
    }, ms);
    battleTimers.push(id);
    return id;
  }

  function clearBattleTimers() {
    for (var i = 0; i < battleTimers.length; i++) {
      clearTimeout(battleTimers[i]);
    }
    battleTimers = [];
  }

  function nextTriviaQuestion() {
    if (triviaDeck.length === 0) {
      triviaDeck = TRIVIA_BANK.slice();
      for (var i = triviaDeck.length - 1; i > 0; i--) {
        var j = Math.floor(Math.random() * (i + 1));
        var tmp = triviaDeck[i];
        triviaDeck[i] = triviaDeck[j];
        triviaDeck[j] = tmp;
      }
    }
    return triviaDeck.pop();
  }

  function addCombatLog(text, cls) {
    var log = dom['combat-log'];
    if (!log) return;
    var row = document.createElement('div');
    row.className = 'clog-entry ' + (cls || '');
    row.textContent = '> ' + text;
    log.appendChild(row);
    log.scrollTop = log.scrollHeight;
  }

  function setDialogue(speaker, text) {
    if (dom['dialogue-speaker']) dom['dialogue-speaker'].textContent = '[ ' + speaker + ' ]';
    if (dom['dialogue-text']) dom['dialogue-text'].textContent = text;
  }

  function triggerArenaFx(classes) {
    var frame = dom['arena-frame'];
    if (!frame) return;
    frame.classList.remove('shake-heavy', 'shake-light', 'flash-damage', 'flash-crit');
    void frame.offsetWidth;
    var list = Array.isArray(classes) ? classes : [classes];
    for (var i = 0; i < list.length; i++) {
      if (list[i]) frame.classList.add(list[i]);
    }
  }

  function triggerBossAnim(cls) {
    var wrap = dom['boss-avatar-wrap'];
    if (!wrap) return;
    wrap.classList.remove('boss-hit', 'boss-attack');
    void wrap.offsetWidth;
    wrap.classList.add(cls);
  }

  function spawnFloatText(text, cls, xPct, yPct) {
    var layer = dom['damage-layer'];
    if (!layer) return;
    var el = document.createElement('div');
    el.className = 'float-dmg ' + (cls || 'dmg-hit');
    el.textContent = text;
    el.style.left = (xPct || 40) + '%';
    el.style.top = (yPct || 42) + '%';
    layer.appendChild(el);
    setTimeout(function () {
      if (el.parentNode) el.parentNode.removeChild(el);
    }, 1080);
  }

  function showPhaseBanner(kicker, title) {
    if (!dom['phase-banner']) return;
    dom['phase-banner-kicker'].textContent = kicker;
    dom['phase-banner-title'].textContent = title;
    dom['phase-banner'].hidden = false;
    AudioSynth.phaseTransition();
    scheduleBattle(function () {
      if (dom['phase-banner']) dom['phase-banner'].hidden = true;
    }, 1150);
  }

  function updateBattleHud() {
    if (!battle) return;
    var b = battle;
    var bossPct = clamp((b.bossHp / b.bossMaxHp) * 100, 0, 100);
    var playerPct = clamp((b.playerHp / b.playerMaxHp) * 100, 0, 100);

    dom['boss-kicker'].textContent = b.cfg.kicker;
    dom['boss-name'].textContent = b.cfg.name;
    dom['boss-phase-pill'].textContent = 'FAZA ' + (b.phaseIdx + 1) + '/' + b.cfg.phases.length;
    dom['boss-phase-name'].textContent = b.cfg.phases[b.phaseIdx].name;
    dom['boss-hp-text'].textContent = b.bossHp + ' / ' + b.bossMaxHp + ' HP';
    dom['boss-hp-fill'].style.width = bossPct + '%';
    dom['boss-hp-trail'].style.width = bossPct + '%';
    dom['boss-status-pill'].hidden = !b.bossStunned;
    if (b.bossStunned) dom['boss-status-pill'].textContent = 'OGŁUSZONY';

    dom['player-name'].textContent = displayOperatorName().toUpperCase();
    dom['player-kicker'].textContent = state.className ? ('OPERATOR // ' + state.className.toUpperCase()) : 'OPERATOR ROOT // AT MANS';
    dom['player-hp-text'].textContent = b.playerHp + ' / ' + b.playerMaxHp + ' HP';
    dom['player-hp-fill'].style.width = playerPct + '%';
    dom['player-hp-trail'].style.width = playerPct + '%';
    dom['player-hp-fill'].classList.toggle('is-low', playerPct <= 32);

    dom['player-charge-pill'].textContent = b.charge >= 100 ? 'PRZECIĄŻENIE: GOTOWE (+15)' : ('PRZECIĄŻENIE: ' + b.charge + '%');
    dom['player-charge-pill'].classList.toggle('is-full', b.charge >= 100);
    dom['player-patch-pill'].textContent = 'KAWA: x' + b.healsLeft;
    dom['heal-count-tag'].textContent = 'POZOSTAŁO: ' + b.healsLeft;

    dom['player-status-note'].textContent =
      b.playerHp <= 30 ? 'UWAGA: Krytycznie niska integralność!' :
      (b.charge >= 100 ? 'Przeciążenie gotowe — następny atak zadaje +15 DMG!' : 'Integralność połączenia stabilna');

    dom['turn-indicator'].textContent = b.turn === 'player' ? 'TWOJA TURA' : 'ATAK SYSTEMU';
    dom['turn-indicator'].classList.toggle('is-boss-turn', b.turn !== 'player');

    dom['btn-move-heal'].disabled = b.healsLeft <= 0 || b.playerHp >= b.playerMaxHp;
  }

  function showBattlePanel(panelName) {
    dom['combat-actions'].hidden = panelName !== 'actions';
    dom['mg-timing'].hidden = panelName !== 'timing';
    dom['mg-nodes'].hidden = panelName !== 'nodes';
    dom['mg-trivia'].hidden = panelName !== 'trivia';
  }

  function startBattle(bossId) {
    clearBattleTimers();
    var cfg = BOSS_CATALOG[bossId];
    if (!cfg) return;

    var maxPlayerHp = state.shieldOverclocked ? 125 : 100;
    var healCharges = state.shieldOverclocked ? 3 : 2;

    battle = {
      bossId: bossId,
      cfg: cfg,
      bossHp: cfg.maxHp,
      bossMaxHp: cfg.maxHp,
      playerHp: maxPlayerHp,
      playerMaxHp: maxPlayerHp,
      healsLeft: healCharges,
      charge: 0,
      phaseIdx: 0,
      bossStunned: false,
      turn: 'player',
      turnCount: 0,
      busy: false,
      activeMg: null // null | 'timing' | 'nodes' | 'trivia'
    };

    dom['mister-e-victory-modal'].hidden = true;
    dom['phase-banner'].hidden = true;
    dom['combat-log'].innerHTML = '';
    dom['boss-avatar-wrap'].innerHTML = getBossAvatarSvg(bossId);

    switchAct('battle');
    setDialogue(cfg.name, cfg.introLine);
    addCombatLog('Rozpoczęto starcie: ' + cfg.name + ' (' + cfg.maxHp + ' HP).', 'c-sys');
    updateBattleHud();
    showBattlePanel('actions');
  }

  function damageBoss(amount, label, dmgClass) {
    if (!battle) return;
    var finalDmg = amount;
    var usedOverdrive = false;
    if (battle.charge >= 100 && finalDmg > 0) {
      finalDmg += 15;
      battle.charge = 0;
      usedOverdrive = true;
    }

    battle.bossHp = Math.max(0, battle.bossHp - finalDmg);
    triggerBossAnim('boss-hit');
    if (dmgClass === 'dmg-crit' || usedOverdrive) {
      triggerArenaFx(['flash-crit', 'shake-heavy']);
    } else {
      triggerArenaFx('shake-light');
    }

    spawnFloatText(
      '-' + finalDmg + (usedOverdrive ? ' OVERDRIVE!' : (label ? ' ' + label : '')),
      dmgClass || 'dmg-hit',
      38 + Math.random() * 10,
      34
    );
    addCombatLog('Zadano ' + finalDmg + ' DMG (' + (label || 'Atak') + (usedOverdrive ? ' + Przeciążenie' : '') + ').', dmgClass === 'dmg-crit' ? 'c-crit' : 'c-good');

    // Check phase escalation
    if (battle.bossHp > 0) {
      var ratio = battle.bossHp / battle.bossMaxHp;
      var nextPhase = battle.phaseIdx;
      for (var p = battle.phaseIdx + 1; p < battle.cfg.phases.length; p++) {
        if (ratio <= battle.cfg.phases[p].threshold) {
          nextPhase = p;
        }
      }
      if (nextPhase > battle.phaseIdx) {
        battle.phaseIdx = nextPhase;
        var pObj = battle.cfg.phases[nextPhase];
        showPhaseBanner('FAZA ' + (nextPhase + 1) + ' / ' + battle.cfg.phases.length, pObj.name.toUpperCase());
        var pLine = battle.cfg.phaseLines[nextPhase - 1] || ('Eskalacja: ' + pObj.name);
        setDialogue(battle.cfg.name, pLine);
        addCombatLog('FAZA ' + (nextPhase + 1) + ': ' + pObj.name, 'c-sys');

        // Haker M. assist damage on Protocol Zero phase transitions!
        if (battle.bossId === 'protocol_zero' && battle.bossHp > 15) {
          var assist = nextPhase === 1 ? 12 : 15;
          battle.bossHp = Math.max(1, battle.bossHp - assist);
          spawnFloatText('-' + assist + ' HAKER M.', 'dmg-reflect', 52, 46);
          addCombatLog('Haker M. dorzuca impuls wsparcia: -' + assist + ' DMG!', 'c-good');
        }
      } else {
        var hl = battle.cfg.hitLines;
        setDialogue(battle.cfg.name, hl[Math.floor(Math.random() * hl.length)]);
      }
    }

    updateBattleHud();

    if (battle.bossHp <= 0) {
      handleBossDefeated();
    }
  }

  function damagePlayer(amount, reasonText) {
    if (!battle) return;
    battle.playerHp = Math.max(0, battle.playerHp - amount);
    AudioSynth.bossLaser();
    triggerBossAnim('boss-attack');
    triggerArenaFx(['flash-damage', 'shake-heavy']);
    spawnFloatText('-' + amount + ' HP', 'dmg-player', 56, 52);
    addCombatLog(reasonText + ' (-' + amount + ' HP).', 'c-bad');
    updateBattleHud();

    if (battle.playerHp <= 0) {
      handlePlayerDefeated();
    }
  }

  function handleBossDefeated() {
    clearBattleTimers();
    battle.busy = true;
    battle.activeMg = null;
    showBattlePanel('none');
    AudioSynth.victoryFanfare();

    if (battle.bossId === 'mister_e') {
      state.misterEDefeated = true;
      addCombatLog('MISTER E. ZNEUTRALIZOWANY! Zapora Sali 603 otwarta.', 'c-crit');
      setDialogue('MISTER E.', 'Niech będzie... tym razem kod działał bezbłędnie. Wracaj do swojej konsoli, ale bez telefonów na ławce!');
      scheduleBattle(function () {
        if (dom['mister-e-secret-pill']) {
          dom['mister-e-secret-pill'].hidden = !state.log042Decrypted;
        }
        dom['mister-e-victory-modal'].hidden = false;
      }, 850);
      return;
    }

    if (battle.bossId === 'agent_p') {
      state.agentPDefeated = true;
      setDialogue('AGENT P.', 'Pieczęć Sali 603 pękła... Niezapowiedziane kartkówki zostały wstrzymane. Dobrze zagrane.');
      scheduleBattle(function () { triggerEnding('wyzwoliciel_603'); }, 1050);
      return;
    }

    if (battle.bossId === 'mister_w') {
      state.misterWDefeated = true;
      setDialogue('MISTER W.', 'Rdzeń ZSA-NT 7.0 zaakceptował Twój klucz. Od dziś Ty dyktujesz zasady w ZSA OS...');
      scheduleBattle(function () { triggerEnding('architekt_zsa'); }, 1050);
      return;
    }

    if (battle.bossId === 'protocol_zero') {
      state.misterEDefeated = true;
      state.agentPDefeated = true;
      state.misterWDefeated = true;
      setDialogue('HAKER M.', 'PROTOCOL ZERO WYKONANY W 100%! Oba rdzenie przejęte — AT MANS Łomża należy do nas!');
      scheduleBattle(function () { triggerEnding('sojusznik_hakera'); }, 1100);
    }
  }

  function handlePlayerDefeated() {
    clearBattleTimers();
    battle.busy = true;
    battle.activeMg = null;
    showBattlePanel('none');
    AudioSynth.defeatDown();
    setDialogue(battle.cfg.name, 'Integralność operatora spadła do zera! Przekazuję sesję bezpośrednio do ZSA Guardian 7.0!');
    addCombatLog('UTRACONO POŁĄCZENIE — ZŁAPANY PRZEZ RDZEŃ.', 'c-bad');
    scheduleBattle(function () {
      triggerEnding('zlapany_przez_rdzen');
    }, 1150);
  }

  function beginBossTurn(skipHeavy) {
    if (!battle || battle.bossHp <= 0 || battle.playerHp <= 0) return;

    battle.turn = 'boss';
    battle.turnCount += 1;
    battle.busy = true;
    showBattlePanel('none');
    updateBattleHud();

    // Check stun
    if (battle.bossStunned) {
      battle.bossStunned = false;
      setDialogue(battle.cfg.name, battle.cfg.stunLine);
      addCombatLog(battle.cfg.name + ' jest ogłuszony i traci turę!', 'c-good');
      scheduleBattle(function () {
        if (!battle || battle.bossHp <= 0) return;
        battle.turn = 'player';
        battle.busy = false;
        updateBattleHud();
        showBattlePanel('actions');
      }, 950);
      return;
    }

    // Every 2nd boss turn -> Signature Attack (triggers 8s INF.03 Counter-Firewall Reflect!)
    if (!skipHeavy && battle.turnCount % 2 === 0) {
      setDialogue(
        battle.cfg.name,
        'PRZYGOTUJ SIĘ! Uruchamiam atak specjalny: „' + battle.cfg.signatureName + '”!'
      );
      addCombatLog('ALARM: ' + battle.cfg.name + ' ładuje atak: ' + battle.cfg.signatureName + '!', 'c-bad');
      AudioSynth.phaseTransition();

      scheduleBattle(function () {
        if (!battle || battle.bossHp <= 0 || battle.playerHp <= 0) return;
        startTriviaMiniGame('reflect');
      }, 950);
      return;
    }

    // Standard Boss Attack
    scheduleBattle(function () {
      if (!battle || battle.bossHp <= 0 || battle.playerHp <= 0) return;
      var phaseBonus = battle.phaseIdx * 2;
      var dmg = battle.cfg.baseDamage + phaseBonus + Math.floor(Math.random() * 4);
      var al = battle.cfg.attackLines;
      setDialogue(battle.cfg.name, al[Math.floor(Math.random() * al.length)]);
      damagePlayer(dmg, battle.cfg.name + ' kontratakuje');

      if (battle && battle.playerHp > 0) {
        scheduleBattle(function () {
          if (!battle || battle.playerHp <= 0) return;
          battle.turn = 'player';
          battle.busy = false;
          updateBattleHud();
          showBattlePanel('actions');
        }, 780);
      }
    }, 700);
  }

  /* ------------------------------------------------------------------------
     MINI-GAME 1: TIMING EXPLOIT BAR (ATAK EXPLOITEM)
     ------------------------------------------------------------------------ */
  var mgTiming = {
    pos: 0.05,
    dir: 1,
    speed: 1.25,
    resolved: false
  };

  function startTimingMiniGame() {
    if (!battle || battle.busy || battle.turn !== 'player') return;
    battle.busy = true;
    battle.activeMg = 'timing';

    var phaseCfg = battle.cfg.phases[battle.phaseIdx];
    mgTiming.pos = Math.random() < 0.5 ? 0.04 : 0.96;
    mgTiming.dir = mgTiming.pos < 0.5 ? 1 : -1;
    mgTiming.speed = phaseCfg.speed;
    mgTiming.resolved = false;

    dom['mg-timing-bonus'].textContent = battle.charge >= 100
      ? 'OVERDRIVE AKTYWNY (+15 DMG)! Złoto: 50 | Zieleń: 35'
      : 'Złoto: 35 DMG KRYTYK | Zieleń: 20 DMG | Pudło: Kontra';

    showBattlePanel('timing');
    dom['timing-cursor'].style.left = (mgTiming.pos * 100) + '%';
  }

  function resolveTimingMiniGame() {
    if (!battle || battle.activeMg !== 'timing' || mgTiming.resolved) return;
    mgTiming.resolved = true;
    battle.activeMg = null;

    // Crit zone: [0.44, 0.56], Good zone: [0.32, 0.68]
    var p = mgTiming.pos;
    if (p >= 0.44 && p <= 0.56) {
      AudioSynth.exploitHit(true);
      battle.charge = Math.min(100, battle.charge + 35);
      damageBoss(35, 'KRYTYK!', 'dmg-crit');
      if (battle && battle.bossHp > 0) {
        scheduleBattle(function () { beginBossTurn(false); }, 680);
      }
    } else if (p >= 0.32 && p <= 0.68) {
      AudioSynth.exploitHit(false);
      battle.charge = Math.min(100, battle.charge + 20);
      damageBoss(20, 'EXPLOIT', 'dmg-hit');
      if (battle && battle.bossHp > 0) {
        scheduleBattle(function () { beginBossTurn(false); }, 680);
      }
    } else {
      AudioSynth.errorBuzz();
      spawnFloatText('PUDŁO!', 'dmg-player', 44, 38);
      addCombatLog('Exploit zablokowany przez zaporę — natychmiastowa kontra!', 'c-bad');
      showBattlePanel('none');
      scheduleBattle(function () {
        if (!battle || battle.bossHp <= 0) return;
        damagePlayer(12, 'Błyskawiczna kontra zapory');
        if (battle && battle.playerHp > 0) {
          scheduleBattle(function () {
            if (!battle || battle.playerHp <= 0) return;
            battle.turn = 'player';
            battle.busy = false;
            updateBattleHud();
            showBattlePanel('actions');
          }, 700);
        }
      }, 360);
    }
  }

  /* ------------------------------------------------------------------------
     MINI-GAME 2: FIREWALL NODE DECRYPTOR (PRZEŁAMANIE SZYFRU)
     ------------------------------------------------------------------------ */
  var mgNodes = {
    timeLeft: 4.0,
    duration: 4.0,
    totalThreats: 5,
    cleared: 0,
    resolved: false
  };

  function startNodesMiniGame() {
    if (!battle || battle.busy || battle.turn !== 'player') return;
    battle.busy = true;
    battle.activeMg = 'nodes';

    var phaseCfg = battle.cfg.phases[battle.phaseIdx];
    mgNodes.duration = 4.2;
    mgNodes.timeLeft = mgNodes.duration;
    mgNodes.totalThreats = phaseCfg.nodes;
    mgNodes.cleared = 0;
    mgNodes.resolved = false;

    var grid = dom['nodes-grid'];
    grid.innerHTML = '';

    // Pick unique threat slots among 12 hex nodes
    var indices = [];
    for (var i = 0; i < 12; i++) indices.push(i);
    for (var k = indices.length - 1; k > 0; k--) {
      var r = Math.floor(Math.random() * (k + 1));
      var t = indices[k]; indices[k] = indices[r]; indices[r] = t;
    }
    var threatSet = new Set(indices.slice(0, mgNodes.totalThreats));
    var hexLabels = ['0x603', '0xA4', '0xFF', '0x42', '0x1E', '0x9C', '0x07', '0xD2', '0x3B', '0x88', '0xE1', '0x00'];

    for (var n = 0; n < 12; n++) {
      var btn = document.createElement('button');
      btn.type = 'button';
      var isThreat = threatSet.has(n);
      btn.className = 'hex-node' + (isThreat ? ' is-threat' : '');
      btn.textContent = hexLabels[n];
      btn.setAttribute('data-threat', isThreat ? '1' : '0');
      btn.addEventListener('click', onHexNodeClick);
      grid.appendChild(btn);
    }

    dom['mg-nodes-count'].textContent = '0 / ' + mgNodes.totalThreats;
    dom['mg-nodes-time'].textContent = mgNodes.timeLeft.toFixed(1) + 's';
    dom['mg-nodes-bar'].style.transform = 'scaleX(1)';
    showBattlePanel('nodes');
  }

  function onHexNodeClick(ev) {
    if (!battle || battle.activeMg !== 'nodes' || mgNodes.resolved) return;
    var btn = ev.currentTarget;
    if (btn.classList.contains('is-cleared')) return;

    if (btn.getAttribute('data-threat') === '1') {
      btn.classList.remove('is-threat');
      btn.classList.add('is-cleared');
      btn.textContent = 'OK';
      mgNodes.cleared += 1;
      AudioSynth.nodeClick(mgNodes.cleared - 1);
      dom['mg-nodes-count'].textContent = mgNodes.cleared + ' / ' + mgNodes.totalThreats;

      if (mgNodes.cleared >= mgNodes.totalThreats) {
        finishNodesMiniGame(true);
      }
    } else {
      AudioSynth.errorBuzz();
      btn.classList.remove('is-wrong');
      void btn.offsetWidth;
      btn.classList.add('is-wrong');
      mgNodes.timeLeft = Math.max(0.05, mgNodes.timeLeft - 0.45);
    }
  }

  function finishNodesMiniGame(success) {
    if (!battle || mgNodes.resolved) return;
    mgNodes.resolved = true;
    battle.activeMg = null;
    showBattlePanel('none');

    if (success) {
      AudioSynth.shieldBlock();
      battle.bossStunned = true;
      battle.charge = Math.min(100, battle.charge + 25);
      damageBoss(28, 'PRZEŁAMANIE + OGŁUSZENIE!', 'dmg-reflect');
      if (battle && battle.bossHp > 0) {
        scheduleBattle(function () { beginBossTurn(false); }, 720);
      }
    } else {
      var partial = mgNodes.cleared * 5;
      AudioSynth.errorBuzz();
      if (partial > 0) {
        damageBoss(partial, 'CZĘŚCIOWY WYŁOM', 'dmg-hit');
      } else {
        spawnFloatText('CZAS MINĄŁ', 'dmg-player', 44, 38);
        addCombatLog('Przekroczono czas deszyfracji węzłów.', 'c-bad');
      }
      if (battle && battle.bossHp > 0) {
        scheduleBattle(function () { beginBossTurn(false); }, 680);
      }
    }
  }

  /* ------------------------------------------------------------------------
     MINI-GAME 3: INF.03 / ZSA COUNTER-FIREWALL TRIVIA (ATTACK & REFLECT)
     ------------------------------------------------------------------------ */
  var mgTrivia = {
    mode: 'attack', // 'attack' | 'reflect'
    question: null,
    timeLeft: 8.0,
    duration: 8.0,
    resolved: false
  };

  function startTriviaMiniGame(mode) {
    if (!battle) return;
    if (mode === 'attack' && (battle.busy || battle.turn !== 'player')) return;

    battle.busy = true;
    battle.activeMg = 'trivia';

    var q = nextTriviaQuestion();
    mgTrivia.mode = mode;
    mgTrivia.question = q;
    mgTrivia.duration = 8.0;
    mgTrivia.timeLeft = 8.0;
    mgTrivia.resolved = false;

    if (mode === 'reflect') {
      dom['mg-trivia-badge'].textContent = 'ALARM // ODBICIE ATAKU: ' + battle.cfg.signatureName.toUpperCase();
      dom['mg-trivia-mode'].textContent = 'ODBICIE: -35 DMG';
    } else {
      dom['mg-trivia-badge'].textContent = 'KONTRATAK WIEDZĄ // INF.03 & ZSA';
      dom['mg-trivia-mode'].textContent = '30 DMG + 10 HP';
    }

    dom['mg-trivia-question'].textContent = q.q;
    dom['mg-trivia-time'].textContent = '8.0s';
    dom['mg-trivia-bar'].style.transform = 'scaleX(1)';

    var optsWrap = dom['trivia-options'];
    optsWrap.innerHTML = '';
    var letters = ['A', 'B', 'C', 'D'];
    for (var i = 0; i < q.opts.length; i++) {
      var btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'trivia-opt';
      btn.setAttribute('data-idx', String(i));
      btn.innerHTML = '<span class="trivia-opt-key">' + letters[i] + '</span><span>' + escapeHtml(q.opts[i]) + '</span>';
      btn.addEventListener('click', onTriviaOptionClick);
      optsWrap.appendChild(btn);
    }

    showBattlePanel('trivia');
  }

  function onTriviaOptionClick(ev) {
    var idx = parseInt(ev.currentTarget.getAttribute('data-idx'), 10);
    resolveTriviaMiniGame(idx);
  }

  function resolveTriviaMiniGame(chosenIdx) {
    if (!battle || battle.activeMg !== 'trivia' || mgTrivia.resolved) return;
    mgTrivia.resolved = true;
    battle.activeMg = null;

    var correctIdx = mgTrivia.question.a;
    var isCorrect = chosenIdx === correctIdx;

    // Highlight buttons briefly
    var btns = dom['trivia-options'].querySelectorAll('.trivia-opt');
    for (var i = 0; i < btns.length; i++) {
      btns[i].disabled = true;
      if (i === correctIdx) btns[i].classList.add('is-correct');
      else if (i === chosenIdx) btns[i].classList.add('is-wrong');
    }

    scheduleBattle(function () {
      if (!battle) return;
      showBattlePanel('none');

      if (mgTrivia.mode === 'reflect') {
        if (isCorrect) {
          AudioSynth.shieldBlock();
          battle.charge = Math.min(100, battle.charge + 30);
          spawnFloatText('ODBICIE 100%!', 'dmg-reflect', 55, 48);
          addCombatLog('Perfekcyjna odpowiedź INF.03 — atak specjalny ODBITY w bossa!', 'c-crit');
          damageBoss(35, 'ODBICIE WIEDZĄ!', 'dmg-reflect');
        } else {
          AudioSynth.errorBuzz();
          var sigDmg = battle.cfg.sigDamage + battle.phaseIdx * 2;
          damagePlayer(sigDmg, 'Nieudane odbicie ataku „' + battle.cfg.signatureName + '”');
        }

        if (battle && battle.bossHp > 0 && battle.playerHp > 0) {
          scheduleBattle(function () {
            if (!battle || battle.playerHp <= 0 || battle.bossHp <= 0) return;
            battle.turn = 'player';
            battle.busy = false;
            updateBattleHud();
            showBattlePanel('actions');
          }, 760);
        }
        return;
      }

      // Offensive Knowledge Strike
      if (isCorrect) {
        AudioSynth.exploitHit(true);
        battle.charge = Math.min(100, battle.charge + 25);
        var healAmt = Math.min(10, battle.playerMaxHp - battle.playerHp);
        if (healAmt > 0) {
          battle.playerHp += healAmt;
          spawnFloatText('+' + healAmt + ' HP', 'dmg-heal', 62, 54);
        }
        damageBoss(30, 'WIEDZA INF.03!', 'dmg-crit');
        if (battle && battle.bossHp > 0) {
          scheduleBattle(function () { beginBossTurn(false); }, 700);
        }
      } else {
        AudioSynth.errorBuzz();
        spawnFloatText('BŁĘDNA ODPOWIEDŹ', 'dmg-player', 44, 38);
        addCombatLog('Błędna odpowiedź — kontratak wiedzą nie przebił zapory.', 'c-bad');
        scheduleBattle(function () { beginBossTurn(false); }, 560);
      }
    }, 440);
  }

  /* ------------------------------------------------------------------------
     MOVE 4: EMERGENCY PATCH (LECZENIE / KAWA)
     ------------------------------------------------------------------------ */
  function useEmergencyHeal() {
    if (!battle || battle.busy || battle.turn !== 'player') return;
    if (battle.healsLeft <= 0 || battle.playerHp >= battle.playerMaxHp) {
      AudioSynth.errorBuzz();
      return;
    }

    battle.busy = true;
    battle.healsLeft -= 1;
    var restored = Math.min(25, battle.playerMaxHp - battle.playerHp);
    battle.playerHp += restored;
    AudioSynth.healPulse();
    spawnFloatText('+' + restored + ' HP KAWA', 'dmg-heal', 58, 48);
    addCombatLog('Wstrzyknięto kawę z bufetu AT MANS: +' + restored + ' HP.', 'c-good');
    updateBattleHud();
    showBattlePanel('none');

    scheduleBattle(function () {
      beginBossTurn(true); // After heal, boss uses normal turn rather than instant ult
    }, 640);
  }

  /* ========================================================================
     9. ACT IV — 4 UNLOCKABLE ENDINGS & BRIDGE OUTCOME DISPATCH
     ======================================================================== */
  function getEndingCrestSvg(endingId) {
    if (endingId === 'wyzwoliciel_603') {
      return '<svg viewBox="0 0 88 88"><polygon points="44,4 82,24 82,64 44,84 6,64 6,24" fill="#160B26" stroke="#C084FC" stroke-width="2.4"/><polygon points="44,18 68,62 20,62" fill="none" stroke="#EF4444" stroke-width="2.2" stroke-dasharray="5 3"/><line x1="20" y1="68" x2="68" y2="20" stroke="#34D399" stroke-width="3"/><text x="44" y="54" text-anchor="middle" fill="#F3E8FF" font-family="Consolas,monospace" font-size="11" font-weight="800">603</text></svg>';
    }
    if (endingId === 'architekt_zsa') {
      return '<svg viewBox="0 0 88 88"><polygon points="44,4 82,24 82,64 44,84 6,64 6,24" fill="#1B1308" stroke="#FACC15" stroke-width="2.4"/><polygon points="22,58 28,30 44,44 60,30 66,58" fill="#F97316" stroke="#FEF08A" stroke-width="1.8"/><rect x="22" y="62" width="44" height="6" rx="2" fill="#FACC15"/></svg>';
    }
    if (endingId === 'sojusznik_hakera') {
      return '<svg viewBox="0 0 88 88"><polygon points="44,4 82,24 82,64 44,84 6,64 6,24" fill="#051B16" stroke="#34D399" stroke-width="2.6"/><circle cx="44" cy="44" r="22" fill="none" stroke="#22D3EE" stroke-width="2" stroke-dasharray="6 4"/><polygon points="44,24 62,44 44,64 26,44" fill="#10B981" fill-opacity="0.25" stroke="#FACC15" stroke-width="2"/><text x="44" y="48" text-anchor="middle" fill="#FFFFFF" font-family="Consolas,monospace" font-size="11" font-weight="900">ZERO</text></svg>';
    }
    return '<svg viewBox="0 0 88 88"><polygon points="44,4 82,24 82,64 44,84 6,64 6,24" fill="#1B0A0C" stroke="#EF4444" stroke-width="2.4"/><rect x="26" y="38" width="36" height="28" rx="4" fill="#2A0D10" stroke="#F87171" stroke-width="2"/><path d="M34 38 V28 A10 10 0 0 1 54 28 V38" fill="none" stroke="#F59E0B" stroke-width="2.5"/><circle cx="44" cy="52" r="4" fill="#F59E0B"/></svg>';
  }

  function buildEndingDetails(endingId) {
    var op = displayOperatorName();
    var meta = ALL_ENDING_META[0];
    for (var i = 0; i < ALL_ENDING_META.length; i++) {
      if (ALL_ENDING_META[i].id === endingId) {
        meta = ALL_ENDING_META[i];
        break;
      }
    }

    var story = '';
    var newsHeadline = '';

    if (endingId === 'wyzwoliciel_603') {
      story = 'Pieczęć Kultu Sali 603 rozpadła się na tysiąc świetlistych pakietów SQL. Agent P. z uznaniem poprawił kapelusz i po raz pierwszy w historii AT MANS w Łomży ogłosił tydzień bez niezapowiedzianych kartkówek. ' + op + ' wraca na korytarz VI piętra jako legenda pracowni 606 — a w nagrodę na konto trafiają ZSA Coiny, punkty oraz 60-minutowa Przepustka.';
      newsHeadline = 'PILNE: Pieczęć Kultu Sali 603 przełamana! ' + op + ' zdemontował niezapowiedziane kartkówki Agenta P.!';
    } else if (endingId === 'architekt_zsa') {
      story = 'Rdzeń ZSA-NT 7.0 w Serwerowni MANS przyjął Twoje uprawnienia roota. Mister W. ustąpił ze stanowiska, wyłączył generator 99 reklam na minutę i przekazał klucze do ekosystemu. ' + op + ' zostaje Nowym Architektem ZSA OS 9.1.2, odblokowując elitarny motyw Matrix dla całego systemu!';
      newsHeadline = 'PILNE: Przewrót w serwerowni AT MANS! ' + op + ' przejął Rdzeń ZSA-NT 7.0 od Mister W. i odblokował motyw Matrix!';
    } else if (endingId === 'sojusznik_hakera') {
      story = 'Dzięki rozszyfrowaniu tajnego Logu #042 oraz wspólnej egzekucji PROTOCOL ZERO, ' + op + ' i Haker M. zneutralizowali JEDNOCZEŚNIE Kult Sali 603 oraz Rdzeń Architekta. Wszystkie reklamy ucichły, niezapowiedziane kartkówki wyparowały z dziennika, a na ekranach szkoły pojawił się zielony kod wolności. Najwyższa ranga w historii ZSA OS 9.1.2 zdobyta!';
      newsHeadline = 'PILNE: PROTOCOL ZERO WYKONANY! Haker M. i ' + op + ' przejęli jednocześnie Salę 603 i Rdzeń ZSA-NT 7.0!';
    } else {
      story = 'Twoja integralność spadła do zera, a ZSA Guardian 7.0 natychmiast zatrzasnął połączenie root! Mister E. osobiście wyłączył przedłużacz w Sali 603 i wpisał Ci honorową wzmiankę za odwagę w walce z systemem. Dostajesz +15 ZSA Coinów pocieszenia na kawę w bufecie — wróć do konsoli i spróbuj innej taktyki!';
      newsHeadline = 'PILNE: ZSA Guardian 7.0 przechwycił tajny tunel! ' + op + ' skierowany na dodatkową powtórkę z SQL w s. 603.';
    }

    return {
      meta: meta,
      story: story,
      newsHeadline: newsHeadline
    };
  }

  function triggerEnding(endingId) {
    clearBattleTimers();
    battle = null;
    state.unlockedEndings.add(endingId);

    var details = buildEndingDetails(endingId);
    var m = details.meta;

    // Dispatch exact secret_event_outcome contract to C# SecretEventWindow
    var outcomePayload = {
      endingId: m.id,
      endingTitle: m.title,
      ernestDefeated: Boolean(state.misterEDefeated),
      agentPDefeated: Boolean(endingId === 'wyzwoliciel_603' || endingId === 'sojusznik_hakera' || state.agentPDefeated),
      wolodymyrDefeated: Boolean(endingId === 'architekt_zsa' || endingId === 'sojusznik_hakera' || state.misterWDefeated),
      coinsReward: m.coinsReward,
      pointsReward: m.pointsReward,
      passMinutes: m.passMinutes,
      unlockMatrixTheme: Boolean(m.unlockMatrixTheme),
      newsHeadline: details.newsHeadline
    };
    Bridge.send('secret_event_outcome', outcomePayload);

    // Render Act IV Epilogue Card
    dom['epilogue-card'].setAttribute('data-ending', m.id);
    dom['epilogue-crest'].innerHTML = getEndingCrestSvg(m.id);
    dom['epilogue-type-badge'].textContent = m.badge;
    dom['epilogue-counter-badge'].textContent = 'Zakończenia: ' + state.unlockedEndings.size + '/4';
    dom['epilogue-title'].textContent = m.title;
    dom['epilogue-subtitle'].textContent = m.subtitle;
    dom['epilogue-story'].textContent = details.story;
    dom['epilogue-news-text'].textContent = details.newsHeadline;

    // Rewards Chips
    var rewWrap = dom['epilogue-rewards'];
    rewWrap.innerHTML = '';
    var chips = [];
    if (m.coinsReward > 0) chips.push({ text: '+' + m.coinsReward + ' ZSA COINS', cls: 'r-gold' });
    if (m.pointsReward > 0) chips.push({ text: '+' + m.pointsReward + ' PKT DZIENNIKA', cls: '' });
    if (m.passMinutes > 0) chips.push({ text: m.passMinutes + ' MIN PRZEPUSTKI', cls: 'r-cyan' });
    if (m.unlockMatrixTheme) chips.push({ text: 'MOTYW MATRIX: ODBLOKOWANY', cls: '' });
    for (var i = 0; i < chips.length; i++) {
      var chip = document.createElement('span');
      chip.className = 'reward-chip ' + chips[i].cls;
      chip.textContent = chips[i].text;
      rewWrap.appendChild(chip);
    }

    // 4 Ending Slots Matrix
    var slotsWrap = dom['epilogue-slots'];
    slotsWrap.innerHTML = '';
    for (var s = 0; s < ALL_ENDING_META.length; s++) {
      var item = ALL_ENDING_META[s];
      var unlocked = state.unlockedEndings.has(item.id);
      var slot = document.createElement('div');
      slot.className = 'ending-slot' + (unlocked ? ' is-unlocked' : '') + (item.id === m.id ? ' is-current' : '');
      slot.innerHTML =
        '<div class="slot-code">' + item.code + (unlocked ? ' // ODBLOKOWANE' : ' // ZABLOKOWANE') + '</div>' +
        '<div class="slot-name">' + (unlocked ? escapeHtml(item.shortName) : '[ ??? ]') + '</div>';
      slotsWrap.appendChild(slot);
    }

    switchAct('epilogue');
  }

  function closeEventToDesktop() {
    clearBattleTimers();
    if (typewriterTimer) {
      clearInterval(typewriterTimer);
      typewriterTimer = null;
    }
    AudioSynth.commandExec();
    Bridge.send('secret_event_close', {});
    try { window.close(); } catch (e) {}
  }

  /* ========================================================================
     10. EMERGENCY ESCAPE x3 WITHIN 2 SECONDS
     ======================================================================== */
  var escTimestamps = [];
  var escToastHideTimer = null;

  function handleEscapePress() {
    if (state.emergencyTriggered) return;
    var now = performance.now();
    escTimestamps = escTimestamps.filter(function (ts) {
      return now - ts <= 2000;
    });
    escTimestamps.push(now);

    if (escTimestamps.length >= 3) {
      state.emergencyTriggered = true;
      clearBattleTimers();
      if (typewriterTimer) {
        clearInterval(typewriterTimer);
        typewriterTimer = null;
      }
      if (dom['esc-toast']) dom['esc-toast'].hidden = true;
      if (dom['emergency-curtain']) dom['emergency-curtain'].hidden = false;
      Bridge.send('emergency_exit', {});
      try { window.close(); } catch (e) {}
      return;
    }

    var rem = 3 - escTimestamps.length;
    if (dom['esc-toast'] && dom['esc-toast-text']) {
      dom['esc-toast-text'].textContent =
        'ESC ' + escTimestamps.length + '/3 — naciśnij jeszcze ' + rem + 'x w ciągu 2s, aby aktywować wyjście awaryjne';
      dom['esc-toast'].hidden = false;
      if (escToastHideTimer) clearTimeout(escToastHideTimer);
      escToastHideTimer = setTimeout(function () {
        if (dom['esc-toast']) dom['esc-toast'].hidden = true;
      }, 2100);
    }
  }

  /* ========================================================================
     11. UNIFIED DELTA-TIME ANIMATION LOOP (60Hz-165Hz SAFE)
     ======================================================================== */
  var lastFrameTs = 0;

  function mainLoop(now) {
    if (!lastFrameTs) lastFrameTs = now;
    var dt = Math.min((now - lastFrameTs) / 1000, 0.05);
    lastFrameTs = now;

    if (!state.emergencyTriggered) {
      // 1. Ambient Cyber-Void Particles
      VoidField.updateAndDraw(dt);

      // 2. Act I Intro Glitch / Cracks / 3D Shatter Physics
      if (state.act === 'intro' && IntroEngine.isActive()) {
        IntroEngine.updateAndDraw(dt);
      }

      // 3. Act II Shield Overclock Pulse Bar
      if (state.act === 'console' && overclockActive) {
        overclockPos += overclockDir * 1.15 * dt;
        if (overclockPos >= 0.98) { overclockPos = 0.98; overclockDir = -1; }
        else if (overclockPos <= 0.02) { overclockPos = 0.02; overclockDir = 1; }
        if (dom['overclock-cursor']) {
          dom['overclock-cursor'].style.left = (overclockPos * 100).toFixed(2) + '%';
        }
      }

      // 4. Act III Active Mini-Game Timers & Cursors
      if (state.act === 'battle' && battle) {
        if (battle.activeMg === 'timing' && !mgTiming.resolved) {
          mgTiming.pos += mgTiming.dir * mgTiming.speed * dt;
          if (mgTiming.pos >= 0.98) { mgTiming.pos = 0.98; mgTiming.dir = -1; }
          else if (mgTiming.pos <= 0.02) { mgTiming.pos = 0.02; mgTiming.dir = 1; }
          if (dom['timing-cursor']) {
            dom['timing-cursor'].style.left = (mgTiming.pos * 100).toFixed(2) + '%';
          }
        } else if (battle.activeMg === 'nodes' && !mgNodes.resolved) {
          mgNodes.timeLeft = Math.max(0, mgNodes.timeLeft - dt);
          if (dom['mg-nodes-time']) dom['mg-nodes-time'].textContent = mgNodes.timeLeft.toFixed(1) + 's';
          if (dom['mg-nodes-bar']) {
            dom['mg-nodes-bar'].style.transform = 'scaleX(' + clamp(mgNodes.timeLeft / mgNodes.duration, 0, 1).toFixed(4) + ')';
          }
          if (mgNodes.timeLeft <= 0) {
            finishNodesMiniGame(false);
          }
        } else if (battle.activeMg === 'trivia' && !mgTrivia.resolved) {
          mgTrivia.timeLeft = Math.max(0, mgTrivia.timeLeft - dt);
          if (dom['mg-trivia-time']) dom['mg-trivia-time'].textContent = mgTrivia.timeLeft.toFixed(1) + 's';
          if (dom['mg-trivia-bar']) {
            dom['mg-trivia-bar'].style.transform = 'scaleX(' + clamp(mgTrivia.timeLeft / mgTrivia.duration, 0, 1).toFixed(4) + ')';
          }
          if (mgTrivia.timeLeft <= 0) {
            resolveTriviaMiniGame(-1);
          }
        }
      }
    }

    requestAnimationFrame(mainLoop);
  }

  /* ========================================================================
     12. EVENT BINDINGS & BRIDGE INITIALIZATION
     ======================================================================== */
  function bindEvents() {
    // Unlock Web Audio on first gesture
    window.addEventListener('pointerdown', function () { AudioSynth.unlock(); }, { passive: true });
    window.addEventListener('keydown', function () { AudioSynth.unlock(); });

    window.addEventListener('resize', function () {
      VoidField.resize();
      IntroEngine.resize();
    });

    // Global Keyboard Controls
    window.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' || e.key === 'Esc') {
        e.preventDefault();
        handleEscapePress();
        return;
      }

      var targetTag = (e.target && e.target.tagName) ? e.target.tagName.toUpperCase() : '';
      var inInput = targetTag === 'INPUT' || targetTag === 'TEXTAREA';

      if (state.act === 'console' && overclockActive) {
        if (e.code === 'Space' || e.key === ' ') {
          e.preventDefault();
          finishShieldOverclock();
          return;
        }
      }

      if (inInput) return;

      if (state.act === 'battle' && battle) {
        if (battle.activeMg === 'timing' && (e.code === 'Space' || e.key === ' ' || e.key === 'Enter')) {
          e.preventDefault();
          resolveTimingMiniGame();
          return;
        }
        if (battle.activeMg === 'trivia' && !mgTrivia.resolved) {
          var mapIdx = { '1': 0, '2': 1, '3': 2, '4': 3, 'a': 0, 'b': 1, 'c': 2, 'd': 3 };
          var kLower = String(e.key || '').toLowerCase();
          if (mapIdx[kLower] !== undefined) {
            e.preventDefault();
            resolveTriviaMiniGame(mapIdx[kLower]);
            return;
          }
        }
        if (!battle.busy && battle.turn === 'player' && !battle.activeMg) {
          if (e.key === '1') { e.preventDefault(); startTimingMiniGame(); }
          else if (e.key === '2') { e.preventDefault(); startNodesMiniGame(); }
          else if (e.key === '3') { e.preventDefault(); startTriviaMiniGame('attack'); }
          else if (e.key === '4') { e.preventDefault(); useEmergencyHeal(); }
        }
      }
    });

    // Intro skip button
    dom['btn-skip-intro'].addEventListener('click', function () {
      IntroEngine.skipToConsole();
    });

    // Topbar actions
    dom['btn-sound-toggle'].addEventListener('click', function () {
      state.soundEnabled = !state.soundEnabled;
      if (state.soundEnabled) AudioSynth.commandExec();
      updateHudChips();
    });

    dom['btn-replay-intro'].addEventListener('click', function () {
      clearBattleTimers();
      battle = null;
      IntroEngine.start();
    });

    // Terminal input (submit, Tab autocomplete, Up/Down history)
    dom['terminal-form'].addEventListener('submit', function (e) {
      e.preventDefault();
      var val = dom['terminal-input'].value;
      dom['terminal-input'].value = '';
      executeCommand(val);
    });

    dom['terminal-input'].addEventListener('keydown', function (e) {
      if (e.key === 'Tab') {
        e.preventDefault();
        var cur = dom['terminal-input'].value.trim().toLowerCase();
        if (!cur) {
          dom['terminal-input'].value = 'scan --mans';
          return;
        }
        for (var i = 0; i < KNOWN_COMMANDS.length; i++) {
          if (KNOWN_COMMANDS[i].indexOf(cur) === 0) {
            dom['terminal-input'].value = KNOWN_COMMANDS[i];
            AudioSynth.keystroke();
            return;
          }
        }
      } else if (e.key === 'ArrowUp') {
        if (state.cmdHistory.length > 0) {
          e.preventDefault();
          state.cmdHistoryIdx = Math.min(state.cmdHistory.length - 1, state.cmdHistoryIdx + 1);
          dom['terminal-input'].value = state.cmdHistory[state.cmdHistoryIdx];
        }
      } else if (e.key === 'ArrowDown') {
        if (state.cmdHistoryIdx > 0) {
          e.preventDefault();
          state.cmdHistoryIdx -= 1;
          dom['terminal-input'].value = state.cmdHistory[state.cmdHistoryIdx];
        } else {
          state.cmdHistoryIdx = -1;
          dom['terminal-input'].value = '';
        }
      }
    });

    // Clickable Command Action Cards
    var cardEls = document.querySelectorAll('.cmd-card[data-cmd]');
    for (var c = 0; c < cardEls.length; c++) {
      cardEls[c].addEventListener('click', function (ev) {
        var cmdStr = ev.currentTarget.getAttribute('data-cmd');
        if (cmdStr) executeCommand(cmdStr);
      });
    }

    // Overclock lock button
    dom['btn-overclock-lock'].addEventListener('click', finishShieldOverclock);

    // Battle Action Buttons
    dom['btn-move-exploit'].addEventListener('click', startTimingMiniGame);
    dom['btn-move-decrypt'].addEventListener('click', startNodesMiniGame);
    dom['btn-move-trivia'].addEventListener('click', function () { startTriviaMiniGame('attack'); });
    dom['btn-move-heal'].addEventListener('click', useEmergencyHeal);

    // Timing Mini-Game Clicks
    dom['btn-timing-strike'].addEventListener('click', resolveTimingMiniGame);
    dom['timing-rail'].addEventListener('click', resolveTimingMiniGame);

    // Mini-Boss Victory Modal -> Console
    dom['btn-back-to-console'].addEventListener('click', function () {
      dom['mister-e-victory-modal'].hidden = true;
      battle = null;
      AudioSynth.commandExec();
      switchAct('console');
      appendTermBox([
        { text: '[SUKCES] Zapora Sali 603 zneutralizowana! Mister E. pokonany.', cls: 't-ok' },
        { text: '  Wybierz cel finałowy: raid --agent-p  |  raid --mister-w' + (state.log042Decrypted ? '  |  execute --protocol-zero' : ''), cls: 't-secret' }
      ]);
      hackerSay(
        state.log042Decrypted
          ? 'Mister E. pokonany, a Ty masz klucz PROTOCOL_ZERO! Możesz uderzyć w Agenta P., Mister W. albo odpalić sekretny execute --protocol-zero!'
          : 'Zapora Sali 603 padła! Wybierz finałowy cel po prawej: raid --agent-p albo raid --mister-w. (Psst... sprawdziłeś już decrypt --log042?)'
      );
      updateConsoleDeck();
    });

    // Act IV Epilogue Buttons
    dom['btn-play-another'].addEventListener('click', function () {
      AudioSynth.commandExec();
      switchAct('console');
      appendTermLine('[SYSTEM] Powrót do konsoli roota — odblokowane zakończenia: ' + state.unlockedEndings.size + '/4.', 't-ok');
      hackerSay('Gotowy na kolejną ścieżkę? Wybierz inne polecenie w konsoli, aby zebrać wszystkie 4 zakończenia!');
      updateConsoleDeck();
    });

    dom['btn-close-event'].addEventListener('click', closeEventToDesktop);
  }

  function applyInitPayload(payload) {
    if (!payload || typeof payload !== 'object') return;
    if (typeof payload.userName === 'string' && payload.userName.trim()) {
      state.userName = payload.userName.trim();
    }
    if (typeof payload.className === 'string') {
      state.className = payload.className.trim();
    }
    if (typeof payload.screenWidth === 'number' && payload.screenWidth > 0) {
      state.screenWidth = payload.screenWidth;
    }
    if (typeof payload.screenHeight === 'number' && payload.screenHeight > 0) {
      state.screenHeight = payload.screenHeight;
    }
    if (typeof payload.soundEnabled === 'boolean') {
      state.soundEnabled = payload.soundEnabled;
    }
    if (Array.isArray(payload.unlockedEndings)) {
      for (var i = 0; i < payload.unlockedEndings.length; i++) {
        if (typeof payload.unlockedEndings[i] === 'string' && payload.unlockedEndings[i]) {
          state.unlockedEndings.add(payload.unlockedEndings[i]);
        }
      }
    }
    if (typeof payload.screenshotDataUrl === 'string' && payload.screenshotDataUrl.length > 32) {
      state.screenshotDataUrl = payload.screenshotDataUrl;
      IntroEngine.applyScreenshotDataUrl(payload.screenshotDataUrl);
    }

    updateHudChips();

    if (!state.introStarted) {
      IntroEngine.start();
    }
  }

  function bootstrap() {
    cacheDom();
    if (window.ZsaIcons && typeof window.ZsaIcons.hydrate === 'function') {
      window.ZsaIcons.hydrate(document);
    }
    VoidField.init();
    IntroEngine.init();
    bindEvents();
    updateHudChips();

    // Listen to bridge init & state updates
    Bridge.on('event_init', function (payload) {
      applyInitPayload(payload);
    });

    Bridge.on('state_update', function (payload) {
      if (!payload || typeof payload !== 'object') return;
      if (typeof payload.soundEnabled === 'boolean') {
        state.soundEnabled = payload.soundEnabled;
      }
      if (typeof payload.userName === 'string' && payload.userName.trim() && state.userName === 'Uczeń') {
        state.userName = payload.userName.trim();
      }
      if (typeof payload.className === 'string' && payload.className.trim() && !state.className) {
        state.className = payload.className.trim();
      }
      if (Array.isArray(payload.unlockedSecretEndings)) {
        for (var i = 0; i < payload.unlockedSecretEndings.length; i++) {
          state.unlockedEndings.add(payload.unlockedSecretEndings[i]);
        }
      }
      updateHudChips();
    });

    // Notify host shell that the secret event frontend is mounted
    Bridge.send('event_ready', {});

    // Start unified delta-time RAF loop
    requestAnimationFrame(mainLoop);

    // Grace wait (260ms) for C# event_init screenshot before starting Act I with fallback desktop
    setTimeout(function () {
      if (!state.introStarted) {
        IntroEngine.start();
      }
    }, 260);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', bootstrap);
  } else {
    bootstrap();
  }
})();
