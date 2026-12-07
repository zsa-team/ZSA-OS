/**
 * ZSA OS 9.4.3 — ZSA SpeedThrottle™ Loading Paywall (throttle.js)
 * Receives throttle_init { resourceName, resourceType, durationMs, wastedSecondsTotal }.
 * Teasingly stalling curve (0 -> 42 -> 89 -> 98 -> 99 -> 99.4 -> 100%),
 * live wasted-time counter, gold Premium CTA (throttle_open_premium),
 * and auto-sends throttle_proceed at 100%.
 */
(function () {
  'use strict';

  const QUEUE_LINES = [
    'Pozycja w kolejce Free: #318...',
    'Ograniczanie SSD do prędkości dyskietki 1.44 MB...',
    'Przepuszczanie zasobu przez szkolny modem 56 kbps...',
    'Sprawdzanie czy użytkownik ma kod ZSA2026...',
    'Buforowanie 99%... Prawie gotowe (VIP nie czeka wcale)...',
    'Buforowanie 99.4%... Końcowe dławienie pakietów Free...'
  ];

  const state = {
    resourceName: 'Zasób Systemowy ZSA',
    resourceType: 'APLIKACJA',
    durationMs: 8500,
    wastedSecondsBase: 0,
    startedAt: 0,
    completed: false
  };

  const dom = {
    resourceTypePill: document.getElementById('resource-type-pill'),
    resourceName: document.getElementById('resource-name'),
    queueStatus: document.getElementById('queue-status'),
    progressPct: document.getElementById('progress-pct'),
    progressFill: document.getElementById('progress-fill'),
    etaLabel: document.getElementById('eta-label'),
    wastedVal: document.getElementById('wasted-seconds-val'),
    speedTag: document.getElementById('speed-tag'),
    btnPremium: document.getElementById('btn-instant-premium')
  };

  let tickTimer = null;

  function formatDuration(totalSec) {
    const s = Math.max(0, Math.floor(totalSec));
    if (s < 60) return `${s}s`;
    const mins = Math.floor(s / 60);
    const rem = s % 60;
    return `${mins}m ${rem}s`;
  }

  /**
   * Non-linear stalling curve:
   * 0.00..0.18 -> 0%..42%
   * 0.18..0.48 -> 42%..89%
   * 0.48..0.68 -> 89%..98%
   * 0.68..0.84 -> 98%..99.0%
   * 0.84..0.97 -> 99.0%..99.4%..99.8%
   * 0.97..1.00 -> 99.8%..100.0%
   */
  function computeTeasingPercent(ratio) {
    const t = Math.max(0, Math.min(1, ratio));
    if (t < 0.18) return (t / 0.18) * 42;
    if (t < 0.48) return 42 + ((t - 0.18) / 0.30) * 47;
    if (t < 0.68) return 89 + ((t - 0.48) / 0.20) * 9;
    if (t < 0.84) return 98 + ((t - 0.68) / 0.16) * 1.0;
    if (t < 0.97) return 99.0 + ((t - 0.84) / 0.13) * 0.8;
    return 99.8 + ((t - 0.97) / 0.03) * 0.2;
  }

  function startThrottle(config) {
    if (tickTimer) {
      clearInterval(tickTimer);
      tickTimer = null;
    }

    if (config) {
      if (config.resourceName) state.resourceName = String(config.resourceName);
      if (config.resourceType) state.resourceType = String(config.resourceType).toUpperCase();
      if (typeof config.durationMs === 'number' && config.durationMs >= 1200) {
        state.durationMs = config.durationMs;
      }
      if (typeof config.wastedSecondsTotal === 'number' && config.wastedSecondsTotal >= 0) {
        state.wastedSecondsBase = config.wastedSecondsTotal;
      }
    }

    state.completed = false;
    state.startedAt = performance.now();

    if (dom.resourceTypePill) dom.resourceTypePill.textContent = state.resourceType;
    if (dom.resourceName) dom.resourceName.textContent = state.resourceName;

    tickTimer = setInterval(updateFrame, 80);
    updateFrame();
  }

  function updateFrame() {
    if (state.completed) return;

    const elapsedMs = performance.now() - state.startedAt;
    const ratio = Math.min(1, elapsedMs / state.durationMs);
    const pct = computeTeasingPercent(ratio);

    if (dom.progressFill) dom.progressFill.style.width = `${pct.toFixed(1)}%`;
    if (dom.progressPct) dom.progressPct.textContent = pct >= 99 && pct < 100 ? `${pct.toFixed(1)}%` : `${Math.floor(pct)}%`;

    const lineIdx = Math.min(QUEUE_LINES.length - 1, Math.floor(ratio * QUEUE_LINES.length));
    if (dom.queueStatus) {
      if (ratio >= 0.84 && ratio < 1) {
        dom.queueStatus.textContent = `Buforowanie ${pct.toFixed(1)}%... Dławienie Free aktywne...`;
      } else {
        dom.queueStatus.textContent = QUEUE_LINES[lineIdx];
      }
    }

    const remSec = Math.max(0, Math.ceil((state.durationMs - elapsedMs) / 1000));
    if (dom.etaLabel) {
      dom.etaLabel.textContent = remSec > 0
        ? `Szacowany czas oczekiwania: ${remSec}s`
        : 'Finalizowanie otwarcia zasobu...';
    }

    if (dom.wastedVal) {
      dom.wastedVal.textContent = formatDuration(state.wastedSecondsBase + elapsedMs / 1000);
    }

    if (dom.speedTag) {
      const speedKbps = pct > 98 ? '0.4 KBPS' : (pct > 85 ? '14.4 KBPS' : '56 KBPS');
      dom.speedTag.textContent = `LIMIT: ${speedKbps}`;
    }

    if (ratio >= 1) {
      completeThrottle(elapsedMs);
    }
  }

  function completeThrottle(elapsedMs) {
    if (state.completed) return;
    state.completed = true;
    if (tickTimer) {
      clearInterval(tickTimer);
      tickTimer = null;
    }

    if (dom.progressFill) dom.progressFill.style.width = '100%';
    if (dom.progressPct) dom.progressPct.textContent = '100%';
    if (dom.queueStatus) dom.queueStatus.textContent = 'Gotowe! Otwieranie zasobu...';

    if (window.ZsaBridge) {
      window.ZsaBridge.send('throttle_proceed', {
        resourceName: state.resourceName,
        resourceType: state.resourceType,
        elapsedMs: Math.round(elapsedMs || state.durationMs)
      });
    }
  }

  document.addEventListener('DOMContentLoaded', () => {
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);

    if (dom.btnPremium) {
      dom.btnPremium.addEventListener('click', () => {
        if (window.ZsaBridge) {
          window.ZsaBridge.send('throttle_open_premium', {
            resourceName: state.resourceName,
            resourceType: state.resourceType
          });
        }
      });
    }

    if (window.ZsaBridge) {
      window.ZsaBridge.on('throttle_init', (payload) => {
        startThrottle(payload);
      });
    }

    // Auto-start with sensible defaults in standalone preview
    startThrottle(null);
  });
})();
