/* ZAS — ZSA Asystent 9.2.0 (Pure Indeks Light Editorial, 100% Polski) */
(function () {
  "use strict";

  const DEFAULT_PLACEHOLDER = "Zadaj pytanie z INF.03, INF.04, planu lekcji lub wpisz polecenie...";
  const STUDY_PLACEHOLDER = "Wpisz swoje odpowiedzi na pytania (np. 1. ... 2. ...) lub poproś o wyjaśnienie pojęcia...";

  const state = {
    mode: "offline", // "offline" (default) | "ai"
    busy: false,
    pendingRequestId: "",
    history: [], // { role: "user" | "assistant", content: string }
    studyPrep: null, // { subject, type, topic, dateIso, room, className, requestedAtUtc }
    studyPrepRound: 1,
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
    let listType = ""; // "" | "ul" | "ol"
    let inCodeBlock = false;
    let codeLines = [];

    function closeList() {
      if (listType) {
        html.push("</" + listType + ">");
        listType = "";
      }
    }

    for (let i = 0; i < lines.length; i++) {
      const line = lines[i];
      const trimmed = line.trim();

      if (trimmed.startsWith("```")) {
        closeList();
        if (!inCodeBlock) {
          inCodeBlock = true;
          codeLines = [];
        } else {
          html.push('<pre class="msg-code"><code>' + escapeHtml(codeLines.join("\n")) + "</code></pre>");
          inCodeBlock = false;
          codeLines = [];
        }
        continue;
      }

      if (inCodeBlock) {
        codeLines.push(line);
        continue;
      }

      if (trimmed === "---" || trimmed === "***") {
        closeList();
        html.push('<hr class="msg-rule" />');
        continue;
      }

      const headingMatch = trimmed.match(/^#{1,4}\s+(.+)$/);
      if (headingMatch) {
        closeList();
        html.push('<h4 class="msg-heading">' + formatInlineMarkdown(escapeHtml(headingMatch[1])) + "</h4>");
        continue;
      }

      const ulMatch = trimmed.match(/^(?:•|-|\*)\s+(.+)$/);
      if (ulMatch) {
        if (listType !== "ul") {
          closeList();
          html.push("<ul>");
          listType = "ul";
        }
        html.push("<li>" + formatInlineMarkdown(escapeHtml(ulMatch[1])) + "</li>");
        continue;
      }

      const olMatch = trimmed.match(/^\d+[.)]\s+(.+)$/);
      if (olMatch) {
        if (listType !== "ol") {
          closeList();
          html.push("<ol>");
          listType = "ol";
        }
        html.push("<li>" + formatInlineMarkdown(escapeHtml(olMatch[1])) + "</li>");
        continue;
      }

      closeList();
      if (trimmed.length > 0) {
        html.push("<p>" + formatInlineMarkdown(escapeHtml(trimmed)) + "</p>");
      }
    }

    if (inCodeBlock && codeLines.length > 0) {
      html.push('<pre class="msg-code"><code>' + escapeHtml(codeLines.join("\n")) + "</code></pre>");
    }

    closeList();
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

  /* ==================== STUDY PREP HELPERS ==================== */
  function formatStudyDatePl(dateIso) {
    const raw = String(dateIso || "").trim();
    if (!raw) return "TERMINARZ";
    const isoMatch = raw.match(/^(\d{4})-(\d{2})-(\d{2})/);
    if (isoMatch) {
      return isoMatch[3] + "." + isoMatch[2] + "." + isoMatch[1];
    }
    return raw;
  }

  function normalizeStudyTypeLabel(type) {
    const raw = String(type || "").trim();
    return raw || "Sprawdzian";
  }

  function normalizeStudyTypeUpper(type) {
    return normalizeStudyTypeLabel(type).toLocaleUpperCase("pl-PL");
  }

  function studyTypeLocativePl(type) {
    const lower = normalizeStudyTypeLabel(type).toLowerCase();
    if (lower.includes("kartków") || lower.includes("kartkow")) return "kartkówce";
    if (lower.includes("sprawdzian")) return "sprawdzianie";
    if (lower.includes("praca klasowa")) return "pracy klasowej";
    if (lower.includes("zadanie")) return "zadaniu";
    if (lower.includes("odpowiedź") || lower.includes("odpowiedz")) return "odpowiedzi ustnej";
    return "kartkówce / sprawdzianie";
  }

  function renderStudyBanner() {
    const banner = $("studyPrepBanner");
    const promptEl = $("txtPrompt");
    if (!banner) return;

    if (!state.studyPrep) {
      banner.classList.add("hidden");
      if (promptEl) promptEl.placeholder = DEFAULT_PLACEHOLDER;
      return;
    }

    const sp = state.studyPrep;
    const typeUpper = normalizeStudyTypeUpper(sp.type);
    const subjectUpper = String(sp.subject || "Przedmiot").trim().toLocaleUpperCase("pl-PL");
    const dateText = formatStudyDatePl(sp.dateIso);

    $("studyBannerHeadline").textContent = typeUpper + " • " + subjectUpper + " • " + dateText;

    const metaParts = [];
    const cls = sp.className || state.context.activeClass || "";
    if (cls) metaParts.push("Klasa " + cls);
    if (sp.room) metaParts.push("Sala " + sp.room);

    const metaEl = $("studyBannerMeta");
    if (metaParts.length > 0) {
      metaEl.textContent = metaParts.join(" · ");
      metaEl.classList.remove("hidden");
    } else {
      metaEl.textContent = "";
      metaEl.classList.add("hidden");
    }

    const topicEl = $("studyBannerTopic");
    if (sp.topic) {
      topicEl.textContent = "Zakres: " + sp.topic;
      topicEl.classList.remove("hidden");
    } else {
      topicEl.textContent = "";
      topicEl.classList.add("hidden");
    }

    banner.classList.remove("hidden");
    if (promptEl) promptEl.placeholder = STUDY_PLACEHOLDER;
  }

  function buildInitialStudyPrompt(sp) {
    const typeLabel = normalizeStudyTypeLabel(sp.type);
    const subject = sp.subject || "Przedmiot szkolny";
    const topic = sp.topic || "bieżący dział z lekcji";
    const className = sp.className || state.context.activeClass || "technikum";
    const dateLabel = formatStudyDatePl(sp.dateIso);
    const roomLine = sp.room ? "\n• Sala: " + sp.room : "";
    const locative = studyTypeLocativePl(typeLabel);

    return (
      "Wciel się w rolę rzeczowego, przyjaznego korepetytora dla ucznia technikum (AT MANS Łomża).\n" +
      "Przygotuj ucznia do nadchodzącego wydarzenia z Terminarza Librus:\n" +
      "• Typ: " + typeLabel + "\n" +
      "• Przedmiot: " + subject + "\n" +
      "• Temat / opis zakresu: " + topic + "\n" +
      "• Klasa: " + className + "\n" +
      "• Termin: " + dateLabel + roomLine + "\n\n" +
      "Przygotuj odpowiedź po polsku w przejrzystej strukturze (z nagłówkami ### i wypunktowaniami):\n" +
      "1. Zwięzłą ściągawkę z najważniejszych pojęć, definicji, wzorów lub składni pod ten konkretny temat.\n" +
      "2. Typowe pułapki i błędy na " + locative + " — na co szczególnie uważać, żeby nie stracić punktów.\n" +
      "3. 5 konkretnych pytań sprawdzających (ponumerowanych 1–5, ułożonych od łatwych do trudnych) — bez podawania gotowych odpowiedzi na starcie.\n\n" +
      "Na końcu poproś ucznia o napisanie odpowiedzi na pytania 1–5 do sprawdzenia i krótkiej oceny."
    );
  }

  function buildInitialStudyDisplayText(sp) {
    const typeLabel = normalizeStudyTypeLabel(sp.type);
    const subject = sp.subject || "Przedmiot";
    const dateLabel = formatStudyDatePl(sp.dateIso);
    const cls = sp.className || state.context.activeClass || "";
    const meta = [cls ? "klasa " + cls : "", dateLabel !== "TERMINARZ" ? "termin " + dateLabel : ""]
      .filter(Boolean)
      .join(", ");
    const topicPart = sp.topic ? " — zakres: *" + sp.topic + "*" : "";
    return "Przygotuj mnie do: **" + typeLabel + "** z przedmiotu **" + subject + "**" +
      (meta ? " (" + meta + ")" : "") + topicPart + ".";
  }

  function buildNewQuestionsPrompt(sp, round) {
    const typeLabel = normalizeStudyTypeLabel(sp.type);
    const subject = sp.subject || "Przedmiot szkolny";
    const topic = sp.topic || "bieżący dział z lekcji";
    const className = sp.className || state.context.activeClass || "technikum";

    return (
      "Przygotuj NOWĄ serię 5 konkretnych pytań sprawdzających (seria #" + round + ", inne niż poprzednie, od łatwych do trudnych) dla:\n" +
      "• Typ: " + typeLabel + "\n" +
      "• Przedmiot: " + subject + "\n" +
      "• Temat / zakres: " + topic + "\n" +
      "• Klasa: " + className + "\n\n" +
      "Nie powtarzaj wcześniejszych pytań i nie podawaj odpowiedzi od razu. Ponumeruj pytania 1–5 i poproś ucznia o przesłanie odpowiedzi do sprawdzenia."
    );
  }

  function startStudyPrepSession(rawReq) {
    if (!rawReq) return;

    const normalized = {
      subject: String(rawReq.subject || "Przedmiot").trim(),
      type: normalizeStudyTypeLabel(rawReq.type),
      topic: String(rawReq.topic || "").trim(),
      dateIso: String(rawReq.dateIso || "").trim(),
      room: String(rawReq.room || "").trim(),
      className: String(rawReq.className || state.context.activeClass || "").trim(),
      requestedAtUtc: String(rawReq.requestedAtUtc || "").trim()
    };

    state.studyPrep = normalized;
    state.studyPrepRound = 1;
    state.busy = false;
    state.pendingRequestId = "";
    state.history = [];
    $("chatMessages").innerHTML = "";

    renderStudyBanner();
    setMode("ai");

    const apiPrompt = buildInitialStudyPrompt(normalized);
    const displayText = buildInitialStudyDisplayText(normalized);
    showToast("Tryb nauki: " + normalized.subject);

    sendPrompt(apiPrompt, {
      displayText: displayText,
      studyAction: "initial",
      studyRound: 1
    });
  }

  function requestNewStudyQuestions() {
    if (!state.studyPrep || state.busy) return;
    state.studyPrepRound += 1;
    const round = state.studyPrepRound;
    const apiPrompt = buildNewQuestionsPrompt(state.studyPrep, round);
    const displayText = "Poproszę nową serię 5 pytań sprawdzających (seria #" + round + ") — **" + state.studyPrep.subject + "**.";
    sendPrompt(apiPrompt, {
      displayText: displayText,
      studyAction: "new_questions",
      studyRound: round
    });
  }

  function exitStudyPrepMode() {
    if (!state.studyPrep) return;
    state.studyPrep = null;
    state.studyPrepRound = 1;
    renderStudyBanner();
    showToast("Zamknięto tryb przygotowania do sprawdzianu.");
    $("txtPrompt").focus();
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
    const newQBtn = $("btnStudyNewQuestions");
    if (newQBtn) newQBtn.disabled = busy;

    $("typingModeTag").textContent = state.mode === "ai" ? "AI" : "OFFLINE";
    if (state.studyPrep) {
      $("typingLabel").textContent =
        state.mode === "ai"
          ? "Przygotowywanie materiałów do nauki i pytań sprawdzających (AI)..."
          : "Generowanie zestawu powtórkowego (Offline)...";
    } else {
      $("typingLabel").textContent =
        state.mode === "ai"
          ? "Łączenie z serwerem AI ZSA OS..."
          : "Przygotowywanie odpowiedzi Offline...";
    }
    $("typingIndicatorWrap").classList.toggle("hidden", !busy);
    if (busy) scrollToBottom();
  }

  /* ==================== MESSAGES ==================== */
  function appendMessage(role, content, options) {
    const opts = options || {};
    const container = $("chatMessages");
    const article = document.createElement("article");
    article.className = "msg " + (role === "user" ? "msg-user" : "msg-assistant");

    let sourceTag = "";
    if (role !== "user") {
      const tagLabel = opts.tagLabel || (opts.source || state.mode).toUpperCase();
      const tagClass =
        opts.source === "ai"
          ? " tag-ai"
          : (opts.fallbackFromAi ? " tag-study" : "");
      sourceTag = '<span class="msg-tag' + tagClass + '">' + escapeHtml(tagLabel) + "</span>";
    }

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

  function sendPrompt(text, options) {
    const opts = options || {};
    const clean = String(text || "").trim();
    if (!clean || state.busy) return;

    const displayText = opts.displayText ? String(opts.displayText).trim() : clean;
    appendMessage("user", displayText);
    state.history.push({ role: "user", content: clean });
    if (state.history.length > 20) state.history = state.history.slice(-20);

    const requestId = "req_" + Date.now() + "_" + Math.floor(Math.random() * 1000);
    state.pendingRequestId = requestId;
    setBusy(true);

    const studyAction = opts.studyAction || (state.studyPrep ? "followup" : "");
    const studyRound = opts.studyRound || state.studyPrepRound || 1;

    postBridge("send_message", {
      requestId: requestId,
      mode: state.mode,
      message: clean,
      history: state.history.slice(0, -1),
      studyPrep: state.studyPrep || null,
      studyAction: studyAction,
      studyRound: studyRound
    });
  }

  function triggerQuickAction(actionId, labelText) {
    if (state.busy) return;
    appendMessage("user", labelText);
    const requestId = "qa_" + Date.now();
    state.pendingRequestId = requestId;
    setBusy(true);
    postBridge("quick_action", { requestId: requestId, action: actionId });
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

    if (state.studyPrep && !state.studyPrep.className && ctx.activeClass) {
      state.studyPrep.className = ctx.activeClass;
      renderStudyBanner();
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
      if (state.studyPrep) {
        $("chatMessages").innerHTML = "";
        state.history = [];
        appendMessage(
          "assistant",
          "Wyczyszczono historię rozmowy w trybie nauki dla **" + state.studyPrep.subject +
          "**. Kliknij **„Nowa seria pytań”** powyżej albo wpisz swoje pytanie.",
          { source: state.mode }
        );
      } else {
        renderWelcomeMessage();
      }
      showToast("Wyczyszczono historię rozmowy.");
    });

    $("btnRefreshContext").addEventListener("click", () => {
      postBridge("refresh_context");
      showToast("Odświeżono kontekst ZSA OS i stan PC.");
    });

    $("btnStudyNewQuestions").addEventListener("click", () => {
      requestNewStudyQuestions();
    });

    $("btnStudyExit").addEventListener("click", () => {
      exitStudyPrepMode();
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
          if (isFirst && !state.studyPrep) renderWelcomeMessage();
          break;
        }

        case "study_prep_request": {
          startStudyPrepSession(p);
          break;
        }

        case "chat_reply": {
          if (p && p.requestId && state.pendingRequestId && p.requestId !== state.pendingRequestId) {
            return;
          }
          setBusy(false);
          if (!p) return;
          const replyText = p.reply || "Brak odpowiedzi.";
          const fallbackFromAi = Boolean(p.fallbackFromAi);
          const offerSwitch = Boolean(p.notConfigured) || (!p.ok && p.source === "ai");
          appendMessage("assistant", replyText, {
            source: p.source || state.mode,
            tagLabel: fallbackFromAi ? "OFFLINE · TRYB NAUKI" : undefined,
            fallbackFromAi: fallbackFromAi,
            offerOfflineSwitch: offerSwitch
          });
          if (fallbackFromAi) {
            showToast("AI offline — wygenerowano lokalny przewodnik ZAS Offline.");
          }
          if (p.ok) {
            state.history.push({ role: "assistant", content: replyText });
            if (state.history.length > 20) state.history = state.history.slice(-20);
            if (state.studyPrep) {
              $("txtPrompt").focus();
            }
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
