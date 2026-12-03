/**
 * ZSA OS 9.2.0 — ZSA Empire Clicker
 * Idle clicker: mine ZSA Bytes, buy server infrastructure upgrades, and cash out ZSA Coins.
 * Zero emojis — uses crisp window.ZsaIcons.get(...) SVGs exclusively.
 */
(function () {
  'use strict';

  let container = null;
  let onRewardCallback = null;
  let onHudUpdateCallback = null;
  let tickerInterval = null;
  let isPaused = false;
  let sessionCoinsEarned = 0;

  const SAVE_KEY = 'zsa_clicker_save_v2';

  let state = {
    bytes: 0,
    totalBytesEarned: 0,
    bytesPerClick: 1,
    bytesPerSec: 0,
    upgrades: {
      kawa: 0,
      uczen: 0,
      ups: 0,
      serwerownia: 0,
      blokada_chatgpt: 0,
      superkomputer: 0
    },
    clickUpgrades: {
      srubokret: 0,
      klawiatura: 0,
      myszka: 0
    }
  };

  const UPGRADES_DEF = [
    { id: 'kawa', name: 'Ekspres do Kawy z MANS', baseCost: 25, bps: 1, icon: 'quest', desc: 'Daje kofeinę do kodowania (+1 B/s)' },
    { id: 'uczen', name: 'Uczeń INF.03 na Praktykach', baseCost: 120, bps: 6, icon: 'graduation', desc: 'Darmowa siła robocza technikum (+6 B/s)' },
    { id: 'ups', name: 'Zasilacz Awaryjny UPS', baseCost: 480, bps: 22, icon: 'sparkles', desc: 'Serwerownia nie gaśnie przy burzy (+22 B/s)' },
    { id: 'serwerownia', name: 'Serwerownia MANS w Piwnicy', baseCost: 2000, bps: 85, icon: 'monitor', desc: 'Własny rack z macierzą dyskową (+85 B/s)' },
    { id: 'blokada_chatgpt', name: 'Blokada ChatGPT v9.2.0', baseCost: 8500, bps: 350, icon: 'shield', desc: 'Zmusza uczniów do samodzielnego myślenia (+350 B/s)' },
    { id: 'superkomputer', name: 'Superkomputer Dyrektora ZSA', baseCost: 35000, bps: 1500, icon: 'crown', desc: 'Liczy średnie ocen z prędkością światła (+1500 B/s)' }
  ];

  const CLICK_DEF = [
    { id: 'srubokret', name: 'Magnetyczny Śrubokręt', baseCost: 50, power: 1, icon: 'sliders', desc: '+1 Byte na klik' },
    { id: 'klawiatura', name: 'Klawiatura Mechaniczna Blue', baseCost: 300, power: 5, icon: 'terminal', desc: '+5 Bytes na klik' },
    { id: 'myszka', name: 'Złota Mysz Ergonomiczna', baseCost: 1500, power: 25, icon: 'cpu', desc: '+25 Bytes na klik' }
  ];

  function getSvgIcon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 20);
    }
    return '';
  }

  function playSound(name) {
    if (window.ZsaBridge && typeof window.ZsaBridge.playSound === 'function') {
      window.ZsaBridge.playSound(name);
    }
  }

  function notifyHud() {
    if (typeof onHudUpdateCallback === 'function') {
      onHudUpdateCallback({
        gameId: 'clicker',
        state: isPaused ? 'paused' : 'playing',
        isRunning: !isPaused,
        isPaused: isPaused,
        score: Math.floor(state.bytes),
        highScore: Math.floor(state.totalBytesEarned),
        coinsEarned: sessionCoinsEarned
      });
    }
  }

  function loadState() {
    try {
      const saved = localStorage.getItem(SAVE_KEY);
      if (saved) {
        const parsed = JSON.parse(saved);
        state = Object.assign(state, parsed);
        state.upgrades = Object.assign({
          kawa: 0, uczen: 0, ups: 0, serwerownia: 0, blokada_chatgpt: 0, superkomputer: 0
        }, parsed.upgrades || {});
        state.clickUpgrades = Object.assign({
          srubokret: 0, klawiatura: 0, myszka: 0
        }, parsed.clickUpgrades || {});
      }
    } catch (e) {
      console.warn('Clicker load failed, using defaults', e);
    }
    recalculateRates();
  }

  function saveState() {
    try {
      localStorage.setItem(SAVE_KEY, JSON.stringify(state));
    } catch (e) { /* ignore */ }
  }

  function recalculateRates() {
    let bps = 0;
    for (const def of UPGRADES_DEF) {
      const count = state.upgrades[def.id] || 0;
      bps += count * def.bps;
    }
    state.bytesPerSec = bps;

    let bpc = 1;
    for (const def of CLICK_DEF) {
      const count = state.clickUpgrades[def.id] || 0;
      bpc += count * def.power;
    }
    state.bytesPerClick = bpc;
  }

  function getCost(baseCost, count) {
    return Math.floor(baseCost * Math.pow(1.15, count));
  }

  function render() {
    if (!container) return;

    container.innerHTML = `
      <div class="zsa-clicker-layout">
        <div class="zsa-clicker-left">
          <div class="zsa-clicker-stats">
            <div class="zsa-bytes-count tabular-nums"><span id="clk-bytes">${formatNum(state.bytes)}</span> ZSA Bytes</div>
            <div class="zsa-bps-rate tabular-nums">Wydajność: <span id="clk-bps">${formatNum(state.bytesPerSec)}</span> B/s</div>
            <div class="zsa-bpc-rate tabular-nums">Moc kliknięcia: <span id="clk-bpc">+${formatNum(state.bytesPerClick)}</span> Bytes</div>
          </div>

          <div class="zsa-core-wrapper">
            <button id="zsa-core-btn" class="zsa-core-btn" title="Kliknij, aby generować ZSA Bytes!">
              <div class="zsa-core-pulse"></div>
              <div class="zsa-core-inner">
                <span class="zsa-core-icon">${getSvgIcon('cpu', 38)}</span>
                <span class="zsa-core-text">ZSA CORE</span>
                <span class="zsa-core-sub">KLIKNIJ MNIE</span>
              </div>
            </button>
            <div id="zsa-click-particles" class="zsa-click-particles"></div>
          </div>

          <div class="zsa-cashout-box">
            <h4>Wypłata do ZSA Coins</h4>
            <p>Wymień 500 ZSA Bytes na <strong>5 ZSA Coins</strong> do wydania w Markecie.</p>
            <button id="btn-cashout-coins" class="zsa-btn zsa-btn-primary" ${state.bytes < 500 ? 'disabled' : ''}>
              ${getSvgIcon('coin', 15)} Wypłać 5 ZSA Coins (500 Bytes)
            </button>
          </div>
        </div>

        <div class="zsa-clicker-right">
          <h3 class="zsa-section-title">Infrastruktura Serwerowa (Ulepszenia B/s)</h3>
          <div class="zsa-upgrades-grid">
            ${UPGRADES_DEF.map(def => {
              const count = state.upgrades[def.id] || 0;
              const cost = getCost(def.baseCost, count);
              const canAfford = state.bytes >= cost;
              return `
                <div class="zsa-upgrade-card ${canAfford ? '' : 'disabled'}" data-upgrade="${def.id}">
                  <div class="zsa-upg-icon">${getSvgIcon(def.icon, 22)}</div>
                  <div class="zsa-upg-info">
                    <div class="zsa-upg-header">
                      <span class="zsa-upg-name">${def.name}</span>
                      <span class="zsa-upg-count tabular-nums">Lvl ${count}</span>
                    </div>
                    <div class="zsa-upg-desc">${def.desc}</div>
                    <button class="zsa-btn zsa-btn-secondary zsa-btn-sm btn-buy-upg" data-id="${def.id}" ${canAfford ? '' : 'disabled'}>
                      Kup za ${formatNum(cost)} Bytes
                    </button>
                  </div>
                </div>
              `;
            }).join('')}
          </div>

          <h3 class="zsa-section-title" style="margin-top: 18px;">Ulepszenia Kliknięcia (Moc Ręczna)</h3>
          <div class="zsa-upgrades-grid">
            ${CLICK_DEF.map(def => {
              const count = state.clickUpgrades[def.id] || 0;
              const cost = getCost(def.baseCost, count);
              const canAfford = state.bytes >= cost;
              return `
                <div class="zsa-upgrade-card ${canAfford ? '' : 'disabled'}" data-click-upg="${def.id}">
                  <div class="zsa-upg-icon">${getSvgIcon(def.icon, 22)}</div>
                  <div class="zsa-upg-info">
                    <div class="zsa-upg-header">
                      <span class="zsa-upg-name">${def.name}</span>
                      <span class="zsa-upg-count tabular-nums">Lvl ${count}</span>
                    </div>
                    <div class="zsa-upg-desc">${def.desc}</div>
                    <button class="zsa-btn zsa-btn-secondary zsa-btn-sm btn-buy-click" data-id="${def.id}" ${canAfford ? '' : 'disabled'}>
                      Kup za ${formatNum(cost)} Bytes
                    </button>
                  </div>
                </div>
              `;
            }).join('')}
          </div>
        </div>
      </div>
    `;

    bindEvents();
  }

  function formatNum(n) {
    if (n >= 1e6) return (n / 1e6).toFixed(2) + 'M';
    if (n >= 1e3) return (n / 1e3).toFixed(1) + 'k';
    return Math.floor(n).toLocaleString('pl-PL');
  }

  function bindEvents() {
    if (!container) return;
    const coreBtn = container.querySelector('#zsa-core-btn');
    if (coreBtn) {
      coreBtn.onclick = function (e) {
        handleCoreClick(e);
      };
    }

    const cashoutBtn = container.querySelector('#btn-cashout-coins');
    if (cashoutBtn) {
      cashoutBtn.onclick = function () {
        if (state.bytes >= 500) {
          state.bytes -= 500;
          sessionCoinsEarned += 5;
          playSound('coin');
          if (typeof onRewardCallback === 'function') {
            onRewardCallback('clicker', 500, 5);
          }
          saveState();
          render();
          notifyHud();
        }
      };
    }

    container.querySelectorAll('.btn-buy-upg').forEach(btn => {
      btn.onclick = function () {
        buyUpgrade(this.getAttribute('data-id'));
      };
    });

    container.querySelectorAll('.btn-buy-click').forEach(btn => {
      btn.onclick = function () {
        buyClickUpgrade(this.getAttribute('data-id'));
      };
    });
  }

  function handleCoreClick(e) {
    if (isPaused) isPaused = false;
    state.bytes += state.bytesPerClick;
    state.totalBytesEarned += state.bytesPerClick;
    playSound('coin');

    spawnFloatingText(`+${formatNum(state.bytesPerClick)}`, e.clientX, e.clientY);

    const btn = container ? container.querySelector('#zsa-core-btn') : null;
    if (btn) {
      btn.classList.add('active-press');
      setTimeout(() => btn.classList.remove('active-press'), 80);
    }

    updateHeaderNumbers();
    notifyHud();
  }

  function spawnFloatingText(text, clientX, clientY) {
    if (!container) return;
    const parent = container.querySelector('#zsa-click-particles');
    if (!parent) return;

    const el = document.createElement('div');
    el.className = 'zsa-floating-byte';
    el.textContent = text;

    const rect = parent.getBoundingClientRect();
    const x = clientX ? (clientX - rect.left) : (rect.width / 2);
    const y = clientY ? (clientY - rect.top) : (rect.height / 2);

    el.style.left = `${x}px`;
    el.style.top = `${y}px`;
    parent.appendChild(el);

    setTimeout(() => {
      if (el.parentNode) el.parentNode.removeChild(el);
    }, 800);
  }

  function buyUpgrade(id) {
    const def = UPGRADES_DEF.find(u => u.id === id);
    if (!def) return;

    const count = state.upgrades[id] || 0;
    const cost = getCost(def.baseCost, count);

    if (state.bytes >= cost) {
      state.bytes -= cost;
      state.upgrades[id] = count + 1;
      playSound('pass');
      recalculateRates();
      saveState();
      render();
      notifyHud();
    }
  }

  function buyClickUpgrade(id) {
    const def = CLICK_DEF.find(u => u.id === id);
    if (!def) return;

    const count = state.clickUpgrades[id] || 0;
    const cost = getCost(def.baseCost, count);

    if (state.bytes >= cost) {
      state.bytes -= cost;
      state.clickUpgrades[id] = count + 1;
      playSound('pass');
      recalculateRates();
      saveState();
      render();
      notifyHud();
    }
  }

  function updateHeaderNumbers() {
    if (!container) return;
    const bEl = container.querySelector('#clk-bytes');
    if (bEl) bEl.textContent = formatNum(state.bytes);

    const cashBtn = container.querySelector('#btn-cashout-coins');
    if (cashBtn) cashBtn.disabled = (state.bytes < 500);

    container.querySelectorAll('.btn-buy-upg').forEach(btn => {
      const id = btn.getAttribute('data-id');
      const def = UPGRADES_DEF.find(u => u.id === id);
      if (def) {
        const cost = getCost(def.baseCost, state.upgrades[id] || 0);
        const canAfford = state.bytes >= cost;
        btn.disabled = !canAfford;
        const card = btn.closest('.zsa-upgrade-card');
        if (card) card.classList.toggle('disabled', !canAfford);
      }
    });

    container.querySelectorAll('.btn-buy-click').forEach(btn => {
      const id = btn.getAttribute('data-id');
      const def = CLICK_DEF.find(u => u.id === id);
      if (def) {
        const cost = getCost(def.baseCost, state.clickUpgrades[id] || 0);
        const canAfford = state.bytes >= cost;
        btn.disabled = !canAfford;
        const card = btn.closest('.zsa-upgrade-card');
        if (card) card.classList.toggle('disabled', !canAfford);
      }
    });
  }

  function tick() {
    if (isPaused) return;
    if (state.bytesPerSec > 0) {
      const delta = state.bytesPerSec / 10;
      state.bytes += delta;
      state.totalBytesEarned += delta;
      updateHeaderNumbers();
      notifyHud();
    }
  }

  function unmount() {
    if (tickerInterval) {
      clearInterval(tickerInterval);
      tickerInterval = null;
    }
    saveState();
  }

  function mount(targetContainer, onReward, onHudUpdate) {
    unmount();
    container = targetContainer;
    onRewardCallback = onReward || null;
    onHudUpdateCallback = onHudUpdate || null;
    isPaused = false;
    loadState();
    render();
    notifyHud();

    tickerInterval = setInterval(tick, 100);
  }

  window.ZsaClickerGame = {
    mount: mount,
    unmount: unmount,
    init: mount,
    stop: unmount,
    togglePause: function () {
      isPaused = !isPaused;
      notifyHud();
    },
    restart: function () {
      isPaused = false;
      render();
      notifyHud();
    },
    save: saveState,
    isRunning: function () { return !isPaused; },
    isPaused: function () { return isPaused; },
    getStats: function () {
      return {
        gameId: 'clicker',
        state: isPaused ? 'paused' : 'playing',
        score: Math.floor(state.bytes),
        highScore: Math.floor(state.totalBytesEarned),
        coinsEarned: sessionCoinsEarned
      };
    }
  };
})();
