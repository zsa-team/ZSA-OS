/**
 * ZSA OS 9.1.0 — Friendly Opt-In USB Share Recommendation (usb.js)
 */
(function () {
  'use strict';

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 16);
    }
    return '';
  }

  let driveLetter = 'E:\\';

  const dom = {
    usbTitle: document.getElementById('usb-title'),
    usbDriveMeta: document.getElementById('usb-drive-meta'),
    viewPrompt: document.getElementById('view-prompt'),
    viewProgress: document.getElementById('view-progress'),
    viewDone: document.getElementById('view-done'),
    btnConfirm: document.getElementById('btn-confirm'),
    btnDecline: document.getElementById('btn-decline'),
    btnCloseDone: document.getElementById('btn-close-done'),
    progressPct: document.getElementById('progress-pct'),
    progressFill: document.getElementById('progress-fill'),
    progressStatus: document.getElementById('progress-status'),
    doneBox: document.getElementById('done-box'),
    doneEmoji: document.getElementById('done-emoji'),
    doneTitle: document.getElementById('done-title'),
    doneMsg: document.getElementById('done-msg'),
    donePath: document.getElementById('done-path')
  };

  function showView(name) {
    if (dom.viewPrompt) dom.viewPrompt.classList.toggle('hidden', name !== 'prompt');
    if (dom.viewProgress) dom.viewProgress.classList.toggle('hidden', name !== 'progress');
    if (dom.viewDone) dom.viewDone.classList.toggle('hidden', name !== 'done');
  }

  function applyDriveInfo(payload) {
    if (!payload) return;
    driveLetter = payload.driveLetter || 'E:\\';
    const volumeLabel = payload.volumeLabel || 'PENDRIVE';
    const freeSpace = typeof payload.freeSpaceGb === 'number'
      ? payload.freeSpaceGb.toFixed(1) + ' GB'
      : (payload.freeSpaceGb || '14.2 GB');

    if (dom.usbTitle) dom.usbTitle.textContent = `Wykryto pendrive (${driveLetter})`;
    if (dom.usbDriveMeta) dom.usbDriveMeta.textContent = `Etykieta: ${volumeLabel} • Wolne miejsce: ${freeSpace}`;
    if (dom.btnConfirm) dom.btnConfirm.innerHTML = `${icon('check', 15)} <span>Tak, utwórz instalator na ${driveLetter}</span>`;
  }

  if (dom.btnConfirm) {
    dom.btnConfirm.addEventListener('click', () => {
      showView('progress');
      if (dom.progressPct) dom.progressPct.textContent = '5%';
      if (dom.progressFill) dom.progressFill.style.width = '5%';
      if (dom.progressStatus) dom.progressStatus.textContent = `Kopiowanie ZSA_OS_9.1.0_Setup.exe na ${driveLetter}...`;

      if (window.ZsaBridge) {
        window.ZsaBridge.send('usb_share_confirm', { driveLetter: driveLetter });
      }
    });
  }

  if (dom.btnDecline) {
    dom.btnDecline.addEventListener('click', () => {
      if (window.ZsaBridge) {
        window.ZsaBridge.send('usb_share_decline', { driveLetter: driveLetter });
        window.ZsaBridge.send('close_window', {});
      }
    });
  }

  if (dom.btnCloseDone) {
    dom.btnCloseDone.addEventListener('click', () => {
      if (window.ZsaBridge) {
        window.ZsaBridge.send('close_window', {});
      }
    });
  }

  if (window.ZsaBridge) {
    window.ZsaBridge.on('usb_init', (payload) => {
      applyDriveInfo(payload);
      showView('prompt');
    });

    window.ZsaBridge.on('usb_share_progress', (payload) => {
      if (!payload) return;
      showView('progress');
      const pct = Math.max(0, Math.min(100, Math.round(payload.percent || 0)));
      if (dom.progressPct) dom.progressPct.textContent = pct + '%';
      if (dom.progressFill) dom.progressFill.style.width = pct + '%';
      if (dom.progressStatus && payload.status) dom.progressStatus.textContent = payload.status;
    });

    window.ZsaBridge.on('usb_share_done', (payload) => {
      const ok = Boolean(payload && payload.success);
      showView('done');

      if (dom.doneBox) dom.doneBox.classList.toggle('error', !ok);
      if (dom.doneEmoji) dom.doneEmoji.innerHTML = icon(ok ? 'check-circle' : 'alert', 22);
      if (dom.doneTitle) {
        dom.doneTitle.textContent = ok
          ? 'Gotowe! Zostałeś Ambasadorem ZSA OS 9.1.0'
          : 'Nie udało się skopiować instalatora';
      }
      if (dom.doneMsg) {
        dom.doneMsg.textContent = (payload && payload.message) || (ok
          ? 'Instalator ZSA_OS_9.1.0_Setup.exe został bezpiecznie utworzony. Otrzymujesz +30 ZSA Coins.'
          : 'Sprawdź czy pendrive jest nadal podłączony i ma wystarczającą ilość wolnego miejsca.');
      }
      if (dom.donePath) {
        dom.donePath.textContent = (payload && payload.targetFolder) || `${driveLetter}ZSA_OS_Setup\\ZSA_OS_9.1.0_Setup.exe`;
      }

      if (ok) {
        window.ZsaBridge.playSound('coin');
      } else {
        window.ZsaBridge.playSound('fail');
      }
    });
  }

  if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
})();
