/**
 * ZSA OS 9.0.1 — 10-Min 33.3% Reboot Coin-Flip Engine (coinflip.js)
 * Receives coinflip_init { doubleFlip: bool, forceOutcome: null | bool }.
 * Spins 3D coin (33.3% RESTART PC vs 66.7% PRZEŻYŁEŚ), supports 2 consecutive flips
 * if doubleFlip === true, then sends coinflip_result { willReboot }.
 */
(function () {
  'use strict';

  const dom = {
    coinCard: document.getElementById('coin-card'),
    coinSub: document.getElementById('coin-sub'),
    flipProgressPill: document.getElementById('flip-progress-pill'),
    flipProgressText: document.getElementById('flip-progress-text'),
    coin3d: document.getElementById('coin-3d'),
    verdictStatus: document.getElementById('verdict-status'),
    verdictDetail: document.getElementById('verdict-detail'),
    btnDisable: document.getElementById('btn-disable-coinflip')
  };

  let currentAngle = 0;
  let running = false;
  let hasReceivedInit = false;
  let pendingTimers = [];

  function clearTimers() {
    pendingTimers.forEach((id) => clearTimeout(id));
    pendingTimers = [];
  }

  function later(fn, ms) {
    const id = setTimeout(fn, ms);
    pendingTimers.push(id);
    return id;
  }

  function rollSingleFlip(forced) {
    if (forced === true) return true;
    if (forced === false) return false;
    return Math.random() < (1 / 3);
  }

  function spinToFace(isReboot) {
    // Front (0 deg mod 360) = PRZEŻYŁEŚ, Back (180 deg mod 360) = RESTART PC
    const baseSpins = 6 * 360;
    const normalized = Math.floor(currentAngle / 360) * 360;
    currentAngle = normalized + baseSpins + (isReboot ? 180 : 0);

    if (dom.coin3d) {
      dom.coin3d.style.transform = `rotateY(${currentAngle}deg) rotateX(8deg)`;
    }
    if (window.ZsaBridge) {
      window.ZsaBridge.playSound('bell');
    }
  }

  function runCoinFlipSequence(options) {
    clearTimers();
    running = true;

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

    // Determine flip outcomes up front respecting forceOutcome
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
    if (dom.verdictDetail) dom.verdictDetail.textContent = 'Szansa na RESTART PC: 33.3% • Losowanie kryptograficzne ZSA OS 9.0.1';

    later(() => {
      spinToFace(flip1Reboot);
    }, 180);

    later(() => {
      if (!doubleFlip) {
        finalizeReveal(flip1Reboot);
        return;
      }

      // Reveal flip 1 result before flip 2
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
        spinToFace(flip2Reboot);

        later(() => {
          finalizeReveal(flip1Reboot || flip2Reboot);
        }, 2550);
      }, 1150);
    }, 2650);
  }

  function finalizeReveal(willReboot) {
    running = false;
    if (dom.coinCard) {
      dom.coinCard.classList.toggle('outcome-reboot', willReboot);
      dom.coinCard.classList.toggle('outcome-safe', !willReboot);
    }

    if (willReboot) {
      if (dom.verdictStatus) dom.verdictStatus.textContent = 'WYPADŁO: RESTART PC!';
      if (dom.verdictDetail) dom.verdictDetail.textContent = 'Pecha miałeś (33.3%)! ZSA OS 9.0.1 inicjuje restart systemu...';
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
