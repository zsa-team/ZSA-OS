/**
 * ZSA OS 9.0.1 — KONTRAKT ZSA 2.0 (contract.js)
 * 7-page physical parchment legal act with barcode generator,
 * 3 selectable fountain pens (velocity-sensitive stroke width),
 * DPI/layout-exact canvas coordinates with ResizeObserver ink preservation,
 * Security Contract mode (30-question follow-up exam notice),
 * and 3D crimson wax-seal stamp slam with dust particles.
 */
(function () {
  'use strict';

  // Safe fallback for standalone dev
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
      }
    };
  }

  const TOTAL_PAGES = 7;

  const state = {
    serialNumber: 'ZSA/2026/0842',
    userName: 'Lenovo LOQ',
    date: '25 listopada 2026 r.',
    points: -150,
    strikes: 3,
    maxStrikes: 3,
    recentViolations: 'Próba użycia ChatGPT podczas lekcji, uruchomienie nieautoryzowanej gry (3/3 ostrzeżenia)',
    yearlyCount: 420,
    isSecurityContract: false,
    currentPage: 1,
    totalPages: TOTAL_PAGES,
    pageAccepted: { 1: false, 2: false, 3: false, 4: false, 5: false, 6: false, 7: false },
    penColor: '#0F172A',
    signatureTotalLength: 0,
    isDrawing: false,
    activePointerId: null,
    lastPoint: null,
    lastTime: 0,
    lastWidth: 2.6,
    isSubmitted: false,
    canvasInitialized: false,
    currentDpr: window.devicePixelRatio || 1
  };

  const dom = {
    sirenIntro: document.getElementById('siren-intro'),
    sirenTitle: document.getElementById('siren-title'),
    sirenSubtitle: document.getElementById('siren-subtitle'),
    sirenDirective: document.getElementById('siren-directive'),
    sirenCountdownFill: document.getElementById('siren-countdown-fill'),
    contractWrapper: document.getElementById('contract-wrapper'),
    parchmentSheet: document.getElementById('parchment-sheet'),
    mandatoryRibbon: document.getElementById('mandatory-ribbon'),
    docRepublic: document.getElementById('doc-republic'),
    docTitle: document.getElementById('doc-title'),
    docSubtitle: document.getElementById('doc-subtitle'),
    securityNotice: document.getElementById('security-contract-notice'),
    docSerial: document.getElementById('doc-serial'),
    docDate: document.getElementById('doc-date'),
    docUser: document.getElementById('doc-user'),
    partyStudentName: document.getElementById('party-student-name'),
    docPoints: document.getElementById('doc-points'),
    docViolations: document.getElementById('doc-violations'),
    stampSerial: document.getElementById('stamp-serial'),
    barcodeSvgWrap: document.getElementById('barcode-svg-wrap'),
    barcodeCodeText: document.getElementById('barcode-code-text'),
    pagesStepper: document.querySelectorAll('.step-pill'),
    pages: document.querySelectorAll('.contract-page'),
    btnPrevPage: document.getElementById('btn-prev-page'),
    btnNextPage: document.getElementById('btn-next-page'),
    currentPageNum: document.getElementById('current-page-num'),
    finalChk1: document.getElementById('final-chk-1'),
    finalChk2: document.getElementById('final-chk-2'),
    finalChk3: document.getElementById('final-chk-3'),
    penBtns: document.querySelectorAll('.pen-btn'),
    canvasWrap: document.getElementById('canvas-wrap'),
    signatureCanvas: document.getElementById('signature-canvas'),
    btnClearSig: document.getElementById('btn-clear-sig'),
    stampApproved: document.getElementById('stamp-approved'),
    stampParticles: document.getElementById('stamp-particles'),
    sigFeedbackBox: document.getElementById('sig-feedback-box'),
    sigFeedbackMsg: document.getElementById('sig-feedback-msg'),
    btnSubmitContract: document.getElementById('btn-submit-contract')
  };

  // ==================== 1. BARCODE GENERATOR (STRONA 6) ====================
  function renderStudentBarcode(serial, userName) {
    const cleanSerial = String(serial || 'ZSA/2026/0842').replace(/[^A-Z0-9]/gi, '').toUpperCase();
    const cleanUser = String(userName || 'UCZEN').replace(/[^A-Z0-9]/gi, '').toUpperCase().slice(0, 6);
    const prefix = state.isSecurityContract ? 'ZSA-SEC' : 'ZSA-SLAVE';
    const code = `${prefix}-${cleanSerial.slice(-6)}-${cleanUser || 'MANS'}`;

    if (dom.barcodeCodeText) dom.barcodeCodeText.textContent = code;
    if (!dom.barcodeSvgWrap) return;

    let bars = '';
    let x = 8;
    for (let i = 0; i < code.length; i++) {
      const ch = code.charCodeAt(i);
      const w1 = (ch % 3) + 1.5;
      const g1 = ((ch >> 2) % 2) + 1.5;
      const w2 = ((ch >> 3) % 3) + 1;
      const g2 = ((ch >> 1) % 3) + 1.5;
      bars += `<rect x="${x.toFixed(1)}" y="4" width="${w1}" height="46" fill="#0D1B3E"/>`;
      x += w1 + g1;
      bars += `<rect x="${x.toFixed(1)}" y="4" width="${w2}" height="46" fill="#0D1B3E"/>`;
      x += w2 + g2;
    }
    const totalW = Math.ceil(x + 8);
    dom.barcodeSvgWrap.innerHTML = `<svg width="100%" height="54" viewBox="0 0 ${totalW} 54" preserveAspectRatio="xMidYMid meet">${bars}</svg>`;
  }

  // ==================== 1B. SECURITY CONTRACT MODE ====================
  function applySecurityContractMode(enabled) {
    state.isSecurityContract = Boolean(enabled);
    document.body.classList.toggle('security-mode', state.isSecurityContract);

    if (state.isSecurityContract) {
      if (dom.sirenTitle) dom.sirenTitle.textContent = 'WYKRYTO PRÓBĘ OBCHODZENIA OCHRONY!';
      if (dom.sirenSubtitle) dom.sirenSubtitle.textContent = 'ZSA GUARDIAN 9.0.1 AKTYWOWAŁ PROCEDURĘ BEZPIECZEŃSTWA PRACOWNI';
      if (dom.sirenDirective) dom.sirenDirective.textContent = 'WYMAGANY KONTRAKT BEZPIECZEŃSTWA + OBOWIĄZKOWY EGZAMIN (30 PYTAŃ)';
      if (dom.mandatoryRibbon) dom.mandatoryRibbon.textContent = 'ALERT BEZPIECZEŃSTWA • PRÓBA OBCHODZENIA OCHRONY • ZSA OS 9.0.1';
      if (dom.docRepublic) dom.docRepublic.textContent = 'WYDZIAŁ BEZPIECZEŃSTWA CYFROWEGO ZSA MANS • PROCEDURA SPECJALNA';
      if (dom.docTitle) dom.docTitle.textContent = 'KONTRAKT BEZPIECZEŃSTWA PRACOWNI KOMPUTEROWEJ — PRÓBA OBCHODZENIA OCHRONY';
      if (dom.docSubtitle) dom.docSubtitle.textContent = 'PO PODPISANIU NINIEJSZEGO KONTRAKTU NATYCHMIAST NASTĄPI EGZAMIN 30 PYTAŃ';
      if (dom.securityNotice) dom.securityNotice.classList.remove('hidden');
      if (dom.btnSubmitContract) {
        const txt = dom.btnSubmitContract.querySelector('.submit-btn-text');
        if (txt) txt.textContent = 'PODPISUJĘ KONTRAKT BEZPIECZEŃSTWA I PRZECHODZĘ DO EGZAMINU (30 PYTAŃ)';
      }
    } else {
      if (dom.securityNotice) dom.securityNotice.classList.add('hidden');
    }
  }

  // ==================== 2. SIREN INTRO (2S) ====================
  function runSirenIntro() {
    window.ZsaBridge.playSound('alarm');
    const duration = 2000;
    const startTime = Date.now();

    const timer = setInterval(() => {
      const elapsed = Date.now() - startTime;
      const progress = Math.min(100, Math.floor((elapsed / duration) * 100));
      if (dom.sirenCountdownFill) dom.sirenCountdownFill.style.width = progress + '%';

      if (elapsed >= duration) {
        clearInterval(timer);
        if (dom.sirenIntro) dom.sirenIntro.classList.add('fade-out');
        setTimeout(() => {
          if (dom.sirenIntro) dom.sirenIntro.style.display = 'none';
          if (dom.contractWrapper) dom.contractWrapper.classList.remove('hidden');
          renderStudentBarcode(state.serialNumber, state.userName);
          updateNavigationState();
          if (state.currentPage === TOTAL_PAGES) {
            requestAnimationFrame(() => syncCanvasBackingStore(true));
          }
        }, 500);
      }
    }, 30);
  }

  // ==================== 3. 7-PAGE NAVIGATION ====================
  function goToPage(targetPage) {
    if (targetPage < 1 || targetPage > state.totalPages) return;
    state.currentPage = targetPage;

    dom.pages.forEach(page => {
      const pIndex = parseInt(page.dataset.pageIndex, 10);
      if (pIndex === targetPage) {
        page.classList.remove('hidden');
        page.classList.add('active');
      } else {
        page.classList.add('hidden');
        page.classList.remove('active');
      }
    });

    if (dom.currentPageNum) dom.currentPageNum.textContent = String(targetPage);

    dom.pagesStepper.forEach(pill => {
      const pIndex = parseInt(pill.dataset.page, 10);
      pill.classList.toggle('active', pIndex === targetPage);
      pill.classList.toggle('completed', Boolean(state.pageAccepted[pIndex]));
    });

    if (targetPage === TOTAL_PAGES) {
      if (!state.canvasInitialized) {
        requestAnimationFrame(initCanvas);
      } else {
        requestAnimationFrame(() => syncCanvasBackingStore(true));
      }
    }

    updateNavigationState();
  }

  function updateNavigationState() {
    if (dom.btnPrevPage) dom.btnPrevPage.disabled = state.currentPage === 1;

    if (dom.btnNextPage) {
      if (state.currentPage < state.totalPages) {
        dom.btnNextPage.style.display = 'inline-block';
        dom.btnNextPage.disabled = !state.pageAccepted[state.currentPage];
      } else {
        dom.btnNextPage.style.display = 'none';
      }
    }

    if (state.currentPage === TOTAL_PAGES) {
      validateFinalPage();
    }
  }

  function markPageAccepted(pageIndex) {
    state.pageAccepted[pageIndex] = true;
    const pill = document.querySelector(`.step-pill[data-page="${pageIndex}"]`);
    if (pill) pill.classList.add('completed');
    updateNavigationState();
  }

  function initPageAcceptanceListeners() {
    for (let i = 1; i < TOTAL_PAGES; i++) {
      const chk = document.getElementById(`ack-page-${i}`);
      const scrollContainer = document.getElementById(`scroll-page-${i}`);

      if (chk) {
        chk.addEventListener('change', () => {
          if (chk.checked) {
            markPageAccepted(i);
          } else {
            state.pageAccepted[i] = false;
            const pill = document.querySelector(`.step-pill[data-page="${i}"]`);
            if (pill) pill.classList.remove('completed');
            updateNavigationState();
          }
        });
      }

      if (scrollContainer) {
        scrollContainer.addEventListener('scroll', () => {
          if (scrollContainer.scrollTop + scrollContainer.clientHeight >= scrollContainer.scrollHeight - 20) {
            if (!state.pageAccepted[i]) {
              if (chk) chk.checked = true;
              markPageAccepted(i);
            }
          }
        });
      }
    }

    dom.pagesStepper.forEach(pill => {
      pill.addEventListener('click', () => {
        const target = parseInt(pill.dataset.page, 10);
        goToPage(target);
      });
    });

    if (dom.btnPrevPage) dom.btnPrevPage.addEventListener('click', () => goToPage(state.currentPage - 1));
    if (dom.btnNextPage) dom.btnNextPage.addEventListener('click', () => goToPage(state.currentPage + 1));
  }

  // ==================== 4. PRECISION FOUNTAIN PEN SIGNATURE PAD ====================
  let ctx = null;
  let canvasResizeObserver = null;

  function syncCanvasBackingStore(preserveInk) {
    const canvas = dom.signatureCanvas;
    if (!canvas || !ctx) return;

    const rect = canvas.getBoundingClientRect();
    const borderLeft = canvas.clientLeft || 0;
    const borderTop = canvas.clientTop || 0;
    const cssW = Math.max(0, rect.width - borderLeft * 2);
    const cssH = Math.max(0, rect.height - borderTop * 2);

    // Wait until canvas is actually visible in layout
    if (cssW < 10 || cssH < 10) return;

    const dpr = Math.max(1, window.devicePixelRatio || 1);
    const targetW = Math.max(1, Math.round(cssW * dpr));
    const targetH = Math.max(1, Math.round(cssH * dpr));

    if (canvas.width === targetW && canvas.height === targetH && state.currentDpr === dpr) {
      return;
    }

    // Snapshot existing ink before resizing backing store
    let snapshot = null;
    if (preserveInk && state.signatureTotalLength > 0 && canvas.width > 0 && canvas.height > 0) {
      snapshot = document.createElement('canvas');
      snapshot.width = canvas.width;
      snapshot.height = canvas.height;
      const snapCtx = snapshot.getContext('2d');
      if (snapCtx) {
        snapCtx.drawImage(canvas, 0, 0);
      }
    }

    canvas.width = targetW;
    canvas.height = targetH;
    state.currentDpr = dpr;

    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.lineCap = 'round';
    ctx.lineJoin = 'round';

    if (snapshot) {
      const logicalW = targetW / dpr;
      const logicalH = targetH / dpr;
      ctx.drawImage(snapshot, 0, 0, snapshot.width, snapshot.height, 0, 0, logicalW, logicalH);
    }
  }

  function initCanvas() {
    const canvas = dom.signatureCanvas;
    if (!canvas || state.canvasInitialized) return;
    state.canvasInitialized = true;

    ctx = canvas.getContext('2d');
    syncCanvasBackingStore(false);

    if (typeof ResizeObserver !== 'undefined') {
      canvasResizeObserver = new ResizeObserver(() => {
        syncCanvasBackingStore(true);
      });
      canvasResizeObserver.observe(canvas);
      if (dom.canvasWrap) {
        canvasResizeObserver.observe(dom.canvasWrap);
      }
    }

    window.addEventListener('resize', () => syncCanvasBackingStore(true));

    canvas.addEventListener('pointerdown', handlePointerDown);
    canvas.addEventListener('pointermove', handlePointerMove);
    canvas.addEventListener('pointerup', handlePointerUp);
    canvas.addEventListener('pointercancel', handlePointerUp);
    window.addEventListener('pointerup', handlePointerUp);

    if (dom.btnClearSig) dom.btnClearSig.addEventListener('click', clearSignature);

    dom.penBtns.forEach(btn => {
      btn.addEventListener('click', () => {
        dom.penBtns.forEach(b => b.classList.remove('active'));
        btn.classList.add('active');
        state.penColor = btn.dataset.color || '#0F172A';
      });
    });

    [dom.finalChk1, dom.finalChk2, dom.finalChk3].forEach(chk => {
      if (chk) chk.addEventListener('change', validateFinalPage);
    });

    if (dom.btnSubmitContract) dom.btnSubmitContract.addEventListener('click', submitContract);
  }

  function getCanvasCoords(e) {
    const canvas = dom.signatureCanvas;
    const rect = canvas.getBoundingClientRect();
    const borderLeft = canvas.clientLeft || 0;
    const borderTop = canvas.clientTop || 0;
    const contentW = Math.max(1, rect.width - borderLeft * 2);
    const contentH = Math.max(1, rect.height - borderTop * 2);
    const dpr = state.currentDpr || window.devicePixelRatio || 1;
    const logicalW = canvas.width / dpr;
    const logicalH = canvas.height / dpr;
    const scaleX = logicalW / contentW;
    const scaleY = logicalH / contentH;

    return {
      x: (e.clientX - rect.left - borderLeft) * scaleX,
      y: (e.clientY - rect.top - borderTop) * scaleY
    };
  }

  function handlePointerDown(e) {
    if (state.isSubmitted || !ctx) return;
    if (e.button !== undefined && e.button !== 0 && e.pointerType === 'mouse') return;

    syncCanvasBackingStore(true);

    state.isDrawing = true;
    state.activePointerId = e.pointerId;
    if (dom.signatureCanvas && typeof dom.signatureCanvas.setPointerCapture === 'function') {
      try {
        dom.signatureCanvas.setPointerCapture(e.pointerId);
      } catch (err) {
        // Ignore capture failures on synthetic events
      }
    }

    const pt = getCanvasCoords(e);
    state.lastPoint = pt;
    state.lastTime = performance.now();
    state.lastWidth = 2.8;

    // Draw initial ink dot so tap/start aligns pixel-exact with cursor
    ctx.beginPath();
    ctx.fillStyle = state.penColor;
    ctx.arc(pt.x, pt.y, state.lastWidth * 0.45, 0, Math.PI * 2);
    ctx.fill();

    if (dom.sigFeedbackBox) dom.sigFeedbackBox.classList.add('hidden');
  }

  function handlePointerMove(e) {
    if (!state.isDrawing || state.isSubmitted || !ctx || !state.lastPoint) return;
    if (state.activePointerId !== null && e.pointerId !== undefined && e.pointerId !== state.activePointerId) return;

    const current = getCanvasCoords(e);
    const now = performance.now();

    const dx = current.x - state.lastPoint.x;
    const dy = current.y - state.lastPoint.y;
    const dist = Math.hypot(dx, dy);
    if (dist < 0.7) return;

    const dt = Math.max(1, now - state.lastTime);
    const velocity = dist / dt;

    const targetWidth = Math.max(1.35, Math.min(4.8, 4.4 - velocity * 1.9));
    const smoothWidth = state.lastWidth * 0.65 + targetWidth * 0.35;

    ctx.beginPath();
    ctx.strokeStyle = state.penColor;
    ctx.lineWidth = smoothWidth;
    ctx.moveTo(state.lastPoint.x, state.lastPoint.y);
    const midX = (state.lastPoint.x + current.x) / 2;
    const midY = (state.lastPoint.y + current.y) / 2;
    ctx.quadraticCurveTo(state.lastPoint.x, state.lastPoint.y, midX, midY);
    ctx.lineTo(current.x, current.y);
    ctx.stroke();

    state.signatureTotalLength += dist;
    state.lastPoint = current;
    state.lastTime = now;
    state.lastWidth = smoothWidth;

    validateFinalPage();
  }

  function handlePointerUp(e) {
    if (!state.isDrawing) return;
    if (e && state.activePointerId !== null && e.pointerId !== undefined && e.pointerId !== state.activePointerId) return;

    if (dom.signatureCanvas && state.activePointerId !== null && typeof dom.signatureCanvas.releasePointerCapture === 'function') {
      try {
        if (dom.signatureCanvas.hasPointerCapture && dom.signatureCanvas.hasPointerCapture(state.activePointerId)) {
          dom.signatureCanvas.releasePointerCapture(state.activePointerId);
        }
      } catch (err) {
        // Ignore release errors
      }
    }

    state.isDrawing = false;
    state.activePointerId = null;
    state.lastPoint = null;
    validateFinalPage();
  }

  function clearSignature() {
    if (state.isSubmitted || !ctx) return;
    const canvas = dom.signatureCanvas;
    const dpr = state.currentDpr || window.devicePixelRatio || 1;
    ctx.clearRect(0, 0, canvas.width / dpr, canvas.height / dpr);
    state.signatureTotalLength = 0;
    if (dom.stampApproved) dom.stampApproved.classList.add('hidden');
    if (dom.sigFeedbackBox) dom.sigFeedbackBox.classList.add('hidden');
    validateFinalPage();
  }

  function validateFinalPage() {
    if (!dom.btnSubmitContract) return;
    const allChecked = Boolean(
      dom.finalChk1 && dom.finalChk1.checked &&
      dom.finalChk2 && dom.finalChk2.checked &&
      dom.finalChk3 && dom.finalChk3.checked
    );
    const hasValidSignature = state.signatureTotalLength >= 120;
    dom.btnSubmitContract.disabled = !(allChecked && hasValidSignature && !state.isSubmitted);
  }

  // ==================== 5. 3D WAX SEAL SLAM + DUST PARTICLES ====================
  function spawnWaxDustParticles() {
    if (!dom.stampParticles) return;
    dom.stampParticles.innerHTML = '';
    const count = 18;
    for (let i = 0; i < count; i++) {
      const dot = document.createElement('span');
      dot.className = 'dust-dot';
      const angle = (Math.PI * 2 * i) / count + (Math.random() - 0.5) * 0.3;
      const radius = 65 + Math.random() * 55;
      dot.style.setProperty('--dx', `${Math.cos(angle) * radius}px`);
      dot.style.setProperty('--dy', `${Math.sin(angle) * radius}px`);
      dot.style.background = i % 3 === 0 ? '#DFB559' : '#B91C1C';
      dom.stampParticles.appendChild(dot);
    }
  }

  function submitContract() {
    if (state.isSubmitted) return;

    const allChecked = dom.finalChk1.checked && dom.finalChk2.checked && dom.finalChk3.checked;
    if (!allChecked) {
      showSigError('Musisz zaznaczyć wszystkie 3 oświadczenia lojalnościowe!');
      return;
    }

    if (state.signatureTotalLength < 120) {
      showSigError('To jest kropka, nie podpis! Proszę złożyć czytelny, zamaszysty podpis!');
      shakeCanvas();
      return;
    }

    state.isSubmitted = true;
    dom.btnSubmitContract.disabled = true;

    window.ZsaBridge.playSound('stamp');
    if (dom.parchmentSheet) dom.parchmentSheet.style.animation = 'stamp-shake 0.42s ease';
    if (dom.stampApproved) dom.stampApproved.classList.remove('hidden');
    spawnWaxDustParticles();

    const signaturePngBase64 = dom.signatureCanvas.toDataURL('image/png');
    window.ZsaBridge.send('contract_signed', {
      serialNumber: state.serialNumber,
      signaturePngBase64: signaturePngBase64,
      isSecurityContract: state.isSecurityContract
    });

    if (dom.sigFeedbackBox && dom.sigFeedbackMsg) {
      dom.sigFeedbackBox.className = 'sig-feedback-box';
      dom.sigFeedbackBox.style.background = 'rgba(22, 163, 74, 0.14)';
      dom.sigFeedbackBox.style.borderColor = '#15803D';
      dom.sigFeedbackBox.style.color = '#14532D';
      dom.sigFeedbackMsg.innerHTML = state.isSecurityContract
        ? '<strong>Kontrakt Bezpieczeństwa opieczętowany!</strong> Za chwilę rozpocznie się obowiązkowy egzamin (30 pytań)...'
        : '<strong>Kontrakt opieczętowany i zarejestrowany w Dzienniku ZSA!</strong> Emisja na żywo w ZSA NEWS TV!';
    }

    setTimeout(() => {
      window.ZsaBridge.send('close_window', {});
    }, 2600);
  }

  function showSigError(msg) {
    if (!dom.sigFeedbackBox || !dom.sigFeedbackMsg) return;
    dom.sigFeedbackBox.className = 'sig-feedback-box';
    dom.sigFeedbackMsg.textContent = msg;
    dom.sigFeedbackBox.classList.remove('hidden');
  }

  function shakeCanvas() {
    const wrap = dom.canvasWrap;
    if (wrap) {
      wrap.style.animation = 'shake 0.35s ease';
      setTimeout(() => { wrap.style.animation = ''; }, 400);
    }
  }

  // ==================== 6. BRIDGE CONTRACT_INIT ====================
  window.ZsaBridge.on('contract_init', (payload) => {
    if (!payload) return;
    if (payload.serialNumber) state.serialNumber = payload.serialNumber;
    if (payload.userName) state.userName = payload.userName;
    if (payload.date) state.date = payload.date;
    if (typeof payload.points === 'number') state.points = payload.points;
    if (typeof payload.strikes === 'number') state.strikes = payload.strikes;
    if (payload.recentViolations) state.recentViolations = payload.recentViolations;
    if (typeof payload.yearlyCount === 'number') state.yearlyCount = payload.yearlyCount;

    applySecurityContractMode(payload.isSecurityContract === true);

    if (dom.docSerial) dom.docSerial.textContent = `KONTRAKT NR ${state.serialNumber}`;
    if (dom.stampSerial) dom.stampSerial.textContent = state.serialNumber;
    if (dom.docDate) dom.docDate.textContent = state.date;
    if (dom.docUser) dom.docUser.textContent = state.userName;
    if (dom.partyStudentName) dom.partyStudentName.textContent = state.userName;
    if (dom.docPoints) dom.docPoints.textContent = `${state.points} PKT (STATUS KRYTYCZNY)`;
    if (dom.docViolations) dom.docViolations.textContent = state.recentViolations;

    renderStudentBarcode(state.serialNumber, state.userName);
  });

  document.addEventListener('DOMContentLoaded', () => {
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
    initPageAcceptanceListeners();
    runSirenIntro();
  });
})();
