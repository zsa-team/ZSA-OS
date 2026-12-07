/**
 * ZSA OS 9.4.3 — Admin Panel 2FA, Panel Awaryjny, Vault/Optimizer, Test Launcher & Fleet Control Controller (admin.js)
 * Zero embedded secrets or QR codes for Admin.
 * Communicates strictly with C# WebView2 host via window.ZsaBridge.
 */
(function () {
  'use strict';

  const DEFAULT_BILLING_URL = 'https://zsa-os-billing-v8.zsa-os.workers.dev';

  const ADMIN_TROLLS = [
    { id: 'fps1', label: 'Tryb 1 FPS (fps1)' },
    { id: 'exam30', label: 'Egzamin 30 Pytań (exam30)' },
    { id: 'ads10', label: 'Bomba 10 Reklam (ads10)' },
    { id: 'meme_lock', label: 'Mem na Ekranie 5 min (meme_lock)' },
    { id: 'contract', label: 'Wymuszony Kontrakt 7 str. (contract)' },
    { id: 'news_5m', label: 'Breaking News ZSA 24 (news_5m)' },
    { id: 'giant_snake', label: 'ZSA Mega-Snake (giant_snake)' },
    { id: 'hell_schedule', label: 'Piekło Planu Lekcji (hell_schedule)' },
    { id: 'monetize_chase', label: 'Click-Monetize BLIK (monetize_chase)' },
    { id: 'upside_down', label: 'Ekran Do Góry Nogami (upside_down)' },
    { id: 'blackout', label: 'Czarny Monochrom (blackout)' },
    { id: 'double_coinflip', label: 'Podwójny CoinFlip 33.3% (double_coinflip)' }
  ];

  // Fallback mock bridge for standalone browser preview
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
          console.log('[ZSA Admin Mock Send]', type, payload);
        }
      },
      on: function (type, fn) {
        (this._listeners[type] = this._listeners[type] || []).push(fn);
      },
      _dispatch: function (type, payload) {
        const list = this._listeners[type] || [];
        for (const fn of list) {
          try { fn(payload); } catch (e) { console.error(e); }
        }
      }
    };
    if (window.ZsaBridge.isWebView()) {
      window.chrome.webview.addEventListener('message', function (ev) {
        try {
          const msg = typeof ev.data === 'string' ? JSON.parse(ev.data) : ev.data;
          if (msg && msg.type) window.ZsaBridge._dispatch(msg.type, msg.payload || {});
        } catch (e) {
          console.error('Admin bridge parse error', e);
        }
      });
    }
  }

  const DEMO_HIDDEN_ACTIONS = new Set([
    'coinflip',
    'update_prank',
    'hacker_ad',
    'secret_event',
    'spawn_ad',
    'contract',
    'bsod'
  ]);

  const state = {
    isAdminSessionActive: false,
    isDemoPresentation: false,
    adminSessionExpiresAt: null,
    devices: [],
    blockReports: [],
    selectedDeviceId: 'ALL',
    activeTab: 'fleet',
    isSubmittingLogin: false,
    vaultIntegrity: {
      isEncrypted: true,
      algorithm: 'AES-256-GCM + DPAPI-HKDF',
      epoch: 0,
      tamperDetected: false,
      lastTamperReason: '',
      aclHardened: true,
      vaultPath: ''
    },
    settings: {
      billingServerUrl: DEFAULT_BILLING_URL,
      gitHubRepo: '',
      veyonApprovalKeyword: 'Wszystko OK',
      teacherWebhookUrl: '',
      weakPcPerformanceMode: false,
      autoOptimizeWindowsBloat: true,
      optimizeKillOneDrive: false,
      allowSystemProxyForCloud: false
    },
    logs: []
  };

  const el = {};
  let countdownTimer = null;

  function icon(name, size) {
    if (window.ZsaIcons && typeof window.ZsaIcons.get === 'function') {
      return window.ZsaIcons.get(name, size || 16);
    }
    return '';
  }

  function escapeHtml(str) {
    if (str === null || str === undefined) return '';
    return String(str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#039;');
  }

  function showToast(message, isError) {
    if (!el.toastContainer) return;
    const node = document.createElement('div');
    node.className = 'admin-toast' + (isError ? ' err' : '');
    node.innerHTML = `${icon(isError ? 'alert' : 'check-circle', 15)}<span>${escapeHtml(message)}</span>`;
    el.toastContainer.appendChild(node);
    setTimeout(() => {
      if (node.parentNode) node.parentNode.removeChild(node);
    }, 3600);
  }

  function addLog(text, ok) {
    const now = new Date();
    const ts = now.toLocaleTimeString('pl-PL', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
    state.logs.unshift({ ts: ts, text: text, ok: ok !== false });
    if (state.logs.length > 40) state.logs.length = 40;
    renderLogs();
  }

  function renderLogs() {
    if (!el.activityLog) return;
    if (state.logs.length === 0) {
      el.activityLog.innerHTML = '<div class="admin-log-empty">Brak wykonanych operacji w tej sesji.</div>';
      return;
    }
    el.activityLog.innerHTML = state.logs.map(item => `
      <div class="admin-log-item ${item.ok ? 'ok' : 'err'}">
        <div class="admin-log-meta tabular-nums">${escapeHtml(item.ts)}</div>
        <div>${escapeHtml(item.text)}</div>
      </div>
    `).join('');
  }

  function cacheDom() {
    el.loginView = document.getElementById('admin-login-view');
    el.panelView = document.getElementById('admin-panel-view');
    el.loginForm = document.getElementById('admin-login-form');
    el.totpInput = document.getElementById('admin-totp-input');
    el.authFeedback = document.getElementById('admin-auth-feedback');
    el.btnLoginSubmit = document.getElementById('btn-admin-login-submit');
    el.btnGateClose = document.getElementById('btn-gate-close');

    el.countdownBadge = document.getElementById('admin-countdown-badge');
    el.countdownText = document.getElementById('admin-countdown-text');
    el.btnLogout = document.getElementById('btn-admin-logout');
    el.btnClose = document.getElementById('btn-admin-close');

    el.tabBtns = document.querySelectorAll('.admin-tab-btn');
    el.panes = document.querySelectorAll('.admin-pane');
    el.fleetOnlinePill = document.getElementById('fleet-online-pill');
    el.fleetStatOnline = document.getElementById('fleet-stat-online');
    el.fleetStatTotal = document.getElementById('fleet-stat-total');
    el.fleetTargetLabel = document.getElementById('fleet-selected-target-label');
    el.fleetSearch = document.getElementById('fleet-search-input');
    el.btnFleetSelectAll = document.getElementById('btn-fleet-select-all');
    el.btnFleetRefresh = document.getElementById('btn-fleet-refresh');
    el.fleetLastUpdated = document.getElementById('fleet-last-updated');
    el.fleetTbody = document.getElementById('fleet-devices-tbody');

    el.cardFleetTroll = document.getElementById('card-fleet-troll');
    el.cmdTrollSelect = document.getElementById('cmd-troll-select');
    el.btnCmdTroll = document.getElementById('btn-cmd-troll');
    el.cmdMsgText = document.getElementById('cmd-msg-text');
    el.btnCmdMessage = document.getElementById('btn-cmd-message');
    el.btnCmdHelp = document.getElementById('btn-cmd-help');
    el.cmdOpenPreset = document.getElementById('cmd-open-preset');
    el.cmdOpenUrl = document.getElementById('cmd-open-url');
    el.btnCmdOpen = document.getElementById('btn-cmd-open');
    el.btnCmdAllowList = document.querySelectorAll('.btn-cmd-allow');
    el.btnCmdAd = document.getElementById('btn-cmd-ad');
    el.btnCmdOta = document.getElementById('btn-cmd-ota');

    el.grantForm = document.getElementById('admin-grant-form');
    el.grantTargetSelect = document.getElementById('grant-target-select');
    el.grantTypeSelect = document.getElementById('grant-type-select');
    el.grantAmountInput = document.getElementById('grant-amount-input');
    el.grantDurationSelect = document.getElementById('grant-duration-select');
    el.grantReasonInput = document.getElementById('grant-reason-input');
    el.activityLog = document.getElementById('admin-activity-log');
    el.btnClearLog = document.getElementById('btn-clear-log');

    el.btnExitWindows = document.getElementById('btn-sys-exit-windows');
    el.btnUninstaller = document.getElementById('btn-sys-uninstaller');
    el.btnCheckOta = document.getElementById('btn-sys-check-ota');
    el.btnOpenTeacher = document.getElementById('btn-sys-open-teacher');
    el.btnOpenAdmin = document.getElementById('btn-sys-open-admin');
    el.btnSysGotoTest = document.getElementById('btn-sys-goto-test');
    el.vaultAlgoVal = document.getElementById('vault-algo-val');
    el.vaultEpochVal = document.getElementById('vault-epoch-val');
    el.vaultAclVal = document.getElementById('vault-acl-val');
    el.vaultTamperVal = document.getElementById('vault-tamper-val');
    el.btnInspectVault = document.getElementById('btn-admin-inspect-vault');
    el.btnOptimizePc = document.getElementById('btn-admin-optimize-pc');
    el.vaultModal = document.getElementById('admin-vault-modal');
    el.vaultModalBody = document.getElementById('admin-vault-modal-body');
    el.btnVaultModalClose = document.getElementById('btn-vault-modal-close');
    el.btnVaultModalOk = document.getElementById('btn-vault-modal-ok');

    el.settingsForm = document.getElementById('admin-settings-form');
    el.setGithubRepo = document.getElementById('set-github-repo');
    el.setVeyonKeyword = document.getElementById('set-veyon-keyword');
    el.setTeacherWebhook = document.getElementById('set-teacher-webhook');
    el.setWeakPcMode = document.getElementById('set-weak-pc-mode');
    el.setAutoOptimizeBloat = document.getElementById('set-auto-optimize-bloat');
    el.setOptimizeKillOneDrive = document.getElementById('set-optimize-kill-onedrive');
    el.setAllowSystemProxy = document.getElementById('set-allow-system-proxy');

    // Testy / Demo, Test Launcher & Blocklist Reports (v9.4.3)
    el.testLauncherForm = document.getElementById('admin-test-launcher-form');
    el.adminTestSubject = document.getElementById('admin-test-subject');
    el.adminTestQcount = document.getElementById('admin-test-qcount');
    el.adminTestTimer = document.getElementById('admin-test-timer');
    el.adminReportsPill = document.getElementById('admin-reports-pill');
    el.adminReportsUpdated = document.getElementById('admin-reports-updated');
    el.btnAdminRefreshReports = document.getElementById('btn-admin-refresh-reports');
    el.adminBlockReportsTbody = document.getElementById('admin-block-reports-tbody');
    el.btnAdminDemoList = document.querySelectorAll('.btn-admin-demo');

    // Panel Awaryjny (2FA-only)
    el.cardEmgCloseAds = document.getElementById('card-emg-close-ads');
    el.btnEmgExitWindows = document.getElementById('btn-emg-exit-windows');
    el.btnEmgUninstaller = document.getElementById('btn-emg-uninstaller');
    el.btnEmgCloseAds = document.getElementById('btn-emg-close-ads');
    el.btnEmgUnlockStuck = document.getElementById('btn-emg-unlock-stuck');
    el.btnEmgRestartShell = document.getElementById('btn-emg-restart-shell');
    el.btnEmgOpenBackup = document.getElementById('btn-emg-open-backup');
    el.btnEmgOpenLogs = document.getElementById('btn-emg-open-logs');

    el.toastContainer = document.getElementById('admin-toast-container');
  }

  function populateTrollDropdown() {
    if (!el.cmdTrollSelect) return;
    el.cmdTrollSelect.innerHTML = ADMIN_TROLLS.map(t =>
      `<option value="${escapeHtml(t.id)}">${escapeHtml(t.label)}</option>`
    ).join('');
  }

  function setAuthFeedback(message, kind) {
    if (!el.authFeedback) return;
    if (!message) {
      el.authFeedback.style.display = 'none';
      return;
    }
    el.authFeedback.textContent = message;
    el.authFeedback.className = 'admin-auth-feedback' + (kind ? ` is-${kind}` : '');
    el.authFeedback.style.display = 'block';
  }

  function applyDemoPresentationCleanup() {
    const isDemo = Boolean(state.isDemoPresentation);
    if (el.cardFleetTroll) el.cardFleetTroll.style.display = isDemo ? 'none' : '';
    if (el.btnCmdAd) el.btnCmdAd.style.display = isDemo ? 'none' : '';
    if (el.cardEmgCloseAds) el.cardEmgCloseAds.style.display = isDemo ? 'none' : '';

    if (el.grantTypeSelect) {
      const opts = el.grantTypeSelect.querySelectorAll('option');
      opts.forEach(opt => {
        if (opt.value === 'troll_one' || opt.value === 'troll_all') {
          opt.hidden = isDemo;
          opt.disabled = isDemo;
          opt.style.display = isDemo ? 'none' : '';
        }
      });
      if (isDemo && (el.grantTypeSelect.value === 'troll_one' || el.grantTypeSelect.value === 'troll_all')) {
        el.grantTypeSelect.value = 'monthly';
      }
    }

    if (el.btnAdminDemoList) {
      el.btnAdminDemoList.forEach(btn => {
        const action = (btn.getAttribute('data-demo-action') || '').trim().toLowerCase();
        if (DEMO_HIDDEN_ACTIONS.has(action)) {
          btn.style.display = isDemo ? 'none' : '';
        }
      });
    }
  }

  function renderVaultIntegrity() {
    const v = state.vaultIntegrity || {};
    if (el.vaultAlgoVal) el.vaultAlgoVal.textContent = v.algorithm || 'AES-256-GCM + DPAPI-HKDF';
    if (el.vaultEpochVal) el.vaultEpochVal.textContent = String(v.epoch ?? 0);
    if (el.vaultAclVal) el.vaultAclVal.textContent = v.aclHardened ? 'Utwardzone' : 'Standardowe';
    if (el.vaultTamperVal) {
      el.vaultTamperVal.textContent = v.tamperDetected
        ? `ALERT: ${v.lastTamperReason || 'Wykryto manipulację'}`
        : 'OK (Brak manipulacji)';
      el.vaultTamperVal.style.color = v.tamperDetected ? 'var(--zsa-danger)' : '';
    }
  }

  function renderViewMode() {
    const active = Boolean(state.isAdminSessionActive);
    if (el.loginView) el.loginView.style.display = active ? 'none' : 'flex';
    if (el.panelView) el.panelView.style.display = active ? 'flex' : 'none';

    applyDemoPresentationCleanup();
    if (active) {
      updateCountdown();
      renderDevices();
      renderSettingsInputs();
      renderVaultIntegrity();
    } else if (el.totpInput) {
      el.totpInput.focus();
    }
  }

  function updateCountdown() {
    if (!el.countdownText || !el.countdownBadge) return;
    if (!state.isAdminSessionActive || !state.adminSessionExpiresAt) {
      el.countdownText.textContent = '15:00';
      el.countdownBadge.classList.remove('is-expiring');
      return;
    }
    const expMs = new Date(state.adminSessionExpiresAt).getTime();
    const diffSec = Math.max(0, Math.floor((expMs - Date.now()) / 1000));
    const mm = Math.floor(diffSec / 60);
    const ss = diffSec % 60;
    el.countdownText.textContent = `${mm < 10 ? '0' : ''}${mm}:${ss < 10 ? '0' : ''}${ss}`;
    el.countdownBadge.classList.toggle('is-expiring', diffSec <= 120);

    if (diffSec === 0 && state.isAdminSessionActive) {
      state.isAdminSessionActive = false;
      state.adminSessionExpiresAt = null;
      setAuthFeedback('Sesja administratora wygasła po 15 minutach. Zaloguj się ponownie kodem 2FA.', 'info');
      renderViewMode();
    }
  }

  function switchTab(tabId) {
    state.activeTab = tabId;
    el.tabBtns.forEach(btn => {
      const isAct = btn.getAttribute('data-admin-tab') === tabId;
      btn.classList.toggle('active', isAct);
      btn.setAttribute('aria-selected', isAct ? 'true' : 'false');
    });
    el.panes.forEach(pane => {
      pane.classList.toggle('active', pane.id === `admin-tab-${tabId}`);
    });
    if (tabId === 'demo' && state.isAdminSessionActive) {
      window.ZsaBridge.send('admin_get_block_reports', {});
    }
  }

  function formatReportDate(iso) {
    if (!iso) return '—';
    try {
      const d = new Date(iso);
      if (isNaN(d.getTime())) return String(iso);
      return d.toLocaleString('pl-PL', { dateStyle: 'short', timeStyle: 'short' });
    } catch (e) {
      return String(iso);
    }
  }

  function renderBlockReports() {
    const reports = Array.isArray(state.blockReports) ? state.blockReports : [];
    if (el.adminReportsPill) {
      el.adminReportsPill.textContent = `${reports.length} zgłoszeń`;
    }
    if (!el.adminBlockReportsTbody) return;
    if (reports.length === 0) {
      el.adminBlockReportsTbody.innerHTML = '<tr><td colspan="5" class="admin-empty-cell">Brak zgłoszonych serwisów lub aplikacji do zablokowania.</td></tr>';
      return;
    }
    const catLabels = {
      AI: 'AI',
      GAME: 'Gra',
      TORRENT: 'Torrent',
      BYPASS: 'Obejście',
      OTHER: 'Inne'
    };
    el.adminBlockReportsTbody.innerHTML = reports.map(r => {
      const cat = String(r.category || 'OTHER').toUpperCase();
      const catText = catLabels[cat] || cat;
      return `
        <tr>
          <td><strong>${escapeHtml(r.serviceName || '—')}</strong></td>
          <td><span class="plan-pill">${escapeHtml(catText)}</span></td>
          <td>${escapeHtml(r.reason || '—')}</td>
          <td>${escapeHtml(r.reporterStation || 'Nieznane')}</td>
          <td class="tabular-nums">${escapeHtml(formatReportDate(r.createdAt || r.timestamp))}</td>
        </tr>
      `;
    }).join('');
  }

  function getDeviceDisplayName(d) {
    if (!d) return '';
    return d.stationDisplayName || d.hostName || d.deviceId || '';
  }

  function setSelectedTarget(deviceId) {
    state.selectedDeviceId = deviceId || 'ALL';
    if (el.fleetTargetLabel) {
      if (state.selectedDeviceId === 'ALL') {
        el.fleetTargetLabel.textContent = 'WSZYSTKIE PC (ALL)';
      } else {
        const dev = state.devices.find(d => d.deviceId === state.selectedDeviceId);
        el.fleetTargetLabel.textContent = dev
          ? `${getDeviceDisplayName(dev)} (${dev.studentName || 'Uczeń'})`
          : state.selectedDeviceId;
      }
    }
    if (el.grantTargetSelect) {
      el.grantTargetSelect.value = state.selectedDeviceId;
    }
    renderDevices();
  }

  function syncGrantTargetDropdown() {
    if (!el.grantTargetSelect) return;
    const prev = el.grantTargetSelect.value || state.selectedDeviceId || 'ALL';
    const opts = ['<option value="ALL">WSZYSTKIE KOMPUTERY (ALL)</option>'];
    for (const d of state.devices) {
      const id = d.deviceId || '';
      if (!id) continue;
      const status = d.online ? 'ONLINE' : 'OFFLINE';
      const label = `[${status}] ${getDeviceDisplayName(d)} — ${d.studentName || 'Uczeń ZSA'}`;
      opts.push(`<option value="${escapeHtml(id)}">${escapeHtml(label)}</option>`);
    }
    el.grantTargetSelect.innerHTML = opts.join('');
    el.grantTargetSelect.value = state.devices.some(d => d.deviceId === prev) ? prev : 'ALL';
  }

  function renderDevices() {
    const query = (el.fleetSearch ? el.fleetSearch.value : '').trim().toLowerCase();
    const list = state.devices.filter(d => {
      if (!query) return true;
      const hay = `${d.stationDisplayName || ''} ${d.roomNumber || ''} ${d.hostName || ''} ${d.studentName || ''} ${d.deviceId || ''} ${d.activeApp || ''}`.toLowerCase();
      return hay.includes(query);
    });

    const onlineCount = state.devices.filter(d => Boolean(d.online)).length;
    if (el.fleetOnlinePill) el.fleetOnlinePill.textContent = `${onlineCount} online`;
    if (el.fleetStatOnline) el.fleetStatOnline.textContent = String(onlineCount);
    if (el.fleetStatTotal) el.fleetStatTotal.textContent = String(state.devices.length);

    if (!el.fleetTbody) return;
    if (list.length === 0) {
      el.fleetTbody.innerHTML = '<tr><td colspan="8" class="admin-empty-cell">Brak pasujących stanowisk. Kliknij „Odśwież flotę”.</td></tr>';
      return;
    }

    el.fleetTbody.innerHTML = list.map(d => {
      const id = d.deviceId || '';
      const isSelected = state.selectedDeviceId === id;
      const planRaw = (d.plan || (d.isUltra ? 'ultra' : (d.isMax ? 'max' : 'free'))).toLowerCase();
      const planClass = d.isUltra || planRaw.includes('ultra')
        ? 'is-ultra'
        : (d.isMax || planRaw.includes('max')
          ? 'is-max'
          : (planRaw !== 'free' ? 'is-premium' : ''));
      const planLabel = d.isUltra || planRaw.includes('ultra')
        ? 'ULTRA'
        : (d.isMax || planRaw.includes('max') ? 'MAX' : planRaw.toUpperCase());
      const primaryName = getDeviceDisplayName(d);
      const showSubHost = d.stationDisplayName && d.hostName && d.stationDisplayName !== d.hostName;
      const roomTag = d.roomNumber && !primaryName.toLowerCase().includes(`sala ${String(d.roomNumber).toLowerCase()}`)
        ? `<span class="station-room-badge">Sala ${escapeHtml(d.roomNumber)}</span>`
        : '';
      return `
        <tr data-device-id="${escapeHtml(id)}" class="${isSelected ? 'is-selected' : ''}">
          <td>
            <span class="status-pill ${d.online ? 'online' : 'offline'}">
              ${d.online ? 'ONLINE' : 'OFFLINE'}
            </span>
          </td>
          <td>
            <div class="fleet-station-cell">
              <strong class="fleet-station-name">${escapeHtml(primaryName)}</strong>
              ${roomTag}
              ${showSubHost ? `<div class="fleet-station-sub">${escapeHtml(d.hostName)}</div>` : ''}
            </div>
          </td>
          <td>${escapeHtml(d.studentName || 'Uczeń ZSA')}</td>
          <td>${escapeHtml(d.activeApp || '—')}</td>
          <td><span class="plan-pill ${planClass}">${escapeHtml(planLabel)}</span></td>
          <td class="tabular-nums">${Number(d.points) || 0}</td>
          <td class="tabular-nums">${Number(d.strikes) || 0}</td>
          <td>
            <button type="button" class="zsa-btn zsa-btn-secondary zsa-btn-sm btn-select-device" data-device-id="${escapeHtml(id)}">
              ${isSelected ? 'Wybrany' : 'Wybierz'}
            </button>
          </td>
        </tr>
      `;
    }).join('');

    el.fleetTbody.querySelectorAll('tr[data-device-id]').forEach(row => {
      row.onclick = () => setSelectedTarget(row.getAttribute('data-device-id'));
    });
  }

  function renderSettingsInputs() {
    const s = state.settings || {};
    if (el.setGithubRepo && document.activeElement !== el.setGithubRepo) {
      el.setGithubRepo.value = s.gitHubRepo || '';
    }
    if (el.setVeyonKeyword && document.activeElement !== el.setVeyonKeyword) {
      el.setVeyonKeyword.value = s.veyonApprovalKeyword || 'Wszystko OK';
    }
    if (el.setTeacherWebhook && document.activeElement !== el.setTeacherWebhook) {
      el.setTeacherWebhook.value = s.teacherWebhookUrl || '';
    }
    if (el.setWeakPcMode) el.setWeakPcMode.checked = Boolean(s.weakPcPerformanceMode);
    if (el.setAutoOptimizeBloat) el.setAutoOptimizeBloat.checked = Boolean(s.autoOptimizeWindowsBloat);
    if (el.setOptimizeKillOneDrive) el.setOptimizeKillOneDrive.checked = Boolean(s.optimizeKillOneDrive);
    if (el.setAllowSystemProxy) el.setAllowSystemProxy.checked = Boolean(s.allowSystemProxyForCloud);
  }

  function applyStateSnapshot(snapshot) {
    if (!snapshot) return;
    if (typeof snapshot.isDemoPresentation === 'boolean') {
      state.isDemoPresentation = snapshot.isDemoPresentation;
    }
    if (typeof snapshot.isAdminSessionActive === 'boolean') {
      const wasActive = state.isAdminSessionActive;
      state.isAdminSessionActive = snapshot.isAdminSessionActive;
      if (!wasActive && state.isAdminSessionActive) {
        window.ZsaBridge.send('admin_refresh_devices', {});
      }
    }
    if (snapshot.adminSessionExpiresAt !== undefined) {
      state.adminSessionExpiresAt = snapshot.adminSessionExpiresAt;
    }
    if (snapshot.vaultIntegrity && typeof snapshot.vaultIntegrity === 'object') {
      state.vaultIntegrity = Object.assign({}, state.vaultIntegrity, snapshot.vaultIntegrity);
    }
    if (snapshot.settings) {
      const s = snapshot.settings;
      if (s.billingServerUrl !== undefined) state.settings.billingServerUrl = s.billingServerUrl || DEFAULT_BILLING_URL;
      if (s.gitHubRepo !== undefined || s.GitHubRepo !== undefined) {
        state.settings.gitHubRepo = s.gitHubRepo ?? s.GitHubRepo ?? '';
      }
      if (s.veyonApprovalKeyword !== undefined || s.VeyonApprovalKeyword !== undefined) {
        state.settings.veyonApprovalKeyword = s.veyonApprovalKeyword ?? s.VeyonApprovalKeyword ?? 'Wszystko OK';
      }
      if (s.teacherWebhookUrl !== undefined || s.TeacherWebhookUrl !== undefined) {
        state.settings.teacherWebhookUrl = s.teacherWebhookUrl ?? s.TeacherWebhookUrl ?? '';
      }
      if (s.weakPcPerformanceMode !== undefined || s.WeakPcPerformanceMode !== undefined) {
        state.settings.weakPcPerformanceMode = Boolean(s.weakPcPerformanceMode ?? s.WeakPcPerformanceMode);
      }
      if (s.autoOptimizeWindowsBloat !== undefined || s.AutoOptimizeWindowsBloat !== undefined) {
        state.settings.autoOptimizeWindowsBloat = Boolean(s.autoOptimizeWindowsBloat ?? s.AutoOptimizeWindowsBloat);
      }
      if (s.optimizeKillOneDrive !== undefined || s.OptimizeKillOneDrive !== undefined) {
        state.settings.optimizeKillOneDrive = Boolean(s.optimizeKillOneDrive ?? s.OptimizeKillOneDrive);
      }
      if (s.allowSystemProxyForCloud !== undefined || s.AllowSystemProxyForCloud !== undefined) {
        state.settings.allowSystemProxyForCloud = Boolean(s.allowSystemProxyForCloud ?? s.AllowSystemProxyForCloud);
      }
    }
    renderViewMode();
  }

  function submitAdminLogin() {
    if (state.isSubmittingLogin || !el.totpInput) return;
    const code = el.totpInput.value.replace(/\D/g, '').slice(0, 6);
    el.totpInput.value = code;
    if (code.length !== 6) {
      setAuthFeedback('Wpisz pełny 6-cyfrowy kod z Google Authenticator.', '');
      return;
    }
    state.isSubmittingLogin = true;
    if (el.btnLoginSubmit) el.btnLoginSubmit.disabled = true;
    setAuthFeedback('Weryfikacja kodu TOTP z serwerem Cloudflare...', 'info');
    window.ZsaBridge.send('admin_login', { code: code });
  }

  function sendFleetCommand(commandType, payload, logSummary) {
    const targetDeviceId = state.selectedDeviceId || 'ALL';
    window.ZsaBridge.send('admin_send_command', {
      targetDeviceId: targetDeviceId,
      commandType: commandType,
      payload: payload || {}
    });
    const msg = logSummary || `Wysłano ${commandType} -> ${targetDeviceId}`;
    addLog(msg, true);
    showToast(msg, false);
  }

  function bindEvents() {
    if (el.totpInput) {
      el.totpInput.oninput = () => {
        const clean = el.totpInput.value.replace(/\D/g, '').slice(0, 6);
        el.totpInput.value = clean;
        if (clean.length === 6) {
          submitAdminLogin();
        }
      };
    }

    if (el.loginForm) {
      el.loginForm.onsubmit = (e) => {
        e.preventDefault();
        submitAdminLogin();
      };
    }

    if (el.btnGateClose) el.btnGateClose.onclick = () => window.ZsaBridge.send('close_window', {});
    if (el.btnClose) el.btnClose.onclick = () => window.ZsaBridge.send('close_window', {});

    if (el.btnLogout) {
      el.btnLogout.onclick = () => {
        window.ZsaBridge.send('admin_logout', {});
        state.isAdminSessionActive = false;
        state.adminSessionExpiresAt = null;
        if (el.totpInput) el.totpInput.value = '';
        setAuthFeedback('Wylogowano administratora. Sesja RAM i token zostały unieważnione.', 'info');
        renderViewMode();
      };
    }

    el.tabBtns.forEach(btn => {
      btn.onclick = () => switchTab(btn.getAttribute('data-admin-tab') || 'fleet');
    });

    if (el.fleetSearch) el.fleetSearch.oninput = renderDevices;
    if (el.btnFleetSelectAll) el.btnFleetSelectAll.onclick = () => setSelectedTarget('ALL');
    if (el.btnFleetRefresh) {
      el.btnFleetRefresh.onclick = () => {
        window.ZsaBridge.send('admin_refresh_devices', {});
        showToast('Odświeżanie listy stanowisk online...', false);
      };
    }

    // Fleet commands
    if (el.btnCmdTroll) {
      el.btnCmdTroll.onclick = () => {
        const trollType = el.cmdTrollSelect ? el.cmdTrollSelect.value : 'fps1';
        sendFleetCommand('admin_troll', { trollType: trollType }, `Troll [${trollType}] -> ${state.selectedDeviceId}`);
      };
    }

    if (el.btnCmdMessage) {
      el.btnCmdMessage.onclick = () => {
        const text = el.cmdMsgText ? el.cmdMsgText.value.trim() : '';
        if (!text) { showToast('Wpisz treść komunikatu.', true); return; }
        sendFleetCommand('admin_message', { text: text, title: 'Komunikat Administratora ZSA OS' }, `Powiadomienie -> ${state.selectedDeviceId}: "${text}"`);
        if (el.cmdMsgText) el.cmdMsgText.value = '';
      };
    }

    if (el.btnCmdHelp) {
      el.btnCmdHelp.onclick = () => {
        const text = el.cmdMsgText ? el.cmdMsgText.value.trim() : '';
        if (!text) { showToast('Wpisz treść pomocy dla ucznia.', true); return; }
        sendFleetCommand('admin_help', { text: text, title: 'Pomoc Administratora / Nauczyciela' }, `Pomoc -> ${state.selectedDeviceId}: "${text}"`);
        if (el.cmdMsgText) el.cmdMsgText.value = '';
      };
    }

    if (el.cmdOpenPreset && el.cmdOpenUrl) {
      el.cmdOpenPreset.onchange = () => {
        el.cmdOpenUrl.style.display = el.cmdOpenPreset.value === 'custom' ? 'block' : 'none';
      };
    }

    if (el.btnCmdOpen) {
      el.btnCmdOpen.onclick = () => {
        const preset = el.cmdOpenPreset ? el.cmdOpenPreset.value : 'exam';
        const target = preset === 'custom' ? (el.cmdOpenUrl ? el.cmdOpenUrl.value.trim() : '') : preset;
        if (!target) { showToast('Podaj poprawny adres URL (https://...).', true); return; }
        sendFleetCommand('admin_open', { target: target }, `Otwórz [${target}] -> ${state.selectedDeviceId}`);
      };
    }

    el.btnCmdAllowList.forEach(btn => {
      btn.onclick = () => {
        const mins = parseInt(btn.getAttribute('data-minutes') || '15', 10);
        sendFleetCommand('teacher_allow', { durationMinutes: mins }, `Zezwól (Wszystko OK) ${mins} min -> ${state.selectedDeviceId}`);
      };
    });

    if (el.btnCmdAd) {
      el.btnCmdAd.onclick = () => {
        sendFleetCommand('admin_ad', {}, `Wyświetl reklamę -> ${state.selectedDeviceId}`);
      };
    }

    if (el.btnCmdOta) {
      el.btnCmdOta.onclick = () => {
        sendFleetCommand('admin_ota_update', {}, `Wymuś aktualizację OTA -> ${state.selectedDeviceId}`);
      };
    }

    // ECDSA Signed Grant
    if (el.grantTypeSelect && el.grantAmountInput) {
      el.grantTypeSelect.onchange = () => {
        if (el.grantTypeSelect.value === 'coins' && Number(el.grantAmountInput.value) < 50) {
          el.grantAmountInput.value = '500';
        } else if (el.grantTypeSelect.value !== 'coins') {
          el.grantAmountInput.value = '1';
        }
      };
    }

    if (el.grantForm) {
      el.grantForm.onsubmit = (e) => {
        e.preventDefault();
        const targetDeviceId = el.grantTargetSelect ? el.grantTargetSelect.value : 'ALL';
        const grantType = el.grantTypeSelect ? el.grantTypeSelect.value : 'monthly';
        const amount = Math.max(1, parseInt(el.grantAmountInput ? el.grantAmountInput.value : '1', 10) || 1);
        const durationMinutes = Math.max(1, parseInt(el.grantDurationSelect ? el.grantDurationSelect.value : '43200', 10) || 43200);
        const reason = (el.grantReasonInput ? el.grantReasonInput.value.trim() : '') || 'Pakiet administracyjny ZSA OS';

        window.ZsaBridge.send('admin_grant', {
          targetDeviceId: targetDeviceId,
          grantType: grantType,
          amount: amount,
          durationMinutes: durationMinutes,
          reason: reason
        });
        addLog(`Zlecono podpis ECDSA: ${grantType} x${amount} (${durationMinutes} min) -> ${targetDeviceId}`, true);
        showToast('Wysyłanie podpisanego pakietu ECDSA...', false);
      };
    }

    if (el.btnClearLog) {
      el.btnClearLog.onclick = () => {
        state.logs = [];
        renderLogs();
      };
    }

    // System & Security Tab
    if (el.btnExitWindows) {
      el.btnExitWindows.onclick = () => {
        window.ZsaBridge.send('admin_exit_windows', {});
        showToast('Zamykanie nakładki i powrót do Windows...', false);
      };
    }

    if (el.btnUninstaller) {
      el.btnUninstaller.onclick = () => {
        window.ZsaBridge.send('admin_launch_uninstaller', {});
        showToast('Uruchamianie ZSA_OS_Uninstaller.exe...', false);
      };
    }

    if (el.btnCheckOta) {
      el.btnCheckOta.onclick = () => {
        window.ZsaBridge.send('admin_check_ota', {});
        showToast('Sprawdzanie aktualizacji GitHub OTA...', false);
      };
    }

    if (el.btnOpenTeacher) {
      el.btnOpenTeacher.onclick = () => {
        const base = (state.settings.billingServerUrl || DEFAULT_BILLING_URL).replace(/\/+$/, '');
        window.ZsaBridge.send('open_external_url', { url: `${base}/teacher` });
        showToast('Otwieranie cichego panelu nauczyciela (/teacher)...', false);
      };
    }

    if (el.btnOpenAdmin) {
      el.btnOpenAdmin.onclick = () => {
        const base = (state.settings.billingServerUrl || DEFAULT_BILLING_URL).replace(/\/+$/, '');
        window.ZsaBridge.send('open_external_url', { url: `${base}/admin` });
        showToast('Otwieranie Portalu Administratora (/admin)...', false);
      };
    }

    if (el.btnSysGotoTest) {
      el.btnSysGotoTest.onclick = () => {
        switchTab('demo');
      };
    }

    if (el.btnInspectVault) {
      el.btnInspectVault.onclick = () => {
        window.ZsaBridge.send('admin_inspect_vault', {});
        addLog('Zlecono inspekcję zaszyfrowanej bazy (2FA).', true);
      };
    }

    if (el.btnOptimizePc) {
      el.btnOptimizePc.onclick = () => {
        window.ZsaBridge.send('admin_optimize_pc', {});
        addLog('Uruchomiono Optymalizator PC ZSA OS 9.4.3.', true);
        showToast('Optymalizowanie systemu Windows...', false);
      };
    }

    const closeVaultModal = () => {
      if (el.vaultModal) el.vaultModal.style.display = 'none';
    };
    if (el.btnVaultModalClose) el.btnVaultModalClose.onclick = closeVaultModal;
    if (el.btnVaultModalOk) el.btnVaultModalOk.onclick = closeVaultModal;

    if (el.settingsForm) {
      el.settingsForm.onsubmit = (e) => {
        e.preventDefault();
        const payload = {
          gitHubRepo: el.setGithubRepo ? el.setGithubRepo.value.trim() : '',
          veyonApprovalKeyword: el.setVeyonKeyword ? el.setVeyonKeyword.value.trim() : 'Wszystko OK',
          teacherWebhookUrl: el.setTeacherWebhook ? el.setTeacherWebhook.value.trim() : '',
          weakPcPerformanceMode: el.setWeakPcMode ? Boolean(el.setWeakPcMode.checked) : false,
          autoOptimizeWindowsBloat: el.setAutoOptimizeBloat ? Boolean(el.setAutoOptimizeBloat.checked) : true,
          optimizeKillOneDrive: el.setOptimizeKillOneDrive ? Boolean(el.setOptimizeKillOneDrive.checked) : false,
          allowSystemProxyForCloud: el.setAllowSystemProxy ? Boolean(el.setAllowSystemProxy.checked) : false
        };
        Object.assign(state.settings, payload);
        window.ZsaBridge.send('admin_save_settings', payload);
        addLog('Zapisano ustawienia OTA, Optymalizacji PC & Bezpieczeństwa.', true);
        showToast('Ustawienia bezpieczeństwa i wydajności zapisane.', false);
      };
    }

    if (el.testLauncherForm) {
      el.testLauncherForm.onsubmit = (e) => {
        e.preventDefault();
        const subject = el.adminTestSubject ? el.adminTestSubject.value : 'INF.03';
        const questionCount = Math.max(3, Math.min(30, parseInt(el.adminTestQcount ? el.adminTestQcount.value : '5', 10) || 5));
        const timerSecondsPerQuestion = Math.max(0, parseInt(el.adminTestTimer ? el.adminTestTimer.value : '0', 10) || 0);
        window.ZsaBridge.send('admin_start_test', {
          subject: subject,
          questionCount: questionCount,
          timerSecondsPerQuestion: timerSecondsPerQuestion
        });
        addLog(`Uruchomiono test: ${subject} (${questionCount} pyt., timer: ${timerSecondsPerQuestion > 0 ? timerSecondsPerQuestion + 's' : 'brak'})`, true);
        showToast('Uruchamianie testu ZSA OS 9.4.3...', false);
      };
    }

    // Testy / Demo & Blocklist Reports bindings (v9.4.3)
    if (el.btnAdminDemoList) {
      el.btnAdminDemoList.forEach(btn => {
        btn.onclick = () => {
          const action = btn.getAttribute('data-demo-action') || '';
          if (!action) return;
          window.ZsaBridge.send('admin_trigger_demo', { action: action });
          addLog(`Testy / Demo: wywołano [${action}]`, true);
          showToast(`Uruchomiono procedurę testową: ${action}`, false);
        };
      });
    }
    if (el.btnAdminRefreshReports) {
      el.btnAdminRefreshReports.onclick = () => {
        window.ZsaBridge.send('admin_get_block_reports', {});
        showToast('Pobieranie zgłoszeń blokad z serwera...', false);
      };
    }

    // Panel Awaryjny (2FA-only)
    if (el.btnEmgExitWindows) {
      el.btnEmgExitWindows.onclick = () => {
        window.ZsaBridge.send('admin_exit_windows', {});
        addLog('Panel Awaryjny: Wyjdź do zwykłego Windowsa.', true);
        showToast('Zamykanie nakładki i powrót do zwykłego Windowsa...', false);
      };
    }

    if (el.btnEmgUninstaller) {
      el.btnEmgUninstaller.onclick = () => {
        window.ZsaBridge.send('admin_launch_uninstaller', {});
        addLog('Panel Awaryjny: Uruchomiono Deinstalator.', true);
        showToast('Uruchamianie ZSA_OS_Uninstaller.exe...', false);
      };
    }

    if (el.btnEmgCloseAds) {
      el.btnEmgCloseAds.onclick = () => {
        window.ZsaBridge.send('admin_close_all_ads', {});
        addLog('Panel Awaryjny: Zamknięto wszystkie reklamy.', true);
        showToast('Zamykanie wszystkich okien reklamowych...', false);
      };
    }

    if (el.btnEmgUnlockStuck) {
      el.btnEmgUnlockStuck.onclick = () => {
        window.ZsaBridge.send('admin_unlock_stuck', {});
        addLog('Panel Awaryjny: Odblokowano zawieszone okna / Kontrakt / Egzamin.', true);
        showToast('Odblokowywanie zawieszonych nakładek ZSA OS...', false);
      };
    }

    if (el.btnEmgRestartShell) {
      el.btnEmgRestartShell.onclick = () => {
        window.ZsaBridge.send('admin_restart_shell', {});
        addLog('Panel Awaryjny: Restart powłoki ZSA OS.', true);
        showToast('Restartowanie powłoki ZSA OS 9.4.3...', false);
      };
    }

    if (el.btnEmgOpenBackup) {
      el.btnEmgOpenBackup.onclick = () => {
        window.ZsaBridge.send('admin_open_backup_folder', {});
        addLog('Panel Awaryjny: Otwarto folder kopii zapasowej.', true);
        showToast('Otwieranie folderu kopii zapasowej...', false);
      };
    }

    if (el.btnEmgOpenLogs) {
      el.btnEmgOpenLogs.onclick = () => {
        window.ZsaBridge.send('admin_open_logs', {});
        addLog('Panel Awaryjny: Otwarto logi diagnostyczne.', true);
        showToast('Otwieranie logów diagnostycznych...', false);
      };
    }
  }

  function bindBridgeListeners() {
    window.ZsaBridge.on('state_update', applyStateSnapshot);

    window.ZsaBridge.on('admin_auth_result', (payload) => {
      state.isSubmittingLogin = false;
      if (el.btnLoginSubmit) el.btnLoginSubmit.disabled = false;
      if (!payload) return;

      if (payload.success) {
        state.isAdminSessionActive = true;
        if (payload.expiresAt || payload.expiresAtUtc) {
          state.adminSessionExpiresAt = payload.expiresAt || payload.expiresAtUtc;
        }
        if (el.totpInput) el.totpInput.value = '';
        setAuthFeedback('', '');
        renderViewMode();
        window.ZsaBridge.send('admin_refresh_devices', {});
        window.ZsaBridge.send('admin_get_block_reports', {});
        showToast('Zalogowano jako Administrator (Tryb ULTRA 15 min).', false);
      } else {
        if (el.totpInput) {
          el.totpInput.value = '';
          el.totpInput.focus();
        }
        const msg = payload.message || 'Nieprawidłowy kod Google Authenticator lub przekroczony limit prób.';
        setAuthFeedback(msg, '');
      }
    });

    window.ZsaBridge.on('admin_devices_data', (payload) => {
      if (!payload) return;
      if (Array.isArray(payload.devices)) {
        state.devices = payload.devices;
      }
      if (el.fleetLastUpdated) {
        el.fleetLastUpdated.textContent = `Odświeżono: ${new Date().toLocaleTimeString('pl-PL')}`;
      }
      syncGrantTargetDropdown();
      renderDevices();
    });

    window.ZsaBridge.on('admin_command_result', (payload) => {
      if (!payload) return;
      const msg = payload.message || (payload.success ? 'Komenda zakolejkowana.' : 'Błąd wysyłania komendy.');
      addLog(msg, Boolean(payload.success));
      showToast(msg, !payload.success);
    });

    window.ZsaBridge.on('admin_grant_result', (payload) => {
      if (!payload) return;
      const msg = payload.message || (payload.success ? 'Podpisany pakiet ECDSA został wysłany.' : 'Nie udało się wydać pakietu.');
      addLog(msg, Boolean(payload.success));
      showToast(msg, !payload.success);
    });

    window.ZsaBridge.on('admin_block_reports_data', (payload) => {
      if (!payload) return;
      if (Array.isArray(payload.reports)) {
        state.blockReports = payload.reports;
      }
      if (el.adminReportsUpdated) {
        el.adminReportsUpdated.textContent = `Odświeżono: ${new Date().toLocaleTimeString('pl-PL')}`;
      }
      renderBlockReports();
    });

    window.ZsaBridge.on('admin_vault_inspect_result', (payload) => {
      if (!payload) return;
      if (el.vaultModalBody) {
        el.vaultModalBody.textContent = String(payload.summary || 'Brak danych bazy.');
      }
      if (el.vaultModal) {
        el.vaultModal.style.display = 'flex';
      }
    });

    window.ZsaBridge.on('admin_optimize_pc_result', (payload) => {
      if (!payload) return;
      const msg = String(payload.summary || 'Optymalizacja komputera zakończona.');
      addLog(`Optymalizator PC: ${msg}`, true);
    });

    window.ZsaBridge.on('toast', (payload) => {
      if (payload && payload.message) {
        showToast(payload.message, Boolean(payload.isError));
      }
    });
  }

  function init() {
    cacheDom();
    populateTrollDropdown();
    if (window.ZsaIcons) window.ZsaIcons.hydrate(document);
    bindEvents();
    bindBridgeListeners();
    renderViewMode();

    if (countdownTimer) clearInterval(countdownTimer);
    countdownTimer = setInterval(updateCountdown, 1000);

    window.ZsaBridge.send('get_state', {});
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
