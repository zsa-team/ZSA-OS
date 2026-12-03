/**
 * ZSA OS 9.3.0 — Safe Parody ZSA Guardian Installer Intercept Screen
 */
(function () {
  'use strict';

  const dom = {
    procBadge: document.getElementById('proc-badge'),
    targetNameText: document.getElementById('target-name-text'),
    setupPct: document.getElementById('setup-pct'),
    setupBarFill: document.getElementById('setup-bar-fill'),
    setupStatus: document.getElementById('setup-status'),
    penaltyVal: document.getElementById('penalty-val'),
    strikesCountText: document.getElementById('strikes-count-text'),
    strikesBarFill: document.getElementById('strikes-bar-fill'),
    btnOpenMarket: document.getElementById('btn-open-market'),
    btnOpenQuest: document.getElementById('btn-open-quest'),
    btnDismiss: document.getElementById('btn-dismiss')
  };

  const fakeSteps = [
    { pct: 22, text: 'Przechwytywanie nieautoryzowanego instalatora z paska zadań...' },
    { pct: 48, text: 'Podmienianie ikony na oficjalny podręcznik INF.03 (MySQL + PHP)...' },
    { pct: 74, text: 'Wysyłanie depeszy do studia ZSA 24...' },
    { pct: 96, text: 'Gotowe! Zamiast gry zalecamy powtórkę z baz danych.' }
  ];

  let stepIdx = 0;
  function runParodyProgress() {
    const step = fakeSteps[stepIdx];
    if (dom.setupPct) dom.setupPct.textContent = step.pct + '%';
    if (dom.setupBarFill) dom.setupBarFill.style.width = step.pct + '%';
    if (dom.setupStatus) dom.setupStatus.textContent = step.text;
    stepIdx = (stepIdx + 1) % fakeSteps.length;
  }

  if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
  runParodyProgress();
  setInterval(runParodyProgress, 2400);

  function applyInit(payload) {
    if (!payload) return;
    const targetName = payload.targetName || payload.processName || 'SteamSetup.exe';
    const processName = payload.processName || targetName;
    const penalty = typeof payload.penaltyPoints === 'number' ? Math.abs(payload.penaltyPoints) : 40;
    const strikes = typeof payload.strikes === 'number' ? payload.strikes : 1;
    const maxStrikes = typeof payload.maxStrikes === 'number' && payload.maxStrikes > 0 ? payload.maxStrikes : 3;

    if (dom.procBadge) dom.procBadge.textContent = processName;
    if (dom.targetNameText) dom.targetNameText.textContent = targetName;
    if (dom.penaltyVal) dom.penaltyVal.textContent = `-${penalty} PKT`;
    if (dom.strikesCountText) dom.strikesCountText.textContent = `${strikes} / ${maxStrikes}`;
    if (dom.strikesBarFill) {
      const pct = Math.min(100, Math.max(8, Math.round((strikes / maxStrikes) * 100)));
      dom.strikesBarFill.style.width = pct + '%';
    }
  }

  if (dom.btnOpenMarket) {
    dom.btnOpenMarket.addEventListener('click', () => {
      if (window.ZsaBridge) window.ZsaBridge.send('open_app', { app: 'market' });
    });
  }

  if (dom.btnOpenQuest) {
    dom.btnOpenQuest.addEventListener('click', () => {
      if (window.ZsaBridge) window.ZsaBridge.send('open_app', { app: 'quest' });
    });
  }

  if (dom.btnDismiss) {
    dom.btnDismiss.addEventListener('click', () => {
      if (window.ZsaBridge) window.ZsaBridge.send('intercept_dismiss', {});
    });
  }

  if (window.ZsaBridge) {
    window.ZsaBridge.on('intercept_init', (payload) => {
      window.ZsaBridge.playSound('alarm');
      applyInit(payload);
    });
  }
})();
