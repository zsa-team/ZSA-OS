/**
 * ZSA OS 9.4.0 — 3D Round Metallic Coin-Flip Reboot Engine (coinflip.js)
 * Receives coinflip_init { doubleFlip: bool, forceOutcome: null | bool }.
 * Builds a 12-layer milled metallic rim, animates a physical parabolic 3D toss arc
 * with dynamic ground shadow & landing bounce, supports 2 consecutive flips if
 * doubleFlip === true, then sends coinflip_result { willReboot }.
 */
(function () {
  'use strict';

  const dom = {
    coinCard: document.getElementById('coin-card'),
    coinSub: document.getElementById('coin-sub'),
    flipProgressPill: document.getElementById('flip-progress-pill'),
    flipProgressText: document.getElementById('flip-progress-text'),
    coinTossRig: document.getElementById('coin-toss-rig'),
    coin3d: document.getElementById('coin-3d'),
    coinEdgeStack: document.getElementById('coin-edge-stack'),
    coinShadow: document.getElementById('coin-shadow'),
    verdictStatus: document.getElementById('verdict-status'),
    verdictDetail: document.getElementById('verdict-detail'),
    verdictStamp: document.getElementById('verdict-stamp'),
    btnDisable: document.getElementById('btn-disable-coinflip')
  };

  let currentRotY = 0;
  let running = false;
  let hasReceivedInit = false;
  let pendingTimers = [];
  let animFrameId = null;

  function clearTimers() {
    pendingTimers.forEach((id) => clearTimeout(id));
    pendingTimers = [];
    if (animFrameId !== null) {
      cancelAnimationFrame(animFrameId);
      animFrameId = null;
    }
  }

  function later(fn, ms) {
    const id = setTimeout(fn, ms);
    pendingTimers.push(id);
    return id;
  }

  function buildMilledEdgeLayers() {
    if (!dom.coinEdgeStack) return;
    dom.coinEdgeStack.innerHTML = '';
    const layerCount = 12;
    for (let i = 0; i < layerCount; i++) {
      const z = -6 + (i * (12 / (layerCount - 1)));
      const slice = document.createElement('div');
      slice.className = 'coin-edge-slice' + (i % 2 === 1 ? ' mid' : '');
      slice.style.transform = `translateZ(${z.toFixed(2)}px)`;
      dom.coinEdgeStack.appendChild(slice);
    }
  }

  function rollSingleFlip(forced) {
    if (forced === true) return true;
    if (forced === false) return false;
    return Math.random() < (1 / 3);
  }

  function easeOutCubic(t) {
    return 1 - Math.pow(1 - t, 3);
  }

  function easeOutQuart(t) {
    return 1 - Math.pow(1 - t, 4);
  }

  /**
   * Parabolic 3D coin toss with dynamic ground shadow + crisp landing bounce.
   * Total duration: ~2350ms.
   */
  function animateParabolicToss(isReboot) {
    if (animFrameId !== null) {
      cancelAnimationFrame(animFrameId);
      animFrameId = null;
    }

    const startRotY = currentRotY;
    const normalizedBase = Math.floor(startRotY / 360) * 360;
    const targetRotY = normalizedBase + 6 * 360 + (isReboot ? 180 : 0);
    currentRotY = targetRotY;

    const airDuration = 1950;
    const bounceDuration = 400;
    const totalDuration = airDuration + bounceDuration;
    const peakHeightPx = 92;
    const startTime = performance.now();

    if (window.ZsaBridge) {
      window.ZsaBridge.playSound('bell');
    }

    function step(now) {
      const elapsed = now - startTime;
      const clamped = Math.min(elapsed, totalDuration);

      let yOffset = 0;
      let scale = 1;
      let rotX = 12;
      let rotY = targetRotY;
      let rotZ = 0;

      if (clamped <= airDuration) {
        const p = clamped / airDuration;
        // Parabolic arc: 0 -> -peakHeightPx -> 0
        const arc = 4 * p * (1 - p);
        yOffset = -peakHeightPx * arc;
        scale = 1 + 0.16 * arc;

        // Multi-axis 3D tumble settling cleanly to target face
        const spinProgress = easeOutCubic(p);
        rotY = startRotY + (targetRotY - startRotY) * spinProgress;
        rotX = 12 + Math.sin(p * Math.PI * 3) * 36 * (1 - p * 0.65);
        rotZ = Math.sin(p * Math.PI * 2) * 14 * (1 - p);
      } else {
        // Crisp landing bounce
        const bp = (clamped - airDuration) / bounceDuration;
        const bounceArc = Math.sin(bp * Math.PI) * Math.exp(-bp * 2.2);
        yOffset = -16 * bounceArc;
        scale = 1 + 0.025 * bounceArc;
        rotX = 12 + Math.sin(bp * Math.PI * 2) * 8 * (1 - easeOutQuart(bp));
        rotY = targetRotY;
        rotZ = 0;
      }

      if (dom.coinTossRig) {
        dom.coinTossRig.style.transform = `translateY(${yOffset.toFixed(2)}px) scale(${scale.toFixed(4)})`;
      }
      if (dom.coin3d) {
        dom.coin3d.style.transform = `rotateX(${rotX.toFixed(2)}deg) rotateY(${rotY.toFixed(2)}deg) rotateZ(${rotZ.toFixed(2)}deg)`;
      }
      if (dom.coinShadow) {
        const heightRatio = Math.min(1, Math.abs(yOffset) / peakHeightPx);
        const shadowScale = 1 - heightRatio * 0.42;
        const shadowOpacity = 0.78 - heightRatio * 0.46;
        dom.coinShadow.style.transform = `scale(${shadowScale.toFixed(3)})`;
        dom.coinShadow.style.opacity = shadowOpacity.toFixed(3);
      }

      if (clamped < totalDuration) {
        animFrameId = requestAnimationFrame(step);
      } else {
        animFrameId = null;
      }
    }

    animFrameId = requestAnimationFrame(step);
  }

  function hideStamp() {
    if (!dom.verdictStamp) return;
    dom.verdictStamp.className = 'verdict-stamp hidden';
  }

  function showStamp(willReboot) {
    if (!dom.verdictStamp) return;
    dom.verdictStamp.textContent = willReboot ? 'RESTART PC' : 'PRZEŻYŁEŚ';
    dom.verdictStamp.className = 'verdict-stamp ' + (willReboot ? 'stamp-reboot' : 'stamp-safe');
  }

  function runCoinFlipSequence(options) {
    clearTimers();
    running = true;
    hideStamp();

    const doubleFlip = Boolean(options && options.doubleFlip);
    const forceOutcome = (options && typeof options.forceOutcome === 'boolean') ? options.forceOutcome : null;

    if (dom.coinCard) {
      dom.coinCard.classList.remove('outcome-reboot', 'outcome-safe');
    }

    if (doubleFlip) {
      if (dom.flipProgressPill) dom.flipProgressPill.classList.remove('hidden');
      if (dom.flipProgressText) dom.flipProgressText.textContent = 'PODWÓJNY RZUT (TROLL): RZUT 1 z 2';
      if (dom.coinSub) {
        dom.coinSub.innerHTML = 'Aktywny tryb <strong>PODWÓJNEGO RZUTU</strong>! Jeśli chociaż jedna moneta pokaże <strong>RESTART PC</strong>, system zrestartuje komputer.';
      }
    } else {
      if (dom.flipProgressPill) dom.flipProgressPill.classList.add('hidden');
    }

    let flip1Reboot = false;
    let flip2Reboot = false;
    if (doubleFlip) {
      if (forceOutcome === true) {
        flip1Reboot = false;
        flip2Reboot = true;
      } else if (forceOutcome === false) {
        flip1Reboot = false;
        flip2Reboot = false;
      } else {
        flip1Reboot = rollSingleFlip(null);
        flip2Reboot = rollSingleFlip(null);
      }
    } else {
      flip1Reboot = rollSingleFlip(forceOutcome);
    }

    if (dom.verdictStatus) dom.verdictStatus.textContent = doubleFlip ? 'Rzut 1 z 2 w toku...' : 'Moneta w powietrzu...';
    if (dom.verdictDetail) dom.verdictDetail.textContent = 'Szansa na RESTART PC: 33.3% • Losowanie ZSA OS 9.4.0';

    later(() => {
      animateParabolicToss(flip1Reboot);
    }, 160);

    later(() => {
      if (!doubleFlip) {
        finalizeReveal(flip1Reboot);
        return;
      }

      if (dom.verdictStatus) {
        dom.verdictStatus.textContent = flip1Reboot
          ? 'RZUT 1: RESTART PC! (Czekam na rzut 2 z 2...)'
          : 'RZUT 1: PRZEŻYŁEŚ! Przygotowanie do rzutu 2 z 2...';
      }
      if (dom.verdictDetail) {
        dom.verdictDetail.textContent = flip1Reboot
          ? 'Pierwsza moneta już wyznaczyła restart. Drugi rzut potwierdza wyrok...'
          : 'Jeszcze jeden rzut! 33.3% ryzyka nadal aktywne...';
      }
      if (window.ZsaBridge) {
        window.ZsaBridge.playSound(flip1Reboot ? 'alarm' : 'pass');
      }

      later(() => {
        if (dom.flipProgressText) dom.flipProgressText.textContent = 'PODWÓJNY RZUT (TROLL): RZUT 2 z 2';
        if (dom.verdictStatus) dom.verdictStatus.textContent = 'Rzut 2 z 2 w toku...';
        animateParabolicToss(flip2Reboot);

        later(() => {
          finalizeReveal(flip1Reboot || flip2Reboot);
        }, 2480);
      }, 1050);
    }, 2560);
  }

  function finalizeReveal(willReboot) {
    running = false;
    if (dom.coinCard) {
      dom.coinCard.classList.toggle('outcome-reboot', willReboot);
      dom.coinCard.classList.toggle('outcome-safe', !willReboot);
    }
    showStamp(willReboot);

    if (willReboot) {
      if (dom.verdictStatus) dom.verdictStatus.textContent = 'WYPADŁO: RESTART PC!';
      if (dom.verdictDetail) dom.verdictDetail.textContent = 'Pecha miałeś (33.3%)! ZSA OS 9.4.0 inicjuje restart systemu...';
      if (window.ZsaBridge) window.ZsaBridge.playSound('alarm');
    } else {
      if (dom.verdictStatus) dom.verdictStatus.textContent = 'WYPADŁO: PRZEŻYŁEŚ!';
      if (dom.verdictDetail) dom.verdictDetail.textContent = 'Tym razem się udało! Kolejne losowanie za 10 minut (lub wyłącz w ZSA Premium).';
      if (window.ZsaBridge) window.ZsaBridge.playSound('pass');
    }

    later(() => {
      if (window.ZsaBridge) {
        window.ZsaBridge.send('coinflip_result', { willReboot: Boolean(willReboot) });
      }
    }, 1750);
  }

  document.addEventListener('DOMContentLoaded', () => {
    buildMilledEdgeLayers();
    if (dom.coin3d) {
      dom.coin3d.style.transform = 'rotateX(12deg) rotateY(0deg)';
    }
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);

    if (dom.btnDisable) {
      dom.btnDisable.addEventListener('click', () => {
        if (window.ZsaBridge) {
          window.ZsaBridge.send('open_app', { app: 'market' });
        }
      });
    }

    if (window.ZsaBridge) {
      window.ZsaBridge.on('coinflip_init', (payload) => {
        hasReceivedInit = true;
        runCoinFlipSequence(payload || {});
      });
    }

    // Standalone preview fallback if no coinflip_init arrives within 700ms
    later(() => {
      if (!hasReceivedInit && !running) {
        runCoinFlipSequence({ doubleFlip: false, forceOutcome: null });
      }
    }, 700);
  });
})();
