/* ZET — ZSA OS 9.4.2 (Indeks Edition, 100% Polski) */
(function () {
  "use strict";

  const state = {
    sub: {
      hasPro: false,
      isUltra: false,
      isZSendPro: false,
      planId: "free",
      planLabel: "Free",
      planSubtitle: "Limit 150 KB/s · 1 plik naraz",
      stationName: "PC",
      userName: "",
      expiresAtIso: null,
      serverUrl: "https://zsa-os-billing-v8.zsa-os.workers.dev",
      downloadFolder: "",
      zSendProMonthlyUrl: "",
      zSendProAnnualUrl: "",
      ultraMonthlyUrl: "",
      ultraAnnualUrl: ""
    },
    selectedFiles: [],
    pendingMultiFiles: [],
    history: [],
    lastSendResult: null,
    lastRemoteInfo: null,
    lastDownloadPath: "",
    pendingDecryptId: "",
    pendingDecryptCode: "",
    lanStatus: null,
    expiryTimer: null,
    billingCycle: "annual"
  };

  const $ = (id) => document.getElementById(id);

  function postBridge(type, payload) {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage({ type, payload: payload || {} });
    }
  }

  function showToast(msg, kind) {
    const container = $("toastContainer");
    const el = document.createElement("div");
    el.className = "toast" + (kind ? " " + kind : "");
    el.textContent = msg;
    container.appendChild(el);
    setTimeout(() => {
      el.remove();
    }, 3600);
  }

  function formatBytes(bytes) {
    if (!bytes || bytes <= 0) return "0 B";
    const units = ["B", "KB", "MB", "GB"];
    let val = bytes;
    let i = 0;
    while (val >= 1024 && i < units.length - 1) {
      val /= 1024;
      i++;
    }
    return val.toFixed(val >= 10 || i === 0 ? 1 : 2).replace(".", ",") + " " + units[i];
  }

  function formatCodeDisplay(code) {
    const clean = String(code || "").replace(/\D/g, "");
    if (clean.length === 6) return clean.slice(0, 3) + " " + clean.slice(3);
    return clean;
  }

  function escapeHtml(str) {
    return String(str || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function triggerStampAnimation() {
    const frame = $("codeStampFrame");
    if (!frame) return;
    frame.classList.remove("is-stamped");
    void frame.offsetWidth;
    frame.classList.add("is-stamped");
  }

  /* ==================== TAB NAVIGATION ==================== */
  function checkoutLink(product, cycle) {
    const prefix = product === "ultra" ? "ultra" : "zSendPro";
    const value = state.sub[prefix + (cycle === "annual" ? "AnnualUrl" : "MonthlyUrl")];
    try {
      const url = new URL(value);
      return url.origin === "https://buy.stripe.com" && !url.username && !url.password ? url.href : "";
    } catch {
      return "";
    }
  }

  function switchTab(tabName) {
    const target = $("tab-" + tabName);
    if (!target) return;
    document.querySelectorAll(".nav-item").forEach((button) => {
      const current = button.dataset.tab === tabName;
      button.classList.toggle("active", current);
      button.setAttribute("aria-selected", current ? "true" : "false");
      if (current) button.setAttribute("aria-current", "page");
      else button.removeAttribute("aria-current");
    });
    document.querySelectorAll(".tab-panel").forEach((panel) => {
      panel.classList.toggle("active", panel === target);
    });
    const workspace = document.querySelector(".workspace");
    if (workspace) workspace.scrollTop = 0;
    if (tabName === "profile") postBridge("get_init_state");
  }

  function renderPlans() {
    const sub = state.sub;
    const annual = state.billingCycle === "annual";
    const activePlan = sub.isUltra ? "ultra" : sub.hasPro ? "pro" : "free";

    document.querySelectorAll("[data-billing-cycle]").forEach((btn) => {
      btn.classList.toggle("active", btn.dataset.billingCycle === state.billingCycle);
    });

    const proMeta = $("zetProPriceMeta");
    const proPrice = $("zetProPrice");
    const proCaption = $("zetProCaption");
    if (proMeta) proMeta.classList.toggle("is-hidden", !annual);
    if (proPrice) proPrice.textContent = annual ? "5,99 zł" : "9,99 zł";
    if (proCaption) proCaption.textContent = annual ? "Rozliczane rocznie: 71,88 zł / rok" : "Rozliczane co miesiąc";

    const ultraMeta = $("zetUltraPriceMeta");
    const ultraPrice = $("zetUltraPrice");
    const ultraCaption = $("zetUltraCaption");
    if (ultraMeta) ultraMeta.classList.toggle("is-hidden", !annual);
    if (ultraPrice) ultraPrice.textContent = annual ? "35,99 zł" : "59,99 zł";
    if (ultraCaption) ultraCaption.textContent = annual ? "Rozliczane rocznie: 431,88 zł / rok" : "Rozliczane co miesiąc";

    document.querySelectorAll("[data-plan-card]").forEach((card) => {
      card.classList.toggle("is-current-plan", card.dataset.planCard === activePlan);
    });

    const freeBtn = $("btnPlanFree");
    if (freeBtn) {
      freeBtn.disabled = true;
      freeBtn.textContent = activePlan === "free" ? "Twój domyślny plan" : "W ramach planu";
    }

    let anyUnavailable = false;
    document.querySelectorAll("[data-checkout]").forEach((button) => {
      const product = button.dataset.checkout;
      button.dataset.cycle = state.billingCycle;
      const cycle = state.billingCycle;
      const isUltraBtn = product === "ultra";
      const isIncluded = !isUltraBtn && sub.isUltra;
      const isAlreadyPro = !isUltraBtn && sub.hasPro && !sub.isUltra;
      const isAlreadyUltra = isUltraBtn && sub.isUltra;
      const url = checkoutLink(product, cycle);
      const defaultLabel = isUltraBtn ? "Wybierz ZSA ULTRA" : "Wybierz ZET PRO";

      if (isAlreadyUltra || isAlreadyPro) {
        button.disabled = true;
        button.textContent = "Aktywny plan";
        button.title = "";
      } else if (isIncluded) {
        button.disabled = true;
        button.textContent = "W pakiecie ZSA ULTRA";
        button.title = "";
      } else if (!url) {
        anyUnavailable = true;
        button.disabled = true;
        button.title = "Płatności Stripe (Karta / Przelewy24) wymagają aktywnego adresu bramki";
        button.textContent = defaultLabel;
      } else {
        button.disabled = false;
        button.title = "Płatność Stripe: Karta · Przelewy24";
        button.textContent = defaultLabel;
      }
    });

    const statusEl = $("checkoutStatus");
    if (statusEl) {
      statusEl.hidden = sub.isUltra || !anyUnavailable;
      statusEl.textContent = "Płatności online przez Stripe (Karta / Przelewy24) wymagają aktywnego adresu bramki. Poniżej możesz aktywować klucz licencyjny ECDSA.";
    }
  }

  function applySubscriptionUi() {
    const sub = state.sub;
    const planDisplay = sub.isUltra ? "ZSA ULTRA All-in-One" : sub.hasPro ? "ZET PRO" : "Free";

    $("profileUser").textContent = sub.userName || "—";
    $("profileStation").textContent = sub.stationName || "—";
    $("profilePlan").textContent = planDisplay;
    $("profilePlan").classList.toggle("plan-active-pro", !!sub.hasPro);

    const expiry = sub.expiresAtIso ? new Date(sub.expiresAtIso) : null;
    const hasValidExpiry = expiry && !Number.isNaN(expiry.getTime());
    $("profileExpiry").textContent = hasValidExpiry ? expiry.toLocaleDateString("pl-PL") : (sub.hasPro ? "Bezterminowo" : "—");

    const chip = $("headerPlanChip");
    if (chip) {
      chip.textContent = sub.isUltra ? "ZSA ULTRA" : sub.hasPro ? "ZET PRO" : "FREE";
      chip.classList.toggle("is-pro", !!sub.hasPro);
    }

    $("btnPickFiles").textContent = "Wybierz pliki";
    $("encProTag").textContent = sub.hasPro ? "" : "PRO";
    $("lanProTag").textContent = sub.hasPro ? "" : "PRO";
    $("receiveFolderText").textContent = sub.downloadFolder || "Pobrane";
    renderPlans();
  }

  /* ==================== FILE SELECTION & FREE MULTI-FILE RULE ==================== */
  function handleIncomingFiles(files) {
    if (!Array.isArray(files) || files.length === 0) return;

    const map = new Map();
    state.selectedFiles.forEach((f) => map.set(f.path.toLowerCase(), f));
    files.forEach((f) => map.set(f.path.toLowerCase(), f));
    const merged = Array.from(map.values());

    if (!state.sub.hasPro && merged.length >= 2) {
      state.pendingMultiFiles = merged;
      $("multiFileMessage").textContent =
        "Plan Free obsługuje 1 plik naraz (do 10 MB). Możesz wysłać pierwszy plik po kolei albo przejść na ZET PRO / ZSA ULTRA.";
      $("multiFileModal").classList.remove("hidden");
      return;
    }

    state.selectedFiles = merged;
    renderSelectedFiles();
    switchTab("send");
  }

  function renderSelectedFiles() {
    const card = $("selectedFilesCard");
    const list = $("selectedFilesList");
    const files = state.selectedFiles;

    if (files.length === 0) {
      card.classList.add("hidden");
      return;
    }

    card.classList.remove("hidden");
    const totalBytes = files.reduce((acc, f) => acc + (f.sizeBytes || 0), 0);
    const zipHint = files.length > 1 ? " · Automatyczna paczka ZIP" : "";
    $("selectedFilesTitle").textContent = "Wybrane pliki (" + files.length + ")";
    $("selectedFilesMeta").textContent = "Łączny rozmiar: " + formatBytes(totalBytes) + zipHint;

    list.innerHTML = "";
    files.forEach((f, idx) => {
      const li = document.createElement("li");
      li.className = "file-row";
      li.innerHTML =
        '<span class="file-row-name">' + escapeHtml(f.name) + "</span>" +
        '<span class="file-row-right"><span class="muted">' + formatBytes(f.sizeBytes) + "</span>" +
        '<button type="button" class="file-remove" data-idx="' + idx + '" title="Usuń">✕</button></span>';
      list.appendChild(li);
    });

    list.querySelectorAll(".file-remove").forEach((btn) => {
      btn.addEventListener("click", () => {
        const idx = Number(btn.dataset.idx);
        state.selectedFiles.splice(idx, 1);
        renderSelectedFiles();
      });
    });
  }

  /* ==================== CLOUD SEND & LAN TURBO ==================== */
  function startCloudSend() {
    if (state.selectedFiles.length === 0) {
      showToast("Najpierw wybierz plik do wysłania.", "err");
      return;
    }

    if (!state.sub.hasPro && state.selectedFiles.length > 1) {
      handleIncomingFiles(state.selectedFiles);
      return;
    }

    let password = "";
    if ($("chkEncrypt").checked) {
      if (!state.sub.hasPro) {
        openProfile();
        return;
      }
      password = $("txtSendPassword").value || "";
      if (password.length < 3) {
        showToast("Wpisz hasło AES-256 (min. 3 znaki) lub wyłącz szyfrowanie.", "err");
        return;
      }
    }

    $("sendResultCard").classList.add("hidden");
    $("sendProgressCard").classList.remove("hidden");
    $("sendProgressFill").style.width = "8%";
    $("sendProgressStatus").textContent = "Przygotowywanie plików...";
    $("sendSpeedBadge").textContent = state.sub.hasPro ? "Bez limitu" : "150 KB/s — Free";
    $("sendSpeedBadge").classList.toggle("unlimited", state.sub.hasPro);
    $("btnSendCloud").disabled = true;

    postBridge("send_files", {
      paths: state.selectedFiles.map((f) => f.path),
      password
    });
  }

  function startLanTurbo() {
    if (!state.sub.hasPro) {
      showToast("Tryb LAN Turbo Direct wymaga ZET PRO lub ZSA ULTRA.", "err");
      openProfile();
      return;
    }
    if (state.selectedFiles.length === 0) {
      showToast("Wybierz plik(i) przed uruchomieniem LAN Turbo.", "err");
      return;
    }

    let password = "";
    if ($("chkEncrypt").checked) {
      password = $("txtSendPassword").value || "";
      if (password.length < 3) {
        showToast("Wpisz hasło AES-256 (min. 3 znaki) lub wyłącz szyfrowanie.", "err");
        return;
      }
    }

    postBridge("start_lan_turbo", {
      paths: state.selectedFiles.map((f) => f.path),
      password
    });
  }

  function renderSendResult(res) {
    $("sendProgressCard").classList.add("hidden");
    $("btnSendCloud").disabled = false;

    if (!res || !res.ok) {
      showToast((res && res.error) || "Nie udało się wysłać pliku.", "err");
      return;
    }

    state.lastSendResult = res;
    $("sendResultCard").classList.remove("hidden");
    $("resultCodeDisplay").textContent = formatCodeDisplay(res.code);
    triggerStampAnimation();

    $("resultFileMeta").textContent =
      res.fileName + " (" + formatBytes(res.sizeBytes) + ")" + (res.fileCount > 1 ? " · Paczka ZIP (" + res.fileCount + " plików)" : "");

    const badges = [];
    badges.push(res.ttlMinutes >= 1440 ? "Ważny 24 godz." : "Ważny " + (res.ttlMinutes || 15) + " min");
    if (res.encrypted) badges.push("AES-256");
    badges.push("QR gotowy");

    $("resultBadges").innerHTML = badges.map((b) => '<span class="mini-pill">' + escapeHtml(b) + "</span>").join("");

    renderQrCode($("cloudQrContainer"), res.shareUrl);
    startExpiryCountdown(res.expiresAtUtc);
    showToast("Plik wysłany. Kod: " + formatCodeDisplay(res.code), "ok");
  }

  function startExpiryCountdown(isoStr) {
    if (state.expiryTimer) clearInterval(state.expiryTimer);
    const target = Date.parse(isoStr || "");
    if (Number.isNaN(target)) {
      $("resultExpiryText").textContent = "";
      return;
    }
    const tick = () => {
      const diffSec = Math.max(0, Math.floor((target - Date.now()) / 1000));
      if (diffSec <= 0) {
        $("resultExpiryText").textContent = "Kod wygasł — wyślij plik ponownie.";
        clearInterval(state.expiryTimer);
        return;
      }
      const h = Math.floor(diffSec / 3600);
      const m = Math.floor((diffSec % 3600) / 60);
      const s = diffSec % 60;
      const parts = [];
      if (h > 0) parts.push(h + " godz.");
      parts.push(String(m).padStart(2, "0") + " min");
      parts.push(String(s).padStart(2, "0") + " sek");
      $("resultExpiryText").textContent = "Wygasa za: " + parts.join(" ");
    };
    tick();
    state.expiryTimer = setInterval(tick, 1000);
  }

  function renderLanStatus(status) {
    state.lanStatus = status;
    const card = $("lanTurboCard");
    if (!status || !status.isRunning) {
      card.classList.add("hidden");
      return;
    }

    card.classList.remove("hidden");
    $("lanUrlDisplay").textContent = status.url;
    $("lanFileMeta").textContent = status.fileName + " (" + formatBytes(status.sizeBytes) + ")" + (status.isEncrypted ? " · AES-256" : "");
    $("lanStatsText").textContent = "Pobrania w tej sesji: " + (status.downloadCount || 0) + " · Pełna prędkość sieci LAN";

    const warnEl = $("lanWarningText");
    if (status.warning) {
      warnEl.textContent = status.warning;
      warnEl.classList.remove("hidden");
    } else {
      warnEl.classList.add("hidden");
    }

    renderQrCode($("lanQrContainer"), status.url);
  }

  /* ==================== RECEIVE FLOW ==================== */
  function checkReceiveCode() {
    const code = ($("txtReceiveCode").value || "").replace(/\D/g, "");
    if (code.length !== 6) {
      showToast("Wpisz dokładnie 6 cyfr kodu odbioru.", "err");
      return;
    }
    $("receiveInfoCard").classList.add("hidden");
    $("receiveDoneCard").classList.add("hidden");
    $("btnCheckCode").disabled = true;
    $("btnCheckCode").textContent = "Sprawdzanie...";
    postBridge("fetch_code_info", { code });
  }

  function renderCodeInfo(info) {
    $("btnCheckCode").disabled = false;
    $("btnCheckCode").textContent = "Sprawdź kod";

    if (!info || !info.ok) {
      showToast((info && info.error) || "Nie znaleziono kodu lub transfer wygasł.", "err");
      return;
    }

    state.lastRemoteInfo = info;
    $("receiveInfoCard").classList.remove("hidden");
    $("remoteFileName").textContent = info.fileName;
    $("remoteFileDetails").textContent =
      "Rozmiar: " + formatBytes(info.sizeBytes) + " · Nadawca: " + (info.senderStation || "ZSA OS") + " · Kod: " + formatCodeDisplay(info.code);
    $("remoteEncryptedBadge").classList.toggle("hidden", !info.encrypted);
  }

  function startDownload() {
    if (!state.lastRemoteInfo) return;
    $("receiveDoneCard").classList.add("hidden");
    $("receiveProgressCard").classList.remove("hidden");
    $("receiveProgressFill").style.width = "4%";
    $("receiveProgressStatus").textContent = state.sub.hasPro
      ? "Pobieranie z pełną prędkością..."
      : "Pobieranie (150 KB/s — Free)...";
    $("receiveSpeedBadge").textContent = state.sub.hasPro ? "Bez limitu" : "150 KB/s — Free";
    $("receiveSpeedBadge").classList.toggle("unlimited", !!state.sub.hasPro);
    $("btnStartDownload").disabled = true;

    postBridge("download_code", { code: state.lastRemoteInfo.code });
  }

  function handleProgress(p) {
    if (!p) return;
    const pct = Math.max(0, Math.min(100, Math.round(p.percent || 0)));
    const speedLabel = p.isThrottled
      ? "150 KB/s — Free"
      : p.speedBytesPerSec > 0
        ? formatBytes(p.speedBytesPerSec) + "/s"
        : "Bez limitu";

    if (p.phase === "download") {
      $("receiveProgressCard").classList.remove("hidden");
      $("receiveProgressStatus").textContent = p.statusText || "Pobieranie...";
      $("receiveProgressFill").style.width = pct + "%";
      $("receiveProgressDetail").textContent =
        pct + "% (" + formatBytes(p.bytesTransferred) + " / " + formatBytes(p.totalBytes) + ")";
      $("receiveSpeedBadge").textContent = speedLabel;
      $("receiveSpeedBadge").classList.toggle("unlimited", !p.isThrottled);
    } else {
      $("sendProgressCard").classList.remove("hidden");
      $("sendProgressStatus").textContent = p.statusText || "Wysyłanie...";
      $("sendProgressFill").style.width = pct + "%";
      $("sendProgressDetail").textContent = pct + "%";
      $("sendSpeedBadge").textContent = speedLabel;
      $("sendSpeedBadge").classList.toggle("unlimited", !p.isThrottled);
    }
  }

  function handleDownloadResult(res) {
    $("receiveProgressCard").classList.add("hidden");
    $("btnStartDownload").disabled = false;

    if (!res || !res.ok) {
      showToast((res && res.error) || "Błąd podczas pobierania pliku.", "err");
      return;
    }

    if (res.requiresDecryption) {
      state.pendingDecryptId = res.pendingId || "";
      state.pendingDecryptCode = state.lastRemoteInfo ? state.lastRemoteInfo.code : "";
      $("txtDecryptPassword").value = "";
      $("decryptError").classList.add("hidden");
      $("decryptModal").classList.remove("hidden");
      $("txtDecryptPassword").focus();
      return;
    }

    showDownloadComplete(res);
  }

  function handleDecryptResult(res) {
    $("btnDecryptSubmit").disabled = false;
    $("btnDecryptSubmit").textContent = "Odszyfruj i zapisz";

    if (!res || !res.ok) {
      $("decryptError").textContent = (res && res.error) || "Nieprawidłowe hasło AES-256.";
      $("decryptError").classList.remove("hidden");
      return;
    }

    $("decryptModal").classList.add("hidden");
    showDownloadComplete(res);
  }

  function showDownloadComplete(res) {
    state.lastDownloadPath = res.savedPath || "";
    $("receiveDoneCard").classList.remove("hidden");
    $("receiveSavedPath").textContent = res.savedPath || res.fileName;
    showToast("Zapisano plik: " + res.fileName, "ok");
  }

  /* ==================== HISTORY ==================== */
  function renderHistory() {
    const list = $("historyList");
    const empty = $("historyEmpty");
    const items = state.history || [];

    if (items.length === 0) {
      empty.classList.remove("hidden");
      list.innerHTML = "";
      return;
    }

    empty.classList.add("hidden");
    list.innerHTML = "";

    items.forEach((item) => {
      const row = document.createElement("div");
      row.className = "history-item";

      const dirIcon = item.direction === "receive" ? "↓" : item.direction === "lan" ? "L" : "↑";
      const dirLabel = item.direction === "receive" ? "Odebrano" : item.direction === "lan" ? "LAN Turbo" : "Wysłano";
      const dt = item.createdAtUtc ? new Date(item.createdAtUtc).toLocaleString("pl-PL") : "";
      const hasSources = Array.isArray(item.sourcePaths) && item.sourcePaths.length > 0;

      let actionButtons = "";
      if (hasSources) {
        actionButtons += '<button type="button" class="btn-primary btn-resend" data-id="' + escapeHtml(item.id) + '">Wyślij ponownie</button>';
      }
      if (item.savedPath) {
        actionButtons += '<button type="button" class="btn-ghost btn-open-hist" data-path="' + escapeHtml(item.savedPath) + '">Folder</button>';
      }
      actionButtons += '<button type="button" class="btn-ghost danger-text btn-del-hist" data-id="' + escapeHtml(item.id) + '" title="Usuń">✕</button>';

      row.innerHTML =
        '<div class="history-left">' +
        '<div class="hist-dir ' + escapeHtml(item.direction || "send") + '">' + dirIcon + "</div>" +
        '<div style="min-width:0">' +
        '<div class="hist-title">' + escapeHtml(item.fileName) + (item.encrypted ? " · AES-256" : "") + "</div>" +
        '<div class="hist-meta">' + dirLabel + " · " + formatBytes(item.sizeBytes) +
        (item.code ? " · Kod: " + escapeHtml(formatCodeDisplay(item.code)) : "") +
        (dt ? " · " + escapeHtml(dt) : "") + "</div>" +
        "</div></div>" +
        '<div class="hist-actions">' + actionButtons + "</div>";

      list.appendChild(row);
    });

    list.querySelectorAll(".btn-resend").forEach((btn) => {
      btn.addEventListener("click", () => {
        const item = state.history.find((h) => h.id === btn.dataset.id);
        if (!item || !item.sourcePaths || item.sourcePaths.length === 0) return;
        state.selectedFiles = item.sourcePaths.map((p) => ({
          path: p,
          name: p.split(/[\\/]/).pop() || p,
          sizeBytes: item.sizeBytes || 0
        }));
        renderSelectedFiles();
        switchTab("send");
        startCloudSend();
      });
    });

    list.querySelectorAll(".btn-open-hist").forEach((btn) => {
      btn.addEventListener("click", () => postBridge("open_folder", { path: btn.dataset.path }));
    });

    list.querySelectorAll(".btn-del-hist").forEach((btn) => {
      btn.addEventListener("click", () => postBridge("delete_history", { id: btn.dataset.id }));
    });
  }

  function openProfile() {
    switchTab("profile");
    const profileBtn = document.querySelector('.nav-item[data-tab="profile"]');
    if (profileBtn) profileBtn.focus();
  }

  /* ==================== PURE-JS OFFLINE QR CODE GENERATOR ==================== */
  /* ISO/IEC 18004 Byte Mode, Error Correction Level M, Versions 1..10 (up to 213 bytes) */
  const QR = (function () {
    const EXP = new Uint8Array(512);
    const LOG = new Uint8Array(256);
    let v = 1;
    for (let i = 0; i < 255; i++) {
      EXP[i] = v;
      LOG[v] = i;
      v <<= 1;
      if (v & 256) v ^= 0x11d;
    }
    for (let i = 255; i < 512; i++) EXP[i] = EXP[i - 255];

    function gfMul(a, b) {
      return a === 0 || b === 0 ? 0 : EXP[LOG[a] + LOG[b]];
    }

    function rsPoly(ecCount) {
      let poly = [1];
      for (let i = 0; i < ecCount; i++) {
        const next = new Array(poly.length + 1).fill(0);
        for (let j = 0; j < poly.length; j++) {
          next[j] ^= poly[j];
          next[j + 1] ^= gfMul(poly[j], EXP[i]);
        }
        poly = next;
      }
      return poly;
    }

    function rsEncode(data, ecCount) {
      const gen = rsPoly(ecCount);
      const res = new Uint8Array(ecCount);
      for (let i = 0; i < data.length; i++) {
        const factor = data[i] ^ res[0];
        for (let j = 0; j < ecCount - 1; j++) res[j] = res[j + 1];
        res[ecCount - 1] = 0;
        for (let j = 0; j < ecCount; j++) res[j] ^= gfMul(gen[j + 1], factor);
      }
      return res;
    }

    const VER_M = [
      null,
      [16, 10, 1, 16, 0, 0, []],
      [28, 16, 1, 28, 0, 0, [6, 18]],
      [44, 26, 1, 44, 0, 0, [6, 22]],
      [64, 18, 2, 32, 0, 0, [6, 26]],
      [86, 24, 2, 43, 0, 0, [6, 30]],
      [108, 16, 4, 27, 0, 0, [6, 34]],
      [124, 18, 4, 31, 0, 0, [6, 22, 38]],
      [154, 22, 2, 38, 2, 39, [6, 24, 42]],
      [182, 22, 3, 36, 2, 37, [6, 26, 46]],
      [216, 26, 4, 43, 1, 44, [6, 28, 50]]
    ];

    function makeMatrix(text) {
      const bytes = new TextEncoder().encode(text);
      let ver = 1;
      for (; ver <= 10; ver++) {
        const cap = VER_M[ver][0] - (ver < 10 ? 2 : 3);
        if (bytes.length <= cap) break;
      }
      if (ver > 10) return null;

      const spec = VER_M[ver];
      const totalData = spec[0];
      const ecPerBlock = spec[1];
      const bits = [];
      const pushBits = (val, len) => {
        for (let i = len - 1; i >= 0; i--) bits.push((val >> i) & 1);
      };

      pushBits(0b0100, 4);
      pushBits(bytes.length, ver < 10 ? 8 : 16);
      for (let i = 0; i < bytes.length; i++) pushBits(bytes[i], 8);
      for (let i = 0; i < 4 && bits.length < totalData * 8; i++) bits.push(0);
      while (bits.length % 8 !== 0) bits.push(0);

      const dataBytes = [];
      for (let i = 0; i < bits.length; i += 8) {
        let b = 0;
        for (let j = 0; j < 8; j++) b = (b << 1) | bits[i + j];
        dataBytes.push(b);
      }
      const pads = [0xec, 0x11];
      let pi = 0;
      while (dataBytes.length < totalData) dataBytes.push(pads[pi++ % 2]);

      const blocks = [];
      const ecBlocks = [];
      let offset = 0;
      for (let i = 0; i < spec[2]; i++) {
        const blk = dataBytes.slice(offset, offset + spec[3]);
        offset += spec[3];
        blocks.push(blk);
        ecBlocks.push(rsEncode(blk, ecPerBlock));
      }
      for (let i = 0; i < spec[4]; i++) {
        const blk = dataBytes.slice(offset, offset + spec[5]);
        offset += spec[5];
        blocks.push(blk);
        ecBlocks.push(rsEncode(blk, ecPerBlock));
      }

      const finalBytes = [];
      const maxDataLen = Math.max(spec[3], spec[5]);
      for (let i = 0; i < maxDataLen; i++) {
        for (let b = 0; b < blocks.length; b++) {
          if (i < blocks[b].length) finalBytes.push(blocks[b][i]);
        }
      }
      for (let i = 0; i < ecPerBlock; i++) {
        for (let b = 0; b < ecBlocks.length; b++) finalBytes.push(ecBlocks[b][i]);
      }

      const size = ver * 4 + 17;
      const mat = Array.from({ length: size }, () => new Int8Array(size));
      const isFunc = Array.from({ length: size }, () => new Uint8Array(size));

      const setMod = (r, c, dark, fn) => {
        if (r < 0 || c < 0 || r >= size || c >= size) return;
        mat[r][c] = dark ? 2 : 1;
        if (fn) isFunc[r][c] = 1;
      };

      const drawFinder = (r0, c0) => {
        for (let dr = -1; dr <= 7; dr++) {
          for (let dc = -1; dc <= 7; dc++) {
            const r = r0 + dr;
            const c = c0 + dc;
            if (r < 0 || c < 0 || r >= size || c >= size) continue;
            const dark =
              (dr >= 0 && dr <= 6 && (dc === 0 || dc === 6)) ||
              (dc >= 0 && dc <= 6 && (dr === 0 || dr === 6)) ||
              (dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4);
            setMod(r, c, dark, true);
          }
        }
      };

      drawFinder(0, 0);
      drawFinder(0, size - 7);
      drawFinder(size - 7, 0);

      const centers = spec[6];
      for (let i = 0; i < centers.length; i++) {
        for (let j = 0; j < centers.length; j++) {
          const cr = centers[i];
          const cc = centers[j];
          if (isFunc[cr][cc]) continue;
          for (let dr = -2; dr <= 2; dr++) {
            for (let dc = -2; dc <= 2; dc++) {
              const dark = Math.max(Math.abs(dr), Math.abs(dc)) !== 1;
              setMod(cr + dr, cc + dc, dark, true);
            }
          }
        }
      }

      for (let i = 8; i < size - 8; i++) {
        setMod(6, i, i % 2 === 0, true);
        setMod(i, 6, i % 2 === 0, true);
      }

      for (let i = 0; i < 9; i++) {
        if (!isFunc[8][i]) isFunc[8][i] = 1;
        if (!isFunc[i][8]) isFunc[i][8] = 1;
      }
      for (let i = size - 8; i < size; i++) {
        isFunc[8][i] = 1;
        isFunc[i][8] = 1;
      }
      setMod(size - 8, 8, true, true);

      if (ver >= 7) {
        let rem = ver;
        for (let i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1f25);
        const vbits = (ver << 12) | rem;
        for (let i = 0; i < 18; i++) {
          const dark = ((vbits >> i) & 1) !== 0;
          const a = size - 11 + (i % 3);
          const b = Math.floor(i / 3);
          setMod(a, b, dark, true);
          setMod(b, a, dark, true);
        }
      }

      let bitIdx = 0;
      const totalBits = finalBytes.length * 8;
      let upward = true;
      for (let col = size - 1; col >= 1; col -= 2) {
        if (col === 6) col = 5;
        for (let step = 0; step < size; step++) {
          const row = upward ? size - 1 - step : step;
          for (let dx = 0; dx < 2; dx++) {
            const c = col - dx;
            if (isFunc[row][c]) continue;
            let bit = 0;
            if (bitIdx < totalBits) {
              bit = (finalBytes[bitIdx >> 3] >> (7 - (bitIdx & 7))) & 1;
              bitIdx++;
            }
            if ((row + c) % 2 === 0) bit ^= 1;
            mat[row][c] = bit ? 2 : 1;
          }
        }
        upward = !upward;
      }

      const fmtBits = 0x5412;
      for (let i = 0; i <= 5; i++) setMod(8, i, ((fmtBits >> (14 - i)) & 1) !== 0, true);
      setMod(8, 7, ((fmtBits >> 8) & 1) !== 0, true);
      setMod(8, 8, ((fmtBits >> 7) & 1) !== 0, true);
      setMod(7, 8, ((fmtBits >> 6) & 1) !== 0, true);
      for (let i = 9; i < 15; i++) setMod(14 - i, 8, ((fmtBits >> (14 - i)) & 1) !== 0, true);

      for (let i = 0; i < 8; i++) setMod(8, size - 1 - i, ((fmtBits >> i) & 1) !== 0, true);
      for (let i = 8; i < 15; i++) setMod(size - 15 + i, 8, ((fmtBits >> i) & 1) !== 0, true);

      return mat;
    }

    return { makeMatrix };
  })();

  function renderQrCode(container, text) {
    container.innerHTML = "";
    if (!text) return;
    const mat = QR.makeMatrix(text);
    if (!mat) {
      container.textContent = "Skopiuj link, aby udostępnić.";
      return;
    }
    const size = mat.length;
    const quiet = 4;
    const scale = Math.max(3, Math.floor(156 / (size + quiet * 2)));
    const dim = (size + quiet * 2) * scale;

    const canvas = document.createElement("canvas");
    canvas.width = dim;
    canvas.height = dim;
    const ctx = canvas.getContext("2d");
    ctx.fillStyle = "#FFFFFF";
    ctx.fillRect(0, 0, dim, dim);
    ctx.fillStyle = "#222421";
    for (let r = 0; r < size; r++) {
      for (let c = 0; c < size; c++) {
        if (mat[r][c] === 2) {
          ctx.fillRect((c + quiet) * scale, (r + quiet) * scale, scale, scale);
        }
      }
    }
    container.appendChild(canvas);
  }

  /* ==================== EVENT WIRING ==================== */
  function bindEvents() {
    document.querySelectorAll(".nav-item").forEach((btn) => {
      btn.addEventListener("click", () => switchTab(btn.dataset.tab));
    });

    const chip = $("headerPlanChip");
    if (chip) chip.addEventListener("click", openProfile);

    // Dropzone & File Picker
    const dz = $("dropzone");
    dz.addEventListener("click", () => postBridge("pick_files"));
    dz.addEventListener("keydown", (e) => {
      if (e.key === "Enter" || e.key === " ") {
        e.preventDefault();
        postBridge("pick_files");
      }
    });
    dz.addEventListener("dragover", (e) => {
      e.preventDefault();
      dz.classList.add("dragover");
    });
    dz.addEventListener("dragleave", () => dz.classList.remove("dragover"));
    dz.addEventListener("drop", (e) => {
      e.preventDefault();
      dz.classList.remove("dragover");
      const files = Array.from(e.dataTransfer?.files || []);
      if (files.length && window.chrome?.webview?.postMessageWithAdditionalObjects) {
        window.chrome.webview.postMessageWithAdditionalObjects({ type: "files_dropped" }, files);
      }
    });

    $("btnPickFiles").addEventListener("click", (e) => {
      e.stopPropagation();
      postBridge("pick_files");
    });
    $("btnAddMoreFiles").addEventListener("click", () => postBridge("pick_files"));
    $("btnClearFiles").addEventListener("click", () => {
      state.selectedFiles = [];
      renderSelectedFiles();
    });

    // Encryption toggle
    $("chkEncrypt").addEventListener("change", () => {
      if ($("chkEncrypt").checked && !state.sub.hasPro) {
        $("chkEncrypt").checked = false;
        showToast("Szyfrowanie AES-256 wymaga ZET PRO lub ZSA ULTRA.", "err");
        openProfile();
        return;
      }
      $("txtSendPassword").classList.toggle("hidden", !$("chkEncrypt").checked);
      if ($("chkEncrypt").checked) $("txtSendPassword").focus();
    });

    // Send actions
    $("btnSendCloud").addEventListener("click", startCloudSend);
    $("btnStartLanTurbo").addEventListener("click", startLanTurbo);
    $("btnCancelSend").addEventListener("click", () => {
      postBridge("cancel_transfer");
      $("sendProgressCard").classList.add("hidden");
      $("btnSendCloud").disabled = false;
    });

    $("btnCopyCode").addEventListener("click", () => {
      if (!state.lastSendResult) return;
      postBridge("copy_text", { text: state.lastSendResult.code });
      triggerStampAnimation();
      showToast("Skopiowano kod: " + formatCodeDisplay(state.lastSendResult.code), "ok");
    });

    $("btnCopyLink").addEventListener("click", () => {
      if (!state.lastSendResult) return;
      postBridge("copy_text", { text: state.lastSendResult.shareUrl });
      showToast("Skopiowano link dla telefonu.", "ok");
    });

    $("btnNewSend").addEventListener("click", () => {
      $("sendResultCard").classList.add("hidden");
      state.selectedFiles = [];
      renderSelectedFiles();
    });

    $("btnCopyLanUrl").addEventListener("click", () => {
      if (!state.lanStatus || !state.lanStatus.url) return;
      postBridge("copy_text", { text: state.lanStatus.url });
      showToast("Skopiowano adres LAN Turbo.", "ok");
    });

    $("btnStopLanTurbo").addEventListener("click", () => {
      postBridge("stop_lan_turbo");
      showToast("Zatrzymano serwer LAN Turbo.", "ok");
    });

    // Multi-file Free modal buttons
    $("btnMultiFileSendFirst").addEventListener("click", () => {
      $("multiFileModal").classList.add("hidden");
      if (state.pendingMultiFiles.length > 0) {
        state.selectedFiles = [state.pendingMultiFiles[0]];
        state.pendingMultiFiles = [];
        renderSelectedFiles();
        switchTab("send");
      }
    });
    $("btnMultiFileUpgrade").addEventListener("click", () => {
      $("multiFileModal").classList.add("hidden");
      openProfile();
    });
    $("btnMultiFileClose").addEventListener("click", () => {
      $("multiFileModal").classList.add("hidden");
      state.pendingMultiFiles = [];
    });

    // Receive tab
    $("txtReceiveCode").addEventListener("input", (e) => {
      const digits = e.target.value.replace(/\D/g, "").slice(0, 6);
      e.target.value = digits.length > 3 ? digits.slice(0, 3) + " " + digits.slice(3) : digits;
      e.target.style.setProperty("--entered", Math.min(6, digits.length) / 6);
    });
    $("txtReceiveCode").addEventListener("keydown", (e) => {
      if (e.key === "Enter") checkReceiveCode();
    });
    $("btnCheckCode").addEventListener("click", checkReceiveCode);
    $("btnPickFolder").addEventListener("click", () => postBridge("pick_download_folder"));
    $("btnStartDownload").addEventListener("click", startDownload);
    $("btnCancelDownload").addEventListener("click", () => {
      postBridge("cancel_transfer");
      $("receiveProgressCard").classList.add("hidden");
      $("btnStartDownload").disabled = false;
    });
    $("btnOpenDownloadedFile").addEventListener("click", () => {
      if (state.lastDownloadPath) postBridge("open_file", { path: state.lastDownloadPath });
    });
    $("btnOpenDownloadedFolder").addEventListener("click", () => {
      if (state.lastDownloadPath) postBridge("open_folder", { path: state.lastDownloadPath });
    });

    // Decrypt modal
    $("btnDecryptCancel").addEventListener("click", () => $("decryptModal").classList.add("hidden"));
    $("btnDecryptSubmit").addEventListener("click", () => {
      const pwd = $("txtDecryptPassword").value || "";
      if (!pwd) {
        $("decryptError").textContent = "Wpisz hasło odszyfrowania.";
        $("decryptError").classList.remove("hidden");
        return;
      }
      $("btnDecryptSubmit").disabled = true;
      $("btnDecryptSubmit").textContent = "Odszyfrowywanie...";
      postBridge("decrypt_and_save", {
        pendingId: state.pendingDecryptId,
        code: state.pendingDecryptCode,
        password: pwd
      });
    });
    $("txtDecryptPassword").addEventListener("keydown", (e) => {
      if (e.key === "Enter") $("btnDecryptSubmit").click();
    });

    // History
    $("btnClearHistory").addEventListener("click", () => postBridge("clear_history"));

    // Profile billing cycle toggle, checkout & license activation
    document.querySelectorAll("[data-billing-cycle]").forEach((button) => {
      button.addEventListener("click", () => {
        const next = button.dataset.billingCycle;
        if (next === "monthly" || next === "annual") {
          state.billingCycle = next;
          renderPlans();
        }
      });
    });

    document.querySelectorAll("[data-checkout]").forEach((button) => {
      button.addEventListener("click", () => {
        const cycle = button.dataset.cycle || state.billingCycle || "annual";
        const url = checkoutLink(button.dataset.checkout, cycle);
        if (url) postBridge("open_url", { url });
      });
    });

    $("licenseForm").addEventListener("submit", (event) => {
      event.preventDefault();
      const key = $("txtLicenseKey").value.trim();
      if (!key) {
        $("licenseMsg").textContent = "Wprowadź klucz licencyjny.";
        $("licenseMsg").className = "license-msg err";
        $("txtLicenseKey").focus();
        return;
      }
      postBridge("activate_license", { key });
    });

    window.addEventListener("keydown", (event) => {
      if (event.key !== "Escape") return;
      if (!$("decryptModal").classList.contains("hidden")) $("btnDecryptCancel").click();
      else if (!$("multiFileModal").classList.contains("hidden")) $("btnMultiFileClose").click();
    });
  }

  /* ==================== BRIDGE RECEIVER ==================== */
  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (event) => {
      const msg = event.data;
      if (!msg || !msg.type) return;
      const p = msg.payload;

      switch (msg.type) {
        case "init_state":
          if (p.subscription) state.sub = p.subscription;
          if (Array.isArray(p.history)) state.history = p.history;
          applySubscriptionUi();
          renderHistory();
          if (p.lanStatus) renderLanStatus(p.lanStatus);
          break;

        case "files_picked":
          if (p && Array.isArray(p.files)) handleIncomingFiles(p.files);
          break;

        case "transfer_progress":
          handleProgress(p);
          break;

        case "send_result":
          renderSendResult(p);
          break;

        case "lan_status":
          renderLanStatus(p);
          break;

        case "code_info":
          renderCodeInfo(p);
          break;

        case "download_result":
          handleDownloadResult(p);
          break;

        case "decrypt_result":
          handleDecryptResult(p);
          break;

        case "history_updated":
          if (Array.isArray(p)) {
            state.history = p;
            renderHistory();
          }
          break;

        case "license_result":
          if (p) {
            if (p.status) {
              state.sub = p.status;
              applySubscriptionUi();
            }
            const msgEl = $("licenseMsg");
            msgEl.textContent = p.message || "";
            msgEl.className = "license-msg " + (p.ok ? "ok" : "err");
            if (p.ok) {
              showToast(p.message, "ok");
              $("txtLicenseKey").value = "";
            }
          }
          break;

        case "transfer_error":
          $("sendProgressCard").classList.add("hidden");
          $("receiveProgressCard").classList.add("hidden");
          $("btnSendCloud").disabled = false;
          $("btnStartDownload").disabled = false;
          showToast((p && p.message) || "Wystąpił błąd transferu.", "err");
          break;
      }
    });
  }

  bindEvents();
  applySubscriptionUi();
  postBridge("get_init_state");
})();
