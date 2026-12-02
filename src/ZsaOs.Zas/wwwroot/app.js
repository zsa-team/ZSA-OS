/* ZAS — ZSA Asystent 9.1.2 (Pure Indeks Light Editorial, 100% Polski) */
(function () {
  "use strict";

  const state = {
    mode: "offline", // "offline" (default) | "ai"
    busy: false,
    pendingRequestId: "",
    history: [], // { role: "user" | "assistant", content: string }
    context: {
      studentName: "Uczeń",
      activeClass: "",
      stationName: "PC",
      librusConnected: false,
      currentLesson: "—",
      nextLesson: "—",
      pcStats: null
    }
  };

  const $ = (id) => document.getElementById(id);

  function postBridge(type, payload) {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage({ type, payload: payload || {} });
    }
  }

  function escapeHtml(str) {
    return String(str || "")
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function formatInlineMarkdown(escaped) {
    return escaped
      .replace(/`([^`]+)`/g, "<code>$1</code>")
      .replace(/\*\*([^*]+)\*\*/g, "<strong>$1</strong>")
      .replace(/\*([^*]+)\*/g, "<em>$1</em>");
  }

  function renderMarkdownSafe(text) {
    const lines = String(text || "").replace(/\r\n/g, "\n").split("\n");
    const html = [];
    let inList = false;

    for (let i = 0; i < lines.length; i++) {
      const line = lines[i];
      const trimmed = line.trim();

      if (trimmed.startsWith("• ") || trimmed.startsWith("- ")) {
        if (!inList) {
          html.push("<ul>");
          inList = true;
        }
        const item = formatInlineMarkdown(escapeHtml(trimmed.slice(2)));
        html.push("<li>" + item + "</li>");
      } else {
        if (inList) {
          html.push("</ul>");
          inList = false;
        }
        if (trimmed.length > 0) {
          html.push("<p>" + formatInlineMarkdown(escapeHtml(trimmed)) + "</p>");
        }
      }
    }

    if (inList) html.push("</ul>");
    return html.join("");
  }

  function nowTimeLabel() {
    const d = new Date();
    return String(d.getHours()).padStart(2, "0") + ":" + String(d.getMinutes()).padStart(2, "0");
  }

  function showToast(msg) {
    const container = $("toastContainer");
    const el = document.createElement("div");
    el.className = "toast";
    el.textContent = msg;
    container.appendChild(el);
    setTimeout(() => el.remove(), 2800);
  }

  function scrollToBottom() {
    const ws = $("chatWorkspace");
    if (ws) ws.scrollTop = ws.scrollHeight;
  }

  /* ==================== MODE SWITCHING (OFFLINE / AI) ==================== */
  function setMode(nextMode) {
    const mode = nextMode === "ai" ? "ai" : "offline";
    state.mode = mode;

    const btnOff = $("btnModeOffline");
    const btnAi = $("btnModeAi");
    btnOff.classList.toggle("active", mode === "offline");
    btnOff.setAttribute("aria-selected", mode === "offline" ? "true" : "false");
    btnAi.classList.toggle("active", mode === "ai");
    btnAi.setAttribute("aria-selected", mode === "ai" ? "true" : "false");

    $("composerModeNote").textContent =
      mode === "ai"
        ? "Tryb AI · poufne proxy serwerowe ZSA OS (bez kluczy API w aplikacji)"
        : "Tryb Offline · lokalna baza INF.03/INF.04, plan Librus i diagnostyka PC";
  }

  function setBusy(busy) {
    state.busy = busy;
    $("btnSend").disabled = busy;
    $("typingModeTag").textContent = state.mode === "ai" ? "AI" : "OFFLINE";
    $("typingLabel").textContent =
      state.mode === "ai"
        ? "Łączenie z serwerem AI ZSA OS..."
        : "Przygotowywanie odpowiedzi Offline...";
    $("typingIndicatorWrap").classList.toggle("hidden", !busy);
    if (busy) scrollToBottom();
  }

  /* ==================== MESSAGES ==================== */
  function appendMessage(role, content, options) {
    const opts = options || {};
    const container = $("chatMessages");
    const article = document.createElement("article");
    article.className = "msg " + (role === "user" ? "msg-user" : "msg-assistant");

    const sourceTag =
      role === "user"
        ? ""
        : '<span class="msg-tag' + (opts.source === "ai" ? " tag-ai" : "") + '">' +
          escapeHtml((opts.source || state.mode).toUpperCase()) +
          "</span>";

    const authorLabel = role === "user" ? (state.context.studentName || "Ty") : "ZAS";

    let actionsHtml = "";
    if (role === "assistant") {
      const btns = [];
      if (opts.offerOfflineSwitch) {
        btns.push('<button type="button" class="msg-action-btn switch-offline-btn">Przełącz na tryb Offline</button>');
      }
      btns.push('<button type="button" class="msg-action-btn copy-reply-btn">Kopiuj odpowiedź</button>');
      actionsHtml = '<div class="msg-actions">' + btns.join("") + "</div>";
    }

    article.innerHTML =
      '<div class="msg-meta">' +
      '<div class="msg-meta-left">' +
      '<span class="msg-author">' + escapeHtml(authorLabel) + "</span>" +
      sourceTag +
      "</div>" +
      '<span class="msg-time">' + escapeHtml(nowTimeLabel()) + "</span>" +
      "</div>" +
      '<div class="msg-body">' + renderMarkdownSafe(content) + "</div>" +
      actionsHtml;

    const copyBtn = article.querySelector(".copy-reply-btn");
    if (copyBtn) {
      copyBtn.addEventListener("click", () => {
        postBridge("copy_text", { text: content });
        showToast("Skopiowano odpowiedź do schowka.");
      });
    }

    const switchBtn = article.querySelector(".switch-offline-btn");
    if (switchBtn) {
      switchBtn.addEventListener("click", () => {
        setMode("offline");
        showToast("Przełączono na tryb Offline.");
        $("txtPrompt").focus();
      });
    }

    container.appendChild(article);
    scrollToBottom();
  }

  function renderWelcomeMessage() {
    $("chatMessages").innerHTML = "";
    state.history = [];
    const name = state.context.studentName && state.context.studentName !== "Uczeń"
      ? ", **" + state.context.studentName + "**"
      : "";
    const welcome =
      "Witaj" + name + ". Jestem **ZAS** — asystent ZSA OS.\n\n" +
      "Domyślnie działam w trybie **Offline**: sprawdzam Twój plan lekcji z Librusa, monitoruję stan komputera i odpowiadam na pytania z **INF.03** oraz **INF.04**.\n\n" +
      "Użyj szybkich akcji powyżej albo przełącz w nagłówku na tryb **AI**, aby zapytać chmurowy model ZSA OS.";
    appendMessage("assistant", welcome, { source: "offline" });
  }

  function sendPrompt(text) {
    const clean = String(text || "").trim();
    if (!clean || state.busy) return;

    appendMessage("user", clean);
    state.history.push({ role: "user", content: clean });
    if (state.history.length > 20) state.history = state.history.slice(-20);

    const requestId = "req_" + Date.now();
    state.pendingRequestId = requestId;
    setBusy(true);

    postBridge("send_message", {
      requestId,
      mode: state.mode,
      message: clean,
      history: state.history.slice(0, -1)
    });
  }

  function triggerQuickAction(actionId, labelText) {
    if (state.busy) return;
    appendMessage("user", labelText);
    const requestId = "qa_" + Date.now();
    state.pendingRequestId = requestId;
    setBusy(true);
    postBridge("quick_action", { requestId, action: actionId });
  }

  /* ==================== CONTEXT RENDER ==================== */
  function applyContext(ctx) {
    if (!ctx) return;
    state.context = ctx;

    const studentLabel = ctx.activeClass
      ? (ctx.studentName || "Uczeń") + " (" + ctx.activeClass + ")"
      : (ctx.studentName || "Uczeń");
    $("ctxStudent").textContent = studentLabel;

    $("ctxLesson").textContent = ctx.librusConnected
      ? (ctx.currentLesson || "Brak lekcji")
      : "Librus niepołączony";

    if (ctx.pcStats) {
      $("ctxPcStats").textContent =
        "CPU " + ctx.pcStats.cpuPercent + "% · RAM " +
        Number(ctx.pcStats.ramUsedGb).toFixed(1).replace(".", ",") + "/" +
        Number(ctx.pcStats.ramTotalGb).toFixed(1).replace(".", ",") + " GB";
    }
  }

  /* ==================== EVENTS & BRIDGE ==================== */
  function autoResizeTextarea(el) {
    el.style.height = "auto";
    el.style.height = Math.min(132, Math.max(40, el.scrollHeight)) + "px";
  }

  function bindEvents() {
    $("btnModeOffline").addEventListener("click", () => setMode("offline"));
    $("btnModeAi").addEventListener("click", () => setMode("ai"));

    $("btnClearChat").addEventListener("click", () => {
      renderWelcomeMessage();
      showToast("Wyczyszczono historię rozmowy.");
    });

    $("btnRefreshContext").addEventListener("click", () => {
      postBridge("refresh_context");
      showToast("Odświeżono kontekst ZSA OS i stan PC.");
    });

    document.querySelectorAll(".quick-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        triggerQuickAction(btn.dataset.action, btn.textContent.trim());
      });
    });

    const promptEl = $("txtPrompt");
    promptEl.addEventListener("input", () => autoResizeTextarea(promptEl));
    promptEl.addEventListener("keydown", (e) => {
      if (e.key === "Enter" && !e.shiftKey) {
        e.preventDefault();
        $("chatForm").requestSubmit();
      }
    });

    $("chatForm").addEventListener("submit", (e) => {
      e.preventDefault();
      const val = promptEl.value.trim();
      if (!val || state.busy) return;
      promptEl.value = "";
      autoResizeTextarea(promptEl);
      sendPrompt(val);
    });
  }

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener("message", (event) => {
      const msg = event.data;
      if (!msg || !msg.type) return;
      const p = msg.payload;

      switch (msg.type) {
        case "init_state": {
          const isFirst = $("chatMessages").children.length === 0;
          applyContext(p);
          if (isFirst) renderWelcomeMessage();
          break;
        }

        case "chat_reply": {
          setBusy(false);
          if (!p) return;
          const replyText = p.reply || "Brak odpowiedzi.";
          const offerSwitch = Boolean(p.notConfigured) || (!p.ok && p.source === "ai");
          appendMessage("assistant", replyText, {
            source: p.source || state.mode,
            offerOfflineSwitch: offerSwitch
          });
          if (p.ok) {
            state.history.push({ role: "assistant", content: replyText });
            if (state.history.length > 20) state.history = state.history.slice(-20);
          }
          break;
        }
      }
    });
  }

  bindEvents();
  setMode("offline");
  postBridge("get_init_state");
})();
