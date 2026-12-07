/* ZCord — ZSA OS 9.4.2 Real-Time Messenger (Indeks Editorial, Zero-XSS, WebCrypto AES-256-GCM E2EE) */
(function () {
  "use strict";

  /* ==================== CONSTANTS & TIER DEFINITIONS ==================== */
  const DEFAULT_BILLING_URLS = {
    zcordPlusMonthlyUrl: "https://buy.stripe.com/4gM00j85uer64JKayv4Ja0d",
    zcordPlusAnnualUrl: "https://buy.stripe.com/aFaaEXdpOdn2dggayv4Ja0e",
    zcordProMonthlyUrl: "https://buy.stripe.com/5kQcN5etS3Msfoo3634Ja0f",
    zcordProAnnualUrl: "https://buy.stripe.com/3cI14n5Xm82I0tu7mj4Ja0g",
    zcordMaxMonthlyUrl: "https://buy.stripe.com/eVq28r85uciYgssbCz4Ja0h",
    zcordMaxAnnualUrl: "https://buy.stripe.com/00w00jadC1Ek1xy3634Ja0i",
    ultraMonthlyUrl: "https://buy.stripe.com/28E9AT4Ti96Mdgg0XV4Ja09",
    ultraAnnualUrl: "https://buy.stripe.com/3cI14nfxWfva2BC0XV4Ja0a",
    zSendProMonthlyUrl: "https://buy.stripe.com/00w28rfxWfvaccc21Z4Ja0b",
    zSendProAnnualUrl: "https://buy.stripe.com/28E00jbhGbeUa44bCz4Ja0c",
    customerPortalUrl: "https://billing.stripe.com/p/login/dRm8wPadCbeUdgggWT4Ja00",
    promoCode: "ZSA2026"
  };

  const TIER_LIMITS = {
    free:  { rank: 0, label: "ZCord Free",  badge: "FREE",  maxChars: 500,  slowmodeSec: 3, maxChannels: 1,   maxMembers: 15,  polls: false, reactions: false, e2ee: false, pins: false, exportMd: false, zasAi: false, pomodoro: false, customInvite: false, hideAds: false },
    plus:  { rank: 1, label: "ZCord Plus",  badge: "PLUS",  maxChars: 2000, slowmodeSec: 0, maxChannels: 5,   maxMembers: 200, polls: true,  reactions: true,  e2ee: false, pins: false, exportMd: false, zasAi: false, pomodoro: false, customInvite: false, hideAds: true  },
    pro:   { rank: 2, label: "ZCord Pro",   badge: "PRO",   maxChars: 4000, slowmodeSec: 0, maxChannels: 20,  maxMembers: 200, polls: true,  reactions: true,  e2ee: true,  pins: true,  exportMd: true,  zasAi: false, pomodoro: false, customInvite: false, hideAds: true  },
    max:   { rank: 3, label: "ZCord Max",   badge: "MAX",   maxChars: 8000, slowmodeSec: 0, maxChannels: 100, maxMembers: 200, polls: true,  reactions: true,  e2ee: true,  pins: true,  exportMd: true,  zasAi: true,  pomodoro: true,  customInvite: true,  hideAds: true  },
    ultra: { rank: 4, label: "ZSA ULTRA",   badge: "ULTRA", maxChars: 8000, slowmodeSec: 0, maxChannels: 100, maxMembers: 200, polls: true,  reactions: true,  e2ee: true,  pins: true,  exportMd: true,  zasAi: true,  pomodoro: true,  customInvite: true,  hideAds: true  }
  };

  const OFFICIAL_CHANNEL_IDS = new Set([
    "zsa-oferty",
    "ogolny",
    "inf03-pomoc",
    "inf04-projekty",
    "notatki-i-bazy",
    "memy-szkolne"
  ]);

  const DEFAULT_OFFLINE_CHANNELS = [
    { id: "zsa-oferty", name: "zsa-oferty", topic: "Oficjalne promocje ZSA OS, ZCord Plus/Pro/Max, ZSA ULTRA i kody rabatowe", official: true, mandatory: true, lockedAdChannel: true, readOnly: true },
    { id: "ogolny", name: "ogólny", topic: "Główny korytarz szkolny ZSA OS — rozmowy uczniów", official: true },
    { id: "inf03-pomoc", name: "inf03-pomoc", topic: "SQL, PHP, HTML/CSS/JS i przygotowanie do egzaminu INF.03", official: true },
    { id: "inf04-projekty", name: "inf04-projekty", topic: "C#, WPF, aplikacje mobilne, algorytmy i testy INF.04", official: true },
    { id: "notatki-i-bazy", name: "notatki-i-bazy", topic: "Wspólne notatki z lekcji, wzory i bazy danych", official: true },
    { id: "memy-szkolne", name: "memy-szkolne", topic: "Korytarz przerwowy i szkolny humor", official: true }
  ];

  const PROMO_CARDS = [
    {
      id: "promo-plus",
      eyebrow: "ZCORD PLUS · ZERO REKLAM",
      title: "Wyłącz #zsa-oferty i pisz bez slowmode",
      body: "ZCord Plus usuwa obowiązkowy kanał reklamowy, znosi 3-sekundowy slowmode, zwiększa limit wiadomości do 2 000 znaków i odblokowuje reakcje, ankiety w czacie, do 5 własnych kanałów oraz odznakę PLUS.",
      price: "7,99 zł/m · 57,48 zł/rok (-40%)",
      tier: "plus",
      style: ""
    },
    {
      id: "promo-pro",
      eyebrow: "ZCORD PRO · PRYWATNOŚĆ E2EE + TABLICA KLASY",
      title: "Prywatne pokoje szyfrowane AES-256-GCM",
      body: "Szyfruj wiadomości lokalnie w WebCrypto (PBKDF2 150 000 iteracji) zanim opuszczą komputer. Do tego Tablica Klasy z przypiętymi wzorami, eksport notatek do Markdown (.md), 20 kanałów, 4 000 znaków i ramka PRO.",
      price: "14,99 zł/m · 107,88 zł/rok (-40%)",
      tier: "pro",
      style: ""
    },
    {
      id: "promo-max",
      eyebrow: "ZCORD MAX · /ZAS AI + POKÓJ NAUKI POMODORO",
      title: "Asystent /zas AI w czacie i zsynchronizowana nauka 25/5",
      body: "Wywołuj komendę /zas bezpośrednio na kanale, prowadź wspólne sesje Pomodoro 25/5 dla całej klasy, twórz własne kody zaproszeń, korzystaj z moderacji, nielimitowanych kanałów, 8 000 znaków i herbu MAX.",
      price: "24,99 zł/m · 179,88 zł/rok (-40%)",
      tier: "max",
      style: "ad-max"
    },
    {
      id: "promo-ultra",
      eyebrow: "ZSA ULTRA ALL-IN-ONE · WSZYSTKO W JEDNYM",
      title: "ZCord Max + ZET Premium + ZSA OS ULTRA",
      body: "Jedna subskrypcja odblokowuje najwyższy poziom w całym ekosystemie: ZCord Max bez limitów, ZET Premium z AES-256 i LAN Turbo Direct oraz pełne uprawnienia ZSA OS ULTRA na 10 urządzeniach.",
      price: "59,99 zł/m · 431,88 zł/rok",
      tier: "ultra",
      style: "ad-ultra"
    },
    {
      id: "promo-zet",
      eyebrow: "ZET PREMIUM · PRZESYŁANIE PLIKÓW",
      title: "Wysyłaj projekty ZIP i szyfruj transfery AES-256",
      body: "Udostępniaj projekty INF.03/INF.04 między komputerami w sali przez LAN Turbo Direct bez limitów rozmiaru lub kodem 6-cyfrowym w chmurze z 24-godzinną ważnością.",
      price: "W zestawie ZSA ULTRA lub osobno w ZET",
      tier: "zet",
      style: ""
    },
    {
      id: "promo-code",
      eyebrow: "KOD SZKOLNY · AKTYWNY TERAZ",
      title: "Użyj kodu rabatowego ZSA2026 w Stripe Checkout",
      body: "Wpisz kod ZSA2026 podczas finalizacji płatności w oknie Stripe wewnątrz ZCord. Subskrypcja synchronizuje się automatycznie z Twoim kontem Librus w chmurze ZSA OS.",
      price: "Kod: ZSA2026",
      tier: "code",
      style: ""
    }
  ];

  const QUICK_REACTIONS = ["👍", "🔥", "🧠", "✅", "😂", "💻", "🚀", "👏"];

  /* ==================== PRIVATE RAM-ONLY SECURITY STORAGE ==================== */
  // Strictly kept inside IIFE closure (NEVER stored in localStorage/sessionStorage/cookies)
  let sessionToken = null;
  let sessionExpiresAtMs = 0;
  const e2eeKeys = new Map(); // channelId -> { key: CryptoKey, fingerprint: string }
  const decryptedCache = new Map(); // `${channelId}:${msgId}:${iv}` -> string
  const codeBlockStore = new Map(); // blockId -> rawCodeText

  /* ==================== APPLICATION STATE ==================== */
  const state = {
    initReceived: false,
    billingServerUrl: "https://zsa-os-billing-v8.zsa-os.workers.dev",
    billingUrls: Object.assign({}, DEFAULT_BILLING_URLS),
    librusHash: "",
    librusConnected: false,
    className: "",
    schoolName: "Akademickie Technikum MANS w Łomży",
    nickname: "Uczeń ZSA",
    avatarDataUrl: "",
    deviceId: "",
    stationName: "",
    soundEnabled: true,
    isDemoPresentation: false,
    isUltra: false,
    effectiveTier: "free", // "free" | "plus" | "pro" | "max" | "ultra"
    billingCycle: "annual", // "monthly" | "annual"
    lastTierSyncAtMs: 0,
    connected: false,
    authError: "",

    channels: [],
    activeChannelId: "ogolny",
    unreadCounts: {}, // channelId -> count

    messagesByChannel: {}, // channelId -> normalized message[]
    lastSinceByChannel: {}, // channelId -> timestamp/id
    pinsByChannel: {}, // channelId -> pin[]
    pomodoroByChannel: {}, // channelId -> pomodoro object

    replyTo: null, // { id, author, snippet }
    slowmodeUntilMs: 0,
    drawerOpen: true,
    drawerTab: "pins",
    sending: false,
    polling: false,
    pollTimerId: null,
    pomoTickId: null,
    pomoLastNotifiedEnd: "",
    promoRotateId: null,
    promoRotationStep: 0,
    reportTarget: null, // { channelId, messageId, preview }
    openReactPickerMsgId: null
  };

  /* ==================== DOM & BRIDGE HELPERS ==================== */
  const $ = (id) => document.getElementById(id);

  function postBridge(type, payload) {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage({ type, payload: payload || {} });
    }
  }

  function escapeHtml(str) {
    return String(str == null ? "" : str)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;")
      .replace(/'/g, "&#39;");
  }

  function sanitizeAvatarUrl(raw) {
    if (typeof raw !== "string") return "";
    const trimmed = raw.trim();
    if (!trimmed || trimmed.length > 140000) return "";
    return /^data:image\/(png|jpeg|jpg|webp);base64,[A-Za-z0-9+/=]+$/.test(trimmed) ? trimmed : "";
  }

  function isSafeHttpsUrl(raw) {
    try {
      const u = new URL(String(raw || "").trim());
      return u.protocol === "https:" && !!u.hostname;
    } catch {
      return false;
    }
  }

  function normalizeTier(tier, isUltraFlag) {
    if (isUltraFlag) return "ultra";
    const t = String(tier || "free").trim().toLowerCase();
    if (t === "ultra" || t.startsWith("ultra_")) return "ultra";
    if (t === "max" || t.startsWith("zcord_max")) return "max";
    if (t === "pro" || t.startsWith("zcord_pro")) return "pro";
    if (t === "plus" || t.startsWith("zcord_plus")) return "plus";
    return "free";
  }

  function getTierSpec(tierOverride) {
    const key = tierOverride || state.effectiveTier || "free";
    const base = TIER_LIMITS[key] || TIER_LIMITS.free;
    if (!tierOverride && state.isDemoPresentation && !base.hideAds) {
      return Object.assign({}, base, { hideAds: true });
    }
    return base;
  }

  function tierBadgeClass(tier) {
    const t = normalizeTier(tier, false);
    if (t === "ultra") return "tier-ultra";
    if (t === "max") return "tier-max";
    if (t === "pro") return "tier-pro";
    if (t === "plus") return "tier-plus";
    return "tier-free";
  }

  function tierFrameClass(tier) {
    const t = normalizeTier(tier, false);
    if (t === "ultra") return "tier-frame-ultra";
    if (t === "max") return "tier-frame-max";
    if (t === "pro") return "tier-frame-pro";
    return "tier-frame-free";
  }

  function getInitials(name) {
    const clean = String(name || "U").trim();
    if (!clean) return "U";
    const parts = clean.split(/\s+/).filter(Boolean);
    if (parts.length >= 2) {
      return (parts[0][0] + parts[1][0]).toUpperCase();
    }
    return clean.slice(0, 2).toUpperCase();
  }

  function slugifyChannel(raw) {
    return String(raw || "")
      .toLowerCase()
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "")
      .replace(/ł/g, "l")
      .replace(/[^a-z0-9-_]+/g, "-")
      .replace(/^-+|-+$/g, "")
      .slice(0, 32) || "nowy-kanal";
  }

  function formatTimeShort(isoOrMs) {
    if (!isoOrMs) return "";
    const d = new Date(isoOrMs);
    if (Number.isNaN(d.getTime())) return "";
    return String(d.getHours()).padStart(2, "0") + ":" + String(d.getMinutes()).padStart(2, "0");
  }

  function formatDateTimeFull(isoOrMs) {
    if (!isoOrMs) return "";
    const d = new Date(isoOrMs);
    if (Number.isNaN(d.getTime())) return "";
    return d.toLocaleString("pl-PL", { dateStyle: "short", timeStyle: "short" });
  }

  function showToast(message, variant) {
    const container = $("toastContainer");
    if (!container) return;
    const el = document.createElement("div");
    el.className = "toast" + (variant === "error" ? " toast-error" : variant === "success" ? " toast-success" : "");
    el.textContent = String(message || "");
    container.appendChild(el);
    setTimeout(() => el.remove(), 3200);
  }

  function playSound(soundName) {
    if (!state.soundEnabled) return;
    postBridge("play_sound", { sound: soundName, enabled: true });
  }

  function copyText(text, successMsg) {
    if (!text) return;
    postBridge("copy_text", { text: String(text) });
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(String(text)).catch(() => {});
    }
    if (successMsg) showToast(successMsg, "success");
  }

  /* ==================== WEBCRYPTO E2EE (PBKDF2-SHA256 150k + AES-256-GCM) ==================== */
  function bytesToBase64(bytes) {
    let bin = "";
    for (let i = 0; i < bytes.length; i++) {
      bin += String.fromCharCode(bytes[i]);
    }
    return btoa(bin);
  }

  function base64ToBytes(b64) {
    const bin = atob(String(b64 || ""));
    const arr = new Uint8Array(bin.length);
    for (let i = 0; i < bin.length; i++) {
      arr[i] = bin.charCodeAt(i);
    }
    return arr;
  }

  async function deriveChannelE2eeKey(passphrase, channelId) {
    const enc = new TextEncoder();
    const keyMaterial = await crypto.subtle.importKey(
      "raw",
      enc.encode(String(passphrase)),
      "PBKDF2",
      false,
      ["deriveKey", "deriveBits"]
    );

    const salt = enc.encode(String(channelId));
    const aesKey = await crypto.subtle.deriveKey(
      {
        name: "PBKDF2",
        salt: salt,
        iterations: 150000,
        hash: "SHA-256"
      },
      keyMaterial,
      { name: "AES-GCM", length: 256 },
      false,
      ["encrypt", "decrypt"]
    );

    const fpBits = await crypto.subtle.deriveBits(
      {
        name: "PBKDF2",
        salt: enc.encode("fp:" + String(channelId)),
        iterations: 150000,
        hash: "SHA-256"
      },
      keyMaterial,
      64
    );
    const fpHex = Array.from(new Uint8Array(fpBits).slice(0, 4))
      .map((b) => b.toString(16).padStart(2, "0").toUpperCase())
      .join("");
    const fingerprint = fpHex.slice(0, 4) + "-" + fpHex.slice(4, 8);

    e2eeKeys.set(String(channelId), { key: aesKey, fingerprint });
    // Clear stale decrypt cache entries for this channel so they re-decrypt with the new key
    for (const k of Array.from(decryptedCache.keys())) {
      if (k.startsWith(String(channelId) + ":")) {
        decryptedCache.delete(k);
      }
    }
    return fingerprint;
  }

  async function encryptChannelPayload(channelId, plaintext) {
    const entry = e2eeKeys.get(String(channelId));
    if (!entry) {
      throw new Error("Pokój E2EE jest zablokowany. Wpisz hasło pokoju, aby zaszyfrować wiadomość.");
    }
    const iv = crypto.getRandomValues(new Uint8Array(12));
    const encoded = new TextEncoder().encode(String(plaintext));
    const cipherBuf = await crypto.subtle.encrypt({ name: "AES-GCM", iv }, entry.key, encoded);
    return {
      e2ee: true,
      iv: bytesToBase64(iv),
      ciphertext: bytesToBase64(new Uint8Array(cipherBuf))
    };
  }

  async function decryptChannelPayload(channelId, msgId, ivB64, ciphertextB64) {
    const entry = e2eeKeys.get(String(channelId));
    if (!entry) return { ok: false, locked: true, text: "" };

    const cacheKey = String(channelId) + ":" + String(msgId) + ":" + String(ivB64);
    if (decryptedCache.has(cacheKey)) {
      return { ok: true, locked: false, text: decryptedCache.get(cacheKey) };
    }

    try {
      const iv = base64ToBytes(ivB64);
      const cipherBytes = base64ToBytes(ciphertextB64);
      const plainBuf = await crypto.subtle.decrypt({ name: "AES-GCM", iv }, entry.key, cipherBytes);
      const text = new TextDecoder().decode(plainBuf);
      decryptedCache.set(cacheKey, text);
      return { ok: true, locked: false, text };
    } catch {
      return { ok: false, locked: false, text: "" };
    }
  }

  /* ==================== ZERO-XSS AST MARKDOWN & SYNTAX HIGHLIGHTER ==================== */
  function highlightCodeSafe(escapedCode, rawLang) {
    const lang = String(rawLang || "").trim().toLowerCase();
    let pattern;

    if (lang === "sql") {
      pattern = /(--[^\n]*)|('(?:[^'\\]|\\.)*')|\b(SELECT|FROM|WHERE|JOIN|INNER|LEFT|RIGHT|OUTER|ON|GROUP|BY|ORDER|HAVING|INSERT|INTO|VALUES|UPDATE|SET|DELETE|CREATE|TABLE|ALTER|DROP|PRIMARY|KEY|FOREIGN|REFERENCES|NOT|NULL|AND|OR|AS|DISTINCT|COUNT|SUM|AVG|MAX|MIN|LIMIT|DESC|ASC|INDEX|VIEW|DATABASE|USE)\b|\b(\d+(?:\.\d+)?)\b/gi;
      return escapedCode.replace(pattern, (m, cmt, str, kw, num) => {
        if (cmt) return '<span class="tok-cmt">' + cmt + "</span>";
        if (str) return '<span class="tok-str">' + str + "</span>";
        if (kw) return '<span class="tok-kw">' + kw + "</span>";
        if (num) return '<span class="tok-num">' + num + "</span>";
        return m;
      });
    }

    if (lang === "html" || lang === "xml") {
      pattern = /(&lt;!--[\s\S]*?--&gt;)|(&quot;[^&]*?&quot;|&#39;[^&]*?&#39;)|(&lt;\/?[a-zA-Z0-9-]+|\/?&gt;)/g;
      return escapedCode.replace(pattern, (m, cmt, str, tag) => {
        if (cmt) return '<span class="tok-cmt">' + cmt + "</span>";
        if (str) return '<span class="tok-str">' + str + "</span>";
        if (tag) return '<span class="tok-tag">' + tag + "</span>";
        return m;
      });
    }

    if (lang === "css") {
      pattern = /(\/\*[\s\S]*?\*\/)|(&quot;[^&]*?&quot;|&#39;[^&]*?&#39;)|(@[a-zA-Z-]+|\b(?:display|flex|grid|color|background|border|margin|padding|position|width|height|font|transition|transform|z-index|gap|align-items|justify-content)\b)|\b(\d+(?:\.\d+)?(?:px|rem|em|%|vh|vw|ms|s)?)\b/g;
      return escapedCode.replace(pattern, (m, cmt, str, kw, num) => {
        if (cmt) return '<span class="tok-cmt">' + cmt + "</span>";
        if (str) return '<span class="tok-str">' + str + "</span>";
        if (kw) return '<span class="tok-kw">' + kw + "</span>";
        if (num) return '<span class="tok-num">' + num + "</span>";
        return m;
      });
    }

    // PHP, C#, JS, Python, generic code
    pattern = /(\/\/[^\n]*|#[^\n]*|\/\*[\s\S]*?\*\/)|(&quot;(?:\\.|[^&])*?&quot;|&#39;(?:\\.|[^&])*?&#39;)|\b(function|const|let|var|return|if|else|for|while|switch|case|break|continue|class|public|private|protected|static|async|await|new|try|catch|finally|throw|using|namespace|void|int|string|bool|var|decimal|double|echo|foreach|endforeach|def|import|from|elif|True|False|None|null|true|false|interface|record|sealed|readonly)\b|\b(\d+(?:\.\d+)?)\b/g;
    return escapedCode.replace(pattern, (m, cmt, str, kw, num) => {
      if (cmt) return '<span class="tok-cmt">' + cmt + "</span>";
      if (str) return '<span class="tok-str">' + str + "</span>";
      if (kw) return '<span class="tok-kw">' + kw + "</span>";
      if (num) return '<span class="tok-num">' + num + "</span>";
      return m;
    });
  }

  function renderInlineSafe(rawLine) {
    // Tokenize inline code first so code contents are never formatted as bold/links
    const parts = [];
    const codeRe = /`([^`\n]+)`/g;
    let last = 0;
    let match;
    while ((match = codeRe.exec(rawLine)) !== null) {
      if (match.index > last) {
        parts.push({ type: "text", val: rawLine.slice(last, match.index) });
      }
      parts.push({ type: "code", val: match[1] });
      last = codeRe.lastIndex;
    }
    if (last < rawLine.length) {
      parts.push({ type: "text", val: rawLine.slice(last) });
    }

    return parts.map((part) => {
      if (part.type === "code") {
        return '<code class="inline-code">' + escapeHtml(part.val) + "</code>";
      }

      // Escape ALL raw user characters first (100% Zero-XSS)
      let safe = escapeHtml(part.val);

      // Safe HTTPS URL linkification ONLY (never javascript:, data:, file:, http:)
      safe = safe.replace(/\b(https:\/\/[^\s<>"'`]+)/g, (url) => {
        const clean = url.replace(/[.,;:!?)]+$/, "");
        const trailing = url.slice(clean.length);
        if (!isSafeHttpsUrl(clean)) return url;
        return '<a href="#" class="safe-link" data-safe-url="' + escapeHtml(clean) + '">' + clean + "</a>" + trailing;
      });

      // Safe emphasis tags
      safe = safe
        .replace(/\*\*([^*\n]+)\*\*/g, "<strong>$1</strong>")
        .replace(/~~([^~\n]+)~~/g, "<del>$1</del>")
        .replace(/(^|[^*])\*([^*\n]+)\*(?!\*)/g, "$1<em>$2</em>");

      return safe;
    }).join("");
  }

  function renderProseSafe(rawProse) {
    const lines = String(rawProse || "").replace(/\r\n/g, "\n").split("\n");
    const out = [];
    let inList = false;

    for (let i = 0; i < lines.length; i++) {
      const line = lines[i];
      const trimmed = line.trim();

      if (trimmed.startsWith("- ") || trimmed.startsWith("• ")) {
        if (!inList) {
          out.push("<ul>");
          inList = true;
        }
        out.push("<li>" + renderInlineSafe(trimmed.slice(2)) + "</li>");
      } else {
        if (inList) {
          out.push("</ul>");
          inList = false;
        }
        if (trimmed.startsWith("> ")) {
          out.push("<blockquote>" + renderInlineSafe(trimmed.slice(2)) + "</blockquote>");
        } else if (trimmed.length > 0) {
          out.push("<p>" + renderInlineSafe(line) + "</p>");
        }
      }
    }

    if (inList) out.push("</ul>");
    return out.join("");
  }

  let nextCodeBlockSeq = 1;
  function renderSafeMarkdown(rawText) {
    const text = String(rawText || "").replace(/\r\n/g, "\n");
    const fenceRe = /```([a-zA-Z0-9_#+-]*)\n([\s\S]*?)```/g;
    const chunks = [];
    let last = 0;
    let match;

    while ((match = fenceRe.exec(text)) !== null) {
      if (match.index > last) {
        chunks.push({ type: "prose", val: text.slice(last, match.index) });
      }
      chunks.push({
        type: "codeblock",
        lang: (match[1] || "kod").trim().slice(0, 16),
        val: match[2].replace(/\n$/, "")
      });
      last = fenceRe.lastIndex;
    }

    if (last < text.length) {
      chunks.push({ type: "prose", val: text.slice(last) });
    }

    return chunks.map((chunk) => {
      if (chunk.type === "prose") {
        return renderProseSafe(chunk.val);
      }

      const blockId = "cb-" + (nextCodeBlockSeq++);
      codeBlockStore.set(blockId, chunk.val);
      if (codeBlockStore.size > 400) {
        const oldest = codeBlockStore.keys().next().value;
        if (oldest) codeBlockStore.delete(oldest);
      }

      const safeLang = escapeHtml(chunk.lang || "kod");
      const highlighted = highlightCodeSafe(escapeHtml(chunk.val), chunk.lang);
      return (
        '<div class="code-block">' +
        '<div class="code-block-head">' +
        '<span class="code-lang-label">' + safeLang + "</span>" +
        '<button type="button" class="btn-copy-code" data-copy-code="' + blockId + '">Kopiuj kod</button>' +
        "</div>" +
        '<pre class="code-pre"><code>' + highlighted + "</code></pre>" +
        "</div>"
      );
    }).join("");
  }

  /* ==================== API CLIENT (SIGNED BEARER TOKEN IN RAM) ==================== */
  async function apiFetch(path, options) {
    const opts = options || {};
    const base = String(state.billingServerUrl || "https://zsa-os-billing-v8.zsa-os.workers.dev").replace(/\/+$/, "");
    const headers = Object.assign({ "Content-Type": "application/json" }, opts.headers || {});

    if (!opts.skipAuth) {
      if (!sessionToken || (sessionExpiresAtMs > 0 && Date.now() > sessionExpiresAtMs - 30000)) {
        const authed = await authenticateZcord(true);
        if (!authed) {
          return { ok: false, status: 401, error: state.authError || "Brak aktywnej sesji ZCord." };
        }
      }
      if (sessionToken) {
        headers["Authorization"] = "Bearer " + sessionToken;
      }
    }

    try {
      const resp = await fetch(base + path, {
        method: opts.method || "GET",
        headers,
        body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined
      });

      const raw = await resp.text();
      let data = {};
      if (raw) {
        try {
          data = JSON.parse(raw);
        } catch {
          data = { ok: resp.ok, raw };
        }
      }

      if (resp.status === 401 && !opts.skipAuth && !opts._retried) {
        sessionToken = null;
        const reAuthed = await authenticateZcord(true);
        if (reAuthed) {
          return apiFetch(path, Object.assign({}, opts, { _retried: true }));
        }
      }

      return Object.assign({ status: resp.status, httpOk: resp.ok }, data);
    } catch (err) {
      return { ok: false, status: 0, error: "Brak połączenia z serwerem ZCord (" + (err && err.message ? err.message : "sieć") + ")." };
    }
  }

  function setConnectionStatus(status, label) {
    const el = $("connIndicator");
    const lbl = $("connLabel");
    if (!el || !lbl) return;
    el.classList.remove("online", "offline");
    if (status === "online") el.classList.add("online");
    else if (status === "offline") el.classList.add("offline");
    lbl.textContent = label;
  }

  function updateAuthBanner() {
    const banner = $("authBanner");
    if (!banner) return;
    if (!state.librusHash) {
      $("authBannerTitle").textContent = "Połącz konto Librus w ZSA OS";
      $("authBannerDetail").textContent = "ZCord wymaga zweryfikowanego konta Librus do bezpiecznego logowania na korytarze szkolne. Po zalogowaniu kliknij „Połącz ponownie”.";
      banner.classList.remove("hidden");
      return;
    }
    if (!state.connected && state.authError) {
      $("authBannerTitle").textContent = "Tryb ograniczony — serwer ZCord niedostępny";
      $("authBannerDetail").textContent = state.authError;
      banner.classList.remove("hidden");
      return;
    }
    banner.classList.add("hidden");
  }

  async function authenticateZcord(silent) {
    if (!state.librusHash || !/^[a-f0-9]{16,64}$/i.test(state.librusHash)) {
      sessionToken = null;
      state.connected = false;
      state.authError = "Brak połączonego konta Librus w ZSA OS.";
      setConnectionStatus("offline", "Brak Librus");
      updateAuthBanner();
      ensureFallbackChannels();
      return false;
    }

    setConnectionStatus("connecting", "Łączenie");
    const res = await apiFetch("/api/zcord/auth", {
      method: "POST",
      skipAuth: true,
      body: {
        librusHash: state.librusHash,
        nickname: state.nickname,
        deviceId: state.deviceId,
        avatarDataUrl: state.avatarDataUrl
      }
    });

    if (res && res.ok && res.token) {
      sessionToken = String(res.token);
      sessionExpiresAtMs = res.expiresAtUtc ? Date.parse(res.expiresAtUtc) : Date.now() + 3300 * 1000;
      state.connected = true;
      state.authError = "";

      const srvUltra = Boolean(res.isUltra) || state.isUltra;
      state.isUltra = srvUltra;
      state.effectiveTier = normalizeTier(res.tier || state.effectiveTier, srvUltra);
      if (res.user && res.user.nickname) {
        state.nickname = String(res.user.nickname);
      }

      setConnectionStatus("online", "Online");
      updateAuthBanner();
      renderTierChrome();
      return true;
    }

    sessionToken = null;
    state.connected = false;
    state.authError = (res && (res.error || res.message)) || "Nie udało się uwierzytelnić w ZCord.";
    setConnectionStatus("offline", "Offline");
    updateAuthBanner();
    if (!silent) showToast(state.authError, "error");
    ensureFallbackChannels();
    return false;
  }

  /* ==================== CHANNELS MANAGEMENT ==================== */
  function normalizeChannel(raw) {
    const id = String(raw.id || raw.channelId || "").trim();
    const isOffers = id === "zsa-oferty";
    const rawName = String(raw.displayName || raw.name || id).replace(/^#+/, "").trim();
    return {
      id,
      name: rawName || id,
      topic: String(raw.topic || raw.description || ""),
      official: Boolean(raw.official || raw.isOfficial || OFFICIAL_CHANNEL_IDS.has(id)),
      isPrivate: Boolean(raw.isPrivate || raw.private),
      isEncrypted: Boolean(raw.isEncrypted || raw.encrypted),
      inviteCode: String(raw.inviteCode || ""),
      ownerHash: String(raw.ownerHash || ""),
      isOwner: Boolean(raw.isOwner),
      memberCount: Number(raw.memberCount || (Array.isArray(raw.members) ? raw.members.length : 0)) || 0,
      members: Array.isArray(raw.members) ? raw.members : [],
      mandatory: isOffers || Boolean(raw.mandatory),
      lockedAdChannel: isOffers || Boolean(raw.lockedAdChannel),
      readOnly: isOffers || Boolean(raw.readOnly)
    };
  }

  function applyTierChannelRules(rawList) {
    const spec = getTierSpec();
    const map = new Map();
    for (const item of rawList) {
      const ch = normalizeChannel(item);
      if (!ch.id) continue;
      if (ch.id === "zsa-oferty" && spec.hideAds) continue;
      map.set(ch.id, ch);
    }

    // Free tier: mandatory #zsa-oferty ALWAYS present and pinned
    if (!spec.hideAds && !map.has("zsa-oferty")) {
      map.set("zsa-oferty", normalizeChannel(DEFAULT_OFFLINE_CHANNELS[0]));
    }

    const ordered = [];
    if (map.has("zsa-oferty")) {
      ordered.push(map.get("zsa-oferty"));
      map.delete("zsa-oferty");
    }
    for (const ch of map.values()) {
      ordered.push(ch);
    }
    return ordered;
  }

  function ensureFallbackChannels() {
    if (state.channels.length === 0) {
      state.channels = applyTierChannelRules(DEFAULT_OFFLINE_CHANNELS);
    } else {
      state.channels = applyTierChannelRules(state.channels);
    }

    if (!state.channels.some((c) => c.id === state.activeChannelId)) {
      const firstRegular = state.channels.find((c) => c.id !== "zsa-oferty") || state.channels[0];
      state.activeChannelId = firstRegular ? firstRegular.id : "ogolny";
    }
    renderChannelList();
    renderActiveChannelHeader();
    renderMessages();
  }

  async function loadChannels() {
    if (!state.connected) {
      ensureFallbackChannels();
      return;
    }

    const res = await apiFetch("/api/zcord/channels");
    if (res && res.ok && Array.isArray(res.channels)) {
      if (res.tier) {
        state.effectiveTier = normalizeTier(res.tier, state.isUltra);
        renderTierChrome();
      }
      state.channels = applyTierChannelRules(res.channels);
      if (!state.channels.some((c) => c.id === state.activeChannelId)) {
        const next = state.channels.find((c) => c.id !== "zsa-oferty") || state.channels[0];
        state.activeChannelId = next ? next.id : "ogolny";
      }
      renderChannelList();
      renderActiveChannelHeader();
    } else {
      ensureFallbackChannels();
    }
  }

  function getActiveChannel() {
    return state.channels.find((c) => c.id === state.activeChannelId) || null;
  }

  function selectChannel(channelId) {
    if (state.isDemoPresentation && channelId === "zsa-oferty") return;
    if (!channelId || !state.channels.some((c) => c.id === channelId)) return;
    state.activeChannelId = channelId;
    state.unreadCounts[channelId] = 0;
    state.replyTo = null;
    state.openReactPickerMsgId = null;

    renderReplyBar();
    renderChannelList();
    renderActiveChannelHeader();
    renderE2eeBar();
    renderMessages(true);
    renderDrawerContent();

    if (state.connected) {
      pollActiveChannel(true);
    }
  }

  /* ==================== MESSAGES POLLING & NORMALIZATION ==================== */
  function normalizeMessage(raw) {
    const id = String(raw.id || raw.messageId || ("m-" + Math.random().toString(36).slice(2, 10)));
    const authorHash = String(raw.authorHash || raw.userHash || raw.sub || "").toLowerCase();
    const authorLabel = String(raw.authorNick || raw.authorName || raw.author || raw.nickname || "Uczeń");
    const isAi = Boolean(raw.isAi) || authorLabel.trim().toUpperCase() === "ZAS AI";
    const myHash = state.librusHash.toLowerCase();
    const isMine = raw.isMine !== undefined ? Boolean(raw.isMine) : Boolean(myHash && authorHash === myHash);
    const createdAt = raw.createdAtUtc || raw.createdAt || raw.timestamp || new Date().toISOString();
    const updatedAt = raw.updatedAtUtc || raw.updatedAt || createdAt;
    return {
      id,
      channelId: String(raw.channelId || state.activeChannelId),
      authorHash,
      author: authorLabel,
      authorTier: normalizeTier(raw.authorTier || raw.tier || "free", Boolean(raw.authorIsUltra || raw.isUltra)),
      avatarDataUrl: sanitizeAvatarUrl(raw.authorAvatar || raw.avatarDataUrl || raw.avatar || ""),
      isMine,
      canDelete: raw.canDelete !== undefined ? Boolean(raw.canDelete) : isMine,
      content: String(raw.content || raw.text || ""),
      createdAt,
      updatedAt,
      replyToId: raw.replyToId ? String(raw.replyToId) : null,
      replyPreview: raw.replyPreview && typeof raw.replyPreview === "object" ? raw.replyPreview : null,
      e2ee: Boolean(raw.e2ee),
      iv: raw.iv ? String(raw.iv) : "",
      ciphertext: raw.ciphertext ? String(raw.ciphertext) : "",
      poll: raw.poll && typeof raw.poll === "object" ? raw.poll : null,
      reactions: raw.reactions && typeof raw.reactions === "object" ? raw.reactions : {},
      isAi,
      isPromoCard: Boolean(raw.isPromoCard),
      promoBadge: String(raw.promoBadge || ""),
      promoPlan: String(raw.promoPlan || ""),
      promoAnnualPlan: String(raw.promoAnnualPlan || ""),
      promoPrice: String(raw.promoPrice || ""),
      promoCtaLabel: String(raw.promoCtaLabel || ""),
      promoCode: String(raw.promoCode || ""),
      _isNew: false
    };
  }

  async function pollActiveChannel(forceFull) {
    if (state.polling || !state.connected) return;
    const ch = getActiveChannel();
    if (!ch) return;

    state.polling = true;
    try {
      const since = forceFull ? "" : (state.lastSinceByChannel[ch.id] || "");
      const qs = "?channelId=" + encodeURIComponent(ch.id) + (since ? "&since=" + encodeURIComponent(since) : "");
      const res = await apiFetch("/api/zcord/messages" + qs);

      if (!res || !res.ok) {
        return;
      }

      if (Array.isArray(res.pins)) {
        state.pinsByChannel[ch.id] = res.pins;
      }
      if (res.pomodoro !== undefined) {
        state.pomodoroByChannel[ch.id] = res.pomodoro;
      }

      const incoming = Array.isArray(res.messages) ? res.messages.map(normalizeMessage) : [];
      const existing = state.messagesByChannel[ch.id] || [];
      const existingIds = new Set(existing.map((m) => m.id));
      let hasBrandNewOtherMsg = false;

      if (forceFull || !since) {
        state.messagesByChannel[ch.id] = incoming;
      } else if (incoming.length > 0) {
        const merged = existing.slice();
        for (const msg of incoming) {
          const idx = merged.findIndex((x) => x.id === msg.id);
          if (idx >= 0) {
            merged[idx] = msg;
          } else {
            msg._isNew = true;
            merged.push(msg);
            if (!existingIds.has(msg.id) && !msg.isMine) {
              hasBrandNewOtherMsg = true;
            }
          }
        }
        state.messagesByChannel[ch.id] = merged;
      }

      const currentList = state.messagesByChannel[ch.id] || [];
      if (currentList.length > 0) {
        let maxIso = "";
        let maxMs = 0;
        for (const m of currentList) {
          const iso = m.updatedAt || m.createdAt || "";
          const ms = Date.parse(iso);
          if (Number.isFinite(ms) && ms >= maxMs) {
            maxMs = ms;
            maxIso = iso;
          }
        }
        state.lastSinceByChannel[ch.id] = maxIso || currentList[currentList.length - 1].id;
      }

      // Decrypt any E2EE messages if unlocked in RAM
      if (ch.isEncrypted && e2eeKeys.has(ch.id)) {
        for (const msg of currentList) {
          if (msg.e2ee && msg.iv && msg.ciphertext) {
            await decryptChannelPayload(ch.id, msg.id, msg.iv, msg.ciphertext);
          }
        }
      }

      if (state.activeChannelId === ch.id) {
        const stream = $("messageStream");
        const nearBottom = !stream || (stream.scrollHeight - stream.scrollTop - stream.clientHeight) < 110;
        renderMessages(forceFull || nearBottom);
        if (!nearBottom && hasBrandNewOtherMsg) {
          $("btnJumpBottom").classList.remove("hidden");
        }
        renderDrawerContent();
        updatePomodoroUi();
      }

      if (hasBrandNewOtherMsg) {
        playSound("message");
      }
    } finally {
      state.polling = false;
    }
  }

  function startPollingLoop() {
    if (state.pollTimerId) clearInterval(state.pollTimerId);
    state.pollTimerId = setInterval(() => {
      if (state.connected) {
        pollActiveChannel(false);
      }
    }, 3000);

    if (state.pomoTickId) clearInterval(state.pomoTickId);
    state.pomoTickId = setInterval(updatePomodoroUi, 1000);

    if (state.promoRotateId) clearInterval(state.promoRotateId);
    state.promoRotateId = setInterval(() => {
      if (!getTierSpec().hideAds && state.activeChannelId === "zsa-oferty") {
        state.promoRotationStep = (state.promoRotationStep + 1) % PROMO_CARDS.length;
        renderMessages(false);
      }
    }, 45000);
  }

  /* ==================== RENDERING: CHROME & LEFT RAIL ==================== */
  function renderTierChrome() {
    const spec = getTierSpec();
    const cls = tierBadgeClass(state.effectiveTier);

    const railBadge = $("railTierBadge");
    if (railBadge) {
      railBadge.className = "tier-badge " + cls;
      railBadge.textContent = spec.badge;
    }

    const railSub = $("railPlanSub");
    if (railSub) {
      railSub.textContent =
        state.effectiveTier === "ultra"
          ? "Wszystkie aplikacje ZSA ULTRA aktywne"
          : state.effectiveTier === "max"
            ? "Pełny ZCord Max · /zas AI + Pomodoro"
            : "Ulepsz do Plus, Pro, Max lub ULTRA →";
    }

    const mini = $("profileTierMini");
    if (mini) {
      mini.className = "tier-mini " + cls;
      mini.textContent = spec.badge;
    }

    const avatarBox = $("profileAvatarBox");
    if (avatarBox) {
      avatarBox.className = "profile-avatar " + tierFrameClass(state.effectiveTier);
      avatarBox.innerHTML = "";
      if (state.avatarDataUrl) {
        const img = document.createElement("img");
        img.src = state.avatarDataUrl;
        img.alt = state.nickname;
        avatarBox.appendChild(img);
      } else {
        const span = document.createElement("span");
        span.textContent = getInitials(state.nickname);
        avatarBox.appendChild(span);
      }
    }

    $("profileNick").textContent = state.nickname || "Uczeń ZSA";
    const metaParts = [];
    if (state.className) metaParts.push("Klasa " + state.className);
    metaParts.push(state.librusConnected ? "Librus OK" : "Brak Librus");
    $("profileMeta").textContent = metaParts.join(" · ");

    // Composer tier gates
    $("pollGateBadge").classList.toggle("hidden", spec.polls);
    $("zasGateBadge").classList.toggle("hidden", spec.zasAi);
    $("slowmodeLabel").classList.toggle("hidden", spec.slowmodeSec <= 0);
    if (spec.slowmodeSec > 0) {
      $("slowmodeLabel").textContent = "Slowmode: " + spec.slowmodeSec + "s";
    }

    // Free-tier promo bar
    const ch = getActiveChannel();
    const showFreeBar = !spec.hideAds && (!ch || ch.id !== "zsa-oferty");
    $("freePromoStrip").classList.toggle("hidden", !showFreeBar);

    updateCharCounter();
    renderDrawerGates();
  }

  function renderChannelList() {
    const nav = $("channelList");
    if (!nav) return;

    const spec = getTierSpec();
    const adChannels = state.channels.filter((c) => c.id === "zsa-oferty" && !spec.hideAds);
    const officialChannels = state.channels.filter((c) => c.official && c.id !== "zsa-oferty");
    const customChannels = state.channels.filter((c) => !c.official && c.id !== "zsa-oferty");

    const html = [];

    if (adChannels.length > 0) {
      html.push('<div class="ch-group">');
      html.push('<div class="ch-group-title"><span>OFERTY ZSA</span><span>OBOWIĄZKOWY</span></div>');
      for (const ch of adChannels) {
        const active = ch.id === state.activeChannelId ? " active" : "";
        html.push(
          '<div class="ch-item ch-mandatory' + active + '" data-channel-id="' + escapeHtml(ch.id) + '" role="button" tabindex="0">' +
          '<span class="ch-sym">★</span>' +
          '<span class="ch-item-name">' + escapeHtml(ch.name) + "</span>" +
          '<span class="ch-tag ch-tag-ad">FREE</span>' +
          '<button type="button" class="ch-mute-locked" data-mute-ad="1" title="Ukrycie kanału #zsa-oferty wymaga ZCord Plus">Wycisz</button>' +
          "</div>"
        );
      }
      html.push("</div>");
    }

    if (officialChannels.length > 0) {
      html.push('<div class="ch-group">');
      html.push('<div class="ch-group-title"><span>KORYTARZE SZKOLNE</span><span>' + officialChannels.length + "</span></div>");
      for (const ch of officialChannels) {
        html.push(renderChannelItemHtml(ch));
      }
      html.push("</div>");
    }

    html.push('<div class="ch-group">');
    html.push('<div class="ch-group-title"><span>TWOJE POKOJE</span><span>' + customChannels.length + "</span></div>");
    if (customChannels.length === 0) {
      html.push('<div style="padding:4px 14px;font-size:11.5px;color:var(--muted);">Brak własnych pokoi. Utwórz kanał lub dołącz kodem.</div>');
    } else {
      for (const ch of customChannels) {
        html.push(renderChannelItemHtml(ch));
      }
    }
    html.push("</div>");

    nav.innerHTML = html.join("");
  }

  function renderChannelItemHtml(ch) {
    const active = ch.id === state.activeChannelId ? " active" : "";
    const sym = ch.isEncrypted ? "🔒" : ch.isPrivate ? "◈" : "#";
    const unread = state.unreadCounts[ch.id] || 0;
    const tag = ch.isEncrypted
      ? '<span class="ch-tag ch-tag-e2ee">E2EE</span>'
      : ch.isPrivate
        ? '<span class="ch-tag">PRYW</span>'
        : "";
    const unreadHtml = unread > 0 ? '<span class="ch-unread">' + unread + "</span>" : "";

    return (
      '<button type="button" class="ch-item' + active + '" data-channel-id="' + escapeHtml(ch.id) + '">' +
      '<span class="ch-sym">' + sym + "</span>" +
      '<span class="ch-item-name">' + escapeHtml(ch.name) + "</span>" +
      tag +
      unreadHtml +
      "</button>"
    );
  }

  function renderActiveChannelHeader() {
    const ch = getActiveChannel();
    if (!ch) return;

    $("activeChannelPrefix").textContent = ch.id === "zsa-oferty" ? "★" : ch.isEncrypted ? "🔒" : "#";
    $("activeChannelName").textContent = ch.name;
    $("activeChannelTopic").textContent = ch.topic || "Korytarz komunikacyjny ZSA OS";

    // E2EE pill
    const e2eeBtn = $("btnE2eeBadge");
    if (ch.isEncrypted) {
      const unlocked = e2eeKeys.has(ch.id);
      e2eeBtn.classList.remove("hidden");
      e2eeBtn.classList.toggle("locked", !unlocked);
      $("e2eeBadgeText").textContent = unlocked
        ? "E2EE · " + e2eeKeys.get(ch.id).fingerprint
        : "E2EE · ZABLOKOWANY";
    } else {
      e2eeBtn.classList.add("hidden");
    }

    // Invite code button
    const invBtn = $("btnCopyInvite");
    if (ch.inviteCode) {
      invBtn.classList.remove("hidden");
      $("hdrInviteCode").textContent = ch.inviteCode;
    } else {
      invBtn.classList.add("hidden");
    }

    // Delete / Leave button
    const delBtn = $("btnDeleteChannel");
    if (ch.id === "zsa-oferty") {
      delBtn.classList.remove("hidden");
      delBtn.textContent = "Opuść #zsa-oferty";
    } else if (!ch.official && (ch.isOwner || (ch.ownerHash && ch.ownerHash.toLowerCase() === state.librusHash.toLowerCase()))) {
      delBtn.classList.remove("hidden");
      delBtn.textContent = "Usuń kanał";
    } else {
      delBtn.classList.add("hidden");
    }

    // Read-only composer vs normal composer
    const isReadOnly = ch.readOnly || ch.id === "zsa-oferty";
    $("readOnlyBar").classList.toggle("hidden", !isReadOnly);
    $("composerShell").classList.toggle("hidden", isReadOnly);
    $("composerE2eeTag").classList.toggle("hidden", !(ch.isEncrypted && e2eeKeys.has(ch.id)));

    const input = $("txtMessage");
    if (input) {
      input.placeholder = ch.isEncrypted
        ? "Napisz zaszyfrowaną wiadomość AES-256-GCM na #" + ch.name + "..."
        : "Napisz wiadomość na #" + ch.name + "... (Enter wyślij · Shift+Enter nowa linia · ```sql kod · /zas AI)";
    }

    const showFreeBar = !getTierSpec().hideAds && ch.id !== "zsa-oferty";
    $("freePromoStrip").classList.toggle("hidden", !showFreeBar);

    renderE2eeBar();
    updatePomodoroUi();
  }

  function renderE2eeBar() {
    const ch = getActiveChannel();
    const bar = $("e2eeUnlockBar");
    if (!bar) return;

    if (!ch || !ch.isEncrypted) {
      bar.classList.add("hidden");
      return;
    }

    const entry = e2eeKeys.get(ch.id);
    bar.classList.remove("hidden");
    if (entry) {
      bar.classList.remove("locked-state");
      $("e2eeBarTag").textContent = "E2EE AKTYWNE · " + entry.fingerprint;
      $("e2eeBarTitle").textContent = "Klucz AES-256-GCM załadowany w pamięci RAM";
      $("e2eeBarHint").textContent = "Porównaj skrót " + entry.fingerprint + " ze znajomymi z pokoju, aby potwierdzić zgodność hasła.";
      $("btnUnlockE2ee").textContent = "Zmień hasło";
      $("btnLockE2ee").classList.remove("hidden");
    } else {
      bar.classList.add("locked-state");
      $("e2eeBarTag").textContent = "E2EE · ZABLOKOWANY";
      $("e2eeBarTitle").textContent = "Wpisz hasło pokoju, aby odszyfrować i pisać";
      $("e2eeBarHint").textContent = "PBKDF2-SHA256 (150 000 iteracji, sól = ID kanału) + AES-256-GCM. Serwer nigdy nie poznaje hasła ani treści.";
      $("btnUnlockE2ee").textContent = "Odblokuj";
      $("btnLockE2ee").classList.add("hidden");
    }
  }

  /* ==================== RENDERING: MESSAGE STREAM & #ZSA-OFERTY ==================== */
  function renderMessages(scrollBottom) {
    const listEl = $("messageList");
    const ch = getActiveChannel();
    if (!listEl || !ch) return;

    if (ch.id === "zsa-oferty") {
      renderPromoOffersFeed(listEl);
      if (scrollBottom) scrollStreamToBottom();
      return;
    }

    const messages = state.messagesByChannel[ch.id] || [];
    const byId = new Map(messages.map((m) => [m.id, m]));

    if (messages.length === 0) {
      listEl.innerHTML =
        '<div class="empty-feed">' +
        '<span class="eyebrow-tag">' + (ch.isEncrypted ? "POKÓJ E2EE AES-256-GCM" : "POCZĄTEK KANAŁU") + "</span>" +
        "<h3>Witaj na #" + escapeHtml(ch.name) + "</h3>" +
        "<p>" + escapeHtml(ch.topic || "Rozpocznij rozmowę! Możesz wysyłać bloki kodu ```sql / php / cs, tworzyć ankiety lub wywołać asystenta /zas AI.") + "</p>" +
        "</div>";
      return;
    }

    const myHash = state.librusHash.toLowerCase();
    const isChannelOwner = ch.isOwner || (ch.ownerHash && ch.ownerHash.toLowerCase() === myHash);
    const html = [];

    for (const msg of messages) {
      const isOwn = Boolean(msg.isMine || (myHash && msg.authorHash === myHash));
      const canDelete = Boolean(msg.canDelete || isOwn || isChannelOwner);

      let bodyHtml = "";
      if (msg.e2ee && msg.iv && msg.ciphertext) {
        const cacheKey = ch.id + ":" + msg.id + ":" + msg.iv;
        if (decryptedCache.has(cacheKey)) {
          bodyHtml = renderSafeMarkdown(decryptedCache.get(cacheKey));
        } else if (e2eeKeys.has(ch.id)) {
          bodyHtml = '<div class="msg-encrypted-locked">🔒 Nie udało się odszyfrować — sprawdź zgodność hasła pokoju E2EE.</div>';
        } else {
          bodyHtml = '<div class="msg-encrypted-locked">🔒 Wiadomość zaszyfrowana (AES-256-GCM) — wpisz hasło pokoju powyżej, aby odszyfrować.</div>';
        }
      } else {
        bodyHtml = renderSafeMarkdown(msg.content);
      }

      // Reply reference (local message lookup OR server replyPreview fallback)
      let replyHtml = "";
      if (msg.replyToId && byId.has(msg.replyToId)) {
        const target = byId.get(msg.replyToId);
        const targetKey = ch.id + ":" + target.id + ":" + target.iv;
        const snippetRaw = target.e2ee
          ? (decryptedCache.get(targetKey) || "[Wiadomość zaszyfrowana E2EE]")
          : target.content;
        replyHtml =
          '<div class="msg-reply-ref" data-jump-msg="' + escapeHtml(target.id) + '">' +
          "<span>↩</span><strong>" + escapeHtml(target.author) + "</strong>" +
          "<span>" + escapeHtml(snippetRaw.slice(0, 90)) + "</span>" +
          "</div>";
      } else if (msg.replyPreview) {
        replyHtml =
          '<div class="msg-reply-ref" data-jump-msg="' + escapeHtml(msg.replyToId || "") + '">' +
          "<span>↩</span><strong>" + escapeHtml(msg.replyPreview.authorNick || msg.replyPreview.author || "Uczeń") + "</strong>" +
          "<span>" + escapeHtml(String(msg.replyPreview.snippet || msg.replyPreview.content || "").slice(0, 90)) + "</span>" +
          "</div>";
      }

      // Poll widget
      const pollHtml = msg.poll ? renderPollHtml(msg.id, msg.poll) : "";

      // Reactions
      const reactionsHtml = renderReactionsHtml(msg.id, msg.reactions);

      // Author tier badge
      let badgeHtml = "";
      if (msg.isAi) {
        badgeHtml = '<span class="tier-mini tier-ai">ZAS AI</span>';
      } else if (msg.authorTier && msg.authorTier !== "free") {
        badgeHtml = '<span class="tier-mini ' + tierBadgeClass(msg.authorTier) + '">' + escapeHtml(getTierSpec(msg.authorTier).badge) + "</span>";
      }

      const e2eeChip = msg.e2ee ? '<span class="msg-e2ee-chip">E2EE</span>' : "";

      const avatarInner = msg.avatarDataUrl
        ? '<img src="' + escapeHtml(msg.avatarDataUrl) + '" alt="" />'
        : "<span>" + escapeHtml(msg.isAi ? "AI" : getInitials(msg.author)) + "</span>";

      const quickPicker = state.openReactPickerMsgId === msg.id
        ? '<div class="quick-react-strip">' +
          QUICK_REACTIONS.map((em) => '<button type="button" class="qr-btn" data-react-msg="' + escapeHtml(msg.id) + '" data-react-emoji="' + escapeHtml(em) + '">' + escapeHtml(em) + "</button>").join("") +
          "</div>"
        : "";

      html.push(
        '<article class="msg-card' + (isOwn ? " msg-own" : "") + (msg.isAi ? " msg-ai" : "") + (msg._isNew ? " msg-new" : "") + '" id="msg-' + escapeHtml(msg.id) + '" data-msg-id="' + escapeHtml(msg.id) + '">' +
        '<div class="msg-avatar ' + tierFrameClass(msg.authorTier) + '">' + avatarInner + "</div>" +
        '<div class="msg-content-col">' +
        '<div class="msg-meta">' +
        '<span class="msg-author">' + escapeHtml(msg.author) + "</span>" +
        badgeHtml +
        e2eeChip +
        '<span class="msg-time" title="' + escapeHtml(formatDateTimeFull(msg.createdAt)) + '">' + escapeHtml(formatTimeShort(msg.createdAt)) + "</span>" +
        "</div>" +
        replyHtml +
        '<div class="msg-body">' + bodyHtml + "</div>" +
        pollHtml +
        reactionsHtml +
        "</div>" +
        '<div class="msg-hover-bar">' +
        '<button type="button" class="msg-act-btn" data-act="reply" data-msg-id="' + escapeHtml(msg.id) + '">Odpowiedz</button>' +
        '<button type="button" class="msg-act-btn" data-act="react" data-msg-id="' + escapeHtml(msg.id) + '">Reaguj</button>' +
        '<button type="button" class="msg-act-btn" data-act="copy" data-msg-id="' + escapeHtml(msg.id) + '">Kopiuj</button>' +
        (canDelete ? '<button type="button" class="msg-act-btn danger" data-act="delete" data-msg-id="' + escapeHtml(msg.id) + '">Usuń</button>' : "") +
        (!isOwn ? '<button type="button" class="msg-act-btn danger" data-act="report" data-msg-id="' + escapeHtml(msg.id) + '">Zgłoś</button>' : "") +
        "</div>" +
        quickPicker +
        "</article>"
      );
      msg._isNew = false;
    }

    listEl.innerHTML = html.join("");
    if (scrollBottom) {
      scrollStreamToBottom();
    }
  }

  function renderPollHtml(msgId, poll) {
    const question = String(poll.question || "Ankieta");
    const rawOpts = Array.isArray(poll.options) ? poll.options : [];
    if (rawOpts.length === 0) return "";

    const myHash = state.librusHash.toLowerCase();
    const votesObj = poll.votes && typeof poll.votes === "object" ? poll.votes : null;
    const optionCounts = rawOpts.map((opt, idx) => {
      if (typeof opt === "object" && opt !== null) {
        if (typeof opt.count === "number") return opt.count;
        if (typeof opt.votes === "number") return opt.votes;
        if (Array.isArray(opt.voters)) return opt.voters.length;
        if (Array.isArray(opt.votes)) return opt.votes.length;
      }
      if (votesObj) {
        return Object.values(votesObj).filter((v) => Number(v) === idx).length;
      }
      return 0;
    });
    const totalVotes = typeof poll.totalVotes === "number"
      ? poll.totalVotes
      : optionCounts.reduce((a, b) => a + b, 0);

    const optsHtml = rawOpts.map((opt, idx) => {
      const label = typeof opt === "string" ? opt : String(opt.text || opt.label || ("Opcja " + (idx + 1)));
      const count = optionCounts[idx] || 0;
      const pct = totalVotes > 0 ? Math.round((count / totalVotes) * 100) : 0;
      const votedByMe =
        (typeof opt === "object" && opt !== null && Boolean(opt.voted)) ||
        (typeof poll.myVote === "number" && poll.myVote === idx) ||
        (typeof opt === "object" && Array.isArray(opt.voters) && myHash && opt.voters.includes(myHash)) ||
        (votesObj && myHash && Number(votesObj[myHash]) === idx);

      return (
        '<button type="button" class="poll-opt-btn' + (votedByMe ? " voted" : "") + '" data-poll-msg="' + escapeHtml(msgId) + '" data-poll-opt="' + idx + '">' +
        '<span class="poll-bar-fill" style="width:' + pct + '%"></span>' +
        '<span class="poll-opt-text">' + (votedByMe ? "✓ " : "") + escapeHtml(label) + "</span>" +
        '<span class="poll-opt-stat">' + pct + "% (" + count + ")</span>" +
        "</button>"
      );
    }).join("");

    return (
      '<div class="poll-card">' +
      '<div class="poll-head">' +
      '<span class="poll-q">' + escapeHtml(question) + "</span>" +
      '<span class="poll-total">' + totalVotes + " głosów</span>" +
      "</div>" +
      '<div class="poll-options">' + optsHtml + "</div>" +
      "</div>"
    );
  }

  function renderReactionsHtml(msgId, reactions) {
    if (!reactions || typeof reactions !== "object") return "";
    const myHash = state.librusHash.toLowerCase();
    const chips = [];

    for (const [emoji, val] of Object.entries(reactions)) {
      let count = 0;
      let mine = false;
      if (Array.isArray(val)) {
        count = val.length;
        mine = Boolean(myHash && val.includes(myHash));
      } else if (val && typeof val === "object") {
        count = Number(val.count || 0);
        mine = Boolean(val.mine || val.reacted);
      } else {
        count = Number(val || 0);
      }
      if (count <= 0) continue;

      chips.push(
        '<button type="button" class="react-chip' + (mine ? " mine" : "") + '" data-react-msg="' + escapeHtml(msgId) + '" data-react-emoji="' + escapeHtml(emoji) + '">' +
        "<span>" + escapeHtml(emoji) + "</span>" +
        '<span class="react-chip-cnt">' + count + "</span>" +
        "</button>"
      );
    }

    if (chips.length === 0) return "";
    return '<div class="reactions-row">' + chips.join("") + "</div>";
  }

  function inferPromoTierKey(planId) {
    const p = String(planId || "").toLowerCase();
    if (p.includes("ultra")) return "ultra";
    if (p.includes("max")) return "max";
    if (p.includes("pro")) return "pro";
    if (p.includes("plus")) return "plus";
    return "";
  }

  function renderPromoOffersFeed(listEl) {
    if (state.isDemoPresentation) {
      listEl.innerHTML = "";
      return;
    }
    const serverMsgs = (state.messagesByChannel["zsa-oferty"] || []).filter((m) => m && m.content);
    const rotated = PROMO_CARDS.slice(state.promoRotationStep).concat(PROMO_CARDS.slice(0, state.promoRotationStep));

    const html = [
      '<div class="promo-feed-header">' +
      '<span class="eyebrow-tag tag-ad">KANAŁ OBOWIĄZKOWY · PLAN ZCORD FREE</span>' +
      "<h2>Oficjalne oferty ZSA OS 9.4.2</h2>" +
      "<p>Ten kanał finansuje darmowe serwery szkolnego komunikatora ZCord. Przejdź na <strong>ZCord Plus (7,99 zł/m)</strong>, aby natychmiast go ukryć i zyskać 0s slowmode, ankiety oraz 2 000 znaków.</p>" +
      "</div>"
    ];

    // If the live server returned curated promotional cards, render them with native Stripe modal CTAs
    if (serverMsgs.length > 0) {
      const serverRotated = serverMsgs.slice(state.promoRotationStep % serverMsgs.length)
        .concat(serverMsgs.slice(0, state.promoRotationStep % serverMsgs.length));

      for (const msg of serverRotated) {
        const tierKey = inferPromoTierKey(msg.promoPlan || msg.authorTier);
        const cardStyle = tierKey === "ultra" ? "ad-ultra" : tierKey === "max" ? "ad-max" : "";
        const eyebrow = msg.promoBadge || "OFERTA ZSA OS";
        const ctaLabel = msg.promoCtaLabel || (tierKey ? "Aktywuj " + tierKey.toUpperCase() + " (Stripe)" : "Porównaj plany");
        const actions = [];
        if (tierKey) {
          actions.push('<button type="button" class="btn-primary btn-sm" data-direct-checkout="' + escapeHtml(tierKey) + '">' + escapeHtml(ctaLabel) + "</button>");
        }
        actions.push('<button type="button" class="btn-secondary btn-sm" data-open-plans="' + escapeHtml(tierKey || "plus") + '">Porównaj wszystkie plany</button>');
        if (msg.promoCode) {
          actions.push('<button type="button" class="btn-secondary btn-sm" data-copy-promo="1">Kopiuj ' + escapeHtml(msg.promoCode) + "</button>");
        }

        html.push(
          '<article class="ad-card ' + cardStyle + '">' +
          '<div class="ad-card-top">' +
          '<span class="eyebrow-tag">' + escapeHtml(eyebrow) + "</span>" +
          (msg.promoPrice ? '<span class="ad-card-price">' + escapeHtml(msg.promoPrice) + "</span>" : "") +
          "</div>" +
          '<div class="msg-body" style="margin-bottom:10px;">' + renderSafeMarkdown(msg.content) + "</div>" +
          '<div class="ad-card-actions">' + actions.join("") + "</div>" +
          "</article>"
        );
      }

      listEl.innerHTML = html.join("");
      return;
    }

    for (const card of rotated) {
      let primaryBtn = '<button type="button" class="btn-primary btn-sm" data-open-plans="' + escapeHtml(card.tier) + '">Porównaj plany ZCord</button>';
      if (card.tier === "plus" || card.tier === "pro" || card.tier === "max" || card.tier === "ultra") {
        primaryBtn =
          '<button type="button" class="btn-primary btn-sm" data-direct-checkout="' + escapeHtml(card.tier) + '">Aktywuj ' + escapeHtml(card.tier.toUpperCase()) + " (Stripe)</button>" +
          '<button type="button" class="btn-secondary btn-sm" data-open-plans="' + escapeHtml(card.tier) + '">Porównaj plany</button>';
      } else if (card.tier === "zet") {
        primaryBtn = '<button type="button" class="btn-primary btn-sm" data-direct-checkout="ultra">Odblokuj ZSA ULTRA (ZCord + ZET)</button>';
      } else if (card.tier === "code") {
        primaryBtn =
          '<button type="button" class="btn-primary btn-sm" data-copy-promo="1">Kopiuj kod ZSA2026</button>' +
          '<button type="button" class="btn-secondary btn-sm" data-open-plans="plus">Otwórz Subskrypcje ZCord</button>';
      }

      html.push(
        '<article class="ad-card ' + escapeHtml(card.style) + '">' +
        '<div class="ad-card-top">' +
        '<span class="eyebrow-tag">' + escapeHtml(card.eyebrow) + "</span>" +
        '<span class="ad-card-price">' + escapeHtml(card.price) + "</span>" +
        "</div>" +
        "<h3>" + escapeHtml(card.title) + "</h3>" +
        "<p>" + escapeHtml(card.body) + "</p>" +
        '<div class="ad-card-actions">' + primaryBtn + "</div>" +
        "</article>"
      );
    }

    listEl.innerHTML = html.join("");
  }

  function scrollStreamToBottom() {
    const stream = $("messageStream");
    if (stream) {
      stream.scrollTop = stream.scrollHeight;
      $("btnJumpBottom").classList.add("hidden");
    }
  }

  /* ==================== RENDERING: RIGHT DRAWER ==================== */
  function renderDrawerGates() {
    const spec = getTierSpec();
    const ch = getActiveChannel();
    const isOffers = ch && ch.id === "zsa-oferty";

    $("pinForm").classList.toggle("hidden", !spec.pins || isOffers);
    $("pinsUpgradeGate").classList.toggle("hidden", spec.pins || isOffers);

    $("pomoControls").classList.toggle("hidden", !spec.pomodoro || isOffers);
    $("pomoUpgradeGate").classList.toggle("hidden", spec.pomodoro || isOffers);
  }

  function renderDrawerContent() {
    const ch = getActiveChannel();
    if (!ch) return;

    renderDrawerGates();

    // 1. Tablica Klasy (Pins)
    const pins = state.pinsByChannel[ch.id] || [];
    $("drawerPinCount").textContent = String(pins.length);
    const pinsEl = $("pinsList");
    if (pins.length === 0) {
      pinsEl.innerHTML = '<div style="padding:12px;border:1px dashed var(--rule);background:var(--sheet);font-size:12px;color:var(--muted);">Brak przypiętych notatek w tym pokoju.</div>';
    } else {
      const canManagePins = getTierSpec().pins;
      pinsEl.innerHTML = pins.map((p, idx) => {
        const pid = String(p.id || p.pinId || idx);
        const allowDel = p.canDelete !== undefined ? Boolean(p.canDelete && canManagePins) : canManagePins;
        return (
          '<article class="pin-item">' +
          '<div class="pin-item-head">' +
          '<span class="pin-title">' + escapeHtml(p.title || "Notatka") + "</span>" +
          (allowDel ? '<button type="button" class="icon-btn" data-del-pin="' + escapeHtml(pid) + '" title="Usuń przypięcie">×</button>' : "") +
          "</div>" +
          '<div class="pin-body">' + renderSafeMarkdown(p.body || p.content || "") + "</div>" +
          '<div class="pin-meta">' +
          "<span>" + escapeHtml(p.authorNick || p.author || p.createdBy || "Klasa") + "</span>" +
          "<span>" + escapeHtml(formatTimeShort(p.createdAtUtc || p.createdAt)) + "</span>" +
          "</div>" +
          "</article>"
        );
      }).join("");
    }

    // 2. Room Info & Members
    const spec = getTierSpec();
    const fp = e2eeKeys.has(ch.id) ? e2eeKeys.get(ch.id).fingerprint : "Zablokowany";
    $("roomInfoCard").innerHTML =
      '<div class="ri-row"><span class="ri-label">Kanał</span><span class="ri-val">#' + escapeHtml(ch.name) + "</span></div>" +
      '<div class="ri-row"><span class="ri-label">Dostęp</span><span class="ri-val">' + (ch.isPrivate ? "Prywatny (kod)" : "Publiczny szkolny") + "</span></div>" +
      '<div class="ri-row"><span class="ri-label">Szyfrowanie</span><span class="ri-val">' + (ch.isEncrypted ? "<code>AES-256-GCM (" + escapeHtml(fp) + ")</code>" : "TLS (standardowe)") + "</span></div>" +
      (ch.inviteCode ? '<div class="ri-row"><span class="ri-label">Kod zaproszenia</span><span class="ri-val"><code>' + escapeHtml(ch.inviteCode) + "</code></span></div>" : "") +
      '<div class="ri-row"><span class="ri-label">Limit znaków</span><span class="ri-val">' + spec.maxChars + " znaków (" + escapeHtml(spec.badge) + ")</span></div>";

    // Derive active participants from server member list + message authors + self
    const peopleMap = new Map();
    peopleMap.set(state.librusHash.toLowerCase() || "self", {
      name: state.nickname + " (Ty)",
      tier: state.effectiveTier
    });

    const msgs = state.messagesByChannel[ch.id] || [];
    for (const m of msgs) {
      if (m.isAi) continue;
      const key = m.authorHash || m.author.toLowerCase();
      if (!peopleMap.has(key)) {
        peopleMap.set(key, { name: m.author, tier: m.authorTier || "free" });
      }
    }

    const membersList = $("membersList");
    membersList.innerHTML = Array.from(peopleMap.values()).map((person) => {
      const badge = person.tier && person.tier !== "free"
        ? '<span class="tier-mini ' + tierBadgeClass(person.tier) + '">' + escapeHtml(getTierSpec(person.tier).badge) + "</span>"
        : "";
      return (
        '<li class="member-item">' +
        '<div class="member-left"><span class="member-status-sq"></span><span class="member-name">' + escapeHtml(person.name) + "</span></div>" +
        badge +
        "</li>"
      );
    }).join("");

    updatePomodoroUi();
  }

  function updatePomodoroUi() {
    const ch = getActiveChannel();
    const pomo = ch ? state.pomodoroByChannel[ch.id] : null;
    const badge = $("btnPomodoroBadge");
    const badgeText = $("pomoBadgeText");
    const clockEl = $("pomoClock");
    const phaseEl = $("pomoPhase");
    const fillEl = $("pomoProgressFill");
    const metaEl = $("pomoMeta");

    const isRunning = Boolean(pomo && (pomo.state === "running" || pomo.running === true));
    const isPaused = Boolean(pomo && pomo.state === "paused");
    const rawRem = pomo ? (pomo.remainingSec !== undefined ? pomo.remainingSec : pomo.remainingSeconds) : undefined;

    if (!pomo || (!isRunning && !isPaused && !pomo.endsAtUtc)) {
      if (badge) badge.classList.add("hidden");
      if (clockEl) {
        const idleMin = pomo && Number(pomo.minutes) > 0 ? Number(pomo.minutes) : 25;
        clockEl.textContent = String(idleMin).padStart(2, "0") + ":00";
      }
      if (phaseEl) phaseEl.textContent = "GOTOWY DO SESJI";
      if (fillEl) fillEl.style.width = "0%";
      if (metaEl) metaEl.textContent = "Brak aktywnej sesji w tym pokoju.";
      return;
    }

    const totalSec = Math.max(60, Number(pomo.durationSec || pomo.durationSeconds || (pomo.minutes ? pomo.minutes * 60 : 1500)));
    let remaining = 0;

    if (isRunning && pomo.endsAtUtc) {
      remaining = Math.max(0, Math.ceil((Date.parse(pomo.endsAtUtc) - Date.now()) / 1000));
    } else if (typeof rawRem === "number") {
      remaining = Math.max(0, Math.floor(rawRem));
    }

    const mins = Math.floor(remaining / 60);
    const secs = remaining % 60;
    const formatted = String(mins).padStart(2, "0") + ":" + String(secs).padStart(2, "0");
    const pct = Math.min(100, Math.max(0, Math.round(((totalSec - remaining) / totalSec) * 100)));

    if (clockEl) clockEl.textContent = formatted;
    if (fillEl) fillEl.style.width = pct + "%";

    const isBreak = totalSec <= 600;
    const phaseLabel = remaining === 0 && isRunning
      ? "SESJA ZAKOŃCZONA"
      : isRunning
        ? (isBreak ? "PRZERWA" : "SESJA SKUPIENIA")
        : "WSTRZYMANO";

    if (phaseEl) phaseEl.textContent = phaseLabel;
    if (metaEl) {
      const starter = pomo.startedByNick || pomo.startedBy || pomo.author || "Uczestnik";
      metaEl.textContent = isRunning
        ? "Prowadzi: " + starter + " · zsynchronizowano z klasą"
        : "Zatrzymano przez: " + starter;
    }

    if (badge && badgeText) {
      if (isRunning && remaining > 0) {
        badge.classList.remove("hidden");
        badgeText.textContent = (isBreak ? "PRZERWA " : "POMODORO ") + formatted;
      } else {
        badge.classList.add("hidden");
      }
    }

    if (isRunning && remaining === 0 && pomo.endsAtUtc && state.pomoLastNotifiedEnd !== pomo.endsAtUtc) {
      state.pomoLastNotifiedEnd = pomo.endsAtUtc;
      playSound("pomodoro");
      showToast(isBreak ? "Koniec przerwy Pomodoro! Wracamy do nauki." : "Sesja Pomodoro zakończona! Czas na 5 min przerwy.", "success");
    }
  }

  /* ==================== SUBSKRYPCJE ZCORD MODAL (ALL 5 TIERS) ==================== */
  function getCheckoutUrlForTier(tierKey, cycleOverride) {
    const cycle = cycleOverride || state.billingCycle || "annual";
    const u = state.billingUrls || DEFAULT_BILLING_URLS;
    if (tierKey === "plus") return cycle === "annual" ? u.zcordPlusAnnualUrl : u.zcordPlusMonthlyUrl;
    if (tierKey === "pro") return cycle === "annual" ? u.zcordProAnnualUrl : u.zcordProMonthlyUrl;
    if (tierKey === "max") return cycle === "annual" ? u.zcordMaxAnnualUrl : u.zcordMaxMonthlyUrl;
    if (tierKey === "ultra") return cycle === "annual" ? u.ultraAnnualUrl : u.ultraMonthlyUrl;
    return "";
  }

  function syncTierAuto(force) {
    const now = Date.now();
    if (!force && (now - state.lastTierSyncAtMs) < 15000) return;
    state.lastTierSyncAtMs = now;
    postBridge("refresh_tier", {});
    postBridge("get_init_state", {});
  }

  function openStripeModalCheckout(url) {
    if (!isSafeHttpsUrl(url)) {
      showToast("Brak poprawnego adresu płatności Stripe.", "error");
      return;
    }
    postBridge("open_stripe_checkout", { url });
  }

  function renderPlansModal() {
    const annual = state.billingCycle === "annual";
    $("btnCycleMonthly").classList.toggle("active", !annual);
    $("btnCycleAnnual").classList.toggle("active", annual);
    const promoCode = state.billingUrls.promoCode || "ZSA2026";
    $("promoCodeLabel").textContent = promoCode;

    const tiers = [
      {
        key: "free",
        name: "ZCord Free",
        badge: "FREE",
        promoText: "PLAN STARTOWY",
        promoClass: "promo-free",
        cardClass: "plan-free",
        isFree: true,
        price: "0 zł",
        period: "/ na zawsze",
        caption: "Dla każdego ucznia ZSA OS",
        features: [
          { text: "Oficjalne kanały szkolne ZSA OS", warn: false },
          { text: "1 własny kanał (maks. 15 osób)", warn: false },
          { text: "Limit 500 znaków · slowmode 3s", warn: false },
          { text: "Obowiązkowy kanał #zsa-oferty", warn: true }
        ]
      },
      {
        key: "plus",
        name: "ZCord Plus",
        badge: "PLUS",
        promoText: "BEZ REKLAM",
        promoClass: "promo-plus",
        cardClass: "plan-plus",
        isFree: false,
        oldPrice: "7,99 zł",
        price: annual ? "4,79 zł" : "7,99 zł",
        period: "/ mies.",
        caption: annual ? "Rozliczane rocznie: 57,48 zł / rok" : "Rozliczane co miesiąc • kod " + promoCode,
        features: [
          { text: "Zero reklam — ukrywa #zsa-oferty", warn: false },
          { text: "Do 5 własnych kanałów", warn: false },
          { text: "2 000 znaków · 0s slowmode", warn: false },
          { text: "Reakcje, ankiety i odznaka PLUS", warn: false }
        ]
      },
      {
        key: "pro",
        name: "ZCord Pro",
        badge: "PRO",
        promoText: "POPULARNY • E2EE",
        promoClass: "promo-pro",
        cardClass: "plan-pro",
        isFree: false,
        oldPrice: "14,99 zł",
        price: annual ? "8,99 zł" : "14,99 zł",
        period: "/ mies.",
        caption: annual ? "Rozliczane rocznie: 107,88 zł / rok" : "Rozliczane co miesiąc • kod " + promoCode,
        features: [
          { text: "Wszystko z Plus + 20 kanałów", warn: false },
          { text: "4 000 znaków w wiadomości", warn: false },
          { text: "Pokoje szyfrowane E2EE (AES-256)", warn: false },
          { text: "Tablica Klasy, eksport .md, ramka PRO", warn: false }
        ]
      },
      {
        key: "max",
        name: "ZCord Max",
        badge: "MAX",
        promoText: "PEŁNY PAKIET",
        promoClass: "promo-max",
        cardClass: "plan-max",
        isFree: false,
        oldPrice: "24,99 zł",
        price: annual ? "14,99 zł" : "24,99 zł",
        period: "/ mies.",
        caption: annual ? "Rozliczane rocznie: 179,88 zł / rok" : "Rozliczane co miesiąc • kod " + promoCode,
        features: [
          { text: "Wszystko z Pro + nielimitowane kanały", warn: false },
          { text: "8 000 znaków · własne kody zaproszeń", warn: false },
          { text: "Asystent /zas AI w czacie", warn: false },
          { text: "Pomodoro 25/5, moderacja, herb MAX", warn: false }
        ]
      },
      {
        key: "ultra",
        name: "ZSA ULTRA",
        badge: "ULTRA",
        promoText: "ALL-IN-ONE • VIP",
        promoClass: "promo-ultra",
        cardClass: "plan-ultra",
        isFree: false,
        oldPrice: "59,99 zł",
        price: annual ? "35,99 zł" : "59,99 zł",
        period: "/ mies.",
        caption: annual ? "Rozliczane rocznie: 431,88 zł / rok" : "Rozliczane co miesiąc • kod " + promoCode,
        features: [
          { text: "ZCord Max (wszystkie funkcje)", warn: false },
          { text: "ZET PRO (AES-256 + LAN Turbo)", warn: false },
          { text: "ZSA OS ULTRA na 10 urządzeniach", warn: false },
          { text: "Jedna subskrypcja na cały ekosystem", warn: false }
        ]
      }
    ];

    const curRank = getTierSpec().rank;
    const grid = $("plansGrid");
    grid.innerHTML = tiers.map((t) => {
      const isCurrent = t.key === state.effectiveTier;
      const isIncluded = TIER_LIMITS[t.key].rank < curRank;

      let ctaHtml;
      if (isCurrent) {
        ctaHtml = '<button type="button" class="btn-secondary btn-sm btn-full" disabled>Aktywny plan</button>';
      } else if (t.key === "free" || isIncluded) {
        ctaHtml = '<button type="button" class="btn-secondary btn-sm btn-full" disabled>W ramach planu</button>';
      } else {
        const btnCls = t.key === "ultra"
          ? "btn-primary btn-ultra-flagship btn-stamp btn-sm btn-full"
          : "btn-primary btn-stamp btn-sm btn-full";
        ctaHtml =
          '<button type="button" class="' + btnCls + '" data-buy-tier="' + escapeHtml(t.key) + '">' +
          "Wybierz " + escapeHtml(t.name) +
          "</button>";
      }

      let metaRowHtml;
      if (t.isFree) {
        metaRowHtml = '<div class="tier-price-meta-row"><span class="tier-price-placeholder">Plan podstawowy</span></div>';
      } else if (annual) {
        metaRowHtml =
          '<div class="tier-price-meta-row">' +
          '<span class="tier-old-price">' + escapeHtml(t.oldPrice) + "</span>" +
          '<span class="tier-save-pill">-40% TANIEJ</span>' +
          "</div>";
      } else {
        metaRowHtml = '<div class="tier-price-meta-row is-hidden"></div>';
      }

      return (
        '<article class="plan-card ' + t.cardClass + (isCurrent ? " plan-current" : "") + '">' +
        '<div class="tier-promo-bar ' + t.promoClass + '"><span>' + escapeHtml(t.promoText) + "</span></div>" +
        '<div class="plan-card-inner">' +
        '<div class="plan-card-head">' +
        '<h3 class="plan-card-name">' + escapeHtml(t.name) + "</h3>" +
        '<span class="tier-mini ' + tierBadgeClass(t.key) + '">' + escapeHtml(t.badge) + "</span>" +
        "</div>" +
        '<div class="tier-price-block">' +
        metaRowHtml +
        '<div class="plan-price-row">' +
        '<span class="plan-price">' + escapeHtml(t.price) + "</span>" +
        '<span class="plan-period">' + escapeHtml(t.period) + "</span>" +
        "</div>" +
        '<div class="plan-alt-price">' + escapeHtml(t.caption) + "</div>" +
        "</div>" +
        '<ul class="plan-features">' +
        t.features.map((f) =>
          '<li><span class="pf-mark' + (f.warn ? " pf-warn" : "") + '">' + (f.warn ? "!" : "✓") + "</span><span>" + escapeHtml(f.text) + "</span></li>"
        ).join("") +
        "</ul>" +
        '<div class="plan-card-footer">' + ctaHtml + "</div>" +
        "</div>" +
        "</article>"
      );
    }).join("");

    $("plansStatusNote").textContent =
      "Aktywny plan: " + getTierSpec().label + (state.librusConnected ? " · powiązano z kontem Librus" : " · połącz Librus w ZSA OS, aby przypisać zakup do konta");
  }

  /* ==================== MODALS & CONTEXTUAL UPGRADE PROMPTS ==================== */
  function openModal(id) {
    const el = $(id);
    if (!el) return;
    el.classList.remove("hidden");
    if (id === "modalPlans") {
      renderPlansModal();
      syncTierAuto(true);
    }
  }

  function closeModal(id) {
    const el = $(id);
    if (el) el.classList.add("hidden");
  }

  function closeAllModals() {
    document.querySelectorAll(".modal-backdrop").forEach((m) => m.classList.add("hidden"));
  }

  function showUpgradePrompt(eyebrow, title, desc, highlight) {
    $("upgradeEyebrow").textContent = eyebrow;
    $("modalUpgradeTitle").textContent = title;
    $("upgradeDesc").textContent = desc;
    $("upgradeHighlight").textContent = highlight;
    openModal("modalUpgradeNotice");
  }

  /* ==================== USER ACTIONS (SEND, /ZAS AI, POLLS, REACTIONS, PINS, POMODORO) ==================== */
  function updateCharCounter() {
    const txt = $("txtMessage");
    const counter = $("charCounter");
    if (!txt || !counter) return;
    const max = getTierSpec().maxChars;
    const len = txt.value.length;
    counter.textContent = len + " / " + max;
    counter.classList.toggle("over-limit", len > max);
  }

  function renderReplyBar() {
    const bar = $("replyBar");
    if (!state.replyTo) {
      bar.classList.add("hidden");
      return;
    }
    $("replyTargetAuthor").textContent = state.replyTo.author;
    $("replyTargetSnippet").textContent = state.replyTo.snippet;
    bar.classList.remove("hidden");
  }

  async function handleSendMessage(ev) {
    if (ev) ev.preventDefault();
    if (state.sending) return;

    const ch = getActiveChannel();
    if (!ch || ch.readOnly || ch.id === "zsa-oferty") return;

    const input = $("txtMessage");
    const raw = (input.value || "").trim();
    if (!raw) return;

    const spec = getTierSpec();
    if (raw.length > spec.maxChars) {
      showToast("Przekroczono limit " + spec.maxChars + " znaków dla planu " + spec.label + ".", "error");
      return;
    }

    // Special /zas AI command (Max / ULTRA)
    if (raw.toLowerCase().startsWith("/zas ") || raw.toLowerCase() === "/zas") {
      if (!spec.zasAi) {
        showUpgradePrompt(
          "ASYSTENT /ZAS AI W CZACIE",
          "Komenda /zas wymaga ZCord Max lub ZSA ULTRA",
          "Asystent AI ZAS odpowiada bezpośrednio na kanale klasowym na pytania z INF.03, INF.04, matematyki i baz danych.",
          "ZCord Max (24,99 zł/m) lub ZSA ULTRA All-in-One (59,99 zł/m) odblokowują /zas AI oraz Pokój Nauki Pomodoro."
        );
        return;
      }
      const question = raw.slice(4).trim();
      if (!question) {
        showToast("Wpisz pytanie po komendzie, np. /zas wyjaśnij różnicę między INNER JOIN a LEFT JOIN", "error");
        return;
      }
      input.value = "";
      autoResizeTextarea();
      updateCharCounter();
      await runZasAiCommand(ch, question);
      return;
    }

    // Enforce Free 3s slowmode client-side
    const now = Date.now();
    if (spec.slowmodeSec > 0 && now < state.slowmodeUntilMs) {
      const waitSec = Math.ceil((state.slowmodeUntilMs - now) / 1000);
      showToast("Slowmode planu Free: poczekaj jeszcze " + waitSec + " s (0s slowmode w ZCord Plus).", "error");
      return;
    }

    if (!state.connected) {
      showToast("Brak połączenia z serwerem ZCord. Połącz Librus i odśwież sesję.", "error");
      return;
    }

    if (ch.isEncrypted && !e2eeKeys.has(ch.id)) {
      showToast("Najpierw odblokuj pokój E2EE, wpisując hasło szyfrowania u góry kanału.", "error");
      $("txtE2eePass").focus();
      return;
    }

    state.sending = true;
    $("btnSendMsg").disabled = true;

    try {
      let body;
      if (ch.isEncrypted) {
        const enc = await encryptChannelPayload(ch.id, raw);
        body = {
          channelId: ch.id,
          content: "[E2EE]",
          replyToId: state.replyTo ? state.replyTo.id : null,
          poll: null,
          e2ee: true,
          iv: enc.iv,
          ciphertext: enc.ciphertext
        };
      } else {
        body = {
          channelId: ch.id,
          content: raw,
          replyToId: state.replyTo ? state.replyTo.id : null,
          poll: null,
          e2ee: false
        };
      }

      const res = await apiFetch("/api/zcord/messages", { method: "POST", body });
      if (!res || !res.ok) {
        showToast((res && (res.error || res.message)) || "Nie udało się wysłać wiadomości.", "error");
        return;
      }

      input.value = "";
      autoResizeTextarea();
      updateCharCounter();
      state.replyTo = null;
      renderReplyBar();

      if (spec.slowmodeSec > 0) {
        state.slowmodeUntilMs = Date.now() + spec.slowmodeSec * 1000;
        startSlowmodeCountdown();
      }

      if (res.message) {
        const norm = normalizeMessage(res.message);
        norm._isNew = true;
        if (ch.isEncrypted && norm.e2ee && norm.iv) {
          decryptedCache.set(ch.id + ":" + norm.id + ":" + norm.iv, raw);
        }
        const list = state.messagesByChannel[ch.id] || [];
        if (!list.some((m) => m.id === norm.id)) {
          list.push(norm);
          state.messagesByChannel[ch.id] = list;
          state.lastSinceByChannel[ch.id] = norm.createdAt || norm.id;
        }
        renderMessages(true);
      } else {
        await pollActiveChannel(false);
      }
    } catch (err) {
      showToast(err && err.message ? err.message : "Błąd podczas wysyłania wiadomości.", "error");
    } finally {
      state.sending = false;
      $("btnSendMsg").disabled = false;
    }
  }

  function startSlowmodeCountdown() {
    const lbl = $("slowmodeLabel");
    if (!lbl) return;
    const tick = () => {
      const rem = Math.ceil((state.slowmodeUntilMs - Date.now()) / 1000);
      if (rem > 0) {
        lbl.textContent = "Slowmode: " + rem + "s";
        setTimeout(tick, 300);
      } else {
        lbl.textContent = "Slowmode: " + getTierSpec().slowmodeSec + "s";
      }
    };
    tick();
  }

  async function runZasAiCommand(ch, question) {
    $("zasAiWorking").classList.remove("hidden");
    scrollStreamToBottom();

    try {
      // Build brief recent text context for AI (never send encrypted ciphertext)
      const recent = (state.messagesByChannel[ch.id] || [])
        .filter((m) => !m.e2ee && m.content)
        .slice(-6)
        .map((m) => ({
          role: m.isAi ? "assistant" : "user",
          content: m.author + ": " + m.content.slice(0, 300)
        }));

      const aiRes = await apiFetch("/api/ai/chat", {
        method: "POST",
        body: {
          message: question,
          history: recent,
          studentName: state.nickname,
          activeClass: state.className
        }
      });

      const answer = aiRes && (aiRes.reply || aiRes.answer || aiRes.text || aiRes.content);
      if (!answer) {
        const errTxt = (aiRes && (aiRes.error || aiRes.message)) || "Serwer AI ZAS nie zwrócił odpowiedzi.";
        showToast(errTxt, "error");
        return;
      }

      const formatted = "**[ZAS AI · odpowiedź na:** `" + question.slice(0, 120) + "` **]**\n\n" + String(answer).trim();
      const maxLen = getTierSpec().maxChars;
      const safeOut = formatted.length > maxLen ? formatted.slice(0, maxLen - 3) + "..." : formatted;

      // Publish the AI answer to the channel so the class benefits (encrypting if E2EE room!)
      if (state.connected && (!ch.isEncrypted || e2eeKeys.has(ch.id))) {
        let postBody;
        if (ch.isEncrypted) {
          const enc = await encryptChannelPayload(ch.id, safeOut);
          postBody = { channelId: ch.id, content: "[E2EE]", e2ee: true, iv: enc.iv, ciphertext: enc.ciphertext };
        } else {
          postBody = { channelId: ch.id, content: safeOut, e2ee: false };
        }
        const sent = await apiFetch("/api/zcord/messages", { method: "POST", body: postBody });
        if (sent && sent.ok) {
          await pollActiveChannel(false);
          playSound("pass");
          return;
        }
      }

      // Fallback local AI card in stream
      const list = state.messagesByChannel[ch.id] || [];
      list.push(normalizeMessage({
        id: "zas-ai-" + Date.now(),
        channelId: ch.id,
        author: "ZAS AI",
        authorTier: "max",
        content: safeOut,
        createdAt: new Date().toISOString(),
        isAi: true
      }));
      state.messagesByChannel[ch.id] = list;
      renderMessages(true);
      playSound("pass");
    } finally {
      $("zasAiWorking").classList.add("hidden");
    }
  }

  async function handleCreateChannel(ev) {
    ev.preventDefault();
    const errBox = $("createChError");
    errBox.classList.add("hidden");

    const name = ($("txtNewChName").value || "").trim();
    const topic = ($("txtNewChTopic").value || "").trim();
    const isPrivate = $("chkNewChPrivate").checked;
    const isEncrypted = $("chkNewChEncrypted").checked;
    const localPass = ($("txtNewChPass").value || "").trim();
    const customInviteCode = ($("txtNewChCustomCode").value || "").trim();

    const spec = getTierSpec();
    if (isEncrypted && !spec.e2ee) {
      closeModal("modalCreateChannel");
      showUpgradePrompt(
        "SZYFROWANIE END-TO-END",
        "Pokoje E2EE AES-256-GCM wymagają ZCord Pro",
        "Szyfrowanie wiadomości kluczem wyprowadzanym lokalnie (PBKDF2-SHA256) jest dostępne od planu ZCord Pro.",
        "ZCord Pro (14,99 zł/m) odblokowuje prywatne pokoje E2EE, Tablicę Klasy oraz eksport notatek Markdown."
      );
      return;
    }

    if (customInviteCode && !spec.customInvite) {
      closeModal("modalCreateChannel");
      showUpgradePrompt(
        "WŁASNE KODY ZAPROSZEŃ",
        "Własne kody zaproszeń wymagają ZCord Max",
        "Tworzenie własnych, zapamiętywalnych kodów zaproszeń (np. KLASA4TP) odblokowuje się w planie ZCord Max i ZSA ULTRA.",
        "ZCord Max (24,99 zł/m) oferuje również /zas AI w czacie oraz Pokój Nauki Pomodoro."
      );
      return;
    }

    if (!state.connected) {
      errBox.textContent = "Najpierw połącz konto Librus i sesję ZCord.";
      errBox.classList.remove("hidden");
      return;
    }

    $("btnSubmitCreateCh").disabled = true;
    try {
      const res = await apiFetch("/api/zcord/channels", {
        method: "POST",
        body: {
          name,
          topic,
          isPrivate: isPrivate || isEncrypted,
          isEncrypted,
          customInviteCode: customInviteCode || undefined
        }
      });

      if (!res || !res.ok || !res.channel) {
        errBox.textContent = (res && (res.error || res.message)) || "Nie udało się utworzyć kanału.";
        errBox.classList.remove("hidden");
        return;
      }

      const created = normalizeChannel(res.channel);
      if (created.isEncrypted && localPass) {
        await deriveChannelE2eeKey(localPass, created.id);
      }

      await loadChannels();
      selectChannel(created.id);
      closeModal("modalCreateChannel");
      $("createChannelForm").reset();
      $("newChPassWrap").classList.add("hidden");
      $("newChSlugPreview").textContent = "#nowy-kanal";
      showToast("Utworzono kanał #" + created.name + (created.inviteCode ? " · kod: " + created.inviteCode : ""), "success");
      playSound("pass");
    } finally {
      $("btnSubmitCreateCh").disabled = false;
    }
  }

  async function handleJoinChannel(ev) {
    ev.preventDefault();
    const errBox = $("joinChError");
    errBox.classList.add("hidden");

    const inviteCode = ($("txtJoinCode").value || "").trim().toUpperCase();
    if (!inviteCode) return;

    if (!state.connected) {
      errBox.textContent = "Najpierw połącz konto Librus i sesję ZCord.";
      errBox.classList.remove("hidden");
      return;
    }

    $("btnSubmitJoinCh").disabled = true;
    try {
      const res = await apiFetch("/api/zcord/channels/join", {
        method: "POST",
        body: { inviteCode }
      });

      if (!res || !res.ok || !res.channel) {
        errBox.textContent = (res && (res.error || res.message)) || "Nieprawidłowy kod zaproszenia lub osiągnięto limit członków.";
        errBox.classList.remove("hidden");
        return;
      }

      const joined = normalizeChannel(res.channel);
      await loadChannels();
      selectChannel(joined.id);
      closeModal("modalJoinChannel");
      $("joinChannelForm").reset();
      showToast("Dołączono do pokoju #" + joined.name, "success");
      playSound("pass");
    } finally {
      $("btnSubmitJoinCh").disabled = false;
    }
  }

  async function handleDeleteOrLeaveChannel() {
    const ch = getActiveChannel();
    if (!ch) return;

    if (ch.id === "zsa-oferty") {
      showUpgradePrompt(
        "OBOWIĄZKOWY KANAŁ PLANU FREE",
        "Ukryj #zsa-oferty w ZCord Plus",
        "Kanał #zsa-oferty nie może zostać opuszczony ani wyciszony w planie ZCord Free. Po aktywacji ZCord Plus, Pro, Max lub ZSA ULTRA znika automatycznie!",
        "ZCord Plus: tylko 7,99 zł/m lub 57,48 zł/rok (-40%) · kod rabatowy ZSA2026."
      );
      return;
    }

    if (ch.official) return;

    const res = await apiFetch("/api/zcord/channels", {
      method: "DELETE",
      body: { channelId: ch.id }
    });

    if (!res || !res.ok) {
      showToast((res && (res.error || res.message)) || "Nie udało się usunąć kanału.", "error");
      return;
    }

    e2eeKeys.delete(ch.id);
    delete state.messagesByChannel[ch.id];
    await loadChannels();
    showToast("Usunięto kanał #" + ch.name, "success");
  }

  async function handleCreatePoll(ev) {
    ev.preventDefault();
    const errBox = $("pollError");
    errBox.classList.add("hidden");

    const ch = getActiveChannel();
    if (!ch || ch.readOnly) return;

    const question = ($("txtPollQuestion").value || "").trim();
    const options = Array.from(document.querySelectorAll(".poll-opt-input"))
      .map((el) => el.value.trim())
      .filter(Boolean);

    if (!question || options.length < 2) {
      errBox.textContent = "Podaj pytanie oraz co najmniej 2 opcje odpowiedzi.";
      errBox.classList.remove("hidden");
      return;
    }

    $("btnSubmitPoll").disabled = true;
    try {
      const res = await apiFetch("/api/zcord/messages", {
        method: "POST",
        body: {
          channelId: ch.id,
          content: "Ankieta: " + question,
          poll: { question, options: options.slice(0, 5) },
          e2ee: false
        }
      });

      if (!res || !res.ok) {
        errBox.textContent = (res && (res.error || res.message)) || "Nie udało się opublikować ankiety.";
        errBox.classList.remove("hidden");
        return;
      }

      closeModal("modalPoll");
      $("pollForm").reset();
      await pollActiveChannel(false);
      showToast("Opublikowano ankietę na #" + ch.name, "success");
      playSound("pass");
    } finally {
      $("btnSubmitPoll").disabled = false;
    }
  }

  async function handlePollVote(messageId, optionIndex) {
    const ch = getActiveChannel();
    if (!ch || !state.connected) return;
    const res = await apiFetch("/api/zcord/polls/vote", {
      method: "POST",
      body: { channelId: ch.id, messageId, optionIndex: Number(optionIndex) }
    });
    if (res && res.ok && res.poll) {
      const list = state.messagesByChannel[ch.id] || [];
      const target = list.find((m) => m.id === messageId);
      if (target) target.poll = res.poll;
      renderMessages(false);
    } else if (res && res.error) {
      showToast(res.error, "error");
    }
  }

  async function handleToggleReaction(messageId, emoji) {
    if (!getTierSpec().reactions) {
      showUpgradePrompt(
        "REAKCJE W CZACIE",
        "Reakcje emoji wymagają ZCord Plus",
        "Reagowanie na wiadomości kolegów i głosowanie w ankietach odblokowuje się już w planie ZCord Plus.",
        "ZCord Plus (7,99 zł/m) usuwa także #zsa-oferty oraz slowmode 3s!"
      );
      return;
    }
    const ch = getActiveChannel();
    if (!ch || !state.connected) return;

    state.openReactPickerMsgId = null;
    const res = await apiFetch("/api/zcord/reactions", {
      method: "POST",
      body: { channelId: ch.id, messageId, emoji }
    });

    if (res && res.ok && res.reactions) {
      const list = state.messagesByChannel[ch.id] || [];
      const target = list.find((m) => m.id === messageId);
      if (target) target.reactions = res.reactions;
      renderMessages(false);
    } else if (res && res.error) {
      showToast(res.error, "error");
    }
  }

  async function handleDeleteMessage(messageId) {
    const ch = getActiveChannel();
    if (!ch || !state.connected) return;
    const res = await apiFetch("/api/zcord/messages", {
      method: "DELETE",
      body: { channelId: ch.id, messageId }
    });
    if (res && res.ok) {
      state.messagesByChannel[ch.id] = (state.messagesByChannel[ch.id] || []).filter((m) => m.id !== messageId);
      renderMessages(false);
      showToast("Wiadomość została usunięta.", "success");
    } else {
      showToast((res && (res.error || res.message)) || "Brak uprawnień do usunięcia tej wiadomości.", "error");
    }
  }

  async function handleSubmitReport(ev) {
    ev.preventDefault();
    if (!state.reportTarget) return;

    const reasonBase = $("selReportReason").value || "Inne";
    const note = ($("txtReportNote").value || "").trim();
    const reason = note ? reasonBase + " — " + note : reasonBase;

    const res = await apiFetch("/api/zcord/report", {
      method: "POST",
      body: {
        channelId: state.reportTarget.channelId,
        messageId: state.reportTarget.messageId,
        reason
      }
    });

    closeModal("modalReport");
    $("reportForm").reset();
    state.reportTarget = null;

    if (res && res.ok) {
      showToast("Zgłoszenie zostało przekazane do moderacji ZSA OS.", "success");
    } else {
      showToast((res && (res.error || res.message)) || "Nie udało się wysłać zgłoszenia.", "error");
    }
  }

  async function handleAddPin(ev) {
    ev.preventDefault();
    const ch = getActiveChannel();
    if (!ch || !state.connected) return;
    if (!getTierSpec().pins) {
      showUpgradePrompt("TABLICA KLASY", "Przypinanie notatek wymaga ZCord Pro", "Przypinaj wzory, terminy sprawdzianów i materiały na Tablicy Klasy w planie ZCord Pro.", "ZCord Pro: 14,99 zł/m lub 107,88 zł/rok (-40%).");
      return;
    }

    const title = ($("txtPinTitle").value || "").trim();
    const body = ($("txtPinBody").value || "").trim();
    if (!title || !body) return;

    const res = await apiFetch("/api/zcord/pins", {
      method: "POST",
      body: { channelId: ch.id, title, body, action: "add" }
    });

    if (res && res.ok) {
      if (Array.isArray(res.pins)) {
        state.pinsByChannel[ch.id] = res.pins;
      }
      $("pinForm").reset();
      renderDrawerContent();
      showToast("Przypięto notatkę na Tablicy Klasy.", "success");
    } else {
      showToast((res && (res.error || res.message)) || "Nie udało się przypiąć notatki.", "error");
    }
  }

  async function handleDeletePin(pinId) {
    const ch = getActiveChannel();
    if (!ch || !state.connected) return;
    const res = await apiFetch("/api/zcord/pins", {
      method: "POST",
      body: { channelId: ch.id, pinId, action: "delete" }
    });
    if (res && res.ok) {
      if (Array.isArray(res.pins)) {
        state.pinsByChannel[ch.id] = res.pins;
      } else {
        state.pinsByChannel[ch.id] = (state.pinsByChannel[ch.id] || []).filter((p) => String(p.id || p.pinId) !== String(pinId));
      }
      renderDrawerContent();
      showToast("Usunięto przypiętą notatkę.", "success");
    }
  }

  async function handlePomodoroAction(action, minutes) {
    if (!getTierSpec().pomodoro) {
      showUpgradePrompt("POKÓJ NAUKI POMODORO", "Sterowanie Pomodoro wymaga ZCord Max", "Synchronizuj wspólne sesje skupienia 25/5 na kanale klasowym z planem ZCord Max lub ZSA ULTRA.", "ZCord Max: 24,99 zł/m · ZSA ULTRA: 59,99 zł/m.");
      return;
    }
    const ch = getActiveChannel();
    if (!ch || !state.connected) return;

    const res = await apiFetch("/api/zcord/pomodoro", {
      method: "POST",
      body: { channelId: ch.id, action, minutes: Number(minutes) || 25 }
    });

    if (res && res.ok && res.pomodoro !== undefined) {
      state.pomodoroByChannel[ch.id] = res.pomodoro;
      state.pomoLastNotifiedEnd = "";
      updatePomodoroUi();
      showToast(action === "start" ? "Uruchomiono Pokój Nauki Pomodoro (" + minutes + " min)." : action === "pause" ? "Wstrzymano zegar Pomodoro." : "Zresetowano zegar Pomodoro.", "success");
    } else {
      showToast((res && (res.error || res.message)) || "Nie udało się zaktualizować zegara Pomodoro.", "error");
    }
  }

  function handleExportMarkdown() {
    if (!getTierSpec().exportMd) {
      showUpgradePrompt(
        "EKSPORT NOTATEK MARKDOWN",
        "Eksport .md wymaga ZCord Pro",
        "Eksportuj wiadomości z kanału oraz przypiętą Tablicę Klasy do czystego pliku Markdown (.md) od planu ZCord Pro.",
        "ZCord Pro (14,99 zł/m) obejmuje również E2EE AES-256-GCM oraz Tablicę Klasy."
      );
      return;
    }

    const ch = getActiveChannel();
    if (!ch) return;

    const lines = [
      "# ZCord — #" + ch.name,
      "",
      "> Temat: " + (ch.topic || "Brak"),
      "> Data eksportu: " + new Date().toLocaleString("pl-PL"),
      ""
    ];

    const pins = state.pinsByChannel[ch.id] || [];
    if (pins.length > 0) {
      lines.push("## Tablica Klasy (Przypięte notatki)", "");
      for (const p of pins) {
        lines.push("### " + (p.title || "Notatka"), "", (p.body || p.content || ""), "");
      }
    }

    lines.push("## Wiadomości", "");
    const msgs = state.messagesByChannel[ch.id] || [];
    for (const m of msgs) {
      const cacheKey = ch.id + ":" + m.id + ":" + m.iv;
      const body = m.e2ee ? (decryptedCache.get(cacheKey) || "[Zaszyfrowano E2EE]") : m.content;
      lines.push("- **" + m.author + "** (" + formatDateTimeFull(m.createdAt) + "):", "", body, "");
    }

    const markdown = lines.join("\n");
    copyText(markdown, "Skopiowano eksport Markdown (#" + ch.name + ") do schowka i zapisano plik .md!");

    try {
      const blob = new Blob([markdown], { type: "text/markdown;charset=utf-8" });
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = "zcord-" + slugifyChannel(ch.name) + ".md";
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch {
      // Clipboard copy already succeeded
    }
  }

  function autoResizeTextarea() {
    const el = $("txtMessage");
    if (!el) return;
    el.style.height = "auto";
    el.style.height = Math.min(140, Math.max(40, el.scrollHeight)) + "px";
  }

  /* ==================== INIT STATE FROM WPF BRIDGE ==================== */
  async function applyInitState(payload) {
    if (!payload || typeof payload !== "object") return;
    state.initReceived = true;

    if (payload.billingServerUrl) state.billingServerUrl = String(payload.billingServerUrl);
    if (payload.billingUrls && typeof payload.billingUrls === "object") {
      state.billingUrls = Object.assign({}, DEFAULT_BILLING_URLS, payload.billingUrls);
    }

    const prevHash = state.librusHash;
    state.librusHash = String(payload.librusAccountHash || "").trim();
    state.nickname = String(payload.userName || "Uczeń ZSA").trim();
    state.avatarDataUrl = sanitizeAvatarUrl(payload.profileAvatarDataUrl || "");
    state.deviceId = String(payload.deviceId || "zcord-pc");
    state.stationName = String(payload.stationName || "");
    state.soundEnabled = payload.soundEnabled !== false;

    if (payload.librus && typeof payload.librus === "object") {
      state.librusConnected = Boolean(payload.librus.isConnected);
      state.className = String(payload.librus.className || "");
      state.schoolName = String(payload.librus.schoolName || state.schoolName);
    }

    state.isDemoPresentation = Boolean(payload.isDemoPresentation);
    state.isUltra = Boolean(payload.isUltra);
    state.effectiveTier = normalizeTier(payload.zcordTier || "free", state.isUltra);

    updateSoundIcon();
    renderTierChrome();

    if (!sessionToken || prevHash !== state.librusHash) {
      const ok = await authenticateZcord(true);
      if (ok) {
        await loadChannels();
        await pollActiveChannel(true);
      } else {
        ensureFallbackChannels();
      }
    } else {
      await loadChannels();
    }
  }

  function updateSoundIcon() {
    const btn = $("btnToggleSound");
    const wave = $("soundWavePath");
    if (!btn) return;
    btn.classList.toggle("muted-off", !state.soundEnabled);
    btn.title = state.soundEnabled ? "Dźwięki powiadomień: Włączone" : "Dźwięki powiadomień: Wyciszone";
    if (wave) wave.style.display = state.soundEnabled ? "" : "none";
  }

  /* ==================== EVENT BINDING ==================== */
  function bindEvents() {
    // Bridge listener from WPF MainWindow
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.addEventListener("message", (event) => {
        const msg = event.data;
        if (!msg || typeof msg !== "object") return;
        if (msg.type === "init_state") {
          applyInitState(msg.payload);
        } else if (msg.type === "checkout_closed") {
          // Immediately re-auth to pull newly purchased Stripe tier from Cloudflare D1!
          authenticateZcord(true).then((ok) => {
            if (ok) {
              loadChannels();
              renderPlansModal();
              showToast("Odświeżono status subskrypcji ZCord.", "success");
            }
          });
        }
      });
    }

    // Left rail actions
    $("btnOpenPlans").addEventListener("click", () => openModal("modalPlans"));
    $("btnAuthPlans").addEventListener("click", () => openModal("modalPlans"));
    $("btnFreeUpgrade").addEventListener("click", () => openModal("modalPlans"));
    $("btnReadOnlyUpgrade").addEventListener("click", () => openModal("modalPlans"));
    $("btnUpgradeGoPlans").addEventListener("click", () => {
      closeModal("modalUpgradeNotice");
      openModal("modalPlans");
    });

    $("btnJumpOffers").addEventListener("click", () => selectChannel("zsa-oferty"));

    $("btnCreateChannel").addEventListener("click", () => {
      $("createChError").classList.add("hidden");
      openModal("modalCreateChannel");
      $("txtNewChName").focus();
    });

    $("btnJoinChannel").addEventListener("click", () => {
      $("joinChError").classList.add("hidden");
      openModal("modalJoinChannel");
      $("txtJoinCode").focus();
    });

    $("btnToggleSound").addEventListener("click", () => {
      state.soundEnabled = !state.soundEnabled;
      updateSoundIcon();
      showToast(state.soundEnabled ? "Włączono dźwięki ZCord." : "Wyciszono dźwięki ZCord.");
    });

    $("btnReconnect").addEventListener("click", async () => {
      postBridge("get_init_state");
      const ok = await authenticateZcord(false);
      if (ok) {
        await loadChannels();
        await pollActiveChannel(true);
        showToast("Połączono z serwerem ZCord.", "success");
      }
    });

    $("btnAuthRetry").addEventListener("click", async () => {
      postBridge("get_init_state");
      const ok = await authenticateZcord(false);
      if (ok) {
        await loadChannels();
        await pollActiveChannel(true);
      }
    });

    // Channel list clicks (delegated)
    $("channelList").addEventListener("click", (ev) => {
      const muteBtn = ev.target.closest("[data-mute-ad]");
      if (muteBtn) {
        ev.stopPropagation();
        showUpgradePrompt(
          "OBOWIĄZKOWY KANAŁ PLANU FREE",
          "Nie można wyciszyć #zsa-oferty na Free",
          "Kanał #zsa-oferty jest obowiązkowy w planie ZCord Free. Aktywuj ZCord Plus, aby całkowicie go ukryć!",
          "ZCord Plus: 7,99 zł/m lub 57,48 zł/rok (-40%) · użyj kodu ZSA2026."
        );
        return;
      }

      const item = ev.target.closest("[data-channel-id]");
      if (item) {
        selectChannel(item.getAttribute("data-channel-id"));
      }
    });

    // Header actions
    $("btnCopyInvite").addEventListener("click", () => {
      const ch = getActiveChannel();
      if (ch && ch.inviteCode) {
        copyText(ch.inviteCode, "Skopiowano kod zaproszenia: " + ch.inviteCode);
      }
    });

    $("btnExportMd").addEventListener("click", handleExportMarkdown);
    $("btnDeleteChannel").addEventListener("click", handleDeleteOrLeaveChannel);

    $("btnToggleDrawer").addEventListener("click", () => {
      state.drawerOpen = !state.drawerOpen;
      $("rightDrawer").classList.toggle("collapsed", !state.drawerOpen);
      $("btnToggleDrawer").classList.toggle("hdr-btn-active", state.drawerOpen);
    });

    $("btnPomodoroBadge").addEventListener("click", () => {
      state.drawerOpen = true;
      $("rightDrawer").classList.remove("collapsed");
      $("btnToggleDrawer").classList.add("hdr-btn-active");
      switchDrawerTab("pomodoro");
    });

    $("btnE2eeBadge").addEventListener("click", () => {
      $("e2eeUnlockBar").classList.remove("hidden");
      $("txtE2eePass").focus();
    });

    // E2EE form
    $("e2eeForm").addEventListener("submit", async (ev) => {
      ev.preventDefault();
      const ch = getActiveChannel();
      if (!ch || !ch.isEncrypted) return;
      const pass = ($("txtE2eePass").value || "").trim();
      if (pass.length < 3) {
        showToast("Hasło pokoju E2EE powinno mieć co najmniej 3 znaki.", "error");
        return;
      }
      $("btnUnlockE2ee").disabled = true;
      try {
        const fp = await deriveChannelE2eeKey(pass, ch.id);
        $("txtE2eePass").value = "";
        renderActiveChannelHeader();
        renderDrawerContent();

        // Decrypt loaded messages immediately
        const msgs = state.messagesByChannel[ch.id] || [];
        for (const m of msgs) {
          if (m.e2ee && m.iv && m.ciphertext) {
            await decryptChannelPayload(ch.id, m.id, m.iv, m.ciphertext);
          }
        }
        renderMessages(false);
        showToast("Odblokowano szyfrowanie AES-256-GCM (skrót: " + fp + ").", "success");
        playSound("pass");
      } finally {
        $("btnUnlockE2ee").disabled = false;
      }
    });

    $("btnLockE2ee").addEventListener("click", () => {
      const ch = getActiveChannel();
      if (!ch) return;
      e2eeKeys.delete(ch.id);
      for (const k of Array.from(decryptedCache.keys())) {
        if (k.startsWith(ch.id + ":")) decryptedCache.delete(k);
      }
      renderActiveChannelHeader();
      renderMessages(false);
      renderDrawerContent();
      showToast("Zablokowano klucz E2EE i wyczyszczono pamięć RAM pokoju.");
    });

    // Composer & shortcuts
    $("composerForm").addEventListener("submit", handleSendMessage);

    $("txtMessage").addEventListener("input", () => {
      autoResizeTextarea();
      updateCharCounter();
    });

    $("txtMessage").addEventListener("keydown", (ev) => {
      if (ev.key === "Enter" && !ev.shiftKey) {
        ev.preventDefault();
        handleSendMessage();
      }
    });

    $("btnCancelReply").addEventListener("click", () => {
      state.replyTo = null;
      renderReplyBar();
    });

    // Code block quick-insert popover
    $("btnInsertCode").addEventListener("click", (ev) => {
      ev.stopPropagation();
      $("codeLangPopover").classList.toggle("hidden");
    });

    $("codeLangPopover").addEventListener("click", (ev) => {
      const opt = ev.target.closest("[data-lang]");
      if (!opt) return;
      const lang = opt.getAttribute("data-lang");
      const ta = $("txtMessage");
      const prefix = ta.value && !ta.value.endsWith("\n") ? "\n" : "";
      ta.value += prefix + "```" + lang + "\n\n```";
      $("codeLangPopover").classList.add("hidden");
      autoResizeTextarea();
      updateCharCounter();
      ta.focus();
      const pos = ta.value.length - 4;
      ta.setSelectionRange(pos, pos);
    });

    // Poll modal button
    $("btnOpenPollModal").addEventListener("click", () => {
      const ch = getActiveChannel();
      if (ch && ch.isEncrypted) {
        showToast("Ankiety nie są obsługiwane w pokojach szyfrowanych E2EE (serwer nie ma wglądu w treść).", "error");
        return;
      }
      if (!getTierSpec().polls) {
        showUpgradePrompt(
          "ANKIETY I QUIZY W CZACIE",
          "Tworzenie ankiet wymaga ZCord Plus",
          "Zbieraj głosy klasy i organizuj szybkie quizy powtórkowe bezpośrednio w kanale dzięki ZCord Plus.",
          "ZCord Plus: 7,99 zł/m · 0s slowmode · ZERO reklam #zsa-oferty."
        );
        return;
      }
      $("pollError").classList.add("hidden");
      openModal("modalPoll");
      $("txtPollQuestion").focus();
    });

    $("btnAddPollOpt").addEventListener("click", () => {
      const wrap = $("pollOptsInputs");
      const count = wrap.querySelectorAll(".poll-opt-input").length;
      if (count >= 5) {
        showToast("Ankieta może mieć maksymalnie 5 opcji.", "error");
        return;
      }
      const inp = document.createElement("input");
      inp.type = "text";
      inp.className = "input-field poll-opt-input";
      inp.maxLength = 80;
      inp.placeholder = "Opcja " + (count + 1);
      wrap.appendChild(inp);
      inp.focus();
    });

    // /zas AI insert button
    $("btnInsertZas").addEventListener("click", () => {
      if (!getTierSpec().zasAi) {
        showUpgradePrompt(
          "ASYSTENT /ZAS AI W CZACIE",
          "Komenda /zas wymaga ZCord Max lub ZSA ULTRA",
          "Zadawaj pytania z INF.03, INF.04, SQL, C# i przedmiotów szkolnych komendą /zas prosto na czacie klasowym.",
          "ZCord Max (24,99 zł/m) lub ZSA ULTRA All-in-One (59,99 zł/m)."
        );
        return;
      }
      const ta = $("txtMessage");
      if (!ta.value.startsWith("/zas ")) {
        ta.value = "/zas " + ta.value;
      }
      autoResizeTextarea();
      updateCharCounter();
      ta.focus();
    });

    // Message stream delegated interactions
    $("messageList").addEventListener("click", (ev) => {
      // Safe HTTPS external link
      const safeLink = ev.target.closest("a.safe-link");
      if (safeLink) {
        ev.preventDefault();
        const url = safeLink.getAttribute("data-safe-url");
        if (isSafeHttpsUrl(url)) postBridge("open_external_safe", { url });
        return;
      }

      // Copy code block
      const copyCodeBtn = ev.target.closest("[data-copy-code]");
      if (copyCodeBtn) {
        const rawCode = codeBlockStore.get(copyCodeBtn.getAttribute("data-copy-code"));
        if (rawCode !== undefined) copyText(rawCode, "Skopiowano blok kodu do schowka.");
        return;
      }

      // Poll vote
      const pollBtn = ev.target.closest("[data-poll-msg]");
      if (pollBtn) {
        handlePollVote(pollBtn.getAttribute("data-poll-msg"), pollBtn.getAttribute("data-poll-opt"));
        return;
      }

      // Reaction chip or quick-react picker
      const reactBtn = ev.target.closest("[data-react-msg]");
      if (reactBtn) {
        handleToggleReaction(reactBtn.getAttribute("data-react-msg"), reactBtn.getAttribute("data-react-emoji"));
        return;
      }

      // Jump to replied message
      const jumpRef = ev.target.closest("[data-jump-msg]");
      if (jumpRef) {
        const el = $("msg-" + jumpRef.getAttribute("data-jump-msg"));
        if (el) el.scrollIntoView({ behavior: "smooth", block: "center" });
        return;
      }

      // Promo card actions (#zsa-oferty)
      const directCheckout = ev.target.closest("[data-direct-checkout]");
      if (directCheckout) {
        const tier = directCheckout.getAttribute("data-direct-checkout");
        openStripeModalCheckout(getCheckoutUrlForTier(tier, state.billingCycle));
        return;
      }

      const openPlansBtn = ev.target.closest("[data-open-plans]");
      if (openPlansBtn) {
        openModal("modalPlans");
        return;
      }

      const copyPromoBtn = ev.target.closest("[data-copy-promo]");
      if (copyPromoBtn) {
        copyText(state.billingUrls.promoCode || "ZSA2026", "Skopiowano kod rabatowy ZSA2026!");
        return;
      }

      // Message hover actions
      const actBtn = ev.target.closest("[data-act]");
      if (actBtn) {
        const act = actBtn.getAttribute("data-act");
        const msgId = actBtn.getAttribute("data-msg-id");
        const ch = getActiveChannel();
        const msg = ch ? (state.messagesByChannel[ch.id] || []).find((m) => m.id === msgId) : null;
        if (!msg || !ch) return;

        const cacheKey = ch.id + ":" + msg.id + ":" + msg.iv;
        const plain = msg.e2ee ? (decryptedCache.get(cacheKey) || "[Wiadomość zaszyfrowana E2EE]") : msg.content;

        if (act === "reply") {
          state.replyTo = { id: msg.id, author: msg.author, snippet: plain.slice(0, 80) };
          renderReplyBar();
          $("txtMessage").focus();
        } else if (act === "react") {
          state.openReactPickerMsgId = state.openReactPickerMsgId === msg.id ? null : msg.id;
          renderMessages(false);
        } else if (act === "copy") {
          copyText(plain, "Skopiowano treść wiadomości.");
        } else if (act === "delete") {
          handleDeleteMessage(msg.id);
        } else if (act === "report") {
          state.reportTarget = { channelId: ch.id, messageId: msg.id };
          $("reportPreview").textContent = msg.author + ": " + plain.slice(0, 140);
          openModal("modalReport");
        }
      }
    });

    $("btnJumpBottom").addEventListener("click", scrollStreamToBottom);
    $("messageStream").addEventListener("scroll", () => {
      const s = $("messageStream");
      if ((s.scrollHeight - s.scrollTop - s.clientHeight) < 80) {
        $("btnJumpBottom").classList.add("hidden");
      }
    });

    // Right drawer tabs & forms
    document.querySelectorAll(".drawer-tab").forEach((tab) => {
      tab.addEventListener("click", () => switchDrawerTab(tab.getAttribute("data-drawer")));
    });

    $("pinForm").addEventListener("submit", handleAddPin);
    $("pinsList").addEventListener("click", (ev) => {
      const del = ev.target.closest("[data-del-pin]");
      if (del) handleDeletePin(del.getAttribute("data-del-pin"));
    });

    $("pomoControls").addEventListener("click", (ev) => {
      const btn = ev.target.closest("[data-pomo-action]");
      if (btn) {
        handlePomodoroAction(btn.getAttribute("data-pomo-action"), btn.getAttribute("data-pomo-min"));
      }
    });

    $("rightDrawer").addEventListener("click", (ev) => {
      const btn = ev.target.closest("[data-open-plans]");
      if (btn) openModal("modalPlans");
    });

    // Modals: Plans
    $("btnCycleMonthly").addEventListener("click", () => {
      state.billingCycle = "monthly";
      renderPlansModal();
    });
    $("btnCycleAnnual").addEventListener("click", () => {
      state.billingCycle = "annual";
      renderPlansModal();
    });

    $("btnCopyPromo").addEventListener("click", () => {
      const code = state.billingUrls.promoCode || "ZSA2026";
      copyText(code, "Skopiowano kod rabatowy " + code + "!");
    });

    $("plansGrid").addEventListener("click", (ev) => {
      const buyBtn = ev.target.closest("[data-buy-tier]");
      if (!buyBtn) return;
      const tierKey = buyBtn.getAttribute("data-buy-tier");
      const url = getCheckoutUrlForTier(tierKey, state.billingCycle);
      openStripeModalCheckout(url);
    });

    if ($("btnRefreshTier")) {
      $("btnRefreshTier").addEventListener("click", async () => {
        syncTierAuto(true);
        const ok = await authenticateZcord(false);
        if (ok) {
          await loadChannels();
          renderPlansModal();
          showToast("Status subskrypcji: " + getTierSpec().label, "success");
        }
      });
    }

    window.addEventListener("focus", () => {
      syncTierAuto(false);
    });

    $("btnManagePortal").addEventListener("click", () => {
      openStripeModalCheckout(state.billingUrls.customerPortalUrl || DEFAULT_BILLING_URLS.customerPortalUrl);
    });

    // Modals: Create / Join / Poll / Report
    $("txtNewChName").addEventListener("input", () => {
      $("newChSlugPreview").textContent = "#" + slugifyChannel($("txtNewChName").value);
    });

    $("chkNewChEncrypted").addEventListener("change", () => {
      const checked = $("chkNewChEncrypted").checked;
      $("newChPassWrap").classList.toggle("hidden", !checked);
      if (checked) $("chkNewChPrivate").checked = true;
    });

    $("createChannelForm").addEventListener("submit", handleCreateChannel);
    $("joinChannelForm").addEventListener("submit", handleJoinChannel);
    $("pollForm").addEventListener("submit", handleCreatePoll);
    $("reportForm").addEventListener("submit", handleSubmitReport);

    // Close modals
    document.querySelectorAll("[data-close-modal]").forEach((btn) => {
      btn.addEventListener("click", () => closeModal(btn.getAttribute("data-close-modal")));
    });

    document.querySelectorAll(".modal-backdrop").forEach((backdrop) => {
      backdrop.addEventListener("click", (ev) => {
        if (ev.target === backdrop) backdrop.classList.add("hidden");
      });
    });

    document.addEventListener("click", (ev) => {
      if (!ev.target.closest(".code-menu-wrap")) {
        $("codeLangPopover").classList.add("hidden");
      }
    });

    document.addEventListener("keydown", (ev) => {
      if (ev.key === "Escape") {
        closeAllModals();
        $("codeLangPopover").classList.add("hidden");
        if (state.openReactPickerMsgId) {
          state.openReactPickerMsgId = null;
          renderMessages(false);
        }
      }
    });
  }

  function switchDrawerTab(tabKey) {
    state.drawerTab = tabKey;
    document.querySelectorAll(".drawer-tab").forEach((t) => {
      const active = t.getAttribute("data-drawer") === tabKey;
      t.classList.toggle("active", active);
      t.setAttribute("aria-selected", active ? "true" : "false");
    });
    $("drawerTabPins").classList.toggle("active", tabKey === "pins");
    $("drawerTabPomodoro").classList.toggle("active", tabKey === "pomodoro");
    $("drawerTabMembers").classList.toggle("active", tabKey === "members");
  }

  /* ==================== BOOTSTRAP ==================== */
  function bootstrap() {
    bindEvents();
    ensureFallbackChannels();
    renderTierChrome();
    renderDrawerContent();
    startPollingLoop();

    // Ask WPF host for %LocalAppData%\ZSA_OS\state.json snapshot
    postBridge("get_init_state");
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", bootstrap);
  } else {
    bootstrap();
  }
})();
