import { bookmark, zetMark, pageStyle } from "./indeks-web.mjs";

/**
 * ZSA OS 9.4.0 — Billing, Fleet Admin, Teacher Panel 3.0 (Test Builder & Live Tracking), Admin Portal 2.0 (Audit Log), Cloud D1 AES-256-GCM Encryption at Rest, Device HMAC-SHA256 Signing, Download Security Whitelist (SHA-256 Anti-Tamper) & Appeals, Classrooms & Activity History, ISP Net Info, Cloud Accounts, 2FA, ZET, Store Reviews, Block Reports, ZAS AI Proxy & ZCord Messenger Worker
 *
 * Magazyn danych: Cloudflare D1 (ZSA_DB, tabela kv_store — 100 000 zapisów/dzień Free, szyfrowanie AES-256-GCM at rest `ENC1:`) + ZSA_KV dla dużych plików binarnych ZET (> 500 KB).
 *
 * Endpointy v8 (zachowana pełna kompatybilność wsteczna):
 *   GET  /health
 *   POST /webhook/stripe        — Weryfikacja podpisu Stripe HMAC-SHA256 + wystawienie klucza ZSA8-... / kredytów / ZCord
 *   GET  /api/license/verify    — Weryfikacja podpisu ECDSA P-256 klucza ZSA8-... + status w magazynie
 *   POST /api/troll/send        — Wysyłka trollingu z weryfikacją limitów, opt-in i immunitetu ULTRA
 *   GET  /api/troll/poll        — Pobieranie kolejki trollingów dla podłączonego PC (opt-in, bez ULTRA)
 *
 * Endpointy v9 / v9.0.1 / v9.1.0 / v9.1.1 / v9.1.2 / v9.2.0:
 *   POST /api/admin/login       — RFC 6238 TOTP (6 cyfr, 30s, ±1 krok, anti-replay, rate-limit) -> 15-min HMAC token
 *   POST /api/admin/logout      — Unieważnienie tokena admina w ZSA_KV (revoked_token:<jti>, TTL 900s)
 *   POST /api/fleet/heartbeat   — Heartbeat PC ucznia + odbiór oczekujących komend (KV write throttled 10 min / zmiana stanu)
 *   GET  /api/admin/devices     — Lista aktywnych urządzeń floty (fleet:*)
 *   POST /api/admin/command     — Kolejkowanie komend administracyjnych dla urządzenia lub ALL
 *   POST /api/admin/grant       — Podpisane ECDSA P-256 (IEEE P1363) nadanie pakietu/monet/przepustki/ZSend PRO/ZCord
 *   POST /api/teacher/alert     — Cichy alert nauczyciela (ZERO popupu u ucznia; ULTRA ignorowane)
 *   GET  /api/teacher/alerts    — Lista alertów dla panelu nauczyciela (Admin Token lub X-Teacher-Pin)
 *   POST /api/teacher/allow     — Zezwolenie nauczyciela (teacher_allow) dla PC (Admin Token lub X-Teacher-Pin)
 *   GET  /teacher               — Responsywny ciemny panel WWW dla nauczyciela (100% PL, bez instalacji)
 *   POST /api/account/sync      — Chmurowa baza konta (account:<librusHash>), nickname, limity urządzeń, 2FA, granty, ZSend PRO, ZCord
 *   POST /api/account/trial     — Jednorazowy okres próbny 10 min (weryfikowany serwerowo w ZSA_KV)
 *   POST /api/account/avatar    — Zapis awatara konta (max 90 KB)
 *   POST /api/account/unlink-device — Odpięcie urządzenia od konta
 *   POST /api/account/2fa/setup     — Konfiguracja TOTP ucznia + 4 kody zapasowe SHA-256 (otpauthUrl + otpAuthUri)
 *   POST /api/account/2fa/confirm   — Potwierdzenie i aktywacja 2FA ucznia
 *   POST /api/account/2fa/verify    — Weryfikacja kodu TOTP lub kodu zapasowego
 *   POST /api/account/2fa/disable   — Wyłączenie 2FA ucznia
 *   POST /api/zsend/create          — ZET: wysłanie pliku i wygenerowanie 6-cyfrowego kodu
 *   GET  /api/zsend/info            — ZET: metadane pliku po 6-cyfrowym kodzie
 *   GET  /api/zsend/download        — ZET: pobranie pliku (binarnie lub ?format=json)
 *   GET  /send                      — ZET: mobilny panel WWW (100% PL, QR, AES-256 WebCrypto)
 *   GET  /api/store/reviews         — ZSA Store: pobranie opinii i średniej oceny (appId: zet|ztv|zas|zcord)
 *   POST /api/store/reviews         — ZSA Store: dodanie/aktualizacja opinii (wymagany librusHash)
 *   DELETE /api/store/reviews       — ZSA Store: usunięcie własnej opinii (wymagany librusHash)
 *   POST /api/reports/block         — Zgłoszenie serwisu do bloklisty (kolejka 200 zgłoszeń w ZSA_KV)
 *   GET  /api/admin/block-reports   — Pobranie kolejki zgłoszeń bloklisty (wymagany Admin Bearer token)
 *   POST /api/ai/chat               — Poufne proxy AI dla asystenta ZAS (Groq lub Gemini, sekret ZSA_AI_API_KEY)
 *   POST /api/zcord/auth            — ZCord: autoryzacja HMAC-SHA256 Bearer (1h) + autorytatywny tier z D1
 *   GET/POST/DELETE /api/zcord/channels (+ /join) — ZCord: kanały szkolne, obowiązkowy #zsa-oferty (Free), pokoje prywatne/E2EE
 *   GET/POST/DELETE /api/zcord/messages           — ZCord: wiadomości, slowmode, antyspam, ankiety, E2EE
 *   POST /api/zcord/polls/vote, /reactions, /pins, /pomodoro, /report — ZCord: funkcje interaktywne i moderacja
 *
 * Bezpieczeństwo: ZERO zakodowanych sekretów w kodzie źródłowym!
 * Sekrety wstrzykiwane wyłącznie przez `wrangler secret put`:
 *   - STRIPE_WEBHOOK_SECRET
 *   - ZSA_ECDSA_PRIVATE_KEY_PEM
 *   - ZSA_ECDSA_PUBLIC_KEY_PEM
 *   - ZSA_ADMIN_TOTP_SECRET
 *   - ZSA_TEACHER_PIN
 *   - ZSA_AI_API_KEY (opcjonalnie: ZSA_AI_PROVIDER, ZSA_AI_MODEL)
 */

const PLAN_LIMITS = {
  free: { maxDevices: 1, troll5h: 0, trollWeekly: 0, immunity: false, canAll: false, rank: 0, zsendPro: false },
  monthly: { maxDevices: 2, troll5h: 2, trollWeekly: 6, immunity: false, canAll: false, rank: 1, zsendPro: false },
  annual: { maxDevices: 3, troll5h: 4, trollWeekly: 15, immunity: false, canAll: false, rank: 2, zsendPro: false },
  max: { maxDevices: 5, troll5h: 6, trollWeekly: 25, immunity: false, canAll: false, rank: 3, zsendPro: false },
  max_monthly: { maxDevices: 5, troll5h: 6, trollWeekly: 25, immunity: false, canAll: false, rank: 3, zsendPro: false },
  max_annual: { maxDevices: 5, troll5h: 6, trollWeekly: 25, immunity: false, canAll: false, rank: 3, zsendPro: false },
  ultra: { maxDevices: 10, troll5h: 10, trollWeekly: 40, immunity: true, canAll: true, rank: 4, zsendPro: true },
  ultra_monthly: { maxDevices: 10, troll5h: 10, trollWeekly: 40, immunity: true, canAll: true, rank: 4, zsendPro: true },
  ultra_annual: { maxDevices: 10, troll5h: 10, trollWeekly: 40, immunity: true, canAll: true, rank: 4, zsendPro: true }
};

const ALLOWED_ADMIN_COMMANDS = new Set([
  "admin_troll",
  "admin_message",
  "admin_help",
  "admin_open",
  "admin_ad",
  "teacher_allow",
  "teacher_exam",
  "admin_ota_update",
  "download_decision"
]);

const DEFAULT_TEACHER_ROOMS = ["Sala 603", "Sala 308", "Sala 606", "Pracownia 204"];
const SECURITY_APPEALS_MAX_ITEMS = 250;
const FLEET_HISTORY_MAX_ITEMS = 160;
const FLEET_HISTORY_TTL_SECONDS = 86400;
const TEACHER_TOKEN_TTL_SECONDS = 7200; // 2 hours
const ADMIN_AUDIT_LOG_MAX_ITEMS = 250;
const EXAM_SESSIONS_MAX_ITEMS = 40;
const EXAM_RESULTS_MAX_ITEMS = 250;
const MAX_JSON_BODY_BYTES = 64 * 1024; // 64 KB
const DEVICE_SIG_SKEW_SECONDS = 300; // ±5 min
const DEVICE_NONCE_TTL_MS = 600_000; // 10 min
const DEVICE_ACTIVE_REENROLL_WINDOW_MS = 15 * 60_000; // 15 min
const STRICT_CORS_ORIGINS = new Set([
  "https://zsa-os-billing-v8.zsa-os.workers.dev",
  "https://zsa.local"
]);
const ALLOWED_EXAM_SUBJECTS = ["INF.03", "INF.04", "Matematyka", "Język Angielski", "Losowy"];

const ALLOWED_GRANT_TYPES = new Set([
  "monthly",
  "annual",
  "max",
  "max_monthly",
  "max_annual",
  "ultra",
  "ultra_monthly",
  "ultra_annual",
  "zsend_pro_monthly",
  "zsend_pro_annual",
  "zcord_plus_monthly",
  "zcord_plus_annual",
  "zcord_pro_monthly",
  "zcord_pro_annual",
  "zcord_max_monthly",
  "zcord_max_annual",
  "troll_one",
  "troll_all",
  "coins",
  "ai_pass",
  "games_pass"
]);

const ZCORD_PLAN_MAP = {
  zcord_plus_monthly: { planId: "zcord_plus_monthly", tier: "plus", days: 30, priceId: "price_1UiNjwGhuJPbNTP9j33EudjO" },
  zcord_plus_annual: { planId: "zcord_plus_annual", tier: "plus", days: 365, priceId: "price_1UiNjyGhuJPbNTP9pX2uoBBn" },
  zcord_pro_monthly: { planId: "zcord_pro_monthly", tier: "pro", days: 30, priceId: "price_1UiNjzGhuJPbNTP9ck2NJO2t" },
  zcord_pro_annual: { planId: "zcord_pro_annual", tier: "pro", days: 365, priceId: "price_1UiNk0GhuJPbNTP9mGp0EuzZ" },
  zcord_max_monthly: { planId: "zcord_max_monthly", tier: "max", days: 30, priceId: "price_1UiNk1GhuJPbNTP9CjiRebfV" },
  zcord_max_annual: { planId: "zcord_max_annual", tier: "max", days: 365, priceId: "price_1UiNk2GhuJPbNTP92n1IeVTF" }
};

const STRIPE_ZCORD_PRICE_MAP = Object.freeze({
  price_1UiNjwGhuJPbNTP9j33EudjO: ZCORD_PLAN_MAP.zcord_plus_monthly,
  price_1UiNjyGhuJPbNTP9pX2uoBBn: ZCORD_PLAN_MAP.zcord_plus_annual,
  price_1UiNjzGhuJPbNTP9ck2NJO2t: ZCORD_PLAN_MAP.zcord_pro_monthly,
  price_1UiNk0GhuJPbNTP9mGp0EuzZ: ZCORD_PLAN_MAP.zcord_pro_annual,
  price_1UiNk1GhuJPbNTP9CjiRebfV: ZCORD_PLAN_MAP.zcord_max_monthly,
  price_1UiNk2GhuJPbNTP92n1IeVTF: ZCORD_PLAN_MAP.zcord_max_annual
});

const BASE32_ALPHABET = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
const ADMIN_TOKEN_TTL_SECONDS = 900; // strict 15 minutes
const RATE_LIMIT_MAX_ATTEMPTS = 5;
const RATE_LIMIT_BLOCK_SECONDS = 900; // 15 minutes
const MAX_AVATAR_BYTES = 90 * 1024; // 90 KB
const MAX_REVIEW_AVATAR_BYTES = 40 * 1024; // 40 KB
const ZSEND_FREE_MAX_BYTES = 10 * 1024 * 1024; // 10 MB
const ZSEND_PRO_MAX_BYTES = 24 * 1024 * 1024; // 24 MB (KV value limit = 25 MiB)
const ZSEND_FREE_TTL_SECONDS = 600; // 10 minutes
const ZSEND_PRO_TTL_SECONDS = 86400; // 24 hours
const ALLOWED_STORE_APP_IDS = new Set(["zet", "ztv", "zas", "zcord"]);
const STORE_REVIEWS_MAX_ITEMS = 100;
const ALLOWED_BLOCK_REPORT_CATEGORIES = new Set(["AI", "GAME", "TORRENT", "BYPASS", "OTHER"]);
const BLOCK_REPORTS_MAX_ITEMS = 200;
const AI_HISTORY_MAX_ITEMS = 8;
const FLEET_KV_WRITE_INTERVAL_MS = 600_000; // 10 minutes
const FLEET_KV_TTL_SECONDS = 900; // 15 minutes
const LIBRUS_HASH_RE = /^[a-f0-9]{16,64}$/i;

if (!(globalThis.__fleetKvWriteAt instanceof Map)) {
  globalThis.__fleetKvWriteAt = new Map();
}
if (!(globalThis.__rateLimitMem instanceof Map)) {
  globalThis.__rateLimitMem = new Map();
}
if (!(globalThis.__usedTotpMem instanceof Map)) {
  globalThis.__usedTotpMem = new Map();
}
if (!(globalThis.__revokedTokensMem instanceof Map)) {
  globalThis.__revokedTokensMem = new Map();
}
if (!(globalThis.__deviceNonceMem instanceof Map)) {
  globalThis.__deviceNonceMem = new Map();
}
if (!(globalThis.__publicPostRlMem instanceof Map)) {
  globalThis.__publicPostRlMem = new Map();
}
if (!(globalThis.__fleetBootMeta instanceof Map)) {
  globalThis.__fleetBootMeta = new Map();
}
if (!(globalThis.__zsaDbEncKeyCache instanceof Map)) {
  globalThis.__zsaDbEncKeyCache = new Map();
}
if (!(globalThis.__deviceEnrollActiveMem instanceof Map)) {
  globalThis.__deviceEnrollActiveMem = new Map();
}

function normalizeLibrusHash(val) {
  const s = String(val || "").trim();
  if (!LIBRUS_HASH_RE.test(s)) return null;
  return s.toLowerCase();
}

function sanitizeNickname(raw) {
  if (typeof raw !== "string") return null;
  const cleaned = raw
    .replace(/<[^>]*>/g, "")
    .replace(/[\x00-\x1f\x7f<>`"'\\]/g, "")
    .replace(/\s+/g, " ")
    .trim()
    .slice(0, 24);
  if (cleaned.length < 2) return null;
  return cleaned;
}

const SECURITY_HEADERS = {
  "Strict-Transport-Security": "max-age=63072000; includeSubDomains; preload",
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "no-referrer",
  "Permissions-Policy": "camera=(), microphone=(), geolocation=()"
};

const HTML_CSP =
  "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'; font-src 'self' data:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";

function isStrictCorsPath(path) {
  return path.startsWith("/api/admin/") || path.startsWith("/api/teacher/");
}

function resolveCorsOrigin(request, path) {
  if (!isStrictCorsPath(path)) return "*";
  const reqOrigin = String(request?.headers?.get("Origin") || "").trim();
  if (STRICT_CORS_ORIGINS.has(reqOrigin)) return reqOrigin;
  return "https://zsa-os-billing-v8.zsa-os.workers.dev";
}

function corsHeaders(extra = {}, allowOrigin = "*") {
  const headers = {
    "Access-Control-Allow-Origin": allowOrigin,
    "Access-Control-Allow-Methods": "GET, POST, DELETE, OPTIONS",
    "Access-Control-Allow-Headers":
      "Content-Type, Authorization, Stripe-Signature, X-Teacher-Pin, X-ZSA-Device-Id, X-ZSA-Device-Token, X-ZSA-Timestamp, X-ZSA-Nonce, X-ZSA-Signature",
    ...SECURITY_HEADERS,
    ...extra
  };
  if (allowOrigin !== "*") {
    headers["Vary"] = "Origin";
  }
  return headers;
}

function jsonResponse(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: corsHeaders({
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store"
    })
  });
}

function htmlResponse(html, status = 200) {
  return new Response(html, {
    status,
    headers: {
      "Content-Type": "text/html; charset=utf-8",
      "Cache-Control": "no-store",
      "X-Frame-Options": "DENY",
      ...SECURITY_HEADERS,
      "Content-Security-Policy": HTML_CSP
    }
  });
}

function applyResponseSecurityHeaders(request, response, path) {
  const headers = new Headers(response.headers);
  for (const [k, v] of Object.entries(SECURITY_HEADERS)) {
    if (!headers.has(k)) headers.set(k, v);
  }
  if (isStrictCorsPath(path)) {
    const strictOrigin = resolveCorsOrigin(request, path);
    headers.set("Access-Control-Allow-Origin", strictOrigin);
    headers.set("Vary", "Origin");
    headers.set("Cache-Control", "no-store");
  }
  return new Response(response.body, {
    status: response.status,
    statusText: response.statusText,
    headers
  });
}

function toBase64Url(bytes) {
  let binary = "";
  const arr = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
  for (let i = 0; i < arr.length; i++) {
    binary += String.fromCharCode(arr[i]);
  }
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
}

function fromBase64Url(str) {
  const normalized = String(str || "").replace(/-/g, "+").replace(/_/g, "/");
  const padded = normalized + "===".slice((normalized.length + 3) % 4);
  const binary = atob(padded);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

function base64ToBytes(b64) {
  const clean = String(b64 || "").replace(/^data:[^;]+;base64,/i, "").replace(/\s+/g, "");
  const binary = atob(clean);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes;
}

function bytesToBase64(bytes) {
  const arr = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
  const CHUNK = 0x8000;
  let binary = "";
  for (let i = 0; i < arr.length; i += CHUNK) {
    const slice = arr.subarray(i, Math.min(i + CHUNK, arr.length));
    binary += String.fromCharCode.apply(null, slice);
  }
  return btoa(binary);
}

function bytesToHex(bytes) {
  const arr = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
  return Array.from(arr)
    .map((b) => b.toString(16).padStart(2, "0"))
    .join("");
}

function randomHex(byteLength = 16) {
  const buf = new Uint8Array(byteLength);
  crypto.getRandomValues(buf);
  return bytesToHex(buf);
}

function pemToArrayBuffer(pem) {
  const clean = String(pem || "")
    .replace(/-----BEGIN [A-Z0-9 ]+-----/g, "")
    .replace(/-----END [A-Z0-9 ]+-----/g, "")
    .replace(/\s+/g, "");
  const binary = atob(clean);
  const bytes = new Uint8Array(binary.length);
  for (let i = 0; i < binary.length; i++) {
    bytes[i] = binary.charCodeAt(i);
  }
  return bytes.buffer;
}

function timingSafeEqualStr(a, b) {
  if (typeof a !== "string" || typeof b !== "string" || a.length !== b.length) {
    return false;
  }
  let diff = 0;
  for (let i = 0; i < a.length; i++) {
    diff |= a.charCodeAt(i) ^ b.charCodeAt(i);
  }
  return diff === 0;
}

function timingSafeEqualHex(a, b) {
  return timingSafeEqualStr(a, b);
}

function getClientIp(request) {
  const cfIp = request.headers.get("CF-Connecting-IP");
  if (cfIp) return cfIp.trim();
  const xff = request.headers.get("X-Forwarded-For");
  if (xff) return xff.split(",")[0].trim();
  return "unknown";
}

async function sha256Hex(text) {
  const digest = await crypto.subtle.digest("SHA-256", new TextEncoder().encode(String(text || "")));
  return bytesToHex(new Uint8Array(digest));
}

async function hmacSha256Hex(secretStr, messageStr) {
  const enc = new TextEncoder();
  const cryptoKey = await crypto.subtle.importKey(
    "raw",
    enc.encode(String(secretStr || "")),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"]
  );
  const mac = await crypto.subtle.sign("HMAC", cryptoKey, enc.encode(String(messageStr || "")));
  return bytesToHex(new Uint8Array(mac));
}

// ============================================================================
// Drop-In Cloudflare D1 Storage Adapter (100,000 writes/day Free Tier)
// With Transparent AES-256-GCM Encryption at Rest (HKDF-SHA256, `ENC1:` prefix)
// Keeps raw ZSA_KV for large binary ZET payloads (> 500 KB up to 24 MB).
// ============================================================================

const MAX_D1_BINARY_BYTES = 500 * 1024; // 500 KB -> ~683 KB Base64 (< 1 MB D1 SQLite limit)
const D1_ENC_PREFIX = "ENC1:";

const ENCRYPTED_STORE_EXACT_KEYS = new Set([
  "teacher_alerts",
  "security_appeals",
  "block_reports",
  "zcord_reports",
  "exam_sessions",
  "exam_results",
  "admin_audit_log"
]);

const ENCRYPTED_STORE_PREFIXES = [
  "account:",
  "account_2fa:",
  "fleet:",
  "fleet_history:",
  "history:",
  "device_enroll:",
  "exam_sessions:",
  "exam_results:"
];

function shouldEncryptStoreKey(key) {
  const k = String(key || "");
  if (!k) return false;
  if (ENCRYPTED_STORE_EXACT_KEYS.has(k)) return true;
  for (let i = 0; i < ENCRYPTED_STORE_PREFIXES.length; i++) {
    if (k.startsWith(ENCRYPTED_STORE_PREFIXES[i])) return true;
  }
  return false;
}

function resolveDbEncryptionSeed(env) {
  const explicit = String(env?.ZSA_DB_ENC_KEY || env?.ZSA_ADMIN_JWT_SECRET || "").trim();
  if (explicit) return explicit;
  const totp = String(env?.ZSA_ADMIN_TOTP_SECRET || "").trim();
  const stripe = String(env?.STRIPE_WEBHOOK_SECRET || "").trim();
  if (totp || stripe) return `${totp}|${stripe}|zsa-db-enc-v1`;
  return "";
}

function isDbEncryptionActive(env) {
  return Boolean(resolveDbEncryptionSeed(env));
}

function getDbAesGcmKey(env) {
  const seed = resolveDbEncryptionSeed(env);
  if (!seed) return null;
  if (!(globalThis.__zsaDbEncKeyCache instanceof Map)) {
    globalThis.__zsaDbEncKeyCache = new Map();
  }
  const cache = globalThis.__zsaDbEncKeyCache;
  let keyPromise = cache.get(seed);
  if (!keyPromise) {
    const enc = new TextEncoder();
    keyPromise = crypto.subtle
      .importKey("raw", enc.encode(seed), "HKDF", false, ["deriveKey"])
      .then((baseKey) =>
        crypto.subtle.deriveKey(
          {
            name: "HKDF",
            hash: "SHA-256",
            salt: enc.encode("zsa-os-d1-aes-gcm-v1-salt"),
            info: enc.encode("zsa-os-9.4.0-d1-at-rest-key")
          },
          baseKey,
          { name: "AES-GCM", length: 256 },
          false,
          ["encrypt", "decrypt"]
        )
      )
      .catch((err) => {
        cache.delete(seed);
        throw err;
      });
    if (cache.size >= 8) {
      cache.clear();
    }
    cache.set(seed, keyPromise);
  }
  return keyPromise;
}

async function encryptStoreString(plainStr, env) {
  const keyPromise = getDbAesGcmKey(env);
  if (!keyPromise) return plainStr;
  const key = await keyPromise;
  const iv = new Uint8Array(12);
  crypto.getRandomValues(iv);
  const plainBytes = new TextEncoder().encode(plainStr);
  const cipherBuf = await crypto.subtle.encrypt(
    { name: "AES-GCM", iv, tagLength: 128 },
    key,
    plainBytes
  );
  const cipherBytes = new Uint8Array(cipherBuf);
  const packed = new Uint8Array(12 + cipherBytes.byteLength);
  packed.set(iv, 0);
  packed.set(cipherBytes, 12);
  return D1_ENC_PREFIX + bytesToBase64(packed);
}

async function decryptStoreString(rawStr, env) {
  if (typeof rawStr !== "string") return rawStr;
  if (!rawStr.startsWith(D1_ENC_PREFIX)) {
    // 100% transparent backward compatibility for legacy plaintext rows
    return rawStr;
  }
  const keyPromise = getDbAesGcmKey(env);
  if (!keyPromise) {
    throw new Error("Brak klucza deszyfrowania bazy D1.");
  }
  const key = await keyPromise;
  const packed = base64ToBytes(rawStr.slice(D1_ENC_PREFIX.length));
  if (packed.byteLength < 12 + 16) {
    throw new Error("Uszkodzony rekord ENC1 w bazie D1.");
  }
  const iv = packed.subarray(0, 12);
  const cipherWithTag = packed.subarray(12);
  const plainBuf = await crypto.subtle.decrypt(
    { name: "AES-GCM", iv, tagLength: 128 },
    key,
    cipherWithTag
  );
  return new TextDecoder().decode(plainBuf);
}

function createStore(env) {
  const db = env && env.ZSA_DB ? env.ZSA_DB : null;
  const rawKv = env && env.ZSA_KV ? env.ZSA_KV : null;
  if (!db && !rawKv) return null;

  const encryptionActive = isDbEncryptionActive(env);
  const nowSec = () => Math.floor(Date.now() / 1000);

  function isBinaryValue(val) {
    return val instanceof ArrayBuffer || ArrayBuffer.isView(val);
  }

  function toUint8Array(val) {
    if (val instanceof Uint8Array) return val;
    if (val instanceof ArrayBuffer) return new Uint8Array(val);
    return new Uint8Array(val.buffer, val.byteOffset, val.byteLength);
  }

  function resolveExp(opts) {
    if (!opts || typeof opts !== "object") return null;
    if (Number.isFinite(Number(opts.expirationTtl)) && Number(opts.expirationTtl) > 0) {
      return nowSec() + Math.floor(Number(opts.expirationTtl));
    }
    if (Number.isFinite(Number(opts.expiration)) && Number(opts.expiration) > 0) {
      return Math.floor(Number(opts.expiration));
    }
    return null;
  }

  function escapeLike(prefix) {
    return String(prefix || "").replace(/[\\%_]/g, "\\$&");
  }

  return {
    encryptionActive,

    async get(key, opts) {
      const k = String(key || "");
      if (!k) return null;
      const type = typeof opts === "string" ? opts : (opts && typeof opts === "object" ? opts.type : "text");

      if (type === "arrayBuffer") {
        if (rawKv) {
          try {
            const kvBuf = await rawKv.get(k, "arrayBuffer");
            if (kvBuf) return kvBuf;
          } catch (kvErr) {
            console.error("KV binary get failed:", k, kvErr?.message || kvErr);
          }
        }
        if (db) {
          try {
            const row = await db
              .prepare("SELECT v FROM kv_store WHERE k = ? AND (exp IS NULL OR exp > ?)")
              .bind(k, nowSec())
              .first();
            if (!row || typeof row.v !== "string") return null;
            if (row.v.startsWith("B64:")) {
              return base64ToBytes(row.v.slice(4)).buffer;
            }
            return new TextEncoder().encode(row.v).buffer;
          } catch (dbErr) {
            console.error("D1 binary get failed:", k, dbErr?.message || dbErr);
            return null;
          }
        }
        return null;
      }

      if (db) {
        try {
          const row = await db
            .prepare("SELECT v FROM kv_store WHERE k = ? AND (exp IS NULL OR exp > ?)")
            .bind(k, nowSec())
            .first();
          if (!row || row.v === null || row.v === undefined) return null;
          const rawText = String(row.v);
          const decoded = rawText.startsWith(D1_ENC_PREFIX)
            ? await decryptStoreString(rawText, env)
            : rawText;
          if (type === "json") {
            try {
              return JSON.parse(decoded);
            } catch {
              return null;
            }
          }
          return decoded;
        } catch (dbErr) {
          console.error("D1 get failed:", k, dbErr?.message || dbErr);
          return null;
        }
      }

      if (rawKv) {
        try {
          const rawText = await rawKv.get(k, "text");
          if (rawText === null || rawText === undefined) return null;
          const decoded = rawText.startsWith(D1_ENC_PREFIX)
            ? await decryptStoreString(rawText, env)
            : rawText;
          if (type === "json") {
            try {
              return JSON.parse(decoded);
            } catch {
              return null;
            }
          }
          return decoded;
        } catch (kvErr) {
          console.error("KV get failed:", k, kvErr?.message || kvErr);
          return null;
        }
      }
      return null;
    },

    async put(key, val, opts) {
      const k = String(key || "");
      if (!k) return false;
      const exp = resolveExp(opts);

      if (isBinaryValue(val)) {
        const bytes = toUint8Array(val);
        if (rawKv) {
          try {
            const buf =
              bytes.byteOffset === 0 && bytes.byteLength === bytes.buffer.byteLength
                ? bytes.buffer
                : bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength);
            await rawKv.put(k, buf, opts);
            return true;
          } catch (kvErr) {
            console.error("KV binary put failed:", k, kvErr?.message || kvErr);
            if (!(db && bytes.byteLength <= MAX_D1_BINARY_BYTES)) {
              return false;
            }
          }
        }
        if (db && bytes.byteLength <= MAX_D1_BINARY_BYTES) {
          try {
            const encoded = "B64:" + bytesToBase64(bytes);
            await db
              .prepare("INSERT OR REPLACE INTO kv_store (k, v, exp) VALUES (?, ?, ?)")
              .bind(k, encoded, exp)
              .run();
            return true;
          } catch (dbErr) {
            console.error("D1 binary fallback put failed:", k, dbErr?.message || dbErr);
            return false;
          }
        }
        return false;
      }

      const plainStr = typeof val === "string" ? val : String(val ?? "");
      let storedVal = plainStr;
      if (encryptionActive && shouldEncryptStoreKey(k) && !plainStr.startsWith(D1_ENC_PREFIX)) {
        try {
          storedVal = await encryptStoreString(plainStr, env);
        } catch (encErr) {
          console.error("D1 encrypt failed:", k, encErr?.message || encErr);
          return false;
        }
      }

      if (db) {
        try {
          await db
            .prepare("INSERT OR REPLACE INTO kv_store (k, v, exp) VALUES (?, ?, ?)")
            .bind(k, storedVal, exp)
            .run();
          if (Math.random() < 0.01) {
            try {
              await db
                .prepare("DELETE FROM kv_store WHERE k IN (SELECT k FROM kv_store WHERE exp IS NOT NULL AND exp <= ? LIMIT 100)")
                .bind(nowSec())
                .run();
            } catch {
              // best-effort background expiry cleanup
            }
          }
          return true;
        } catch (dbErr) {
          console.error("D1 put failed:", k, dbErr?.message || dbErr);
          return false;
        }
      }

      if (rawKv) {
        try {
          await rawKv.put(k, storedVal, opts);
          return true;
        } catch (kvErr) {
          console.error("KV put failed:", k, kvErr?.message || kvErr);
          return false;
        }
      }
      return false;
    },

    async delete(key) {
      const k = String(key || "");
      if (!k) return;
      if (db) {
        try {
          await db.prepare("DELETE FROM kv_store WHERE k = ?").bind(k).run();
        } catch (dbErr) {
          console.error("D1 delete failed:", k, dbErr?.message || dbErr);
        }
      }
      if (rawKv && (!db || k.startsWith("zsend_data:"))) {
        try {
          await rawKv.delete(k);
        } catch (kvErr) {
          console.error("KV delete failed:", k, kvErr?.message || kvErr);
        }
      }
    },

    async list(opts = {}) {
      const prefix = opts && typeof opts.prefix === "string" ? opts.prefix : "";
      const rawLimit = opts && Number.isFinite(Number(opts.limit)) ? Math.floor(Number(opts.limit)) : 500;
      const limit = Math.max(1, Math.min(1000, rawLimit));

      if (db) {
        try {
          const now = nowSec();
          const res = prefix
            ? await db
                .prepare("SELECT k, exp FROM kv_store WHERE k LIKE ? ESCAPE '\\' AND (exp IS NULL OR exp > ?) ORDER BY k LIMIT ?")
                .bind(escapeLike(prefix) + "%", now, limit)
                .all()
            : await db
                .prepare("SELECT k, exp FROM kv_store WHERE (exp IS NULL OR exp > ?) ORDER BY k LIMIT ?")
                .bind(now, limit)
                .all();
          const rows = Array.isArray(res?.results) ? res.results : [];
          return {
            keys: rows.map((r) => ({
              name: r.k,
              ...(r.exp != null ? { expiration: r.exp } : {})
            })),
            list_complete: rows.length < limit
          };
        } catch (dbErr) {
          console.error("D1 list failed:", dbErr?.message || dbErr);
          return { keys: [], list_complete: true };
        }
      }

      if (rawKv) {
        try {
          return await rawKv.list(opts);
        } catch (kvErr) {
          console.error("KV list failed:", kvErr?.message || kvErr);
          return { keys: [], list_complete: true };
        }
      }
      return { keys: [], list_complete: true };
    }
  };
}

// ============================================================================
// Base32 & RFC 6238 TOTP (HMAC-SHA1, 6 digits, 30s, ±1 step) via WebCrypto
// ============================================================================

function base32Encode(bytes) {
  const arr = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
  let bits = 0;
  let value = 0;
  let out = "";
  for (let i = 0; i < arr.length; i++) {
    value = (value << 8) | arr[i];
    bits += 8;
    while (bits >= 5) {
      out += BASE32_ALPHABET[(value >>> (bits - 5)) & 31];
      bits -= 5;
    }
  }
  if (bits > 0) {
    out += BASE32_ALPHABET[(value << (5 - bits)) & 31];
  }
  return out;
}

function base32Decode(str) {
  const clean = String(str || "")
    .toUpperCase()
    .replace(/[\s\-=]+/g, "");
  let bits = 0;
  let value = 0;
  const out = [];
  for (let i = 0; i < clean.length; i++) {
    const idx = BASE32_ALPHABET.indexOf(clean[i]);
    if (idx === -1) {
      throw new Error("Invalid Base32 character.");
    }
    value = (value << 5) | idx;
    bits += 5;
    if (bits >= 8) {
      out.push((value >>> (bits - 8)) & 0xff);
      bits -= 8;
    }
  }
  return new Uint8Array(out);
}

function generateBase32Secret(byteLength = 20) {
  const buf = new Uint8Array(byteLength);
  crypto.getRandomValues(buf);
  return base32Encode(buf);
}

async function generateTotpCodeForStep(secretBase32, step) {
  const keyBytes = base32Decode(secretBase32);
  const counterBuf = new ArrayBuffer(8);
  const view = new DataView(counterBuf);
  const high = Math.floor(step / 0x100000000);
  const low = step >>> 0;
  view.setUint32(0, high, false);
  view.setUint32(4, low, false);

  const cryptoKey = await crypto.subtle.importKey(
    "raw",
    keyBytes,
    { name: "HMAC", hash: "SHA-1" },
    false,
    ["sign"]
  );
  const sig = new Uint8Array(await crypto.subtle.sign("HMAC", cryptoKey, counterBuf));
  const offset = sig[sig.length - 1] & 0x0f;
  const binary =
    ((sig[offset] & 0x7f) << 24) |
    ((sig[offset + 1] & 0xff) << 16) |
    ((sig[offset + 2] & 0xff) << 8) |
    (sig[offset + 3] & 0xff);
  const otp = binary % 1_000_000;
  return String(otp).padStart(6, "0");
}

async function verifyTotpCode(secretBase32, rawCode, nowMs = Date.now()) {
  const code = String(rawCode || "").replace(/\s+/g, "");
  if (!/^\d{6}$/.test(code) || !secretBase32) {
    return { valid: false, step: null };
  }
  const currentStep = Math.floor(nowMs / 1000 / 30);
  for (const delta of [0, -1, 1]) {
    const step = currentStep + delta;
    if (step < 0) continue;
    try {
      const expected = await generateTotpCodeForStep(secretBase32, step);
      if (timingSafeEqualStr(code, expected)) {
        return { valid: true, step };
      }
    } catch {
      return { valid: false, step: null };
    }
  }
  return { valid: false, step: null };
}

// ============================================================================
// Rate Limiting (5 failed attempts = 15 min block) + TOTP Anti-Replay
// Resilient to storage outages via in-memory isolate Map fallback.
// ============================================================================

function getRateLimitMem() {
  if (!(globalThis.__rateLimitMem instanceof Map)) {
    globalThis.__rateLimitMem = new Map();
  }
  return globalThis.__rateLimitMem;
}

function getUsedTotpMem() {
  if (!(globalThis.__usedTotpMem instanceof Map)) {
    globalThis.__usedTotpMem = new Map();
  }
  return globalThis.__usedTotpMem;
}

function getRevokedTokensMem() {
  if (!(globalThis.__revokedTokensMem instanceof Map)) {
    globalThis.__revokedTokensMem = new Map();
  }
  return globalThis.__revokedTokensMem;
}

function pruneExpiryMap(map, nowMs, maxEntries = 2000) {
  if (map.size <= maxEntries) return;
  for (const [k, v] of map.entries()) {
    const exp = typeof v === "number" ? v : Number(v?.expiresAtMs || 0);
    if (!exp || exp <= nowMs) {
      map.delete(k);
    }
  }
}

function parseRateLimitState(data, now) {
  if (!data || typeof data !== "object") {
    return { blocked: false, attempts: 0 };
  }
  if (data.blockedUntil && data.blockedUntil > now) {
    return {
      blocked: true,
      attempts: data.attempts || RATE_LIMIT_MAX_ATTEMPTS,
      retryAfterSec: Math.ceil((data.blockedUntil - now) / 1000)
    };
  }
  return { blocked: false, attempts: Number(data.attempts || 0) };
}

async function checkRateLimit(env, key) {
  const now = Date.now();
  const mem = getRateLimitMem();
  let memEntry = mem.get(key);
  if (memEntry && memEntry.expiresAtMs <= now) {
    mem.delete(key);
    memEntry = null;
  }

  let storageRaw = null;
  let storageFailed = false;
  if (env && env.ZSA_KV) {
    try {
      storageRaw = await env.ZSA_KV.get(key);
    } catch {
      storageFailed = true;
    }
  }

  if (storageRaw) {
    try {
      const parsed = JSON.parse(storageRaw);
      const state = parseRateLimitState(parsed, now);
      if (memEntry) {
        const memState = parseRateLimitState(memEntry, now);
        if (memState.blocked && !state.blocked) return memState;
        if (memState.attempts > state.attempts) return memState;
      }
      return state;
    } catch {
      // fall through to memEntry / default
    }
  }

  if (memEntry && (storageFailed || !storageRaw)) {
    return parseRateLimitState(memEntry, now);
  }
  return { blocked: false, attempts: 0 };
}

async function recordFailedAttempt(env, key) {
  const now = Date.now();
  const current = await checkRateLimit(env, key);
  const attempts = (current.attempts || 0) + 1;
  const blocked = attempts >= RATE_LIMIT_MAX_ATTEMPTS;
  const payload = {
    attempts,
    blockedUntil: blocked ? now + RATE_LIMIT_BLOCK_SECONDS * 1000 : 0,
    updatedAt: new Date(now).toISOString()
  };

  let persisted = false;
  if (env && env.ZSA_KV) {
    try {
      const res = await env.ZSA_KV.put(key, JSON.stringify(payload), {
        expirationTtl: RATE_LIMIT_BLOCK_SECONDS
      });
      persisted = res !== false;
    } catch {
      persisted = false;
    }
  }

  if (!persisted) {
    const mem = getRateLimitMem();
    mem.set(key, {
      ...payload,
      expiresAtMs: now + RATE_LIMIT_BLOCK_SECONDS * 1000
    });
    pruneExpiryMap(mem, now);
  }

  return {
    blocked,
    attempts,
    retryAfterSec: blocked ? RATE_LIMIT_BLOCK_SECONDS : 0
  };
}

async function clearRateLimit(env, key, currentState = null) {
  const mem = getRateLimitMem();
  const hadMem = mem.delete(key);

  if (!env || !env.ZSA_KV) return;
  try {
    const existing = currentState || (await checkRateLimit(env, key));
    const hasState = Boolean(existing && (existing.attempts > 0 || existing.blocked));
    if (!hasState && !hadMem) {
      return;
    }
    await env.ZSA_KV.delete(key);
  } catch {
    // Never crash login/auth polling on storage error
  }
}

async function checkAndMarkTotpReplay(env, replayKey, ttlSeconds = 120) {
  const now = Date.now();
  const mem = getUsedTotpMem();
  const memExp = mem.get(replayKey);
  if (memExp && memExp > now) {
    return { replayed: true };
  }
  if (memExp && memExp <= now) {
    mem.delete(replayKey);
  }

  if (env && env.ZSA_KV) {
    try {
      const alreadyUsed = await env.ZSA_KV.get(replayKey);
      if (alreadyUsed) {
        mem.set(replayKey, now + ttlSeconds * 1000);
        pruneExpiryMap(mem, now);
        return { replayed: true };
      }
      await env.ZSA_KV.put(replayKey, "1", { expirationTtl: ttlSeconds });
    } catch {
      // Storage outage fallback: rely on isolate Map below so login never 500s
    }
  }

  mem.set(replayKey, now + ttlSeconds * 1000);
  pruneExpiryMap(mem, now);
  return { replayed: false };
}

// ============================================================================
// Admin HMAC-SHA256 Token (strict 15-min exp + ZSA_KV revocation)
// ============================================================================

async function getAdminTokenSigningKey(env) {
  const totpSecret = String(env.ZSA_ADMIN_TOTP_SECRET || "");
  const stripeSecret = String(env.STRIPE_WEBHOOK_SECRET || "");
  if (!totpSecret) {
    throw new Error("Brak skonfigurowanego sekretu ZSA_ADMIN_TOTP_SECRET.");
  }
  const combined = `${totpSecret}|${stripeSecret}|zsa-admin-v9`;
  return crypto.subtle.importKey(
    "raw",
    new TextEncoder().encode(combined),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign", "verify"]
  );
}

async function signAdminToken(env) {
  const nowSec = Math.floor(Date.now() / 1000);
  const expSec = nowSec + ADMIN_TOKEN_TTL_SECONDS;
  const jti = randomHex(16);
  const headerB64 = toBase64Url(new TextEncoder().encode(JSON.stringify({ alg: "HS256", typ: "ZSA9" })));
  const payloadObj = {
    sub: "admin",
    role: "admin",
    jti,
    iat: nowSec,
    exp: expSec
  };
  const payloadB64 = toBase64Url(new TextEncoder().encode(JSON.stringify(payloadObj)));
  const signingInput = `${headerB64}.${payloadB64}`;
  const key = await getAdminTokenSigningKey(env);
  const mac = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(signingInput));
  const sigB64 = toBase64Url(new Uint8Array(mac));
  return {
    token: `${signingInput}.${sigB64}`,
    jti,
    expiresAtUtc: new Date(expSec * 1000).toISOString()
  };
}

async function verifyAdminToken(request, env) {
  const auth = request.headers.get("Authorization") || "";
  if (!auth.startsWith("Bearer ")) {
    return { ok: false, status: 401, error: "Wymagany nagłówek Authorization: Bearer <token>." };
  }
  const token = auth.slice(7).trim();
  const parts = token.split(".");
  if (parts.length !== 3) {
    return { ok: false, status: 401, error: "Nieprawidłowy format tokena." };
  }

  let key;
  try {
    key = await getAdminTokenSigningKey(env);
  } catch {
    return { ok: false, status: 500, error: "Brak konfiguracji sekretów admina na serwerze." };
  }

  const signingInput = `${parts[0]}.${parts[1]}`;
  const expectedMac = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(signingInput));
  const expectedSigB64 = toBase64Url(new Uint8Array(expectedMac));
  if (!timingSafeEqualStr(parts[2], expectedSigB64)) {
    return { ok: false, status: 401, error: "Nieprawidłowy podpis tokena." };
  }

  let payload;
  try {
    payload = JSON.parse(new TextDecoder().decode(fromBase64Url(parts[1])));
  } catch {
    return { ok: false, status: 401, error: "Uszkodzony payload tokena." };
  }

  const nowSec = Math.floor(Date.now() / 1000);
  if (
    !payload ||
    payload.role !== "admin" ||
    !payload.jti ||
    typeof payload.exp !== "number" ||
    typeof payload.iat !== "number" ||
    payload.exp <= nowSec ||
    payload.exp - payload.iat > ADMIN_TOKEN_TTL_SECONDS
  ) {
    return { ok: false, status: 401, error: "Token wygasł lub jest nieprawidłowy." };
  }

  const revokedMem = getRevokedTokensMem();
  const revokedExp = revokedMem.get(payload.jti);
  if (revokedExp && revokedExp > Date.now()) {
    return { ok: false, status: 401, error: "Token został unieważniony (wylogowano)." };
  }
  if (env.ZSA_KV) {
    try {
      const revoked = await env.ZSA_KV.get(`revoked_token:${payload.jti}`);
      if (revoked) {
        return { ok: false, status: 401, error: "Token został unieważniony (wylogowano)." };
      }
    } catch {
      // Storage outage — in-memory check above already ran
    }
  }

  return { ok: true, payload };
}

// ============================================================================
// Teacher Session HMAC-SHA256 Bearer Token (TTL 2h, revocable in D1 + memory)
// ============================================================================

async function getTeacherTokenSigningKey(env) {
  const teacherPin = String(env.ZSA_TEACHER_PIN || "").trim();
  const extra = String(env.ZSA_ADMIN_TOTP_SECRET || env.STRIPE_WEBHOOK_SECRET || "").trim();
  if (!teacherPin) {
    throw new Error("Brak skonfigurowanego sekretu ZSA_TEACHER_PIN.");
  }
  const combined = `${teacherPin}|${extra}|zsa-teacher-v940`;
  return crypto.subtle.importKey(
    "raw",
    new TextEncoder().encode(combined),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign", "verify"]
  );
}

async function signTeacherToken(env, room = "ALL") {
  const nowSec = Math.floor(Date.now() / 1000);
  const expSec = nowSec + TEACHER_TOKEN_TTL_SECONDS;
  const jti = randomHex(16);
  const headerB64 = toBase64Url(new TextEncoder().encode(JSON.stringify({ alg: "HS256", typ: "ZSA9T" })));
  const payloadObj = {
    sub: "teacher",
    role: "teacher",
    room: String(room || "ALL").slice(0, 48),
    jti,
    iat: nowSec,
    exp: expSec
  };
  const payloadB64 = toBase64Url(new TextEncoder().encode(JSON.stringify(payloadObj)));
  const signingInput = `${headerB64}.${payloadB64}`;
  const key = await getTeacherTokenSigningKey(env);
  const mac = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(signingInput));
  const sigB64 = toBase64Url(new Uint8Array(mac));
  return {
    token: `${signingInput}.${sigB64}`,
    jti,
    expiresAtUtc: new Date(expSec * 1000).toISOString()
  };
}

async function verifyTeacherToken(request, env) {
  const auth = request.headers.get("Authorization") || "";
  if (!auth.startsWith("Bearer ")) {
    return { ok: false, status: 401, error: "Wymagany nagłówek Authorization: Bearer <token>." };
  }
  const token = auth.slice(7).trim();
  const parts = token.split(".");
  if (parts.length !== 3) {
    return { ok: false, status: 401, error: "Nieprawidłowy format tokena nauczyciela." };
  }

  let key;
  try {
    key = await getTeacherTokenSigningKey(env);
  } catch {
    return { ok: false, status: 500, error: "Brak konfiguracji sekretów nauczyciela na serwerze." };
  }

  const signingInput = `${parts[0]}.${parts[1]}`;
  const expectedMac = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(signingInput));
  const expectedSigB64 = toBase64Url(new Uint8Array(expectedMac));
  if (!timingSafeEqualStr(parts[2], expectedSigB64)) {
    return { ok: false, status: 401, error: "Nieprawidłowy podpis tokena nauczyciela." };
  }

  let payload;
  try {
    payload = JSON.parse(new TextDecoder().decode(fromBase64Url(parts[1])));
  } catch {
    return { ok: false, status: 401, error: "Uszkodzony payload tokena nauczyciela." };
  }

  const nowSec = Math.floor(Date.now() / 1000);
  if (
    !payload ||
    payload.role !== "teacher" ||
    !payload.jti ||
    typeof payload.exp !== "number" ||
    typeof payload.iat !== "number" ||
    payload.exp <= nowSec ||
    payload.exp - payload.iat > TEACHER_TOKEN_TTL_SECONDS + 5
  ) {
    return { ok: false, status: 401, error: "Sesja nauczyciela wygasła lub jest nieprawidłowa." };
  }

  const revokedMem = getRevokedTokensMem();
  const revokedExp = revokedMem.get(`t:${payload.jti}`);
  if (revokedExp && revokedExp > Date.now()) {
    return { ok: false, status: 401, error: "Sesja nauczyciela została zakończona (wylogowano)." };
  }
  if (env.ZSA_KV) {
    try {
      const revoked = await env.ZSA_KV.get(`revoked_teacher_token:${payload.jti}`);
      if (revoked) {
        return { ok: false, status: 401, error: "Sesja nauczyciela została zakończona (wylogowano)." };
      }
    } catch {
      // Storage outage — in-memory check above already ran
    }
  }

  return { ok: true, payload };
}

async function handleTeacherLogin(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const expectedPin = String(env.ZSA_TEACHER_PIN || "").trim();
  if (!expectedPin) {
    return jsonResponse({ ok: false, error: "Brak skonfigurowanego sekretu ZSA_TEACHER_PIN." }, 500);
  }

  const ip = getClientIp(request);
  const rlKey = `ratelimit:teacher_pin:${ip}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    await appendAuditLog(env, {
      action: "TEACHER_LOGIN_BLOCKED",
      actor: "teacher",
      ip,
      target: "/api/teacher/login",
      detail: `Blokada rate-limit (pozostało ${rl.retryAfterSec}s)`,
      severity: "warn"
    });
    return jsonResponse(
      {
        ok: false,
        error: `Zbyt wiele nieudanych prób PIN. Spróbuj ponownie za ${rl.retryAfterSec}s.`,
        retryAfterSec: rl.retryAfterSec
      },
      429
    );
  }

  const pin = String(body?.pin || body?.code || "").trim();
  if (!pin || !timingSafeEqualStr(pin, expectedPin)) {
    const fail = await recordFailedAttempt(env, rlKey);
    await appendAuditLog(env, {
      action: "TEACHER_LOGIN_FAIL",
      actor: "teacher",
      ip,
      target: "/api/teacher/login",
      detail: `Nieprawidłowy PIN nauczyciela (próba ${fail.attempts}/${RATE_LIMIT_MAX_ATTEMPTS})`,
      severity: fail.blocked ? "critical" : "warn"
    });
    return jsonResponse(
      {
        ok: false,
        error: fail.blocked
          ? "Przekroczono limit 5 nieudanych prób PIN. Blokada na 15 minut."
          : "Nieprawidłowy PIN nauczyciela.",
        attemptsRemaining: Math.max(0, RATE_LIMIT_MAX_ATTEMPTS - fail.attempts)
      },
      fail.blocked ? 429 : 401
    );
  }

  await clearRateLimit(env, rlKey, rl);
  const room = sanitizeCleanText(body?.room || "ALL", 48) || "ALL";
  const issued = await signTeacherToken(env, room);
  await appendAuditLog(env, {
    action: "TEACHER_LOGIN_OK",
    actor: "teacher",
    ip,
    target: room,
    detail: `Zalogowano do Panelu Nauczyciela (Bearer TTL 2h, sala: ${room})`,
    severity: "info"
  });
  return jsonResponse({
    ok: true,
    token: issued.token,
    role: "teacher",
    room,
    expiresAtUtc: issued.expiresAtUtc
  });
}

async function handleTeacherLogout(request, env) {
  const ip = getClientIp(request);
  const teacherCheck = await verifyTeacherToken(request, env);
  if (teacherCheck.ok && teacherCheck.payload?.jti) {
    const now = Date.now();
    const revokedMem = getRevokedTokensMem();
    revokedMem.set(`t:${teacherCheck.payload.jti}`, now + TEACHER_TOKEN_TTL_SECONDS * 1000);
    pruneExpiryMap(revokedMem, now);
    if (env.ZSA_KV) {
      try {
        await env.ZSA_KV.put(`revoked_teacher_token:${teacherCheck.payload.jti}`, "1", {
          expirationTtl: TEACHER_TOKEN_TTL_SECONDS
        });
      } catch {
        // Isolate Map already revoked token
      }
    }
    await appendAuditLog(env, {
      action: "TEACHER_LOGOUT",
      actor: "teacher",
      ip,
      target: teacherCheck.payload.room || "ALL",
      detail: "Wylogowano i unieważniono token sesji nauczyciela",
      severity: "info"
    });
    return jsonResponse({ ok: true, revoked: true, role: "teacher" });
  }

  const adminCheck = await verifyAdminToken(request, env);
  if (adminCheck.ok && adminCheck.payload?.jti) {
    const now = Date.now();
    const revokedMem = getRevokedTokensMem();
    revokedMem.set(adminCheck.payload.jti, now + ADMIN_TOKEN_TTL_SECONDS * 1000);
    pruneExpiryMap(revokedMem, now);
    if (env.ZSA_KV) {
      try {
        await env.ZSA_KV.put(`revoked_token:${adminCheck.payload.jti}`, "1", { expirationTtl: 900 });
      } catch {
        // Isolate Map already revoked token
      }
    }
    await appendAuditLog(env, {
      action: "ADMIN_LOGOUT",
      actor: "admin",
      ip,
      target: "/api/teacher/logout",
      detail: "Wylogowano sesję administratora z Panelu Nauczyciela",
      severity: "info"
    });
    return jsonResponse({ ok: true, revoked: true, role: "admin" });
  }

  return jsonResponse({ ok: false, error: "Nieprawidłowa lub wygasła sesja." }, 401);
}

async function verifyTeacherOrAdminAuth(request, env) {
  const authHeader = request.headers.get("Authorization") || "";
  if (authHeader.startsWith("Bearer ")) {
    const adminCheck = await verifyAdminToken(request, env);
    if (adminCheck.ok) {
      return { ok: true, mode: "admin", payload: adminCheck.payload };
    }
    const teacherCheck = await verifyTeacherToken(request, env);
    if (teacherCheck.ok) {
      return { ok: true, mode: "teacher_bearer", payload: teacherCheck.payload };
    }
  }

  const pinHeader = String(request.headers.get("X-Teacher-Pin") || "").trim();
  const expectedPin = String(env.ZSA_TEACHER_PIN || "").trim();
  if (!pinHeader) {
    return { ok: false, status: 401, error: "Wymagany token sesji (Bearer) lub nagłówek X-Teacher-Pin." };
  }
  if (!expectedPin) {
    return { ok: false, status: 500, error: "Brak skonfigurowanego sekretu ZSA_TEACHER_PIN." };
  }

  const ip = getClientIp(request);
  const rlKey = `ratelimit:teacher_pin:${ip}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    return {
      ok: false,
      status: 429,
      error: `Zbyt wiele nieudanych prób PIN. Spróbuj ponownie za ${rl.retryAfterSec}s.`
    };
  }

  if (!timingSafeEqualStr(pinHeader, expectedPin)) {
    const fail = await recordFailedAttempt(env, rlKey);
    return {
      ok: false,
      status: fail.blocked ? 429 : 401,
      error: fail.blocked
        ? "Zbyt wiele nieudanych prób PIN. Blokada 15 min."
        : "Nieprawidłowy Teacher PIN."
    };
  }

  await clearRateLimit(env, rlKey, rl);
  return { ok: true, mode: "teacher_pin" };
}

// ============================================================================
// Admin Security Audit Log (Rolling 250 entries, AES-256-GCM Encrypted in D1)
// ============================================================================

async function appendAuditLog(env, entry) {
  if (!env || !env.ZSA_KV) return;
  try {
    const raw = await env.ZSA_KV.get("admin_audit_log");
    let list = [];
    if (raw) {
      try {
        const parsed = JSON.parse(raw);
        if (Array.isArray(parsed)) list = parsed;
      } catch {
        list = [];
      }
    }
    const sevRaw = String(entry?.severity || "info").toLowerCase();
    const severity = sevRaw === "critical" || sevRaw === "warn" ? sevRaw : "info";
    const record = {
      id: `aud_${Date.now()}_${randomHex(4)}`,
      timestampUtc: new Date().toISOString(),
      action: sanitizeCleanText(entry?.action || "EVENT", 64),
      actor: sanitizeCleanText(entry?.actor || "system", 48),
      ip: sanitizeCleanText(entry?.ip || "", 64),
      target: sanitizeCleanText(entry?.target || "", 120),
      detail: sanitizeCleanText(entry?.detail || "", 320),
      severity
    };
    list.unshift(record);
    await env.ZSA_KV.put("admin_audit_log", JSON.stringify(list.slice(0, ADMIN_AUDIT_LOG_MAX_ITEMS)));
  } catch (err) {
    console.error("Audit log append failed:", err?.message || err);
  }
}

async function handleAdminAuditLogGet(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const entries = await readJsonList(env, "admin_audit_log");
  return jsonResponse({
    ok: true,
    encryption: isDbEncryptionActive(env) ? "AES-256-GCM (ENC1)" : "plaintext",
    dbEncryptedAtRest: isDbEncryptionActive(env),
    count: entries.length,
    entries
  });
}

// ============================================================================
// Device Enrollment & HMAC-SHA256 Request Signing + Anti-Replay (ZSA OS 9.4.0)
// ============================================================================

function getDeviceNonceMem() {
  if (!(globalThis.__deviceNonceMem instanceof Map)) {
    globalThis.__deviceNonceMem = new Map();
  }
  return globalThis.__deviceNonceMem;
}

function getPublicPostRlMem() {
  if (!(globalThis.__publicPostRlMem instanceof Map)) {
    globalThis.__publicPostRlMem = new Map();
  }
  return globalThis.__publicPostRlMem;
}

function checkSlidingWindowMem(map, key, windowMs, maxCount, nowMs = Date.now()) {
  const entry = map.get(key);
  const cutoff = nowMs - windowMs;
  const stamps = entry && Array.isArray(entry.timestamps)
    ? entry.timestamps.filter((t) => t > cutoff)
    : [];
  if (stamps.length >= maxCount) {
    const retryAfterSec = Math.max(1, Math.ceil((stamps[0] + windowMs - nowMs) / 1000));
    map.set(key, { timestamps: stamps, expiresAtMs: nowMs + windowMs });
    return { allowed: false, retryAfterSec };
  }
  stamps.push(nowMs);
  map.set(key, { timestamps: stamps, expiresAtMs: nowMs + windowMs });
  pruneExpiryMap(map, nowMs, 3000);
  return { allowed: true, retryAfterSec: 0 };
}

function checkPublicPostRateLimit(request, path) {
  const ip = getClientIp(request);
  const map = getPublicPostRlMem();
  let limit = null;
  if (path === "/api/fleet/enroll") {
    limit = { windowMs: 60_000, max: 15 };
  } else if (path === "/api/fleet/heartbeat" || path === "/api/fleet/history") {
    limit = { windowMs: 60_000, max: 300 };
  } else if (
    path === "/api/fleet/boot-event" ||
    path === "/api/exams/progress" ||
    path === "/api/exams/result"
  ) {
    limit = { windowMs: 60_000, max: 120 };
  } else if (path === "/api/teacher/alert") {
    limit = { windowMs: 60_000, max: 60 };
  } else if (path === "/api/security/blocked-file" || path === "/api/security/appeal") {
    limit = { windowMs: 60_000, max: 25 };
  } else if (path === "/api/reports/block" || path === "/api/store/reviews") {
    limit = { windowMs: 60_000, max: 20 };
  } else if (path === "/api/ai/chat") {
    limit = { windowMs: 60_000, max: 30 };
  } else if (path === "/api/zsend/create") {
    limit = { windowMs: 60_000, max: 20 };
  }
  if (!limit) return { allowed: true, retryAfterSec: 0 };
  return checkSlidingWindowMem(map, `${path}:${ip}`, limit.windowMs, limit.max);
}

async function handleFleetEnroll(request, env) {
  let body;
  try {
    body = env._parsedBody || (await request.json());
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  if (!deviceId || deviceId === "ALL") {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole deviceId." }, 400);
  }

  const hostName = sanitizeCleanText(body?.hostName, 80);
  const room = sanitizeCleanText(body?.room, 48);
  const version = sanitizeCleanText(body?.version || "9.4.0", 32) || "9.4.0";
  const strictMode = Boolean(body?.strictMode);
  const rotate = Boolean(body?.rotate);
  const ip = getClientIp(request);
  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();

  let existing = null;
  if (env.ZSA_KV) {
    const raw = await env.ZSA_KV.get(`device_enroll:${deviceId}`);
    if (raw) {
      try {
        existing = JSON.parse(raw);
      } catch {
        existing = null;
      }
    }
  }

  const providedToken = String(request.headers.get("X-ZSA-Device-Token") || "").trim();

  if (existing && existing.deviceToken && existing.deviceSecret) {
    const tokenMatches = Boolean(providedToken && timingSafeEqualStr(providedToken, String(existing.deviceToken)));
    if (tokenMatches) {
      const nextToken = rotate ? randomHex(32) : existing.deviceToken;
      const nextSecret = rotate ? randomHex(32) : existing.deviceSecret;
      const updated = {
        ...existing,
        deviceId,
        hostName: hostName || existing.hostName || "",
        room: room || existing.room || "",
        version,
        strictMode: strictMode || Boolean(existing.strictMode),
        deviceToken: nextToken,
        deviceSecret: nextSecret,
        lastActiveUtc: nowIso,
        updatedAtUtc: nowIso
      };
      if (env.ZSA_KV) {
        await env.ZSA_KV.put(`device_enroll:${deviceId}`, JSON.stringify(updated));
      }
      globalThis.__deviceEnrollActiveMem.set(deviceId, nowMs);
      return jsonResponse({
        ok: true,
        deviceId,
        deviceToken: nextToken,
        deviceSecret: nextSecret,
        rotated: rotate,
        enrolledAtUtc: existing.enrolledAtUtc || nowIso
      });
    }

    // Unauthenticated re-enrollment attempt on an already-enrolled device
    const lastActiveMem = Number(globalThis.__deviceEnrollActiveMem.get(deviceId) || 0);
    const lastActiveStored = Date.parse(existing.lastActiveUtc || existing.enrolledAtUtc || "") || 0;
    const lastActiveMs = Math.max(lastActiveMem, lastActiveStored);
    const withinActiveWindow = lastActiveMs > 0 && nowMs - lastActiveMs < DEVICE_ACTIVE_REENROLL_WINDOW_MS;

    const rlKey = `ratelimit:reenroll:${ip}:${deviceId}`;
    const rl = await checkRateLimit(env, rlKey);
    if (rl.blocked) {
      await appendAuditLog(env, {
        action: "DEVICE_REENROLL_SUSPICIOUS",
        actor: "device",
        ip,
        target: deviceId,
        detail: `Zablokowano serię nieautoryzowanych prób ponownej rejestracji (${hostName || deviceId})`,
        severity: "critical"
      });
      return jsonResponse(
        {
          ok: false,
          error: `Zbyt wiele nieautoryzowanych prób rejestracji urządzenia. Spróbuj za ${rl.retryAfterSec}s.`
        },
        429
      );
    }

    if (withinActiveWindow) {
      const fail = await recordFailedAttempt(env, rlKey);
      await appendAuditLog(env, {
        action: "DEVICE_REENROLL_SUSPICIOUS",
        actor: "device",
        ip,
        target: deviceId,
        detail: `Nieautoryzowana próba przejęcia aktywnego deviceId (${hostName || deviceId}, próba ${fail.attempts})`,
        severity: "critical"
      });
      return jsonResponse(
        {
          ok: false,
          error: "Urządzenie jest już aktywnie zarejestrowane. Wymagany aktualny X-ZSA-Device-Token."
        },
        fail.blocked ? 429 : 403
      );
    }

    // Outside active window (e.g., PC reinstalled): strictly rate-limit per IP & audit
    const reenrollIpCheck = checkSlidingWindowMem(getPublicPostRlMem(), `reenroll_ip:${ip}`, 900_000, 3, nowMs);
    if (!reenrollIpCheck.allowed) {
      await appendAuditLog(env, {
        action: "DEVICE_REENROLL_SUSPICIOUS",
        actor: "device",
        ip,
        target: deviceId,
        detail: `Przekroczono limit ponownych rejestracji z IP (${hostName || deviceId})`,
        severity: "warn"
      });
      return jsonResponse(
        {
          ok: false,
          error: `Przekroczono limit ponownych rejestracji urządzeń. Spróbuj za ${reenrollIpCheck.retryAfterSec}s.`
        },
        429
      );
    }

    await appendAuditLog(env, {
      action: "DEVICE_REENROLL",
      actor: "device",
      ip,
      target: deviceId,
      detail: `Ponowna rejestracja nieaktywnego stanowiska ${hostName || deviceId} (${room || "brak sali"})`,
      severity: "warn"
    });
  }

  const deviceToken = randomHex(32);
  const deviceSecret = randomHex(32);
  const record = {
    deviceId,
    hostName,
    room,
    version,
    strictMode,
    deviceToken,
    deviceSecret,
    enrolledAtUtc: nowIso,
    lastActiveUtc: nowIso,
    updatedAtUtc: nowIso
  };
  if (env.ZSA_KV) {
    await env.ZSA_KV.put(`device_enroll:${deviceId}`, JSON.stringify(record));
  }
  globalThis.__deviceEnrollActiveMem.set(deviceId, nowMs);

  return jsonResponse({
    ok: true,
    deviceId,
    deviceToken,
    deviceSecret,
    enrolledAtUtc: nowIso
  });
}

async function verifyDeviceSignature(request, rawBody, env, deviceId) {
  const cleanDeviceId = String(deviceId || request.headers.get("X-ZSA-Device-Id") || "").trim();
  const headerDeviceId = String(request.headers.get("X-ZSA-Device-Id") || "").trim();
  const tokenHeader = String(request.headers.get("X-ZSA-Device-Token") || "").trim();
  const tsHeader = String(request.headers.get("X-ZSA-Timestamp") || "").trim();
  const nonceHeader = String(request.headers.get("X-ZSA-Nonce") || "").trim();
  const sigHeader = String(request.headers.get("X-ZSA-Signature") || "").trim();

  const hasSigHeaders = Boolean(tokenHeader || tsHeader || nonceHeader || sigHeader);

  let enrollment = null;
  if (cleanDeviceId && env && env.ZSA_KV) {
    const raw = await env.ZSA_KV.get(`device_enroll:${cleanDeviceId}`);
    if (raw) {
      try {
        enrollment = JSON.parse(raw);
      } catch {
        enrollment = null;
      }
    }
  }

  const mustVerify = hasSigHeaders || Boolean(enrollment && enrollment.strictMode);
  if (!mustVerify) {
    return { ok: true, verified: false };
  }

  if (!cleanDeviceId || !enrollment || !enrollment.deviceToken || !enrollment.deviceSecret) {
    return { ok: false, status: 401, error: "Urządzenie nie jest zarejestrowane (wymagany /api/fleet/enroll).", verified: false };
  }
  if (headerDeviceId && headerDeviceId !== cleanDeviceId) {
    return { ok: false, status: 401, error: "Niezgodny nagłówek X-ZSA-Device-Id.", verified: false };
  }
  if (!tokenHeader || !tsHeader || !nonceHeader || !sigHeader) {
    return { ok: false, status: 401, error: "Brak wymaganych nagłówków podpisu urządzenia HMAC-SHA256.", verified: false };
  }
  if (!timingSafeEqualStr(tokenHeader, String(enrollment.deviceToken))) {
    return { ok: false, status: 401, error: "Nieprawidłowy X-ZSA-Device-Token.", verified: false };
  }

  const tsRawNum = Number(tsHeader);
  if (!Number.isFinite(tsRawNum)) {
    return { ok: false, status: 401, error: "Nieprawidłowy znacznik czasu X-ZSA-Timestamp.", verified: false };
  }
  const tsSec = tsRawNum > 1e12 ? Math.floor(tsRawNum / 1000) : Math.floor(tsRawNum);
  const nowSec = Math.floor(Date.now() / 1000);
  if (Math.abs(nowSec - tsSec) > DEVICE_SIG_SKEW_SECONDS) {
    return { ok: false, status: 401, error: "Żądanie wygasło (X-ZSA-Timestamp poza oknem ±300s).", verified: false };
  }

  if (nonceHeader.length < 8 || nonceHeader.length > 128) {
    return { ok: false, status: 401, error: "Nieprawidłowy nagłówek X-ZSA-Nonce.", verified: false };
  }

  const nowMs = Date.now();
  const nonceMem = getDeviceNonceMem();
  const nonceKey = `${cleanDeviceId}:${nonceHeader}`;
  const prevExp = nonceMem.get(nonceKey);
  if (prevExp && prevExp > nowMs) {
    return { ok: false, status: 401, error: "Wykryto ponowne użycie X-ZSA-Nonce (ochrona Anti-Replay).", verified: false };
  }

  const path = new URL(request.url).pathname;
  const bodyHash = await sha256Hex(rawBody == null ? "" : String(rawBody));
  const canonical = `${request.method.toUpperCase()}\n${path}\n${tsHeader}\n${nonceHeader}\n${bodyHash}`;
  const expectedSig = await hmacSha256Hex(String(enrollment.deviceSecret), canonical);
  if (!timingSafeEqualStr(sigHeader.toLowerCase(), expectedSig.toLowerCase())) {
    return { ok: false, status: 401, error: "Nieprawidłowy podpis HMAC-SHA256 żądania urządzenia.", verified: false };
  }

  nonceMem.set(nonceKey, nowMs + DEVICE_NONCE_TTL_MS);
  pruneExpiryMap(nonceMem, nowMs, 5000);
  globalThis.__deviceEnrollActiveMem.set(cleanDeviceId, nowMs);

  return { ok: true, verified: true };
}

// ============================================================================
// Stripe & ECDSA P-256 License / Grant Signing (IEEE P1363 raw 64-byte)
// ============================================================================

async function verifyStripeSignature(rawBody, signatureHeader, webhookSecret) {
  if (!signatureHeader || !webhookSecret) {
    return false;
  }

  const parts = Object.create(null);
  const v1List = [];
  for (const segment of signatureHeader.split(",")) {
    const [k, v] = segment.split("=");
    if (!k || !v) continue;
    const key = k.trim();
    const val = v.trim();
    if (key === "v1") {
      v1List.push(val);
    } else {
      parts[key] = val;
    }
  }

  const timestamp = Number(parts.t);
  if (!Number.isFinite(timestamp) || v1List.length === 0) {
    return false;
  }

  const nowSec = Math.floor(Date.now() / 1000);
  if (Math.abs(nowSec - timestamp) > 300) {
    return false;
  }

  const enc = new TextEncoder();
  const cryptoKey = await crypto.subtle.importKey(
    "raw",
    enc.encode(webhookSecret),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"]
  );
  const mac = await crypto.subtle.sign("HMAC", cryptoKey, enc.encode(`${timestamp}.${rawBody}`));
  const expectedHex = bytesToHex(new Uint8Array(mac));

  return v1List.some((sig) => timingSafeEqualHex(sig.toLowerCase(), expectedHex));
}

async function signEcdsaP256Base64Url(canonicalPayload, privateKeyPem) {
  if (!privateKeyPem) {
    throw new Error("Brak skonfigurowanego sekretu ZSA_ECDSA_PRIVATE_KEY_PEM.");
  }
  const key = await crypto.subtle.importKey(
    "pkcs8",
    pemToArrayBuffer(privateKeyPem),
    { name: "ECDSA", namedCurve: "P-256" },
    false,
    ["sign"]
  );
  // WebCrypto ECDSA P-256 outputs IEEE P1363 raw 64-byte (r || s) signature,
  // matching DSASignatureFormat.IeeeP1363FixedFieldConcatenation in LicenseService.cs.
  const sig = await crypto.subtle.sign(
    { name: "ECDSA", hash: "SHA-256" },
    key,
    new TextEncoder().encode(canonicalPayload)
  );
  return toBase64Url(new Uint8Array(sig));
}

async function signZsaLicenseKey(plan, expiryToken, privateKeyPem) {
  const normalizedPlan = String(plan || "MONTHLY").toUpperCase();
  const expiry = String(expiryToken || (normalizedPlan === "ULTRA" ? "LIFE" : "20271231")).toUpperCase();
  const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
  const randBytes = new Uint8Array(8);
  crypto.getRandomValues(randBytes);
  let rand = "";
  for (let i = 0; i < randBytes.length; i++) {
    rand += alphabet[randBytes[i] % alphabet.length];
  }

  const payload = `ZSA8-${normalizedPlan}-${expiry}-${rand}`;
  const sigB64Url = await signEcdsaP256Base64Url(payload, privateKeyPem);
  return `${payload}-${sigB64Url}`;
}

async function verifyZsaLicenseKey(rawKey, publicKeyPem) {
  const trimmed = String(rawKey || "").trim();

  const match = trimmed.match(/^([^-]+)-([^-]+)-([^-]+)-([^-]+)-(.+)$/);
  if (!match || match[1].toUpperCase() !== "ZSA8") {
    return { valid: false, message: "Nieprawidłowy format klucza licencyjnego ZSA8." };
  }

  const [, prefix, planRaw, expiryRaw, randRaw, sigB64Url] = match;
  const plan = planRaw.toUpperCase();
  const expiry = expiryRaw.toUpperCase();
  const rand = randRaw.toUpperCase();

  if (!["MONTHLY", "ANNUAL", "MAX", "MAX_MONTHLY", "MAX_ANNUAL", "ULTRA", "ULTRA_MONTHLY", "ULTRA_ANNUAL"].includes(plan)) {
    return { valid: false, message: "Nieznany pakiet w kluczu licencyjnym." };
  }

  let expiresAt = null;
  if (expiry !== "LIFE") {
    if (!/^\d{8}$/.test(expiry)) {
      return { valid: false, message: "Nieprawidłowy format daty wygaśnięcia klucza." };
    }
    const y = Number(expiry.slice(0, 4));
    const m = Number(expiry.slice(4, 6));
    const d = Number(expiry.slice(6, 8));
    const expDate = new Date(Date.UTC(y, m - 1, d, 23, 59, 59));
    if (Number.isNaN(expDate.getTime()) || expDate.getTime() < Date.now()) {
      return { valid: false, message: "Klucz licencyjny wygasł." };
    }
    expiresAt = expDate.toISOString();
  }

  if (!publicKeyPem) {
    return { valid: false, message: "Brak klucza publicznego ECDSA na serwerze." };
  }

  try {
    const pubKey = await crypto.subtle.importKey(
      "spki",
      pemToArrayBuffer(publicKeyPem),
      { name: "ECDSA", namedCurve: "P-256" },
      false,
      ["verify"]
    );
    const payload = `${prefix.toUpperCase()}-${plan}-${expiry}-${rand}`;
    const sigBytes = fromBase64Url(sigB64Url);
    const verified = await crypto.subtle.verify(
      { name: "ECDSA", hash: "SHA-256" },
      pubKey,
      sigBytes,
      new TextEncoder().encode(payload)
    );
    if (!verified) {
      return { valid: false, message: "Nieprawidłowy podpis kryptograficzny ECDSA." };
    }

    const planId = plan.toLowerCase();
    const billingCycle = planId === "ultra" ? "lifetime" : planId.includes("annual") ? "annual" : "monthly";
    return {
      valid: true,
      planId,
      billingCycle,
      activatedVia: "license_key",
      expiresAt,
      message: "Klucz licencyjny ZSA OS został poprawnie zweryfikowany."
    };
  } catch {
    return { valid: false, message: "Błąd weryfikacji kryptograficznej klucza." };
  }
}

function formatExpiryYyyyMmDd(daysFromNow) {
  const dt = new Date(Date.now() + daysFromNow * 86400_000);
  const y = dt.getUTCFullYear();
  const m = String(dt.getUTCMonth() + 1).padStart(2, "0");
  const d = String(dt.getUTCDate()).padStart(2, "0");
  return `${y}${m}${d}`;
}

// ============================================================================
// Cloud Account Storage (account:<librusHash>, backwards-compatible with acct:)
// ============================================================================

function normalizeZcordTier(raw) {
  const t = String(raw || "free").trim().toLowerCase();
  if (t === "plus" || t === "pro" || t === "max") return t;
  return "free";
}

function isActiveUltraPlan(acct, nowMs = Date.now()) {
  if (!acct) return false;
  const planId = String(acct.planId || "free").trim().toLowerCase();
  if (!["ultra", "ultra_monthly", "ultra_annual"].includes(planId)) return false;
  if (acct.subscriptionExpiresAtUtc) {
    const exp = Date.parse(acct.subscriptionExpiresAtUtc);
    if (Number.isFinite(exp) && exp <= nowMs) {
      return false;
    }
  }
  return true;
}

function computeEffectiveZcordTier(acct, nowMs = Date.now()) {
  if (isActiveUltraPlan(acct, nowMs)) {
    return {
      tier: "max",
      isUltra: true,
      expiresAt: acct?.subscriptionExpiresAtUtc || null,
      source: "ultra"
    };
  }
  const rawTier = normalizeZcordTier(acct?.zcordTier);
  const expIso = acct?.zcordExpiresAt || acct?.zcordExpiresAtUtc || null;
  if (rawTier !== "free") {
    if (expIso) {
      const expMs = Date.parse(expIso);
      if (Number.isFinite(expMs) && expMs <= nowMs) {
        return { tier: "free", isUltra: false, expiresAt: null, source: "expired" };
      }
    }
    return { tier: rawTier, isUltra: false, expiresAt: expIso, source: "zcord" };
  }
  return { tier: "free", isUltra: false, expiresAt: null, source: "free" };
}

async function getCloudAccount(env, librusHash) {
  let raw = env.ZSA_KV ? await env.ZSA_KV.get(`account:${librusHash}`) : null;
  if (!raw && env.ZSA_KV) {
    // Fallback migration from v8 key
    raw = await env.ZSA_KV.get(`acct:${librusHash}`);
  }
  if (raw) {
    try {
      const parsed = JSON.parse(raw);
      return {
        librusHash,
        accountHash: librusHash,
        studentName: parsed.studentName || "",
        nickname: parsed.nickname || "",
        className: parsed.className || "",
        planId: parsed.planId || "free",
        subscriptionExpiresAtUtc: parsed.subscriptionExpiresAtUtc || null,
        zsendPro: Boolean(parsed.zsendPro),
        zsendProPlan: parsed.zsendProPlan || null,
        zsendProExpiresAtUtc: parsed.zsendProExpiresAtUtc || null,
        zcordTier: normalizeZcordTier(parsed.zcordTier),
        zcordPlan: parsed.zcordPlan || null,
        zcordExpiresAt: parsed.zcordExpiresAt || parsed.zcordExpiresAtUtc || null,
        trialUsed: Boolean(parsed.trialUsed),
        trialStartedAt: parsed.trialStartedAt || null,
        trialExpiresAt: parsed.trialExpiresAt || null,
        optIn: typeof parsed.optIn === "boolean" ? parsed.optIn : true,
        coins: Number(parsed.coins || 0),
        inventory: Array.isArray(parsed.inventory) ? parsed.inventory : [],
        avatarDataUrl: parsed.avatarDataUrl || null,
        boundDevices: Array.isArray(parsed.boundDevices)
          ? parsed.boundDevices
          : Array.isArray(parsed.devices)
            ? parsed.devices
            : [],
        trollTimestamps: Array.isArray(parsed.trollTimestamps) ? parsed.trollTimestamps : [],
        bonusCoins: Number(parsed.bonusCoins || 0),
        bonusTrollOneCredits: Number(parsed.bonusTrollOneCredits || 0),
        bonusTrollAllCredits: Number(parsed.bonusTrollAllCredits || 0),
        serverGrants: Array.isArray(parsed.serverGrants) ? parsed.serverGrants : [],
        createdAtUtc: parsed.createdAtUtc || parsed.updatedAt || new Date().toISOString(),
        updatedAtUtc: parsed.updatedAtUtc || parsed.updatedAt || new Date().toISOString()
      };
    } catch {
      // fall through
    }
  }
  const nowIso = new Date().toISOString();
  return {
    librusHash,
    accountHash: librusHash,
    studentName: "",
    nickname: "",
    className: "",
    planId: "free",
    subscriptionExpiresAtUtc: null,
    zsendPro: false,
    zsendProPlan: null,
    zsendProExpiresAtUtc: null,
    zcordTier: "free",
    zcordPlan: null,
    zcordExpiresAt: null,
    trialUsed: false,
    trialStartedAt: null,
    trialExpiresAt: null,
    optIn: true,
    coins: 0,
    inventory: [],
    avatarDataUrl: null,
    boundDevices: [],
    trollTimestamps: [],
    bonusCoins: 0,
    bonusTrollOneCredits: 0,
    bonusTrollAllCredits: 0,
    serverGrants: [],
    createdAtUtc: nowIso,
    updatedAtUtc: nowIso
  };
}

async function saveCloudAccount(env, librusHash, record) {
  const nowIso = new Date().toISOString();
  record.librusHash = librusHash;
  record.accountHash = librusHash;
  record.devices = record.boundDevices; // v8 compat mirror
  record.updatedAtUtc = nowIso;
  record.updatedAt = nowIso;
  if (env.ZSA_KV) {
    await env.ZSA_KV.put(`account:${librusHash}`, JSON.stringify(record));
    const idxRaw = await env.ZSA_KV.get("accounts:index");
    let idx = [];
    try {
      idx = idxRaw ? JSON.parse(idxRaw) : [];
    } catch {
      idx = [];
    }
    if (!idx.includes(librusHash)) {
      idx.push(librusHash);
      await env.ZSA_KV.put("accounts:index", JSON.stringify(idx.slice(-500)));
    }
  }
}

async function getUser2faRecord(env, librusHash) {
  if (!env.ZSA_KV) return null;
  const raw = await env.ZSA_KV.get(`account_2fa:${librusHash}`);
  if (!raw) return null;
  try {
    return JSON.parse(raw);
  } catch {
    return null;
  }
}

async function saveUser2faRecord(env, librusHash, record) {
  if (env.ZSA_KV) {
    await env.ZSA_KV.put(`account_2fa:${librusHash}`, JSON.stringify(record));
  }
}

// ============================================================================
// Command Queue Helpers (Per-Device & Broadcast "ALL")
// ============================================================================

async function enqueueCommand(env, targetDeviceId, command) {
  if (!env.ZSA_KV) return;
  const isAll = targetDeviceId === "ALL";
  const key = isAll ? "cmdq:ALL" : `cmdq:${targetDeviceId}`;
  const raw = await env.ZSA_KV.get(key);
  let list = [];
  try {
    list = raw ? JSON.parse(raw) : [];
  } catch {
    list = [];
  }
  list.push(command);
  const maxItems = isAll ? 40 : 50;
  const ttl = isAll ? 900 : 3600;
  await env.ZSA_KV.put(key, JSON.stringify(list.slice(-maxItems)), { expirationTtl: ttl });
}

async function dequeueCommandsForDevice(env, deviceId) {
  if (!env.ZSA_KV) return [];
  const commands = [];

  // 1. Per-device commands (delivered once and cleared)
  const devKey = `cmdq:${deviceId}`;
  const devRaw = await env.ZSA_KV.get(devKey);
  if (devRaw) {
    try {
      const parsed = JSON.parse(devRaw);
      if (Array.isArray(parsed) && parsed.length > 0) {
        commands.push(...parsed);
      }
    } catch {
      // ignore
    }
    await env.ZSA_KV.delete(devKey);
  }

  // 2. Broadcast "ALL" commands not yet delivered to this deviceId
  const allRaw = await env.ZSA_KV.get("cmdq:ALL");
  if (allRaw) {
    let allList = [];
    try {
      allList = JSON.parse(allRaw);
    } catch {
      allList = [];
    }
    if (Array.isArray(allList) && allList.length > 0) {
      const seenKey = `cmdq_seen:${deviceId}`;
      const seenRaw = await env.ZSA_KV.get(seenKey);
      let seenIds = [];
      try {
        seenIds = seenRaw ? JSON.parse(seenRaw) : [];
      } catch {
        seenIds = [];
      }
      const seenSet = new Set(seenIds);
      let changed = false;
      for (const cmd of allList) {
        if (cmd && cmd.id && !seenSet.has(cmd.id)) {
          commands.push(cmd);
          seenSet.add(cmd.id);
          seenIds.push(cmd.id);
          changed = true;
        }
      }
      if (changed) {
        await env.ZSA_KV.put(seenKey, JSON.stringify(seenIds.slice(-100)), { expirationTtl: 1800 });
      }
    }
  }

  return commands;
}

// ============================================================================
// 1. Admin Auth Handlers (TOTP Login + Logout)
// ============================================================================

async function handleAdminLogin(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const secret = String(env.ZSA_ADMIN_TOTP_SECRET || "").trim();
  if (!secret) {
    return jsonResponse({ ok: false, error: "Brak skonfigurowanego sekretu ZSA_ADMIN_TOTP_SECRET." }, 500);
  }

  const ip = getClientIp(request);
  const rlKey = `ratelimit:admin_login:${ip}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    await appendAuditLog(env, {
      action: "ADMIN_LOGIN_BLOCKED",
      actor: "admin",
      ip,
      target: "/api/admin/login",
      detail: `Blokada 15 min (pozostało ${rl.retryAfterSec}s)`,
      severity: "warn"
    });
    return jsonResponse(
      {
        ok: false,
        error: `Zbyt wiele nieudanych prób logowania. Blokada 15 min (pozostało ${rl.retryAfterSec}s).`,
        retryAfterSec: rl.retryAfterSec
      },
      429
    );
  }

  const code = String(body.code || "").replace(/\s+/g, "");
  const check = await verifyTotpCode(secret, code);
  if (!check.valid) {
    const fail = await recordFailedAttempt(env, rlKey);
    await appendAuditLog(env, {
      action: "ADMIN_LOGIN_FAIL",
      actor: "admin",
      ip,
      target: "/api/admin/login",
      detail: `Nieprawidłowy kod TOTP (próba ${fail.attempts}/${RATE_LIMIT_MAX_ATTEMPTS})`,
      severity: fail.blocked ? "critical" : "warn"
    });
    return jsonResponse(
      {
        ok: false,
        error: fail.blocked
          ? "Przekroczono limit 5 nieudanych prób. IP zablokowane na 15 minut."
          : "Nieprawidłowy 6-cyfrowy kod Google Authenticator.",
        attemptsRemaining: Math.max(0, RATE_LIMIT_MAX_ATTEMPTS - fail.attempts)
      },
      fail.blocked ? 429 : 401
    );
  }

  // Anti-replay check (D1 + isolate Map fallback, TTL 120s)
  const replayKey = `used_totp:admin:${check.step}`;
  const replay = await checkAndMarkTotpReplay(env, replayKey, 120);
  if (replay.replayed) {
    await appendAuditLog(env, {
      action: "ADMIN_LOGIN_REPLAY",
      actor: "admin",
      ip,
      target: "/api/admin/login",
      detail: "Próba ponownego użycia kodu TOTP (anti-replay)",
      severity: "warn"
    });
    return jsonResponse(
      { ok: false, error: "Ten kod TOTP został już użyty. Poczekaj na następny 30-sekundowy kod." },
      401
    );
  }

  await clearRateLimit(env, rlKey, rl);
  const issued = await signAdminToken(env);
  await appendAuditLog(env, {
    action: "ADMIN_LOGIN_OK",
    actor: "admin",
    ip,
    target: "/api/admin/login",
    detail: "Poprawne logowanie 2FA TOTP (token 15 min)",
    severity: "info"
  });
  return jsonResponse({
    ok: true,
    token: issued.token,
    expiresAtUtc: issued.expiresAtUtc
  });
}

async function handleAdminLogout(request, env) {
  const verified = await verifyAdminToken(request, env);
  if (!verified.ok) {
    return jsonResponse({ ok: false, error: verified.error }, verified.status);
  }
  if (verified.payload.jti) {
    const now = Date.now();
    const revokedMem = getRevokedTokensMem();
    revokedMem.set(verified.payload.jti, now + ADMIN_TOKEN_TTL_SECONDS * 1000);
    pruneExpiryMap(revokedMem, now);
    if (env.ZSA_KV) {
      try {
        await env.ZSA_KV.put(`revoked_token:${verified.payload.jti}`, "1", { expirationTtl: 900 });
      } catch {
        // Isolate revocation Map above already recorded the token
      }
    }
  }
  await appendAuditLog(env, {
    action: "ADMIN_LOGOUT",
    actor: "admin",
    ip: getClientIp(request),
    target: "/api/admin/logout",
    detail: "Wylogowano i unieważniono token administratora",
    severity: "info"
  });
  return jsonResponse({ ok: true, revoked: true });
}

// ============================================================================
// 2. Admin Fleet Monitoring, Commands & Signed Grants
// ============================================================================

async function handleFleetHeartbeat(request, env) {
  let rawBody = env._rawBody;
  let body;
  try {
    if (typeof rawBody === "string") {
      body = JSON.parse(rawBody);
    } else {
      rawBody = await request.text();
      body = JSON.parse(rawBody);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = String(body.deviceId || "").trim();
  if (!deviceId || deviceId === "ALL") {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole deviceId." }, 400);
  }

  const sigCheck = await verifyDeviceSignature(request, rawBody, env, deviceId);
  if (!sigCheck.ok) {
    return jsonResponse({ ok: false, error: sigCheck.error }, sigCheck.status || 401);
  }

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const userName = String(body.studentName || body.userName || "").trim();
  const stationName = String(body.hostName || body.stationName || "").trim();
  const plan = String(body.plan || "free").trim();
  const status = String(body.status || "online").trim();
  const room = String(body.room || "").trim().slice(0, 48);
  const activeWindow = String(body.activeWindow || body.activeApp || "").trim().slice(0, 180);
  const guardianEnabled = body.guardianEnabled !== undefined ? Boolean(body.guardianEnabled) : true;
  const bootMeta = globalThis.__fleetBootMeta.get(deviceId) || null;
  let lastBootUtc = bootMeta?.lastBootUtc || (body.lastBootUtc ? String(body.lastBootUtc).trim() : null);
  let bootCount = Number(bootMeta?.bootCount || 0);

  if (env.ZSA_KV) {
    if (!(globalThis.__fleetKvWriteAt instanceof Map)) {
      globalThis.__fleetKvWriteAt = new Map();
    }
    const fingerprint = `${userName}|${plan}|${stationName}|${status}|${room}|${activeWindow}|${guardianEnabled ? 1 : 0}|${sigCheck.verified ? 1 : 0}`;
    const prev = globalThis.__fleetKvWriteAt.get(deviceId);
    const shouldWrite = !prev || nowMs - prev.ts >= FLEET_KV_WRITE_INTERVAL_MS || prev.fp !== fingerprint;
    if (shouldWrite) {
      if (!lastBootUtc) {
        try {
          const prevRaw = await env.ZSA_KV.get(`fleet:${deviceId}`);
          if (prevRaw) {
            const prevRec = JSON.parse(prevRaw);
            if (prevRec?.lastBootUtc) lastBootUtc = prevRec.lastBootUtc;
            if (Number(prevRec?.bootCount) > bootCount) bootCount = Number(prevRec.bootCount);
            if (lastBootUtc) {
              globalThis.__fleetBootMeta.set(deviceId, { lastBootUtc, bootCount });
            }
          }
        } catch {
          // ignore
        }
      }
      const record = {
        deviceId,
        hostName: stationName,
        studentName: userName,
        room,
        activeApp: String(body.activeApp || "").trim(),
        activeWindow,
        guardianEnabled,
        plan,
        status,
        isUltra: Boolean(body.isUltra),
        isDemo: Boolean(body.isDemo),
        points: Number(body.points || 0),
        strikes: Number(body.strikes || 0),
        version: String(body.version || "9.4.0").trim(),
        librusHash: String(body.librusHash || "").trim(),
        deviceAuthVerified: Boolean(sigCheck.verified),
        ...(lastBootUtc ? { lastBootUtc } : {}),
        ...(bootCount > 0 ? { bootCount } : {}),
        lastSeenUtc: nowIso
      };
      await env.ZSA_KV.put(`fleet:${deviceId}`, JSON.stringify(record), { expirationTtl: FLEET_KV_TTL_SECONDS });
      globalThis.__fleetKvWriteAt.set(deviceId, { ts: nowMs, fp: fingerprint });
      if (globalThis.__fleetKvWriteAt.size > 2000) {
        const cutoff = nowMs - FLEET_KV_TTL_SECONDS * 1000;
        for (const [k, v] of globalThis.__fleetKvWriteAt.entries()) {
          if (v.ts < cutoff) globalThis.__fleetKvWriteAt.delete(k);
        }
      }
    }
  }

  const commands = await dequeueCommandsForDevice(env, deviceId);
  return jsonResponse({
    ok: true,
    serverTimeUtc: nowIso,
    deviceAuthVerified: Boolean(sigCheck.verified),
    commands
  });
}

async function handleAdminDevices(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  const devices = [];
  const nowMs = Date.now();
  if (env.ZSA_KV) {
    const listed = await env.ZSA_KV.list({ prefix: "fleet:", limit: 500 });
    const reads = await Promise.all(
      (listed.keys || []).map(async (k) => {
        const raw = await env.ZSA_KV.get(k.name);
        if (!raw) return null;
        try {
          const d = JSON.parse(raw);
          const lastMs = Date.parse(d.lastSeenUtc || "");
          const ageSec = Number.isFinite(lastMs) ? Math.max(0, Math.floor((nowMs - lastMs) / 1000)) : 999;
          return {
            ...d,
            online: ageSec <= 720,
            secondsSinceHeartbeat: ageSec
          };
        } catch {
          return null;
        }
      })
    );
    for (const item of reads) {
      if (item) devices.push(item);
    }
  }

  devices.sort((a, b) => String(b.lastSeenUtc || "").localeCompare(String(a.lastSeenUtc || "")));
  return jsonResponse({
    ok: true,
    count: devices.length,
    devices
  });
}

async function handleAdminCommand(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const targetDeviceId = String(body.targetDeviceId || "").trim();
  const commandType = String(body.commandType || "").trim();
  if (!targetDeviceId) {
    return jsonResponse({ ok: false, error: "Wymagane pole targetDeviceId (ID lub 'ALL')." }, 400);
  }
  if (!ALLOWED_ADMIN_COMMANDS.has(commandType)) {
    return jsonResponse(
      { ok: false, error: `Nieobsługiwany commandType: ${commandType}` },
      400
    );
  }

  const id = `cmd_${Date.now()}_${randomHex(6)}`;
  const issuedAtUtc = new Date().toISOString();
  const command = {
    id,
    commandType,
    targetDeviceId,
    payload: body.payload && typeof body.payload === "object" ? body.payload : {},
    issuedAtUtc
  };

  await enqueueCommand(env, targetDeviceId, command);
  await appendAuditLog(env, {
    action: "ADMIN_COMMAND",
    actor: "admin",
    ip: getClientIp(request),
    target: targetDeviceId,
    detail: `Komenda zdalna: ${commandType}`,
    severity: "info"
  });
  return jsonResponse({
    ok: true,
    commandId: id,
    targetDeviceId,
    commandType,
    issuedAtUtc
  });
}

async function handleAdminGrant(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const targetDeviceId = String(body.targetDeviceId || "").trim();
  const grantType = String(body.grantType || "").trim();
  if (!targetDeviceId) {
    return jsonResponse({ ok: false, error: "Wymagane pole targetDeviceId (ID lub 'ALL')." }, 400);
  }
  if (!ALLOWED_GRANT_TYPES.has(grantType)) {
    return jsonResponse({ ok: false, error: `Nieobsługiwany grantType: ${grantType}` }, 400);
  }

  const amount = Number.isFinite(Number(body.amount)) ? Math.floor(Number(body.amount)) : 1;
  const durationMinutes = Number.isFinite(Number(body.durationMinutes))
    ? Math.max(0, Math.floor(Number(body.durationMinutes)))
    : 0;
  const reason = String(body.reason || "").trim();

  const nowMs = Date.now();
  const issuedAtUtc = new Date(nowMs).toISOString();
  let expMs;
  if (durationMinutes > 0) {
    expMs = nowMs + durationMinutes * 60_000;
  } else if (ZCORD_PLAN_MAP[grantType]) {
    expMs = nowMs + ZCORD_PLAN_MAP[grantType].days * 86400_000;
  } else if (["monthly", "max_monthly", "ultra_monthly", "zsend_pro_monthly"].includes(grantType)) {
    expMs = nowMs + 30 * 86400_000;
  } else if (["annual", "max", "max_annual", "ultra", "ultra_annual", "zsend_pro_annual"].includes(grantType)) {
    expMs = nowMs + 365 * 86400_000;
  } else {
    expMs = nowMs + 24 * 3600_000;
  }
  const expiresAtUtc = new Date(expMs).toISOString();
  const grantId = `grant_${nowMs}_${randomHex(6)}`;

  // Canonical string signed with ECDSA P-256 SHA-256 (IEEE P1363 raw 64-byte base64url)
  const canonical = `GRANT|${grantId}|${targetDeviceId}|${grantType}|${amount}|${durationMinutes}|${expiresAtUtc}`;
  let signature;
  try {
    signature = await signEcdsaP256Base64Url(canonical, env.ZSA_ECDSA_PRIVATE_KEY_PEM);
  } catch (err) {
    console.error("ECDSA grant sign error:", err?.message || err);
    return jsonResponse({ ok: false, error: "Błąd podpisu kryptograficznego grantu." }, 500);
  }

  const grantPayload = {
    grantId,
    targetDeviceId,
    grantType,
    amount,
    durationMinutes,
    issuedAtUtc,
    expiresAtUtc,
    reason,
    signature
  };

  const command = {
    id: grantId,
    commandType: "admin_signed_grant",
    targetDeviceId,
    payload: grantPayload,
    issuedAtUtc
  };

  await enqueueCommand(env, targetDeviceId, command);

  // If librusHash is provided, also record grant in cloud account
  const librusHash = String(body.librusHash || "").trim();
  if (librusHash) {
    const acct = await getCloudAccount(env, librusHash);
    acct.serverGrants = [...(acct.serverGrants || []), grantPayload].slice(-30);
    if (["monthly", "annual", "max", "max_monthly", "max_annual", "ultra", "ultra_monthly", "ultra_annual"].includes(grantType)) {
      acct.planId = grantType;
      acct.subscriptionExpiresAtUtc = expiresAtUtc;
    } else if (grantType === "zsend_pro_monthly" || grantType === "zsend_pro_annual") {
      acct.zsendPro = true;
      acct.zsendProPlan = grantType;
      acct.zsendProExpiresAtUtc = expiresAtUtc;
    } else if (ZCORD_PLAN_MAP[grantType]) {
      acct.zcordTier = ZCORD_PLAN_MAP[grantType].tier;
      acct.zcordPlan = grantType;
      acct.zcordExpiresAt = expiresAtUtc;
    } else if (grantType === "coins" && amount > 0) {
      acct.bonusCoins = (acct.bonusCoins || 0) + amount;
    } else if (grantType === "troll_one" && amount > 0) {
      acct.bonusTrollOneCredits = (acct.bonusTrollOneCredits || 0) + amount;
    } else if (grantType === "troll_all" && amount > 0) {
      acct.bonusTrollAllCredits = (acct.bonusTrollAllCredits || 0) + amount;
    }
    await saveCloudAccount(env, librusHash, acct);
  }

  await appendAuditLog(env, {
    action: "ADMIN_GRANT",
    actor: "admin",
    ip: getClientIp(request),
    target: targetDeviceId,
    detail: `Podpisano grant ECDSA: ${grantType} (ilość=${amount}, min=${durationMinutes})`,
    severity: "info"
  });

  return jsonResponse({
    ok: true,
    grant: grantPayload
  });
}

// ============================================================================
// 3. Silent Teacher / Veyon Dashboard (zero popup on student PC!)
// ============================================================================

async function handleTeacherAlert(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const violationType = String(body.violationType || "unknown").trim();
  const isSecurityTamper = violationType.toUpperCase() === "SECURITY_TAMPER";
  if (body.isUltra === true && !isSecurityTamper) {
    return jsonResponse({ ok: true, ignored: "ultra" }, 200);
  }

  const nowIso = new Date().toISOString();
  const alert = {
    id: `alert_${Date.now()}_${randomHex(4)}`,
    deviceId: String(body.deviceId || "").trim(),
    hostName: String(body.hostName || "").trim(),
    room: String(body.room || "").trim().slice(0, 48),
    studentName: String(body.studentName || "Nieznany uczeń").trim(),
    violationType,
    targetName: String(body.targetName || "").trim(),
    fileName: String(body.fileName || "").trim().slice(0, 180),
    sha256: String(body.sha256 || "").trim().toLowerCase().slice(0, 64),
    sourceUrl: String(body.sourceUrl || "").trim().slice(0, 512),
    reason: String(body.reason || "").trim().slice(0, 300),
    timestamp: String(body.timestamp || nowIso).trim(),
    receivedAtUtc: nowIso,
    allowed: false
  };

  if (env.ZSA_KV) {
    const raw = await env.ZSA_KV.get("teacher_alerts");
    let alerts = [];
    try {
      alerts = raw ? JSON.parse(raw) : [];
    } catch {
      alerts = [];
    }
    alerts.unshift(alert);
    await env.ZSA_KV.put("teacher_alerts", JSON.stringify(alerts.slice(0, 100)));
  }

  if (isSecurityTamper) {
    await appendAuditLog(env, {
      action: "SECURITY_TAMPER",
      actor: alert.studentName || "device",
      ip: getClientIp(request),
      target: alert.hostName || alert.deviceId || "unknown",
      detail: `${alert.reason || alert.targetName || "Wykryto naruszenie integralności sejfu ZSA"} (${alert.room || "brak sali"})`,
      severity: "critical"
    });
  }

  if (alert.deviceId) {
    await appendDeviceHistory(env, alert.deviceId, [
      {
        kind: "alert",
        type: "alert",
        title: `Alert: ${violationType}`,
        detail: alert.reason || alert.targetName || alert.fileName || violationType,
        hostName: alert.hostName,
        room: alert.room,
        studentName: alert.studentName,
        timestamp: alert.timestamp
      }
    ]);
  }

  return jsonResponse({ ok: true, stored: true, id: alert.id });
}

async function handleTeacherAlertsList(request, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let alerts = [];
  if (env.ZSA_KV) {
    const raw = await env.ZSA_KV.get("teacher_alerts");
    try {
      alerts = raw ? JSON.parse(raw) : [];
    } catch {
      alerts = [];
    }
  }

  return jsonResponse({
    ok: true,
    authMode: auth.mode,
    count: alerts.length,
    alerts
  });
}

async function handleTeacherAllow(request, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const targetDeviceId = String(body.targetDeviceId || "").trim();
  if (!targetDeviceId) {
    return jsonResponse({ ok: false, error: "Wymagane pole targetDeviceId (ID lub 'ALL')." }, 400);
  }

  const durationMinutes = Number.isFinite(Number(body.durationMinutes))
    ? Math.max(1, Math.min(240, Math.floor(Number(body.durationMinutes))))
    : 15;
  const reason = String(body.reason || "Wszystko OK — zezwolenie nauczyciela").trim();

  const id = `allow_${Date.now()}_${randomHex(4)}`;
  const issuedAtUtc = new Date().toISOString();
  const command = {
    id,
    commandType: "teacher_allow",
    targetDeviceId,
    payload: {
      durationMinutes,
      reason,
      allowedAtUtc: issuedAtUtc
    },
    issuedAtUtc
  };

  await enqueueCommand(env, targetDeviceId, command);

  // Mark matching alerts as allowed for teacher UI feedback
  if (env.ZSA_KV) {
    const raw = await env.ZSA_KV.get("teacher_alerts");
    if (raw) {
      try {
        const alerts = JSON.parse(raw);
        let updated = false;
        for (const a of alerts) {
          if (targetDeviceId === "ALL" || a.deviceId === targetDeviceId) {
            a.allowed = true;
            a.allowedAtUtc = issuedAtUtc;
            a.allowedMinutes = durationMinutes;
            updated = true;
          }
        }
        if (updated) {
          await env.ZSA_KV.put("teacher_alerts", JSON.stringify(alerts));
        }
      } catch {
        // ignore
      }
    }
  }

  return jsonResponse({
    ok: true,
    commandId: id,
    targetDeviceId,
    durationMinutes,
    issuedAtUtc
  });
}

// ============================================================================
// 3B. ISP Network Info, Download Security Whitelist (SHA-256 Anti-Tamper),
//     Student Appeals, Classrooms & PC Activity History (ZSA OS 9.3.1)
// ============================================================================

function sanitizeCleanText(raw, maxLen = 200) {
  return String(raw || "")
    .replace(/<[^>]*>/g, "")
    .replace(/[\x00-\x1f\x7f]/g, " ")
    .replace(/\s+/g, " ")
    .trim()
    .slice(0, maxLen);
}

function handleNetInfo(request) {
  return jsonResponse({
    ok: true,
    isp: String(request.cf?.asOrganization || ""),
    asn: Number(request.cf?.asn || 0),
    country: String(request.cf?.country || ""),
    city: String(request.cf?.city || "")
  });
}

function normalizeSourceOrigin(rawUrl) {
  const s = String(rawUrl || "").trim();
  if (!s) return "";
  try {
    const u = new URL(s);
    return `${u.origin}${u.pathname}`.toLowerCase().slice(0, 512);
  } catch {
    return s.split(/[?#]/)[0].trim().toLowerCase().slice(0, 512);
  }
}

async function readJsonList(env, key) {
  if (!env || !env.ZSA_KV) return [];
  const raw = await env.ZSA_KV.get(key);
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

function sanitizeRoomName(raw) {
  const cleaned = sanitizeCleanText(raw, 32).replace(/[<>`"'\\]/g, "").trim();
  if (cleaned.length < 2) return null;
  return cleaned;
}

async function getTeacherRooms(env) {
  const stored = await readJsonList(env, "teacher_rooms");
  const valid = stored
    .map((r) => sanitizeRoomName(r))
    .filter(Boolean);
  if (valid.length > 0) return valid;
  return [...DEFAULT_TEACHER_ROOMS];
}

async function handleTeacherRoomsGet(env) {
  const rooms = await getTeacherRooms(env);
  return jsonResponse({ ok: true, rooms });
}

async function handleAdminRoomsPost(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const name = sanitizeRoomName(body?.name);
  if (!name) {
    return jsonResponse({ ok: false, error: "Nazwa sali musi mieć od 2 do 32 znaków." }, 400);
  }

  const rooms = await getTeacherRooms(env);
  const exists = rooms.some((r) => r.toLowerCase() === name.toLowerCase());
  if (!exists) {
    rooms.push(name);
    if (env.ZSA_KV) {
      await env.ZSA_KV.put("teacher_rooms", JSON.stringify(rooms.slice(0, 100)));
    }
    await appendAuditLog(env, {
      action: "ROOM_ADDED",
      actor: "admin",
      ip: getClientIp(request),
      target: name,
      detail: `Dodano salę lekcyjną: ${name}`,
      severity: "info"
    });
  }
  return jsonResponse({ ok: true, added: !exists, name, rooms });
}

async function handleAdminRoomsDelete(request, url, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let nameRaw = url.searchParams.get("name") || "";
  if (!nameRaw) {
    try {
      const body = await request.json();
      nameRaw = body?.name || "";
    } catch {
      nameRaw = "";
    }
  }

  const name = sanitizeRoomName(nameRaw);
  if (!name) {
    return jsonResponse({ ok: false, error: "Wymagana prawidłowa nazwa sali." }, 400);
  }

  const rooms = await getTeacherRooms(env);
  const next = rooms.filter((r) => r.toLowerCase() !== name.toLowerCase());
  if (env.ZSA_KV) {
    await env.ZSA_KV.put("teacher_rooms", JSON.stringify(next));
  }
  await appendAuditLog(env, {
    action: "ROOM_DELETED",
    actor: "admin",
    ip: getClientIp(request),
    target: name,
    detail: `Usunięto salę lekcyjną: ${name}`,
    severity: "info"
  });
  return jsonResponse({ ok: true, deleted: name, rooms: next });
}

async function readDeviceHistory(env, deviceId) {
  if (!env || !env.ZSA_KV || !deviceId) return [];
  const [primary, legacy] = await Promise.all([
    readJsonList(env, `history:${deviceId}`),
    readJsonList(env, `fleet_history:${deviceId}`)
  ]);
  if (legacy.length === 0) return primary;
  if (primary.length === 0) return legacy;
  const merged = [...legacy, ...primary];
  const seen = new Set();
  const deduped = [];
  for (const item of merged) {
    if (!item || typeof item !== "object") continue;
    const sig = `${item.timestamp || ""}|${item.kind || item.type || ""}|${item.title || ""}|${item.detail || ""}`;
    if (seen.has(sig)) continue;
    seen.add(sig);
    deduped.push(item);
  }
  deduped.sort((a, b) => String(a.timestamp || "").localeCompare(String(b.timestamp || "")));
  return deduped.slice(-FLEET_HISTORY_MAX_ITEMS);
}

async function appendDeviceHistory(env, deviceId, newEntries) {
  if (!env || !env.ZSA_KV || !deviceId || !Array.isArray(newEntries) || newEntries.length === 0) {
    return 0;
  }
  const existing = await readDeviceHistory(env, deviceId);
  const normalized = newEntries.map((e) => {
    const k = sanitizeCleanText(e.kind || e.type || "event", 32).toLowerCase() || "event";
    return {
      ...e,
      kind: k,
      type: k
    };
  });
  const merged = [...existing, ...normalized].slice(-FLEET_HISTORY_MAX_ITEMS);
  await env.ZSA_KV.put(`history:${deviceId}`, JSON.stringify(merged), {
    expirationTtl: FLEET_HISTORY_TTL_SECONDS
  });
  return merged.length;
}

async function handleFleetHistoryPost(request, env) {
  let rawBody = env._rawBody;
  let body;
  try {
    if (typeof rawBody === "string") {
      body = JSON.parse(rawBody);
    } else {
      rawBody = await request.text();
      body = JSON.parse(rawBody);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  if (!deviceId || deviceId === "ALL") {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole deviceId." }, 400);
  }

  const sigCheck = await verifyDeviceSignature(request, rawBody, env, deviceId);
  if (!sigCheck.ok) {
    return jsonResponse({ ok: false, error: sigCheck.error }, sigCheck.status || 401);
  }

  const hostName = sanitizeCleanText(body?.hostName, 80);
  const room = sanitizeCleanText(body?.room, 48);
  const studentName = sanitizeCleanText(body?.studentName, 64);
  const nowIso = new Date().toISOString();

  const rawEntries = Array.isArray(body?.entries) ? body.entries : [];
  const sanitized = [];
  for (const item of rawEntries.slice(0, 60)) {
    if (!item || typeof item !== "object") continue;
    const kind = sanitizeCleanText(item.kind || item.type || "event", 32).toLowerCase() || "event";
    const title = sanitizeCleanText(item.title, 180);
    const detail = sanitizeCleanText(item.detail, 300);
    if (!title && !detail) continue;
    sanitized.push({
      kind,
      type: kind,
      title,
      detail,
      hostName,
      room,
      studentName,
      timestamp: sanitizeCleanText(item.timestamp || nowIso, 40) || nowIso
    });
  }

  if (env.ZSA_KV && sanitized.length > 0) {
    const total = await appendDeviceHistory(env, deviceId, sanitized);
    return jsonResponse({
      ok: true,
      deviceId,
      deviceAuthVerified: Boolean(sigCheck.verified),
      stored: sanitized.length,
      total
    });
  }

  return jsonResponse({ ok: true, deviceId, deviceAuthVerified: Boolean(sigCheck.verified), stored: 0 });
}

async function handleTeacherHistoryGet(request, url, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  const deviceId = sanitizeCleanText(url.searchParams.get("deviceId"), 80);
  if (!deviceId) {
    return jsonResponse({ ok: false, error: "Wymagany parametr deviceId." }, 400);
  }

  const entries = await readDeviceHistory(env, deviceId);
  return jsonResponse({
    ok: true,
    deviceId,
    count: entries.length,
    entries
  });
}

// ============================================================================
// 3C. Boot Events, Teacher Test Builder & Live Exam Tracking (ZSA OS 9.4.0)
// ============================================================================

function normalizeExamSubject(raw) {
  const s = sanitizeCleanText(raw || "", 40);
  const low = s.toLowerCase();
  if (low === "inf.03" || low === "inf03") return "INF.03";
  if (low === "inf.04" || low === "inf04") return "INF.04";
  if (low === "matematyka" || low === "math") return "Matematyka";
  if (low === "język angielski" || low === "jezyk angielski" || low === "angielski" || low === "english") {
    return "Język Angielski";
  }
  if (low === "losowy" || low === "random" || low === "mix") return "Losowy";
  return ALLOWED_EXAM_SUBJECTS.includes(s) ? s : "Losowy";
}

async function handleFleetBootEvent(request, env) {
  let rawBody = env._rawBody;
  let body;
  try {
    if (typeof rawBody === "string") {
      body = JSON.parse(rawBody);
    } else {
      rawBody = await request.text();
      body = JSON.parse(rawBody);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  if (!deviceId || deviceId === "ALL") {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole deviceId." }, 400);
  }

  const sigCheck = await verifyDeviceSignature(request, rawBody, env, deviceId);
  if (!sigCheck.ok) {
    return jsonResponse({ ok: false, error: sigCheck.error }, sigCheck.status || 401);
  }

  const nowIso = new Date().toISOString();
  const hostName = sanitizeCleanText(body?.hostName, 80);
  const room = sanitizeCleanText(body?.room, 48);
  const studentName = sanitizeCleanText(body?.studentName, 64);
  const version = sanitizeCleanText(body?.version || "9.4.0", 32) || "9.4.0";
  const isDemo = Boolean(body?.isDemo);
  const parsedTs = Date.parse(String(body?.timestamp || ""));
  const bootUtc = Number.isFinite(parsedTs) ? new Date(parsedTs).toISOString() : nowIso;

  let bootCount = 1;
  if (env.ZSA_KV) {
    let existing = null;
    try {
      const raw = await env.ZSA_KV.get(`fleet:${deviceId}`);
      if (raw) existing = JSON.parse(raw);
    } catch {
      existing = null;
    }
    bootCount = Number(existing?.bootCount || 0) + 1;
    const updatedFleet = {
      ...(existing && typeof existing === "object" ? existing : {}),
      deviceId,
      hostName: hostName || existing?.hostName || "",
      room: room || existing?.room || "",
      studentName: studentName || existing?.studentName || "",
      version,
      isDemo,
      status: existing?.status || "online",
      guardianEnabled: existing?.guardianEnabled !== undefined ? existing.guardianEnabled : true,
      deviceAuthVerified: Boolean(sigCheck.verified),
      lastBootUtc: bootUtc,
      bootCount,
      lastSeenUtc: nowIso
    };
    await env.ZSA_KV.put(`fleet:${deviceId}`, JSON.stringify(updatedFleet), {
      expirationTtl: FLEET_KV_TTL_SECONDS
    });
    globalThis.__fleetBootMeta.set(deviceId, { lastBootUtc: bootUtc, bootCount });
    globalThis.__fleetKvWriteAt.delete(deviceId);

    const detailParts = [
      isDemo ? "Tryb Demo" : "Tryb Standard",
      hostName || deviceId,
      room ? `Sala: ${room}` : "",
      studentName ? `Uczeń: ${studentName}` : "",
      `Start #${bootCount}`
    ].filter(Boolean);

    await appendDeviceHistory(env, deviceId, [
      {
        kind: "boot",
        type: "boot",
        title: `Uruchomienie ZSA OS ${version}`,
        detail: detailParts.join(" · "),
        hostName,
        room,
        studentName,
        timestamp: bootUtc
      }
    ]);
  }

  return jsonResponse({
    ok: true,
    deviceId,
    lastBootUtc: bootUtc,
    bootCount,
    deviceAuthVerified: Boolean(sigCheck.verified)
  });
}

async function listFleetDevices(env) {
  const devices = [];
  const nowMs = Date.now();
  if (!env || !env.ZSA_KV) return devices;
  const listed = await env.ZSA_KV.list({ prefix: "fleet:", limit: 500 });
  const reads = await Promise.all(
    (listed.keys || []).map(async (k) => {
      const raw = await env.ZSA_KV.get(k.name);
      if (!raw) return null;
      try {
        const d = JSON.parse(raw);
        const lastMs = Date.parse(d.lastSeenUtc || "");
        const ageSec = Number.isFinite(lastMs) ? Math.max(0, Math.floor((nowMs - lastMs) / 1000)) : 999;
        return {
          ...d,
          online: ageSec <= 720,
          secondsSinceHeartbeat: ageSec
        };
      } catch {
        return null;
      }
    })
  );
  for (const item of reads) {
    if (item) devices.push(item);
  }
  return devices;
}

async function handleTeacherExamsCreate(request, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const subject = normalizeExamSubject(body?.subject);
  const rawTitle = sanitizeCleanText(body?.title || "", 120);
  const title = rawTitle.length >= 2 ? rawTitle : `Test ${subject}`;
  const rawCount = Number(body?.questionCount);
  const questionCount = Number.isFinite(rawCount)
    ? Math.max(3, Math.min(30, Math.floor(rawCount)))
    : 10;
  const timerEnabled = Boolean(body?.timerEnabled);
  const rawTimerSec = Number(body?.timerSecondsPerQuestion);
  const timerSecondsPerQuestion = Number.isFinite(rawTimerSec)
    ? Math.max(10, Math.min(180, Math.floor(rawTimerSec)))
    : 30;
  const targetModeRaw = String(body?.targetMode || "selected").trim().toLowerCase();
  const targetMode = ["selected", "room", "all_active"].includes(targetModeRaw)
    ? targetModeRaw
    : "selected";
  const room = sanitizeCleanText(body?.room || "", 48);

  const allDevices = await listFleetDevices(env);
  const deviceMap = new Map(allDevices.map((d) => [d.deviceId, d]));

  let resolvedTargets = [];
  if (targetMode === "selected") {
    const rawIds = Array.isArray(body?.targetDeviceIds) ? body.targetDeviceIds : [];
    const uniqueIds = Array.from(
      new Set(
        rawIds
          .map((id) => sanitizeCleanText(id, 80))
          .filter((id) => id && id !== "ALL")
      )
    ).slice(0, 120);
    if (uniqueIds.length === 0) {
      return jsonResponse({ ok: false, error: "Wybierz co najmniej jedno stanowisko docelowe." }, 400);
    }
    resolvedTargets = uniqueIds.map((id) => {
      const dev = deviceMap.get(id);
      return {
        deviceId: id,
        hostName: dev?.hostName || id,
        studentName: dev?.studentName || "",
        room: dev?.room || room || ""
      };
    });
  } else if (targetMode === "room") {
    const roomLower = room && room.toUpperCase() !== "ALL" ? room.toLowerCase() : "";
    resolvedTargets = allDevices
      .filter((d) => d.online && (!roomLower || String(d.room || "").trim().toLowerCase() === roomLower))
      .map((d) => ({
        deviceId: d.deviceId,
        hostName: d.hostName || d.deviceId,
        studentName: d.studentName || "",
        room: d.room || room || ""
      }));
    if (resolvedTargets.length === 0) {
      return jsonResponse(
        { ok: false, error: "Brak aktywnych (ONLINE) stanowisk w wybranej sali." },
        400
      );
    }
  } else {
    resolvedTargets = allDevices
      .filter((d) => d.online)
      .map((d) => ({
        deviceId: d.deviceId,
        hostName: d.hostName || d.deviceId,
        studentName: d.studentName || "",
        room: d.room || ""
      }));
    if (resolvedTargets.length === 0) {
      return jsonResponse({ ok: false, error: "Brak aktywnych (ONLINE) stanowisk we flocie." }, 400);
    }
  }

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const examId = `exam_${nowMs}_${randomHex(5)}`;
  const participants = {};
  for (const t of resolvedTargets) {
    participants[t.deviceId] = {
      deviceId: t.deviceId,
      hostName: t.hostName,
      studentName: t.studentName,
      room: t.room,
      status: "queued",
      currentQuestion: 0,
      totalQuestions: questionCount,
      score: 0,
      percent: 0,
      passed: false,
      attempts: 0,
      updatedAtUtc: nowIso
    };
  }

  const session = {
    id: examId,
    title,
    subject,
    questionCount,
    timerEnabled,
    timerSecondsPerQuestion,
    targetMode,
    targetDeviceIds: resolvedTargets.map((t) => t.deviceId),
    room: room || "ALL",
    createdAtUtc: nowIso,
    createdBy: auth.mode,
    participants
  };

  if (env.ZSA_KV) {
    const sessions = await readJsonList(env, "exam_sessions");
    sessions.unshift(session);
    await env.ZSA_KV.put("exam_sessions", JSON.stringify(sessions.slice(0, EXAM_SESSIONS_MAX_ITEMS)));
  }

  await Promise.all(
    resolvedTargets.map((t) =>
      enqueueCommand(env, t.deviceId, {
        id: `cmd_${nowMs}_${randomHex(5)}`,
        commandType: "teacher_exam",
        targetDeviceId: t.deviceId,
        payload: {
          examId,
          title,
          subject,
          questionCount,
          timerEnabled,
          timerSecondsPerQuestion,
          createdAtUtc: nowIso
        },
        issuedAtUtc: nowIso
      })
    )
  );

  await appendAuditLog(env, {
    action: "TEACHER_EXAM_CREATED",
    actor: auth.mode,
    ip: getClientIp(request),
    target: `${targetMode}:${resolvedTargets.length}`,
    detail: `Test "${title}" (${subject}, ${questionCount} pyt., timer=${timerEnabled ? timerSecondsPerQuestion + "s" : "brak"}) -> ${resolvedTargets.length} PC`,
    severity: "info"
  });

  return jsonResponse({
    ok: true,
    session,
    targetedCount: resolvedTargets.length
  });
}

async function handleTeacherExamsGet(request, url, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  const roomRaw = String(url.searchParams.get("room") || "").trim();
  const roomFilter = roomRaw && roomRaw.toUpperCase() !== "ALL" ? roomRaw.toLowerCase() : "";

  const [allSessions, allResults] = await Promise.all([
    readJsonList(env, "exam_sessions"),
    readJsonList(env, "exam_results")
  ]);

  let sessions = allSessions;
  let results = allResults;
  if (roomFilter) {
    sessions = allSessions.filter((s) => {
      if (!s) return false;
      const sr = String(s.room || "").trim().toLowerCase();
      if (!sr || sr === "all" || sr === roomFilter) return true;
      const parts = s.participants && typeof s.participants === "object" ? Object.values(s.participants) : [];
      return parts.some((p) => String(p?.room || "").trim().toLowerCase() === roomFilter);
    });
    results = allResults.filter((r) => {
      if (!r) return false;
      const rr = String(r.room || "").trim().toLowerCase();
      return !rr || rr === roomFilter;
    });
  }

  return jsonResponse({
    ok: true,
    room: roomRaw || "ALL",
    sessions,
    results
  });
}

async function handleExamsProgress(request, env) {
  let rawBody = env._rawBody;
  let body;
  try {
    if (typeof rawBody === "string") {
      body = JSON.parse(rawBody);
    } else {
      rawBody = await request.text();
      body = JSON.parse(rawBody);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  const examId = sanitizeCleanText(body?.examId, 80);
  if (!deviceId || !examId) {
    return jsonResponse({ ok: false, error: "Wymagane pola: examId oraz deviceId." }, 400);
  }

  const sigCheck = await verifyDeviceSignature(request, rawBody, env, deviceId);
  if (!sigCheck.ok) {
    return jsonResponse({ ok: false, error: sigCheck.error }, sigCheck.status || 401);
  }

  const rawStatus = String(body?.status || "in_progress").trim().toLowerCase();
  const status = ["started", "in_progress", "completed"].includes(rawStatus) ? rawStatus : "in_progress";
  const totalQuestions = Math.max(1, Math.min(100, Math.floor(Number(body?.totalQuestions || 10))));
  const currentQuestion = Math.max(0, Math.min(totalQuestions, Math.floor(Number(body?.currentQuestion || 0))));
  const currentScore = Math.max(0, Math.min(totalQuestions, Math.floor(Number(body?.currentScore ?? body?.score ?? 0))));
  const hostName = sanitizeCleanText(body?.hostName, 80);
  const room = sanitizeCleanText(body?.room, 48);
  const studentName = sanitizeCleanText(body?.studentName, 64);
  const nowIso = new Date().toISOString();

  let updated = false;
  if (env.ZSA_KV) {
    const sessions = await readJsonList(env, "exam_sessions");
    const session = sessions.find((s) => s && s.id === examId);
    if (session) {
      if (!session.participants || typeof session.participants !== "object") {
        session.participants = {};
      }
      const prev = session.participants[deviceId] || {};
      const pct = totalQuestions > 0 ? Math.round((currentScore / totalQuestions) * 100) : 0;
      session.participants[deviceId] = {
        ...prev,
        deviceId,
        hostName: hostName || prev.hostName || deviceId,
        studentName: studentName || prev.studentName || "",
        room: room || prev.room || "",
        status,
        currentQuestion,
        totalQuestions,
        score: currentScore,
        percent: pct,
        passed: status === "completed" ? Boolean(body?.passed ?? pct >= 50) : Boolean(prev.passed),
        attempts: Number(prev.attempts || 0),
        updatedAtUtc: nowIso
      };
      await env.ZSA_KV.put("exam_sessions", JSON.stringify(sessions.slice(0, EXAM_SESSIONS_MAX_ITEMS)));
      updated = true;
    }
  }

  return jsonResponse({
    ok: true,
    examId,
    deviceId,
    status,
    updated,
    deviceAuthVerified: Boolean(sigCheck.verified)
  });
}

async function handleExamsResult(request, env) {
  let rawBody = env._rawBody;
  let body;
  try {
    if (typeof rawBody === "string") {
      body = JSON.parse(rawBody);
    } else {
      rawBody = await request.text();
      body = JSON.parse(rawBody);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  if (!deviceId) {
    return jsonResponse({ ok: false, error: "Wymagane pole deviceId." }, 400);
  }

  const sigCheck = await verifyDeviceSignature(request, rawBody, env, deviceId);
  if (!sigCheck.ok) {
    return jsonResponse({ ok: false, error: sigCheck.error }, sigCheck.status || 401);
  }

  const nowIso = new Date().toISOString();
  const examId = sanitizeCleanText(body?.examId || "", 80);
  const rawKind = String(body?.kind || (examId ? "teacher_exam" : "boot_exam")).trim().toLowerCase();
  const kind = ["boot_exam", "teacher_exam", "admin_test"].includes(rawKind) ? rawKind : "boot_exam";
  const hostName = sanitizeCleanText(body?.hostName, 80) || deviceId;
  const room = sanitizeCleanText(body?.room, 48);
  const studentName = sanitizeCleanText(body?.studentName, 64) || "Nieznany uczeń";
  const subject = normalizeExamSubject(body?.subject);
  const title = sanitizeCleanText(body?.title || "", 120);
  const total = Math.max(1, Math.min(100, Math.floor(Number(body?.total ?? body?.totalQuestions ?? 1))));
  const score = Math.max(0, Math.min(total, Math.floor(Number(body?.score || 0))));
  const rawPercent = Number(body?.percent);
  const percent = Number.isFinite(rawPercent)
    ? Math.max(0, Math.min(100, Math.round(rawPercent)))
    : Math.round((score / total) * 100);
  const passed = body?.passed !== undefined ? Boolean(body.passed) : percent >= 50;
  const durationSec = Math.max(0, Math.min(86400, Math.floor(Number(body?.durationSec || 0))));
  const attemptNumber = Math.max(1, Math.min(99, Math.floor(Number(body?.attemptNumber || 1))));
  const parsedTs = Date.parse(String(body?.timestamp || ""));
  const timestamp = Number.isFinite(parsedTs) ? new Date(parsedTs).toISOString() : nowIso;

  const resultRecord = {
    id: `exres_${Date.now()}_${randomHex(5)}`,
    examId: examId || null,
    kind,
    title: title || (kind === "teacher_exam" ? `Test ${subject}` : kind === "admin_test" ? `Test Admin (${subject})` : `Test startowy (${subject})`),
    deviceId,
    hostName,
    room,
    studentName,
    subject,
    score,
    total,
    percent,
    passed,
    durationSec,
    attemptNumber,
    timestamp,
    receivedAtUtc: nowIso,
    deviceAuthVerified: Boolean(sigCheck.verified)
  };

  if (env.ZSA_KV) {
    if (examId) {
      const sessions = await readJsonList(env, "exam_sessions");
      const session = sessions.find((s) => s && s.id === examId);
      if (session) {
        if (!session.participants || typeof session.participants !== "object") {
          session.participants = {};
        }
        const prev = session.participants[deviceId] || {};
        const nextAttempts = Math.max(Number(prev.attempts || 0) + 1, attemptNumber);
        session.participants[deviceId] = {
          ...prev,
          deviceId,
          hostName,
          studentName,
          room: room || prev.room || "",
          status: "completed",
          currentQuestion: total,
          totalQuestions: total,
          score,
          percent,
          passed,
          durationSec,
          attempts: nextAttempts,
          completedAtUtc: timestamp,
          updatedAtUtc: nowIso
        };
        resultRecord.title = resultRecord.title || session.title;
        await env.ZSA_KV.put("exam_sessions", JSON.stringify(sessions.slice(0, EXAM_SESSIONS_MAX_ITEMS)));
      }
    }

    const results = await readJsonList(env, "exam_results");
    results.unshift(resultRecord);
    await env.ZSA_KV.put("exam_results", JSON.stringify(results.slice(0, EXAM_RESULTS_MAX_ITEMS)));

    const kindLabel =
      kind === "teacher_exam"
        ? "Test nauczyciela"
        : kind === "admin_test"
          ? "Test administratora"
          : "Test startowy";
    await appendDeviceHistory(env, deviceId, [
      {
        kind: "exam",
        type: "exam",
        title: `${kindLabel}: ${subject} (${score}/${total})`,
        detail: `${percent}% · ${passed ? "ZDANY" : "NIEZDANY"} · Próba #${attemptNumber} · Czas: ${durationSec}s`,
        hostName,
        room,
        studentName,
        timestamp
      }
    ]);
  }

  return jsonResponse({
    ok: true,
    id: resultRecord.id,
    result: resultRecord
  });
}

async function handleTeacherDevicesGet(request, url, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  const roomFilterRaw = String(url.searchParams.get("room") || "").trim();
  const roomFilter = roomFilterRaw && roomFilterRaw.toUpperCase() !== "ALL" ? roomFilterRaw.toLowerCase() : "";

  const devices = [];
  const nowMs = Date.now();
  if (env.ZSA_KV) {
    const listed = await env.ZSA_KV.list({ prefix: "fleet:", limit: 500 });
    const reads = await Promise.all(
      (listed.keys || []).map(async (k) => {
        const raw = await env.ZSA_KV.get(k.name);
        if (!raw) return null;
        try {
          const d = JSON.parse(raw);
          const lastMs = Date.parse(d.lastSeenUtc || "");
          const ageSec = Number.isFinite(lastMs) ? Math.max(0, Math.floor((nowMs - lastMs) / 1000)) : 999;
          return {
            ...d,
            online: ageSec <= 720,
            secondsSinceHeartbeat: ageSec
          };
        } catch {
          return null;
        }
      })
    );
    for (const item of reads) {
      if (!item) continue;
      if (roomFilter && String(item.room || "").trim().toLowerCase() !== roomFilter) {
        continue;
      }
      devices.push(item);
    }
  }

  devices.sort((a, b) => String(b.lastSeenUtc || "").localeCompare(String(a.lastSeenUtc || "")));
  return jsonResponse({
    ok: true,
    room: roomFilterRaw || "ALL",
    count: devices.length,
    devices
  });
}

async function handleTeacherDownloadDecision(request, env) {
  const auth = await verifyTeacherOrAdminAuth(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  const fileName = sanitizeCleanText(body?.fileName, 180);
  const sha256 = String(body?.sha256 || "").trim().toLowerCase().slice(0, 64);
  const decision = String(body?.decision || "").trim().toLowerCase();

  if (!deviceId) {
    return jsonResponse({ ok: false, error: "Wymagane pole deviceId." }, 400);
  }
  if (decision !== "allow" && decision !== "deny") {
    return jsonResponse({ ok: false, error: "Pole decision musi mieć wartość 'allow' lub 'deny'." }, 400);
  }

  const id = `dldec_${Date.now()}_${randomHex(4)}`;
  const issuedAtUtc = new Date().toISOString();
  const command = {
    id,
    commandType: "download_decision",
    targetDeviceId: deviceId,
    payload: {
      decision,
      fileName,
      sha256,
      decidedBy: auth.mode,
      decidedAtUtc: issuedAtUtc
    },
    issuedAtUtc
  };

  await enqueueCommand(env, deviceId, command);

  if (env.ZSA_KV) {
    const alerts = await readJsonList(env, "teacher_alerts");
    let updated = false;
    for (const a of alerts) {
      if (a.deviceId !== deviceId) continue;
      const matchHash = sha256 && a.sha256 && String(a.sha256).toLowerCase() === sha256;
      const matchName = fileName && (a.fileName === fileName || a.targetName === fileName);
      if (matchHash || matchName || a.violationType === "BLOCKED_DOWNLOAD") {
        a.allowed = decision === "allow";
        a.downloadDecision = decision;
        a.decidedAtUtc = issuedAtUtc;
        updated = true;
      }
    }
    if (updated) {
      await env.ZSA_KV.put("teacher_alerts", JSON.stringify(alerts));
    }
  }

  return jsonResponse({
    ok: true,
    commandId: id,
    deviceId,
    fileName,
    sha256,
    decision,
    issuedAtUtc
  });
}

async function handleSecurityFileCheck(url, env) {
  const sha256 = String(url.searchParams.get("sha256") || "").trim().toLowerCase();
  const rawSourceUrl = String(url.searchParams.get("sourceUrl") || "").trim();
  if (!rawSourceUrl || !sha256) {
    return jsonResponse({ ok: true, verdict: "unknown" });
  }

  const sourceOrigin = normalizeSourceOrigin(rawSourceUrl);
  if (!sourceOrigin) {
    return jsonResponse({ ok: true, verdict: "unknown" });
  }

  const sourceKey = await sha256Hex(sourceOrigin);
  if (!env.ZSA_KV) {
    return jsonResponse({ ok: true, verdict: "unknown" });
  }

  const raw = await env.ZSA_KV.get(`file_whitelist:${sourceKey}`);
  if (!raw) {
    return jsonResponse({ ok: true, verdict: "unknown" });
  }

  let rec;
  try {
    rec = JSON.parse(raw);
  } catch {
    return jsonResponse({ ok: true, verdict: "unknown" });
  }

  const savedHash = String(rec.sha256 || "").trim().toLowerCase();
  if (rec.approved !== false && savedHash && savedHash === sha256) {
    return jsonResponse({
      ok: true,
      verdict: "approved",
      fileName: rec.fileName || "",
      approvedAtUtc: rec.approvedAtUtc || "",
      note: rec.note || ""
    });
  }

  // ANTI-TAMPER: source was previously approved, but SHA-256 differs (or already flagged)!
  const nowIso = new Date().toISOString();
  rec.tamperDetectedAtUtc = nowIso;
  rec.lastChangedSha256 = sha256;
  rec.approved = false;
  await env.ZSA_KV.put(`file_whitelist:${sourceKey}`, JSON.stringify(rec));

  // Sync tamper status into file_whitelist:index for Admin UI visibility
  const index = await readJsonList(env, "file_whitelist:index");
  let idxChanged = false;
  for (const item of index) {
    if (item && item.sourceKey === sourceKey) {
      item.tamperDetectedAtUtc = nowIso;
      item.lastChangedSha256 = sha256;
      item.approved = false;
      idxChanged = true;
    }
  }
  if (idxChanged) {
    await env.ZSA_KV.put("file_whitelist:index", JSON.stringify(index));
  }

  await appendAuditLog(env, {
    action: "WHITELIST_HASH_TAMPER",
    actor: "security",
    ip: "",
    target: rec.fileName || sourceOrigin,
    detail: `Zmiana SHA-256 pliku na białej liście: ${String(rec.sha256 || "").slice(0, 16)} -> ${sha256.slice(0, 16)}`,
    severity: "critical"
  });

  return jsonResponse({
    ok: true,
    verdict: "hash_changed",
    previousSha256: rec.sha256 || "",
    reason: "Plik z tego źródła został zmodyfikowany (inny SHA-256) — wymagana ponowna apelacja bezpieczeństwa!"
  });
}

async function handleSecurityAppealOrBlocked(request, env, forceAppeal = false) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const nowIso = new Date().toISOString();
  const fileName = sanitizeCleanText(body?.fileName, 180) || "nieznany_plik";
  const sha256 = String(body?.sha256 || "").trim().toLowerCase().replace(/[^a-f0-9]/g, "").slice(0, 64);
  const sourceUrl = String(body?.sourceUrl || "").trim().slice(0, 600);
  const sourceOrigin = normalizeSourceOrigin(sourceUrl || fileName);
  const sourceKey = sourceOrigin ? await sha256Hex(sourceOrigin) : "";
  const reason = sanitizeCleanText(body?.reason, 300) || "Zablokowano przez ochronę pobierania";
  const engine = sanitizeCleanText(body?.engine, 64) || "zsa-guard";
  const deviceId = sanitizeCleanText(body?.deviceId, 80);
  const hostName = sanitizeCleanText(body?.hostName, 80);
  const room = sanitizeCleanText(body?.room, 48);
  const librusHash = normalizeLibrusHash(body?.librusHash) || sanitizeCleanText(body?.librusHash, 64);
  const studentName = sanitizeCleanText(body?.studentName, 64) || "Nieznany uczeń";
  const appealMessage = sanitizeCleanText(body?.appealMessage, 500);
  const isAppeal = forceAppeal ? true : Boolean(body?.isAppeal);

  const record = {
    id: `app_${Date.now()}_${randomHex(4)}`,
    fileName,
    sha256,
    sourceUrl,
    sourceOrigin,
    sourceKey,
    reason,
    engine,
    deviceId,
    hostName,
    room,
    librusHash,
    studentName,
    appealMessage,
    isAppeal,
    status: "pending",
    createdAtUtc: nowIso
  };

  if (env.ZSA_KV) {
    const appeals = await readJsonList(env, "security_appeals");
    appeals.unshift(record);
    await env.ZSA_KV.put("security_appeals", JSON.stringify(appeals.slice(0, SECURITY_APPEALS_MAX_ITEMS)));

    const isBlockedDownload = forceAppeal
      ? body?.isBlockedDownload === true
      : body?.isBlockedDownload !== false;
    if (isBlockedDownload) {
      const alerts = await readJsonList(env, "teacher_alerts");
      alerts.unshift({
        id: `alert_${Date.now()}_${randomHex(4)}`,
        deviceId,
        hostName,
        room,
        studentName,
        violationType: "BLOCKED_DOWNLOAD",
        targetName: fileName,
        fileName,
        sha256,
        sourceUrl,
        reason,
        appealId: record.id,
        timestamp: nowIso,
        receivedAtUtc: nowIso,
        allowed: false
      });
      await env.ZSA_KV.put("teacher_alerts", JSON.stringify(alerts.slice(0, 100)));
    }
  }

  return jsonResponse({
    ok: true,
    id: record.id,
    sourceKey,
    status: "pending"
  });
}

async function handleAdminAppealsGet(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  const [appeals, whitelist] = await Promise.all([
    readJsonList(env, "security_appeals"),
    readJsonList(env, "file_whitelist:index")
  ]);

  return jsonResponse({
    ok: true,
    appeals,
    whitelist
  });
}

async function handleAdminAppealsDecide(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const appealId = sanitizeCleanText(body?.appealId, 80);
  const decision = String(body?.decision || "").trim().toLowerCase();
  const note = sanitizeCleanText(body?.note, 300);

  if (!appealId) {
    return jsonResponse({ ok: false, error: "Wymagane pole appealId." }, 400);
  }
  if (decision !== "approve" && decision !== "reject") {
    return jsonResponse({ ok: false, error: "Pole decision musi mieć wartość 'approve' lub 'reject'." }, 400);
  }

  const appeals = await readJsonList(env, "security_appeals");
  const appeal = appeals.find((a) => a && a.id === appealId);
  if (!appeal) {
    return jsonResponse({ ok: false, error: "Nie znaleziono apelacji o podanym ID." }, 404);
  }

  const nowIso = new Date().toISOString();
  appeal.status = decision === "approve" ? "approved" : "rejected";
  appeal.decidedAtUtc = nowIso;
  appeal.note = note;

  if (decision === "approve" && env.ZSA_KV) {
    const sourceOrigin = appeal.sourceOrigin || normalizeSourceOrigin(appeal.sourceUrl || appeal.fileName);
    const sourceKey = appeal.sourceKey || (sourceOrigin ? await sha256Hex(sourceOrigin) : await sha256Hex(appeal.fileName || appealId));
    appeal.sourceOrigin = sourceOrigin;
    appeal.sourceKey = sourceKey;

    const wlRec = {
      sourceKey,
      sourceOrigin,
      sha256: String(appeal.sha256 || "").toLowerCase(),
      fileName: appeal.fileName || "",
      approvedAtUtc: nowIso,
      note,
      approved: true
    };
    await env.ZSA_KV.put(`file_whitelist:${sourceKey}`, JSON.stringify(wlRec));

    const index = await readJsonList(env, "file_whitelist:index");
    const filtered = index.filter((item) => item && item.sourceKey !== sourceKey);
    filtered.unshift(wlRec);
    await env.ZSA_KV.put("file_whitelist:index", JSON.stringify(filtered.slice(0, 500)));
  }

  if (env.ZSA_KV) {
    await env.ZSA_KV.put("security_appeals", JSON.stringify(appeals));
  }

  if (appeal.deviceId) {
    const cmdId = `dldec_${Date.now()}_${randomHex(4)}`;
    await enqueueCommand(env, appeal.deviceId, {
      id: cmdId,
      commandType: "download_decision",
      targetDeviceId: appeal.deviceId,
      payload: {
        decision: decision === "approve" ? "allow" : "deny",
        fileName: appeal.fileName || "",
        sha256: appeal.sha256 || "",
        sourceUrl: appeal.sourceUrl || "",
        sourceOrigin: appeal.sourceOrigin || "",
        note,
        appealId: appeal.id,
        decidedAtUtc: nowIso
      },
      issuedAtUtc: nowIso
    });
  }

  await appendAuditLog(env, {
    action: decision === "approve" ? "APPEAL_APPROVED" : "APPEAL_REJECTED",
    actor: "admin",
    ip: getClientIp(request),
    target: appeal.fileName || appealId,
    detail: `Apelacja ${appealId} (${appeal.hostName || appeal.deviceId || "—"}): ${decision}${note ? " · " + note : ""}`,
    severity: "info"
  });

  return jsonResponse({
    ok: true,
    appeal,
    decision
  });
}

async function handleAdminWhitelistDelete(request, url, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  let sourceKey = String(url.searchParams.get("sourceKey") || "").trim();
  if (!sourceKey) {
    try {
      const body = await request.json();
      sourceKey = String(body?.sourceKey || "").trim();
    } catch {
      sourceKey = "";
    }
  }
  if (!sourceKey) {
    return jsonResponse({ ok: false, error: "Wymagane pole sourceKey." }, 400);
  }

  if (env.ZSA_KV) {
    await env.ZSA_KV.delete(`file_whitelist:${sourceKey}`);
    const index = await readJsonList(env, "file_whitelist:index");
    const next = index.filter((item) => item && item.sourceKey !== sourceKey);
    await env.ZSA_KV.put("file_whitelist:index", JSON.stringify(next));
  }

  await appendAuditLog(env, {
    action: "WHITELIST_REVOKED",
    actor: "admin",
    ip: getClientIp(request),
    target: sourceKey.slice(0, 24),
    detail: `Unieważniono wpis z białej listy SHA-256 (${sourceKey})`,
    severity: "warn"
  });

  return jsonResponse({ ok: true, deleted: sourceKey });
}

async function handleAdminZcordReportsGet(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const reports = await readJsonList(env, "zcord_reports");
  return jsonResponse({
    ok: true,
    count: reports.length,
    reports
  });
}

function renderTeacherDashboardHtml() {
  return `<!DOCTYPE html>
<html lang="pl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>Panel nauczyciela — ZSA OS 9.4.0</title>
  <style>
    :root {
      color-scheme: light;
      --paper: #F5F2E8;
      --sheet: #FCFAF3;
      --ink: #222421;
      --muted: #595C55;
      --rule: #C8C8BC;
      --cobalt: #2648C7;
      --tint: #E6EAF7;
      --ok: #166045;
      --ok-bg: #E5F1EC;
      --warn: #855008;
      --warn-bg: #F6EFE2;
      --danger: #9F3541;
      --danger-bg: #F8E8EA;
    }
    * { box-sizing: border-box; border-radius: 0 !important; }
    body {
      margin: 0;
      background: var(--paper);
      color: var(--ink);
      font-family: "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif;
      font-size: 14px;
      line-height: 1.45;
      min-height: 100vh;
    }
    .wrap { max-width: 1220px; margin: 0 auto; padding: 24px 18px 56px; }
    header {
      display: flex; flex-wrap: wrap; gap: 14px; align-items: center; justify-content: space-between;
      padding-bottom: 16px; margin-bottom: 18px; border-bottom: 1px solid var(--rule);
    }
    .brand { display: flex; align-items: center; gap: 12px; }
    .indeks-symbol { width: 34px; height: 24px; flex: none; display: inline-block; }
    .indeks-symbol svg { display: block; width: 100%; height: 100%; }
    h1 {
      margin: 0; font-family: Georgia, "Times New Roman", serif; font-weight: 400;
      font-size: clamp(24px, 3.6vw, 34px); letter-spacing: -0.03em; line-height: 1.1; color: var(--ink);
    }
    h2 { margin: 0 0 10px; font-size: 1rem; font-weight: 600; color: var(--ink); }
    h3 { margin: 16px 0 8px; font-size: 0.92rem; font-weight: 600; color: var(--ink); }
    .sub { color: var(--muted); font-size: 0.84rem; }
    .card {
      background: var(--sheet); border: 1px solid var(--rule); padding: 18px; margin-bottom: 16px;
    }
    .kpi-grid {
      display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin-bottom: 16px;
    }
    .kpi-card {
      background: var(--sheet); border: 1px solid var(--rule); padding: 14px 16px;
    }
    .kpi-label {
      font-size: 0.74rem; text-transform: uppercase; letter-spacing: 0.06em; color: var(--muted); font-weight: 600;
    }
    .kpi-val {
      font-family: Georgia, "Times New Roman", serif; font-size: 1.75rem; line-height: 1.15;
      color: var(--ink); margin-top: 4px; font-variant-numeric: tabular-nums;
    }
    .kpi-sub { font-size: 0.78rem; color: var(--muted); margin-top: 2px; }
    .row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .between { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; justify-content: space-between; }
    label.field-label { display: block; font-size: 0.78rem; color: var(--muted); margin-bottom: 4px; font-weight: 600; }
    .field { display: flex; flex-direction: column; min-width: 170px; }
    input, select, button {
      font: inherit; padding: 8px 12px; border: 1px solid var(--rule);
      background: var(--sheet); color: var(--ink);
    }
    input, select { border-color: #878A80; }
    input[type="checkbox"], input[type="radio"] { padding: 0; width: 16px; height: 16px; accent-color: var(--cobalt); }
    button {
      cursor: pointer; font-weight: 600; background: var(--cobalt); color: #fff; border-color: var(--cobalt);
    }
    button:hover { opacity: 0.92; }
    button:disabled { opacity: 0.5; cursor: default; }
    .btn-ghost { background: var(--sheet); color: var(--ink); border: 1px solid var(--rule); }
    .btn-ok { background: var(--ok); color: #fff; border-color: var(--ok); }
    .btn-warn { background: var(--warn); color: #fff; border-color: var(--warn); }
    .btn-danger { background: var(--danger); color: #fff; border-color: var(--danger); }
    .btn-sm { padding: 6px 10px; font-size: 0.82rem; }
    .tabs {
      display: flex; flex-wrap: wrap; gap: 0; border-bottom: 1px solid var(--rule); margin-bottom: 16px;
    }
    .tab-btn {
      background: transparent; color: var(--muted); border: 0; border-bottom: 3px solid transparent;
      padding: 10px 16px; font-weight: 600;
    }
    .tab-btn.active { color: var(--cobalt); border-bottom-color: var(--cobalt); background: var(--tint); }
    .pills { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 12px; }
    .pill-btn {
      background: var(--paper); color: var(--muted); border: 1px solid var(--rule);
      padding: 5px 10px; font-size: 0.8rem; font-weight: 600;
    }
    .pill-btn.active { background: var(--cobalt); color: #fff; border-color: var(--cobalt); }
    .badge {
      display: inline-block; font-size: 0.74rem; font-weight: 600; padding: 2px 8px;
      border: 1px solid var(--rule); background: var(--tint); color: var(--cobalt);
    }
    .badge-ok { background: var(--ok-bg); color: var(--ok); border-color: #B4D4C7; }
    .badge-warn { background: var(--warn-bg); color: var(--warn); border-color: #DFC9A4; }
    .badge-danger { background: var(--danger-bg); color: var(--danger); border-color: #DFB6BC; }
    .badge-muted { background: var(--paper); color: var(--muted); border-color: var(--rule); }
    .alert-item {
      display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px;
      padding: 14px; background: var(--paper); border: 1px solid var(--rule); margin-bottom: 10px;
    }
    .alert-item.tamper { background: var(--danger-bg); border-color: var(--danger); }
    .alert-item.resolved { opacity: 0.65; }
    .alert-title { font-weight: 600; font-size: 0.95rem; margin-bottom: 3px; }
    .alert-meta { color: var(--muted); font-size: 0.82rem; word-break: break-word; }
    .pc-grid {
      display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 12px;
    }
    .pc-card {
      background: var(--paper); border: 1px solid var(--rule); padding: 14px;
      display: flex; flex-direction: column; justify-content: space-between; gap: 10px;
    }
    .pc-check-grid {
      display: grid; grid-template-columns: repeat(auto-fill, minmax(230px, 1fr)); gap: 8px;
      max-height: 220px; overflow-y: auto; padding: 10px; background: var(--paper); border: 1px solid var(--rule);
    }
    .pc-check-item {
      display: flex; align-items: center; gap: 8px; padding: 6px 8px;
      background: var(--sheet); border: 1px solid var(--rule); cursor: pointer; font-size: 0.83rem;
    }
    .session-card {
      background: var(--paper); border: 1px solid var(--rule); padding: 14px; margin-bottom: 12px;
    }
    .progress-bar {
      width: 110px; height: 8px; background: #E2DFD3; border: 1px solid var(--rule); display: inline-block; vertical-align: middle;
    }
    .progress-fill { height: 100%; background: var(--cobalt); }
    .progress-fill.ok { background: var(--ok); }
    .progress-fill.fail { background: var(--danger); }
    .privacy-note {
      padding: 10px 12px; background: var(--tint); border: 1px solid #C4CCE9; color: var(--ink);
      font-size: 0.83rem; margin-bottom: 14px;
    }
    .mono { font-family: Consolas, "Courier New", monospace; font-size: 0.79rem; font-variant-numeric: tabular-nums; }
    .table-wrap { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; font-size: 0.84rem; }
    th, td { text-align: left; padding: 8px 10px; border-bottom: 1px solid var(--rule); vertical-align: top; }
    th { color: var(--muted); font-weight: 600; background: var(--paper); white-space: nowrap; }
    .err { color: var(--danger); margin-top: 6px; font-size: 0.86rem; font-weight: 600; }
    .ok-msg { color: var(--ok); margin-top: 6px; font-size: 0.86rem; font-weight: 600; }
    .empty { text-align: center; color: var(--muted); padding: 28px 12px; border: 1px dashed var(--rule); }
    .hidden { display: none !important; }
    @media (max-width: 820px) {
      .kpi-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    }
    @media (max-width: 640px) {
      .wrap { padding: 16px 12px 40px; }
      .field { min-width: 100%; }
    }
  </style>
</head>
<body>
  <div class="wrap">
    <header>
      <div class="brand">
        <span class="indeks-symbol">${bookmark}</span>
        <div>
          <h1>Panel nauczyciela</h1>
          <div class="sub">ZSA OS 9.4.0 · Nadzór sali, testy na żywo i pełna aktywność stanowisk</div>
        </div>
      </div>
      <div class="row">
        <span id="sessionBadge" class="badge hidden">Sesja Bearer</span>
        <div id="headerRoomBox" class="row hidden">
          <label for="headerRoomSelect" class="sub" style="font-weight:600;">Sala:</label>
          <select id="headerRoomSelect"></select>
        </div>
        <button class="btn-ghost hidden" id="logoutBtn" type="button">Wyloguj</button>
      </div>
    </header>

    <section id="loginCard" class="card">
      <h2>Logowanie do pracowni</h2>
      <p class="sub" style="margin-top:0;">Wybierz salę i wpisz 6-cyfrowy PIN nauczyciela (tworzy szyfrowaną sesję Bearer na 2h wyłącznie w pamięci RAM) lub jednorazowy kod Admin TOTP.</p>
      <div class="row" style="align-items:flex-end;">
        <div class="field">
          <label class="field-label" for="loginRoomSelect">Wybierz salę / gabinet</label>
          <select id="loginRoomSelect">
            <option value="ALL">Wszystkie sale</option>
          </select>
        </div>
        <div class="field">
          <label class="field-label" for="authMode">Metoda logowania</label>
          <select id="authMode">
            <option value="pin">PIN nauczyciela (sesja Bearer 2h)</option>
            <option value="totp">Admin TOTP (Authenticator 15m)</option>
          </select>
        </div>
        <div class="field">
          <label class="field-label" for="secretInput">Kod dostępu</label>
          <input id="secretInput" type="password" inputmode="numeric" maxlength="12" placeholder="000000" autocomplete="one-time-code" />
        </div>
        <button id="loginBtn" type="button">Zaloguj</button>
      </div>
      <div id="loginErr" class="err"></div>
    </section>

    <section id="dashCard" class="hidden">
      <div class="kpi-grid">
        <div class="kpi-card">
          <div class="kpi-label">Stanowiska Online</div>
          <div class="kpi-val" id="kpiOnline">0</div>
          <div class="kpi-sub" id="kpiOnlineSub">z 0 zarejestrowanych</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Aktywne Testy</div>
          <div class="kpi-val" id="kpiTests">0</div>
          <div class="kpi-sub" id="kpiTestsSub">0 wyników w archiwum</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Alerty i Prośby</div>
          <div class="kpi-val" id="kpiAlerts">0</div>
          <div class="kpi-sub" id="kpiAlertsSub">otwartych spraw</div>
        </div>
        <div class="kpi-card">
          <div class="kpi-label">Średni Wynik Testów</div>
          <div class="kpi-val" id="kpiAvgScore">—</div>
          <div class="kpi-sub" id="kpiAvgScoreSub">wszystkie próby</div>
        </div>
      </div>

      <div class="tabs" role="tablist">
        <button class="tab-btn active" data-tab="alerts" type="button">Alerty i Prośby Live</button>
        <button class="tab-btn" data-tab="exams" type="button">Testy i Wyniki Live</button>
        <button class="tab-btn" data-tab="devices" type="button">Stanowiska w Sali</button>
        <button class="tab-btn" data-tab="history" type="button">Pełna Aktywność (24h)</button>
      </div>

      <div id="dashErr" class="err" style="margin-bottom:10px;"></div>
      <div id="dashOk" class="ok-msg" style="margin-bottom:10px;"></div>

      <!-- TAB 1: ALERTY I PROŚBY LIVE -->
      <div id="tab-alerts" class="card">
        <div class="between" style="margin-bottom:14px;">
          <div class="row">
            <span class="badge badge-ok">LIVE · co 5s</span>
            <span class="badge" id="alertsCountBadge">0 alertów</span>
          </div>
          <div class="row">
            <button class="btn-warn btn-sm" id="allowAllBtn" type="button">Zezwól całej klasie (15 min)</button>
            <button class="btn-ghost btn-sm" id="refreshAlertsBtn" type="button">Odśwież</button>
          </div>
        </div>
        <div id="alertsList"></div>
      </div>

      <!-- TAB 2: TESTY I WYNIKI LIVE -->
      <div id="tab-exams" class="hidden">
        <div class="card">
          <h2>Konstruktor Testu (Wysyłka Live na PC)</h2>
          <p class="sub" style="margin-top:0;">Skonfiguruj test przedmiotowy z opcjonalnym limitem czasu na pytanie i uruchom go natychmiast na wybranych stanowiskach lub całej klasie.</p>
          <div class="row" style="align-items:flex-end;margin-bottom:12px;">
            <div class="field" style="flex:2;min-width:220px;">
              <label class="field-label" for="examTitleInput">Tytuł testu</label>
              <input id="examTitleInput" type="text" maxlength="120" placeholder="np. Kartkówka INF.03 — SQL i bazy danych" />
            </div>
            <div class="field">
              <label class="field-label" for="examSubjectSelect">Typ / Przedmiot</label>
              <select id="examSubjectSelect">
                <option value="INF.03">INF.03</option>
                <option value="INF.04">INF.04</option>
                <option value="Matematyka">Matematyka</option>
                <option value="Język Angielski">Język Angielski</option>
                <option value="Losowy">Losowy</option>
              </select>
            </div>
            <div class="field" style="min-width:120px;">
              <label class="field-label" for="examCountInput">Liczba pytań (3–30)</label>
              <input id="examCountInput" type="number" min="3" max="30" value="10" />
            </div>
          </div>

          <div class="row" style="margin-bottom:14px;padding:10px 12px;background:var(--paper);border:1px solid var(--rule);">
            <label class="row" style="gap:8px;cursor:pointer;font-weight:600;">
              <input id="examTimerToggle" type="checkbox" />
              <span>Timer na pytanie</span>
            </label>
            <div id="examTimerSecWrap" class="row hidden">
              <label class="sub" for="examTimerSec">Sekund na pytanie (10–180):</label>
              <input id="examTimerSec" type="number" min="10" max="180" value="30" style="width:90px;" />
            </div>
          </div>

          <div style="margin-bottom:12px;">
            <label class="field-label">Cel wysyłki testu</label>
            <div class="pills" id="examTargetModePills">
              <button class="pill-btn active" type="button" data-target-mode="selected">Wybrane stanowiska</button>
              <button class="pill-btn" type="button" data-target-mode="room">Wszystkie aktywne w sali</button>
              <button class="pill-btn" type="button" data-target-mode="all_active">Wszystkie aktywne PC</button>
            </div>
            <div id="examPcPickerWrap">
              <div class="between" style="margin-bottom:6px;">
                <span class="sub" id="examSelectedCount">Wybrano: 0 stanowisk</span>
                <div class="row">
                  <button class="btn-ghost btn-sm" id="selectOnlinePcsBtn" type="button">Zaznacz wszystkie aktywne</button>
                  <button class="btn-ghost btn-sm" id="clearSelectedPcsBtn" type="button">Wyczyść</button>
                </div>
              </div>
              <div id="examPcCheckboxGrid" class="pc-check-grid"></div>
            </div>
          </div>

          <div class="between">
            <span class="sub">Stanowiska odbiorą polecenie <span class="mono">teacher_exam</span> przy najbliższym sygnale (do 5s).</span>
            <button id="createExamBtn" type="button">Wyślij i rozpocznij test</button>
          </div>
        </div>

        <div class="card">
          <div class="between" style="margin-bottom:12px;">
            <div class="row">
              <h2 style="margin:0;">Monitor Testów na Żywo</h2>
              <span class="badge badge-ok" id="sessionsCountBadge">0 sesji</span>
            </div>
            <button class="btn-ghost btn-sm" id="refreshExamsBtn" type="button">Odśwież testy</button>
          </div>
          <div id="liveExamSessionsBox"></div>
        </div>

        <div class="card">
          <div class="between" style="margin-bottom:10px;">
            <div class="row">
              <h2 style="margin:0;">Pełne Archiwum Wyników</h2>
              <span class="badge" id="resultsCountBadge">0 wyników</span>
            </div>
            <input id="resultsSearchInput" type="text" placeholder="Szukaj ucznia, PC lub przedmiotu..." style="min-width:240px;" />
          </div>
          <div class="pills" id="resultsKindPills">
            <button class="pill-btn active" type="button" data-kind="all">Wszystkie</button>
            <button class="pill-btn" type="button" data-kind="teacher_exam">Testy nauczyciela</button>
            <button class="pill-btn" type="button" data-kind="boot_exam">Testy startowe</button>
            <button class="pill-btn" type="button" data-kind="admin_test">Testy admina</button>
          </div>
          <div class="table-wrap" id="examResultsTable"></div>
        </div>
      </div>

      <!-- TAB 3: STANOWISKA W SALI -->
      <div id="tab-devices" class="card hidden">
        <div class="between" style="margin-bottom:14px;">
          <div class="row">
            <span class="badge" id="devicesCountBadge">0 stanowisk</span>
            <span class="sub" id="devicesRoomLabel">Filtr: Wszystkie sale</span>
          </div>
          <button class="btn-ghost btn-sm" id="refreshDevicesBtn" type="button">Odśwież stanowiska</button>
        </div>
        <div id="devicesGrid" class="pc-grid"></div>
      </div>

      <!-- TAB 4: PEŁNA AKTYWNOŚĆ (24H) -->
      <div id="tab-history" class="card hidden">
        <div class="privacy-note">
          <strong>Prywatność uczniów:</strong> Aktywność w trybie <strong>Pulpit Incognito</strong> jest izolowana lokalnie i nigdy nie jest rejestrowana ani przesyłana do chmury ZSA OS.
        </div>
        <div class="between" style="margin-bottom:12px;">
          <div class="row">
            <label for="historyDeviceSelect" class="sub" style="font-weight:600;">Stanowisko:</label>
            <select id="historyDeviceSelect" style="min-width:250px;">
              <option value="">-- Wybierz komputer --</option>
            </select>
            <input id="historySearchInput" type="text" placeholder="Szukaj aplikacji, strony, zapytania..." style="min-width:230px;" />
            <button class="btn-ghost btn-sm" id="loadHistoryBtn" type="button">Pobierz</button>
          </div>
          <span class="badge badge-muted" id="historyCountBadge">0 wpisów</span>
        </div>
        <div class="pills" id="historyCatPills">
          <button class="pill-btn active" type="button" data-cat="all">Wszystkie</button>
          <button class="pill-btn" type="button" data-cat="app">Aplikacje</button>
          <button class="pill-btn" type="button" data-cat="tab">Strony / Karty</button>
          <button class="pill-btn" type="button" data-cat="search">Wyszukiwania</button>
          <button class="pill-btn" type="button" data-cat="download">Pobrania</button>
          <button class="pill-btn" type="button" data-cat="exam">Testy</button>
          <button class="pill-btn" type="button" data-cat="boot">Start systemu</button>
          <button class="pill-btn" type="button" data-cat="alert">Alerty</button>
        </div>
        <div class="table-wrap" id="historyContainer">
          <div class="empty">Wybierz stanowisko z listy powyżej, aby zobaczyć pełną oś aktywności (24h).</div>
        </div>
      </div>
    </section>
  </div>

  <script>
    let authMode = null;
    let authToken = null;
    let selectedRoom = "ALL";
    let activeTab = "alerts";
    let roomsList = [];
    let lastDevices = [];
    let lastAlerts = [];
    let lastSessions = [];
    let lastResults = [];
    let lastHistoryEntries = [];
    let examTargetMode = "selected";
    let selectedExamDeviceIds = new Set();
    let resultsKindFilter = "all";
    let historyCatFilter = "all";
    let timer = null;

    const $ = (id) => document.getElementById(id);

    function esc(s) {
      return String(s == null ? "" : s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
    }

    function fmtTime(iso) {
      if (!iso) return "—";
      const d = new Date(iso);
      if (isNaN(d.getTime())) return String(iso);
      return d.toLocaleTimeString("pl-PL", { hour: "2-digit", minute: "2-digit", second: "2-digit" });
    }

    function fmtDateTime(iso) {
      if (!iso) return "—";
      const d = new Date(iso);
      if (isNaN(d.getTime())) return String(iso);
      return d.toLocaleString("pl-PL", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" });
    }

    function authHeaders() {
      const h = { "Content-Type": "application/json" };
      if (authToken) h["Authorization"] = "Bearer " + authToken;
      return h;
    }

    function showToast(msg, isErr) {
      $("dashErr").textContent = isErr ? msg : "";
      $("dashOk").textContent = isErr ? "" : msg;
      if (!isErr && msg) {
        setTimeout(() => { if ($("dashOk").textContent === msg) $("dashOk").textContent = ""; }, 4500);
      }
    }

    function updateKpis() {
      const onlineCount = lastDevices.filter((d) => d.online).length;
      $("kpiOnline").textContent = String(onlineCount);
      $("kpiOnlineSub").textContent = "z " + lastDevices.length + " w widoku";

      const activeSessions = lastSessions.filter((s) => {
        const parts = s && s.participants ? Object.values(s.participants) : [];
        return parts.some((p) => p.status === "queued" || p.status === "started" || p.status === "in_progress");
      }).length;
      $("kpiTests").textContent = String(activeSessions);
      $("kpiTestsSub").textContent = lastResults.length + " wyników w archiwum";

      const openAlerts = lastAlerts.filter((a) => !a.allowed && !a.downloadDecision).length;
      $("kpiAlerts").textContent = String(openAlerts);
      $("kpiAlertsSub").textContent = lastAlerts.length + " wszystkich alertów";

      if (lastResults.length > 0) {
        const sum = lastResults.reduce((acc, r) => acc + Number(r.percent || 0), 0);
        const avg = Math.round(sum / lastResults.length);
        const passed = lastResults.filter((r) => r.passed).length;
        $("kpiAvgScore").textContent = avg + "%";
        $("kpiAvgScoreSub").textContent = passed + "/" + lastResults.length + " zdanych";
      } else {
        $("kpiAvgScore").textContent = "—";
        $("kpiAvgScoreSub").textContent = "brak wyników";
      }
    }

    async function loadRooms() {
      try {
        const res = await fetch("/api/teacher/rooms");
        const data = await res.json();
        roomsList = Array.isArray(data.rooms) ? data.rooms : [];
      } catch {
        roomsList = ["Sala 603", "Sala 308", "Sala 606", "Pracownia 204"];
      }
      const optionsHtml = '<option value="ALL">Wszystkie sale</option>' +
        roomsList.map((r) => '<option value="' + esc(r) + '">' + esc(r) + '</option>').join("");
      $("loginRoomSelect").innerHTML = optionsHtml;
      $("headerRoomSelect").innerHTML = optionsHtml;
      $("loginRoomSelect").value = selectedRoom;
      $("headerRoomSelect").value = selectedRoom;
    }

    function switchTab(tab) {
      activeTab = tab;
      document.querySelectorAll(".tab-btn").forEach((b) => {
        b.classList.toggle("active", b.getAttribute("data-tab") === tab);
      });
      ["alerts", "exams", "devices", "history"].forEach((t) => {
        $("tab-" + t).classList.toggle("hidden", t !== tab);
      });
      if (tab === "alerts") loadAlerts();
      if (tab === "exams") { loadExams(); loadDevices(); }
      if (tab === "devices") loadDevices();
      if (tab === "history") {
        if (lastDevices.length === 0) loadDevices();
      }
    }

    async function doLogin() {
      $("loginErr").textContent = "";
      const mode = $("authMode").value;
      const val = $("secretInput").value.trim();
      selectedRoom = $("loginRoomSelect").value || "ALL";
      if (!val) { $("loginErr").textContent = "Wpisz kod dostępu."; return; }

      try {
        if (mode === "totp") {
          const res = await fetch("/api/admin/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ code: val })
          });
          const data = await res.json().catch(() => ({}));
          if (!res.ok || !data.ok) {
            $("loginErr").textContent = data.error || ("Błąd logowania (HTTP " + res.status + ").");
            return;
          }
          authMode = "admin";
          authToken = data.token;
          $("sessionBadge").textContent = "Sesja Admin (15m)";
        } else {
          const res = await fetch("/api/teacher/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ pin: val, room: selectedRoom })
          });
          const data = await res.json().catch(() => ({}));
          if (!res.ok || !data.ok) {
            $("loginErr").textContent = data.error || ("Błąd logowania (HTTP " + res.status + ").");
            return;
          }
          authMode = "teacher";
          authToken = data.token;
          $("sessionBadge").textContent = "Sesja Nauczyciela (2h)";
        }

        $("headerRoomSelect").value = selectedRoom;
        $("loginCard").classList.add("hidden");
        $("dashCard").classList.remove("hidden");
        $("logoutBtn").classList.remove("hidden");
        $("headerRoomBox").classList.remove("hidden");
        $("sessionBadge").classList.remove("hidden");
        $("secretInput").value = "";
        showToast("", false);
        await Promise.all([loadAlerts(), loadDevices(), loadExams()]);
        if (timer) clearInterval(timer);
        timer = setInterval(() => {
          if (activeTab === "alerts") loadAlerts();
          else if (activeTab === "exams") loadExams();
          else if (activeTab === "devices") loadDevices();
        }, 5000);
      } catch {
        $("loginErr").textContent = "Błąd połączenia z serwerem.";
      }
    }

    async function doLogout(reasonMsg) {
      if (timer) { clearInterval(timer); timer = null; }
      if (authToken) {
        try {
          await fetch("/api/teacher/logout", { method: "POST", headers: authHeaders() });
        } catch {}
      }
      authMode = null;
      authToken = null;
      $("dashCard").classList.add("hidden");
      $("logoutBtn").classList.add("hidden");
      $("headerRoomBox").classList.add("hidden");
      $("sessionBadge").classList.add("hidden");
      $("loginCard").classList.remove("hidden");
      if (reasonMsg) $("loginErr").textContent = reasonMsg;
    }

    async function loadAlerts() {
      if (!authToken) return;
      try {
        const res = await fetch("/api/teacher/alerts", { headers: authHeaders() });
        const data = await res.json().catch(() => ({}));
        if (res.status === 401) {
          doLogout(data.error || "Sesja wygasła — zaloguj się ponownie.");
          return;
        }
        if (!res.ok || !data.ok) {
          showToast(data.error || ("Błąd serwera (HTTP " + res.status + ")."), true);
          return;
        }
        let list = Array.isArray(data.alerts) ? data.alerts : [];
        if (selectedRoom && selectedRoom !== "ALL") {
          const rf = selectedRoom.toLowerCase();
          list = list.filter((a) => !a.room || String(a.room).toLowerCase() === rf);
        }
        lastAlerts = list;
        updateKpis();
        $("alertsCountBadge").textContent = list.length + " alertów";
        const container = $("alertsList");
        if (list.length === 0) {
          container.innerHTML = '<div class="empty">Brak aktywnych alertów i próśb w wybranej sali.</div>';
          return;
        }
        container.innerHTML = list.map((a) => {
          const tStr = fmtTime(a.timestamp || a.receivedAtUtc);
          const vType = String(a.violationType || "");
          const isTamper = vType.toUpperCase() === "SECURITY_TAMPER";
          const isDownload = vType === "BLOCKED_DOWNLOAD";
          const isGuardianUnlock = vType === "GUARDIAN_UNLOCK_REQUEST";

          let badgeHtml = '<span class="badge badge-danger">' + esc(vType || "ALERT") + '</span>';
          if (isTamper) badgeHtml = '<span class="badge badge-danger">SECURITY_TAMPER · INTEGRALNOŚĆ</span>';
          else if (a.downloadDecision === "allow") badgeHtml = '<span class="badge badge-ok">Pobranie dozwolone</span>';
          else if (a.downloadDecision === "deny") badgeHtml = '<span class="badge badge-muted">Pobranie zablokowane</span>';
          else if (a.allowed) badgeHtml = '<span class="badge badge-ok">Zezwolono</span>';
          else if (isGuardianUnlock) badgeHtml = '<span class="badge badge-warn">PROŚBA O ODBLOKOWANIE (40 MIN)</span>';
          else if (isDownload) badgeHtml = '<span class="badge badge-danger">ZABLOKOWANE POBRANIE</span>';

          const roomBadge = a.room ? '<span class="badge badge-muted">' + esc(a.room) + '</span> ' : '';
          let actionsHtml = '';
          if (isDownload) {
            actionsHtml =
              '<button class="btn-ok btn-sm" type="button" data-action="dl-decision" data-decision="allow" data-dev="' + esc(a.deviceId || "") + '" data-file="' + esc(a.fileName || a.targetName || "") + '" data-sha="' + esc(a.sha256 || "") + '">Zezwól</button>' +
              '<button class="btn-danger btn-sm" type="button" data-action="dl-decision" data-decision="deny" data-dev="' + esc(a.deviceId || "") + '" data-file="' + esc(a.fileName || a.targetName || "") + '" data-sha="' + esc(a.sha256 || "") + '">Zablokuj</button>';
          } else if (isGuardianUnlock) {
            actionsHtml =
              '<button class="btn-ok btn-sm" type="button" data-action="allow-dev" data-dev="' + esc(a.deviceId || "") + '" data-min="40">Zezwól na 40 min</button>';
          } else if (isTamper) {
            actionsHtml =
              '<button class="btn-ghost btn-sm" type="button" data-action="open-history" data-dev="' + esc(a.deviceId || "") + '">Sprawdź historię</button>';
          } else {
            actionsHtml =
              '<button class="btn-ok btn-sm" type="button" data-action="allow-dev" data-dev="' + esc(a.deviceId || "") + '" data-min="15">Zezwól 15 min</button>' +
              '<button class="btn-ghost btn-sm" type="button" data-action="allow-dev" data-dev="' + esc(a.deviceId || "") + '" data-min="40">40 min</button>';
          }

          const extraInfo = isDownload
            ? ('Plik: <strong>' + esc(a.fileName || a.targetName) + '</strong>' + (a.reason ? ' · ' + esc(a.reason) : '') + (a.sha256 ? '<br><span class="mono">SHA-256: ' + esc(a.sha256.slice(0, 24)) + '...</span>' : ''))
            : esc(a.reason || a.targetName || vType);

          const itemClass = "alert-item" + (isTamper ? " tamper" : "") + ((a.allowed || a.downloadDecision) ? " resolved" : "");
          return '<div class="' + itemClass + '">' +
            '<div>' +
              '<div class="alert-title">' + roomBadge + esc(a.studentName || "Nieznany uczeń") + ' <span class="sub">(' + esc(a.hostName || a.deviceId) + ')</span> ' + badgeHtml + '</div>' +
              '<div class="alert-meta">' + extraInfo + ' · ' + esc(tStr) + ' · ID: <span class="mono">' + esc(a.deviceId) + '</span></div>' +
            '</div>' +
            '<div class="row">' + actionsHtml + '</div>' +
          '</div>';
        }).join("");
      } catch {}
    }

    function renderExamPcPicker() {
      const grid = $("examPcCheckboxGrid");
      if (lastDevices.length === 0) {
        grid.innerHTML = '<div class="sub" style="grid-column:1/-1;">Brak wykrytych stanowisk. Odśwież listę lub wybierz tryb sali.</div>';
        $("examSelectedCount").textContent = "Wybrano: 0 stanowisk";
        return;
      }
      grid.innerHTML = lastDevices.map((d) => {
        const checked = selectedExamDeviceIds.has(d.deviceId) ? " checked" : "";
        const dot = d.online ? '<span class="badge badge-ok">ON</span>' : '<span class="badge badge-muted">OFF</span>';
        return '<label class="pc-check-item">' +
          '<input type="checkbox" class="exam-pc-cb" value="' + esc(d.deviceId) + '"' + checked + ' />' +
          '<span style="flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;"><strong>' + esc(d.hostName || d.deviceId) + '</strong><br><span class="sub">' + esc(d.studentName || "Brak ucznia") + (d.room ? " · " + esc(d.room) : "") + '</span></span>' +
          dot +
        '</label>';
      }).join("");
      $("examSelectedCount").textContent = "Wybrano: " + selectedExamDeviceIds.size + " stanowisk";
    }

    async function loadDevices() {
      if (!authToken) return;
      try {
        const q = selectedRoom && selectedRoom !== "ALL" ? ("?room=" + encodeURIComponent(selectedRoom)) : "";
        const res = await fetch("/api/teacher/devices" + q, { headers: authHeaders() });
        const data = await res.json().catch(() => ({}));
        if (res.status === 401) { doLogout(data.error || "Sesja wygasła."); return; }
        if (!res.ok || !data.ok) return;
        const devs = Array.isArray(data.devices) ? data.devices : [];
        lastDevices = devs;
        updateKpis();
        renderExamPcPicker();

        $("devicesCountBadge").textContent = devs.length + " stanowisk";
        $("devicesRoomLabel").textContent = "Filtr: " + (selectedRoom === "ALL" ? "Wszystkie sale" : selectedRoom);

        const sel = $("historyDeviceSelect");
        const prevVal = sel.value;
        sel.innerHTML = '<option value="">-- Wybierz komputer --</option>' +
          devs.map((d) => '<option value="' + esc(d.deviceId) + '">' + esc((d.hostName || d.deviceId) + " — " + (d.studentName || "brak ucznia") + (d.room ? " [" + d.room + "]" : "")) + '</option>').join("");
        if (prevVal && devs.some((d) => d.deviceId === prevVal)) sel.value = prevVal;

        const grid = $("devicesGrid");
        if (devs.length === 0) {
          grid.innerHTML = '<div class="empty" style="grid-column:1/-1;">Brak aktywnych stanowisk w tej sali.</div>';
          return;
        }
        grid.innerHTML = devs.map((d) => {
          const onlineBadge = d.online
            ? '<span class="badge badge-ok">ONLINE</span>'
            : '<span class="badge badge-muted">OFFLINE</span>';
          const guardBadge = d.guardianEnabled === false
            ? '<span class="badge badge-warn">Guardian: WYŁ.</span>'
            : '<span class="badge">Guardian: AKTYWNY</span>';
          const hmacBadge = d.deviceAuthVerified
            ? '<span class="badge badge-ok">HMAC</span>'
            : '<span class="badge badge-muted">Legacy</span>';
          const roomBadge = d.room ? '<span class="badge badge-muted">' + esc(d.room) + '</span>' : '';
          const bootInfo = d.lastBootUtc
            ? fmtDateTime(d.lastBootUtc) + (d.bootCount ? " (#" + d.bootCount + ")" : "")
            : "brak danych";
          return '<div class="pc-card">' +
            '<div>' +
              '<div class="between" style="margin-bottom:6px;">' +
                '<strong>' + esc(d.hostName || d.deviceId) + '</strong>' +
                '<div class="row" style="gap:4px;">' + onlineBadge + guardBadge + hmacBadge + '</div>' +
              '</div>' +
              '<div class="sub" style="margin-bottom:4px;">Uczeń: <strong>' + esc(d.studentName || "Brak") + '</strong> ' + roomBadge + '</div>' +
              '<div class="alert-meta">Ostatni start ZSA OS: <strong class="mono">' + esc(bootInfo) + '</strong></div>' +
              '<div class="alert-meta">Okno: ' + esc(d.activeWindow || d.activeApp || "—") + '</div>' +
              '<div class="alert-meta mono" style="margin-top:4px;">v' + esc(d.version || "?") + ' · ' + esc(d.deviceId) + '</div>' +
            '</div>' +
            '<div class="row">' +
              '<button class="btn-ok btn-sm" type="button" data-action="allow-dev" data-dev="' + esc(d.deviceId) + '" data-min="40">Zezwól 40 min</button>' +
              '<button class="btn-ghost btn-sm" type="button" data-action="open-history" data-dev="' + esc(d.deviceId) + '">Historia</button>' +
              '<button class="btn-sm" type="button" data-action="quick-test" data-dev="' + esc(d.deviceId) + '">Szybki test</button>' +
            '</div>' +
          '</div>';
        }).join("");
      } catch {}
    }

    async function loadExams() {
      if (!authToken) return;
      try {
        const q = selectedRoom && selectedRoom !== "ALL" ? ("?room=" + encodeURIComponent(selectedRoom)) : "";
        const res = await fetch("/api/teacher/exams" + q, { headers: authHeaders() });
        const data = await res.json().catch(() => ({}));
        if (res.status === 401) { doLogout(data.error || "Sesja wygasła."); return; }
        if (!res.ok || !data.ok) return;
        lastSessions = Array.isArray(data.sessions) ? data.sessions : [];
        lastResults = Array.isArray(data.results) ? data.results : [];
        updateKpis();
        renderExamSessions();
        renderExamResults();
      } catch {}
    }

    function renderExamSessions() {
      $("sessionsCountBadge").textContent = lastSessions.length + " sesji";
      const box = $("liveExamSessionsBox");
      if (lastSessions.length === 0) {
        box.innerHTML = '<div class="empty">Nie utworzono jeszcze żadnego testu nauczyciela. Użyj konstruktora powyżej, aby rozpocząć.</div>';
        return;
      }
      box.innerHTML = lastSessions.slice(0, 10).map((s) => {
        const parts = s.participants && typeof s.participants === "object" ? Object.values(s.participants) : [];
        const timerTxt = s.timerEnabled ? (s.timerSecondsPerQuestion + "s / pytanie") : "Bez timera";
        const rowsHtml = parts.length === 0
          ? '<tr><td colspan="5" class="sub">Brak uczestników</td></tr>'
          : parts.map((p) => {
              const totalQ = Number(p.totalQuestions || s.questionCount || 1);
              const curQ = Number(p.currentQuestion || 0);
              const pctProg = Math.min(100, Math.round((curQ / Math.max(1, totalQ)) * 100));
              let stBadge = '<span class="badge badge-muted">W kolejce</span>';
              let fillCls = "progress-fill";
              if (p.status === "started") stBadge = '<span class="badge">Rozpoczęto</span>';
              else if (p.status === "in_progress") stBadge = '<span class="badge badge-warn">W trakcie</span>';
              else if (p.status === "completed") {
                stBadge = p.passed
                  ? '<span class="badge badge-ok">Zdany</span>'
                  : '<span class="badge badge-danger">Niezdany</span>';
                fillCls = "progress-fill " + (p.passed ? "ok" : "fail");
              }
              return '<tr>' +
                '<td><strong>' + esc(p.studentName || "Brak nazwy") + '</strong><div class="sub mono">' + esc(p.hostName || p.deviceId) + (p.room ? " · " + esc(p.room) : "") + '</div></td>' +
                '<td><div class="progress-bar"><div class="' + fillCls + '" style="width:' + pctProg + '%;"></div></div> <span class="mono">' + curQ + '/' + totalQ + '</span></td>' +
                '<td>' + stBadge + '</td>' +
                '<td class="mono"><strong>' + Number(p.score || 0) + '/' + totalQ + '</strong> (' + Number(p.percent || 0) + '%)</td>' +
                '<td class="mono">' + Number(p.attempts || 0) + '</td>' +
              '</tr>';
            }).join("");

        return '<div class="session-card">' +
          '<div class="between" style="margin-bottom:8px;">' +
            '<div><strong>' + esc(s.title) + '</strong> <span class="badge">' + esc(s.subject) + '</span> <span class="badge badge-muted">' + Number(s.questionCount || 0) + ' pytań</span> <span class="badge badge-muted">' + esc(timerTxt) + '</span></div>' +
            '<span class="sub mono">' + esc(fmtDateTime(s.createdAtUtc)) + '</span>' +
          '</div>' +
          '<div class="table-wrap"><table><thead><tr><th>Uczeń / PC</th><th>Postęp</th><th>Status</th><th>Wynik</th><th>Próby</th></tr></thead><tbody>' +
            rowsHtml +
          '</tbody></table></div>' +
        '</div>';
      }).join("");
    }

    function renderExamResults() {
      const q = ($("resultsSearchInput").value || "").trim().toLowerCase();
      let list = lastResults;
      if (resultsKindFilter !== "all") {
        list = list.filter((r) => String(r.kind || "") === resultsKindFilter);
      }
      if (q) {
        list = list.filter((r) => {
          const hay = (String(r.studentName || "") + " " + String(r.hostName || "") + " " + String(r.subject || "") + " " + String(r.title || "") + " " + String(r.room || "")).toLowerCase();
          return hay.includes(q);
        });
      }
      $("resultsCountBadge").textContent = list.length + " wyników";
      const box = $("examResultsTable");
      if (list.length === 0) {
        box.innerHTML = '<div class="empty">Brak wyników testów pasujących do filtra.</div>';
        return;
      }
      box.innerHTML = '<table><thead><tr><th>Czas</th><th>Stanowisko</th><th>Uczeń</th><th>Typ</th><th>Przedmiot</th><th>Wynik / %</th><th>Status</th><th>Próba</th><th>Czas trwania</th></tr></thead><tbody>' +
        list.map((r) => {
          let kindBadge = '<span class="badge badge-muted">Startowy</span>';
          if (r.kind === "teacher_exam") kindBadge = '<span class="badge">Nauczyciel</span>';
          else if (r.kind === "admin_test") kindBadge = '<span class="badge badge-warn">Admin</span>';
          const statusBadge = r.passed
            ? '<span class="badge badge-ok">ZDANY</span>'
            : '<span class="badge badge-danger">NIEZDANY</span>';
          return '<tr>' +
            '<td class="mono" style="white-space:nowrap;">' + esc(fmtDateTime(r.timestamp || r.receivedAtUtc)) + '</td>' +
            '<td><strong>' + esc(r.hostName || r.deviceId) + '</strong>' + (r.room ? '<div class="sub">' + esc(r.room) + '</div>' : '') + '</td>' +
            '<td>' + esc(r.studentName || "—") + '</td>' +
            '<td>' + kindBadge + '</td>' +
            '<td><strong>' + esc(r.subject || "—") + '</strong>' + (r.title ? '<div class="sub">' + esc(r.title) + '</div>' : '') + '</td>' +
            '<td class="mono"><strong>' + Number(r.score || 0) + '/' + Number(r.total || 0) + '</strong> (' + Number(r.percent || 0) + '%)</td>' +
            '<td>' + statusBadge + '</td>' +
            '<td class="mono">#' + Number(r.attemptNumber || 1) + '</td>' +
            '<td class="mono">' + Number(r.durationSec || 0) + 's</td>' +
          '</tr>';
        }).join("") +
        '</tbody></table>';
    }

    async function createTeacherExam() {
      const title = $("examTitleInput").value.trim();
      const subject = $("examSubjectSelect").value;
      const questionCount = Math.max(3, Math.min(30, parseInt($("examCountInput").value, 10) || 10));
      const timerEnabled = $("examTimerToggle").checked;
      const timerSecondsPerQuestion = Math.max(10, Math.min(180, parseInt($("examTimerSec").value, 10) || 30));
      const targetDeviceIds = Array.from(selectedExamDeviceIds);

      if (examTargetMode === "selected" && targetDeviceIds.length === 0) {
        showToast("Zaznacz przynajmniej jedno stanowisko lub wybierz tryb sali / wszystkich aktywnych.", true);
        return;
      }

      $("createExamBtn").disabled = true;
      try {
        const res = await fetch("/api/teacher/exams/create", {
          method: "POST",
          headers: authHeaders(),
          body: JSON.stringify({
            title,
            subject,
            questionCount,
            timerEnabled,
            timerSecondsPerQuestion,
            targetMode: examTargetMode,
            targetDeviceIds,
            room: selectedRoom
          })
        });
        const data = await res.json().catch(() => ({}));
        if (res.status === 401) { doLogout(data.error || "Sesja wygasła."); return; }
        if (!res.ok || !data.ok) {
          showToast(data.error || "Nie udało się uruchomić testu.", true);
          return;
        }
        $("examTitleInput").value = "";
        showToast("Wysłano test na " + Number(data.targetedCount || 0) + " stanowisk(a)!", false);
        await loadExams();
      } catch {
        showToast("Błąd połączenia podczas tworzenia testu.", true);
      } finally {
        $("createExamBtn").disabled = false;
      }
    }

    function mapHistoryCategory(entry) {
      const k = String(entry?.kind || entry?.type || "event").toLowerCase();
      if (k.includes("boot") || k.includes("start")) return "boot";
      if (k.includes("exam") || k.includes("test") || k.includes("quiz")) return "exam";
      if (k.includes("search") || k.includes("query")) return "search";
      if (k.includes("download") || k.includes("file")) return "download";
      if (k.includes("tab") || k.includes("url") || k.includes("page") || k.includes("web") || k.includes("browser")) return "tab";
      if (k.includes("alert") || k.includes("tamper") || k.includes("block") || k.includes("violation")) return "alert";
      if (k.includes("app") || k.includes("proc") || k.includes("win")) return "app";
      return "app";
    }

    function historyCatLabel(cat) {
      const map = {
        app: "Aplikacja",
        tab: "Strona / Karta",
        search: "Wyszukiwanie",
        download: "Pobranie",
        exam: "Test",
        boot: "Start systemu",
        alert: "Alert"
      };
      return map[cat] || cat;
    }

    function renderHistoryTable() {
      const box = $("historyContainer");
      const q = ($("historySearchInput").value || "").trim().toLowerCase();
      let list = lastHistoryEntries;
      if (historyCatFilter !== "all") {
        list = list.filter((e) => mapHistoryCategory(e) === historyCatFilter);
      }
      if (q) {
        list = list.filter((e) => {
          const hay = (String(e.title || "") + " " + String(e.detail || "") + " " + String(e.kind || "")).toLowerCase();
          return hay.includes(q);
        });
      }
      $("historyCountBadge").textContent = list.length + " wpisów";
      if (list.length === 0) {
        box.innerHTML = '<div class="empty">Brak wpisów aktywności pasujących do wybranego filtra.</div>';
        return;
      }
      box.innerHTML = '<table><thead><tr><th>Czas</th><th>Kategoria</th><th>Tytuł / Aplikacja / Strona</th><th>Szczegóły</th></tr></thead><tbody>' +
        list.map((e) => {
          const cat = mapHistoryCategory(e);
          const badgeCls = cat === "alert" ? "badge badge-danger" : (cat === "exam" ? "badge badge-ok" : (cat === "boot" ? "badge" : "badge badge-muted"));
          return '<tr>' +
            '<td class="mono" style="white-space:nowrap;">' + esc(fmtTime(e.timestamp)) + '</td>' +
            '<td><span class="' + badgeCls + '">' + esc(historyCatLabel(cat)) + '</span></td>' +
            '<td><strong>' + esc(e.title || "—") + '</strong></td>' +
            '<td class="sub">' + esc(e.detail || "") + '</td>' +
          '</tr>';
        }).join("") +
        '</tbody></table>';
    }

    async function loadHistory(deviceId) {
      if (!authToken || !deviceId) return;
      const box = $("historyContainer");
      box.innerHTML = '<div class="empty">Ładowanie historii stanowiska...</div>';
      try {
        const res = await fetch("/api/teacher/history?deviceId=" + encodeURIComponent(deviceId), { headers: authHeaders() });
        const data = await res.json().catch(() => ({}));
        if (res.status === 401) { doLogout(data.error || "Sesja wygasła."); return; }
        if (!res.ok || !data.ok) {
          box.innerHTML = '<div class="err">' + esc(data.error || "Nie udało się pobrać historii.") + '</div>';
          return;
        }
        lastHistoryEntries = Array.isArray(data.entries) ? data.entries.slice().reverse() : [];
        renderHistoryTable();
      } catch {
        box.innerHTML = '<div class="err">Błąd połączenia podczas pobierania historii.</div>';
      }
    }

    async function allowDevice(deviceId, minutes) {
      try {
        const res = await fetch("/api/teacher/allow", {
          method: "POST",
          headers: authHeaders(),
          body: JSON.stringify({ targetDeviceId: deviceId, durationMinutes: minutes })
        });
        const data = await res.json().catch(() => ({}));
        if (res.ok && data.ok) {
          showToast("Wysłano zezwolenie (" + minutes + " min) dla " + deviceId + ".", false);
          await loadAlerts();
        } else {
          showToast(data.error || "Błąd wysyłania zezwolenia.", true);
        }
      } catch {
        showToast("Błąd połączenia.", true);
      }
    }

    async function decideDownload(deviceId, fileName, sha256, decision) {
      try {
        const res = await fetch("/api/teacher/download-decision", {
          method: "POST",
          headers: authHeaders(),
          body: JSON.stringify({ deviceId, fileName, sha256, decision })
        });
        const data = await res.json().catch(() => ({}));
        if (res.ok && data.ok) {
          showToast((decision === "allow" ? "Zezwolono na pobranie: " : "Zablokowano pobranie: ") + fileName, false);
          await loadAlerts();
        } else {
          showToast(data.error || "Błąd zapisu decyzji.", true);
        }
      } catch {
        showToast("Błąd połączenia.", true);
      }
    }

    function openHistoryFor(deviceId) {
      switchTab("history");
      $("historyDeviceSelect").value = deviceId;
      loadHistory(deviceId);
    }

    function openQuickTestFor(deviceId) {
      examTargetMode = "selected";
      selectedExamDeviceIds = new Set([deviceId]);
      document.querySelectorAll("#examTargetModePills .pill-btn").forEach((b) => {
        b.classList.toggle("active", b.getAttribute("data-target-mode") === "selected");
      });
      $("examPcPickerWrap").classList.remove("hidden");
      renderExamPcPicker();
      switchTab("exams");
      $("examTitleInput").focus();
    }

    // Delegated click handlers (zero inline onclick XSS/escaping risks)
    document.addEventListener("click", (ev) => {
      const btn = ev.target.closest("button[data-action]");
      if (!btn) return;
      const act = btn.getAttribute("data-action");
      const dev = btn.getAttribute("data-dev") || "";
      if (act === "allow-dev") {
        const mins = parseInt(btn.getAttribute("data-min") || "15", 10) || 15;
        allowDevice(dev, mins);
      } else if (act === "dl-decision") {
        decideDownload(dev, btn.getAttribute("data-file") || "", btn.getAttribute("data-sha") || "", btn.getAttribute("data-decision") || "deny");
      } else if (act === "open-history") {
        openHistoryFor(dev);
      } else if (act === "quick-test") {
        openQuickTestFor(dev);
      }
    });

    $("examPcCheckboxGrid").addEventListener("change", (ev) => {
      const cb = ev.target.closest(".exam-pc-cb");
      if (!cb) return;
      if (cb.checked) selectedExamDeviceIds.add(cb.value);
      else selectedExamDeviceIds.delete(cb.value);
      $("examSelectedCount").textContent = "Wybrano: " + selectedExamDeviceIds.size + " stanowisk";
    });

    document.querySelectorAll(".tab-btn").forEach((b) => {
      b.addEventListener("click", () => switchTab(b.getAttribute("data-tab")));
    });
    document.querySelectorAll("#examTargetModePills .pill-btn").forEach((b) => {
      b.addEventListener("click", () => {
        examTargetMode = b.getAttribute("data-target-mode") || "selected";
        document.querySelectorAll("#examTargetModePills .pill-btn").forEach((x) => {
          x.classList.toggle("active", x === b);
        });
        $("examPcPickerWrap").classList.toggle("hidden", examTargetMode !== "selected");
      });
    });
    document.querySelectorAll("#resultsKindPills .pill-btn").forEach((b) => {
      b.addEventListener("click", () => {
        resultsKindFilter = b.getAttribute("data-kind") || "all";
        document.querySelectorAll("#resultsKindPills .pill-btn").forEach((x) => x.classList.toggle("active", x === b));
        renderExamResults();
      });
    });
    document.querySelectorAll("#historyCatPills .pill-btn").forEach((b) => {
      b.addEventListener("click", () => {
        historyCatFilter = b.getAttribute("data-cat") || "all";
        document.querySelectorAll("#historyCatPills .pill-btn").forEach((x) => x.classList.toggle("active", x === b));
        renderHistoryTable();
      });
    });

    $("examTimerToggle").addEventListener("change", () => {
      $("examTimerSecWrap").classList.toggle("hidden", !$("examTimerToggle").checked);
    });
    $("selectOnlinePcsBtn").addEventListener("click", () => {
      selectedExamDeviceIds = new Set(lastDevices.filter((d) => d.online).map((d) => d.deviceId));
      renderExamPcPicker();
    });
    $("clearSelectedPcsBtn").addEventListener("click", () => {
      selectedExamDeviceIds.clear();
      renderExamPcPicker();
    });
    $("createExamBtn").addEventListener("click", createTeacherExam);
    $("refreshExamsBtn").addEventListener("click", loadExams);
    $("resultsSearchInput").addEventListener("input", renderExamResults);
    $("historySearchInput").addEventListener("input", renderHistoryTable);

    $("headerRoomSelect").addEventListener("change", () => {
      selectedRoom = $("headerRoomSelect").value || "ALL";
      loadAlerts();
      loadDevices();
      loadExams();
    });
    $("loginBtn").addEventListener("click", doLogin);
    $("secretInput").addEventListener("keydown", (e) => { if (e.key === "Enter") doLogin(); });
    $("logoutBtn").addEventListener("click", () => doLogout());
    $("refreshAlertsBtn").addEventListener("click", loadAlerts);
    $("refreshDevicesBtn").addEventListener("click", loadDevices);
    $("allowAllBtn").addEventListener("click", () => allowDevice("ALL", 15));
    $("loadHistoryBtn").addEventListener("click", () => loadHistory($("historyDeviceSelect").value));
    $("historyDeviceSelect").addEventListener("change", () => {
      if ($("historyDeviceSelect").value) loadHistory($("historyDeviceSelect").value);
    });

    loadRooms();
  </script>
</body>
</html>`;
}

function renderAdminPortalHtml() {
  return `<!DOCTYPE html>
<html lang="pl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>Panel administratora — ZSA OS 9.4.0</title>
  <style>
    :root {
      color-scheme: light;
      --paper: #F5F2E8;
      --sheet: #FCFAF3;
      --ink: #222421;
      --muted: #595C55;
      --rule: #C8C8BC;
      --cobalt: #2648C7;
      --tint: #E6EAF7;
      --ok: #166045;
      --ok-bg: #E5F1EC;
      --warn: #855008;
      --warn-bg: #F6EFE2;
      --danger: #9F3541;
      --danger-bg: #F8E8EA;
    }
    * { box-sizing: border-box; border-radius: 0 !important; }
    body {
      margin: 0;
      background: var(--paper);
      color: var(--ink);
      font-family: "Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif;
      font-size: 14px;
      line-height: 1.45;
      min-height: 100vh;
    }
    .wrap { max-width: 1260px; margin: 0 auto; padding: 24px 18px 56px; }
    header {
      display: flex; flex-wrap: wrap; gap: 14px; align-items: center; justify-content: space-between;
      padding-bottom: 16px; margin-bottom: 20px; border-bottom: 1px solid var(--rule);
    }
    .brand { display: flex; align-items: center; gap: 12px; }
    .indeks-symbol { width: 34px; height: 24px; flex: none; display: inline-block; }
    .indeks-symbol svg { display: block; width: 100%; height: 100%; }
    h1 {
      margin: 0; font-family: Georgia, "Times New Roman", serif; font-weight: 400;
      font-size: clamp(24px, 3.6vw, 34px); letter-spacing: -0.03em; line-height: 1.1; color: var(--ink);
    }
    h2 { margin: 0 0 10px; font-size: 1rem; font-weight: 600; color: var(--ink); }
    h3 { margin: 16px 0 8px; font-size: 0.92rem; font-weight: 600; color: var(--ink); }
    .sub { color: var(--muted); font-size: 0.84rem; }
    .card {
      background: var(--sheet); border: 1px solid var(--rule); padding: 18px; margin-bottom: 16px;
    }
    .kpi-grid {
      display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); gap: 12px; margin-bottom: 16px;
    }
    .kpi-card {
      background: var(--paper); border: 1px solid var(--rule); padding: 12px 14px;
    }
    .kpi-label {
      font-size: 0.72rem; text-transform: uppercase; letter-spacing: 0.06em; color: var(--muted); font-weight: 600;
    }
    .kpi-val {
      font-family: Georgia, "Times New Roman", serif; font-size: 1.45rem; line-height: 1.2;
      color: var(--ink); margin-top: 3px; font-variant-numeric: tabular-nums;
    }
    .row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .between { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; justify-content: space-between; }
    input, select, button {
      font: inherit; padding: 9px 12px; border: 1px solid var(--rule);
      background: var(--sheet); color: var(--ink);
    }
    input, select { border-color: #878A80; }
    button {
      cursor: pointer; font-weight: 600; background: var(--cobalt); color: #fff; border-color: var(--cobalt);
    }
    button:hover { opacity: 0.92; }
    button:disabled { opacity: 0.5; cursor: default; }
    .btn-ghost { background: var(--sheet); color: var(--ink); border: 1px solid var(--rule); }
    .btn-ok { background: var(--ok); color: #fff; border-color: var(--ok); }
    .btn-warn { background: var(--warn); color: #fff; border-color: var(--warn); }
    .btn-danger { background: var(--danger); color: #fff; border-color: var(--danger); }
    .btn-sm { padding: 6px 10px; font-size: 0.82rem; }
    .tabs {
      display: flex; flex-wrap: wrap; gap: 0; border-bottom: 1px solid var(--rule); margin-bottom: 16px;
    }
    .tab-btn {
      background: transparent; color: var(--muted); border: 0; border-bottom: 3px solid transparent;
      padding: 10px 14px; font-weight: 600;
    }
    .tab-btn.active { color: var(--cobalt); border-bottom-color: var(--cobalt); background: var(--tint); }
    .pills { display: flex; flex-wrap: wrap; gap: 6px; margin-bottom: 12px; }
    .pill-btn {
      background: var(--paper); color: var(--muted); border: 1px solid var(--rule);
      padding: 5px 10px; font-size: 0.8rem; font-weight: 600;
    }
    .pill-btn.active { background: var(--cobalt); color: #fff; border-color: var(--cobalt); }
    .badge {
      display: inline-block; font-size: 0.74rem; font-weight: 600; padding: 2px 8px;
      border: 1px solid var(--rule); background: var(--tint); color: var(--cobalt);
    }
    .badge-ok { background: var(--ok-bg); color: var(--ok); border-color: #B4D4C7; }
    .badge-warn { background: var(--warn-bg); color: var(--warn); border-color: #DFC9A4; }
    .badge-danger { background: var(--danger-bg); color: var(--danger); border-color: #DFB6BC; }
    .badge-muted { background: var(--paper); color: var(--muted); border-color: var(--rule); }
    .mono { font-family: Consolas, "Courier New", monospace; font-size: 0.78rem; word-break: break-all; font-variant-numeric: tabular-nums; }
    .table-wrap { overflow-x: auto; }
    table { width: 100%; border-collapse: collapse; font-size: 0.84rem; }
    th, td { text-align: left; padding: 9px 10px; border-bottom: 1px solid var(--rule); vertical-align: top; }
    th { color: var(--muted); font-weight: 600; background: var(--paper); white-space: nowrap; }
    tr.row-critical td { background: var(--danger-bg); }
    tr.row-warn td { background: var(--warn-bg); }
    .appeal-box {
      background: var(--paper); border: 1px solid var(--rule); padding: 14px; margin-bottom: 12px;
    }
    .room-chip {
      display: inline-flex; align-items: center; gap: 8px; padding: 6px 10px;
      background: var(--paper); border: 1px solid var(--rule);
    }
    .err { color: var(--danger); margin-top: 8px; font-size: 0.88rem; font-weight: 600; }
    .ok-msg { color: var(--ok); margin-top: 8px; font-size: 0.88rem; font-weight: 600; }
    .empty { text-align: center; color: var(--muted); padding: 30px 12px; border: 1px dashed var(--rule); }
    .hidden { display: none !important; }
    @media (max-width: 760px) {
      .kpi-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
    }
  </style>
</head>
<body>
  <div class="wrap">
    <header>
      <div class="brand">
        <span class="indeks-symbol">${bookmark}</span>
        <div>
          <h1>Panel administratora</h1>
          <div class="sub">ZSA OS 9.4.0 · Portal 2.0 · D1 AES-256-GCM, Apelacje SHA-256, Sale, Flota OTA i Audyt</div>
        </div>
      </div>
      <div class="row">
        <span id="encBadge" class="badge badge-ok hidden">D1 AES-256-GCM</span>
        <span id="sessionTimer" class="badge hidden">Sesja: 15:00</span>
        <button class="btn-ghost hidden" id="logoutBtn" type="button">Wyloguj</button>
      </div>
    </header>

    <section id="loginCard" class="card" style="max-width:560px;">
      <h2>Logowanie 2FA (Google Authenticator)</h2>
      <p class="sub" style="margin-top:0;">Wpisz 6-cyfrowy kod TOTP administratora. Token HMAC-SHA256 wygasa po 15 minutach i jest przechowywany wyłącznie w pamięci RAM.</p>
      <div class="row">
        <input id="totpInput" type="password" inputmode="numeric" maxlength="6" placeholder="000000" autocomplete="one-time-code" style="font-size:1.25rem;letter-spacing:0.2em;width:180px;" />
        <button id="loginBtn" type="button">Zaloguj</button>
      </div>
      <div id="loginErr" class="err"></div>
    </section>

    <section id="portalCard" class="hidden">
      <div class="tabs" role="tablist">
        <button class="tab-btn active" data-tab="appeals" type="button">Apelacje i Pliki</button>
        <button class="tab-btn" data-tab="whitelist" type="button">Biała Lista SHA-256</button>
        <button class="tab-btn" data-tab="rooms" type="button">Sale i Klasy</button>
        <button class="tab-btn" data-tab="fleet" type="button">Flota &amp; OTA</button>
        <button class="tab-btn" data-tab="reports" type="button">Zgłoszenia</button>
        <button class="tab-btn" data-tab="audit" type="button">Audyt Bezpieczeństwa</button>
      </div>

      <div id="adminErr" class="err" style="margin-bottom:10px;"></div>
      <div id="adminOk" class="ok-msg" style="margin-bottom:10px;"></div>

      <!-- TAB 1: APELACJE I PLIKI -->
      <div id="tab-appeals" class="card">
        <div class="between" style="margin-bottom:14px;">
          <div class="row">
            <h2 style="margin:0;">Apelacje i Zablokowane Pliki</h2>
            <span class="badge" id="appealsCount">0</span>
          </div>
          <button class="btn-ghost btn-sm" id="refreshAppealsBtn" type="button">Odśwież</button>
        </div>
        <div id="appealsList"></div>
      </div>

      <!-- TAB 2: BIAŁA LISTA SHA-256 -->
      <div id="tab-whitelist" class="card hidden">
        <div class="between" style="margin-bottom:14px;">
          <div class="row">
            <h2 style="margin:0;">Biała Lista SHA-256 (Ochrona Anti-Tamper)</h2>
            <span class="badge" id="whitelistCount">0</span>
          </div>
          <button class="btn-ghost btn-sm" id="refreshWhitelistBtn" type="button">Odśwież</button>
        </div>
        <div class="table-wrap" id="whitelistTable"></div>
      </div>

      <!-- TAB 3: SALE I KLASY -->
      <div id="tab-rooms" class="card hidden">
        <h2>Sale i Klasy (Panel Nauczyciela)</h2>
        <p class="sub" style="margin-top:0;">Dodaj lub usuń pracownie dostępne na liście wyboru w Panelu Nauczyciela.</p>
        <div class="row" style="margin-bottom:16px;">
          <input id="newRoomInput" type="text" maxlength="32" placeholder="np. Sala 205" style="min-width:220px;" />
          <button id="addRoomBtn" type="button">Dodaj salę</button>
        </div>
        <div id="roomsContainer" class="row"></div>
      </div>

      <!-- TAB 4: FLOTA & OTA -->
      <div id="tab-fleet" class="card hidden">
        <div class="between" style="margin-bottom:14px;">
          <div class="row">
            <h2 style="margin:0;">Flota Komputerów &amp; OTA</h2>
            <span class="badge" id="fleetCount">0</span>
          </div>
          <div class="row">
            <button class="btn-warn btn-sm" id="otaAllBtn" type="button">Wymuś aktualizację OTA (ALL)</button>
            <button class="btn-ghost btn-sm" id="refreshFleetBtn" type="button">Odśwież flotę</button>
          </div>
        </div>
        <div class="row" style="margin-bottom:14px;padding:12px;background:var(--paper);border:1px solid var(--rule);">
          <select id="cmdTargetSelect" style="min-width:190px;"><option value="ALL">Wszystkie PC (ALL)</option></select>
          <select id="cmdTypeSelect">
            <option value="admin_message">Wiadomość (admin_message)</option>
            <option value="admin_ota_update">Wymuś OTA (admin_ota_update)</option>
            <option value="admin_open">Otwórz URL (admin_open)</option>
          </select>
          <input id="cmdTextInput" type="text" placeholder="Treść wiadomości lub adres URL..." style="flex:1;min-width:200px;" />
          <button class="btn-sm" id="sendCmdBtn" type="button">Wyślij komendę</button>
        </div>
        <div class="table-wrap" id="fleetTable"></div>
      </div>

      <!-- TAB 5: ZGŁOSZENIA -->
      <div id="tab-reports" class="card hidden">
        <div class="between" style="margin-bottom:10px;">
          <h2 style="margin:0;">Zgłoszenia (Bloklista &amp; ZCord)</h2>
          <button class="btn-ghost btn-sm" id="refreshReportsBtn" type="button">Odśwież</button>
        </div>
        <h3>Zgłoszenia bloklisty (<span id="blockReportsCount">0</span>)</h3>
        <div class="table-wrap" id="blockReportsTable"></div>
        <h3>Zgłoszenia ZCord (<span id="zcordReportsCount">0</span>)</h3>
        <div class="table-wrap" id="zcordReportsTable"></div>
      </div>

      <!-- TAB 6: AUDYT BEZPIECZEŃSTWA -->
      <div id="tab-audit" class="card hidden">
        <div class="between" style="margin-bottom:14px;">
          <div class="row">
            <h2 style="margin:0;">Audyt Bezpieczeństwa (Dziennik 250 zdarzeń)</h2>
            <span class="badge badge-ok" id="auditEncBadge">D1 AES-256-GCM (ENC1)</span>
          </div>
          <button class="btn-ghost btn-sm" id="refreshAuditBtn" type="button">Odśwież dziennik</button>
        </div>
        <div class="kpi-grid">
          <div class="kpi-card">
            <div class="kpi-label">Szyfrowanie D1</div>
            <div class="kpi-val" id="auditKpiEnc" style="font-size:1.05rem;">AES-256-GCM</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Zdarzenia w dzienniku</div>
            <div class="kpi-val" id="auditKpiTotal">0</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Alerty SECURITY_TAMPER</div>
            <div class="kpi-val" id="auditKpiTamper" style="color:var(--danger);">0</div>
          </div>
          <div class="kpi-card">
            <div class="kpi-label">Błędy logowania / blokady</div>
            <div class="kpi-val" id="auditKpiFails" style="color:var(--warn);">0</div>
          </div>
        </div>
        <div class="pills" id="auditFilterPills">
          <button class="pill-btn active" type="button" data-audit-filter="all">Wszystkie</button>
          <button class="pill-btn" type="button" data-audit-filter="critical">Krytyczne / SECURITY_TAMPER</button>
          <button class="pill-btn" type="button" data-audit-filter="auth">Logowania</button>
          <button class="pill-btn" type="button" data-audit-filter="admin">Akcje Admina</button>
          <button class="pill-btn" type="button" data-audit-filter="exams_fleet">Testy i Urządzenia</button>
        </div>
        <div class="table-wrap" id="auditTable"></div>
      </div>
    </section>
  </div>

  <script>
    let adminToken = null;
    let expiresAtMs = 0;
    let countdownTimer = null;
    let activeTab = "appeals";
    let lastAuditEntries = [];
    let auditFilter = "all";

    const $ = (id) => document.getElementById(id);

    function esc(s) {
      return String(s == null ? "" : s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
    }

    function fmtDateTime(iso) {
      if (!iso) return "—";
      const d = new Date(iso);
      if (isNaN(d.getTime())) return String(iso);
      return d.toLocaleString("pl-PL", { day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit", second: "2-digit" });
    }

    function authHeaders() {
      return { "Content-Type": "application/json", "Authorization": "Bearer " + adminToken };
    }

    function notify(msg, isErr) {
      $("adminErr").textContent = isErr ? msg : "";
      $("adminOk").textContent = isErr ? "" : msg;
      if (!isErr && msg) {
        setTimeout(() => { if ($("adminOk").textContent === msg) $("adminOk").textContent = ""; }, 4000);
      }
    }

    function updateCountdown() {
      if (!adminToken || !expiresAtMs) return;
      const leftSec = Math.max(0, Math.floor((expiresAtMs - Date.now()) / 1000));
      const mm = String(Math.floor(leftSec / 60)).padStart(2, "0");
      const ss = String(leftSec % 60).padStart(2, "0");
      $("sessionTimer").textContent = "Sesja: " + mm + ":" + ss;
      if (leftSec <= 0) {
        doLogout("Sesja 15-minutowa wygasła. Zaloguj się ponownie.");
      }
    }

    function switchTab(tab) {
      activeTab = tab;
      document.querySelectorAll(".tab-btn").forEach((b) => {
        b.classList.toggle("active", b.getAttribute("data-tab") === tab);
      });
      ["appeals", "whitelist", "rooms", "fleet", "reports", "audit"].forEach((t) => {
        $("tab-" + t).classList.toggle("hidden", t !== tab);
      });
      if (tab === "appeals" || tab === "whitelist") loadAppealsAndWhitelist();
      if (tab === "rooms") loadRooms();
      if (tab === "fleet") loadFleet();
      if (tab === "reports") loadReports();
      if (tab === "audit") loadAuditLog();
    }

    async function doLogin() {
      $("loginErr").textContent = "";
      const code = $("totpInput").value.trim();
      if (!/^\\d{6}$/.test(code)) {
        $("loginErr").textContent = "Wpisz 6-cyfrowy kod z Google Authenticator.";
        return;
      }
      try {
        const res = await fetch("/api/admin/login", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({ code })
        });
        const data = await res.json().catch(() => ({}));
        if (!res.ok || !data.ok) {
          $("loginErr").textContent = data.error || ("Błąd logowania (HTTP " + res.status + ").");
          return;
        }
        adminToken = data.token;
        expiresAtMs = Date.parse(data.expiresAtUtc || "") || (Date.now() + 900000);
        $("totpInput").value = "";
        $("loginCard").classList.add("hidden");
        $("portalCard").classList.remove("hidden");
        $("logoutBtn").classList.remove("hidden");
        $("sessionTimer").classList.remove("hidden");
        $("encBadge").classList.remove("hidden");
        updateCountdown();
        if (countdownTimer) clearInterval(countdownTimer);
        countdownTimer = setInterval(updateCountdown, 1000);
        await Promise.all([loadAppealsAndWhitelist(), loadRooms(), loadFleet(), loadAuditLog()]);
      } catch {
        $("loginErr").textContent = "Błąd połączenia z serwerem.";
      }
    }

    async function doLogout(reasonMsg) {
      if (countdownTimer) { clearInterval(countdownTimer); countdownTimer = null; }
      if (adminToken) {
        try { await fetch("/api/admin/logout", { method: "POST", headers: authHeaders() }); } catch {}
      }
      adminToken = null;
      expiresAtMs = 0;
      $("portalCard").classList.add("hidden");
      $("logoutBtn").classList.add("hidden");
      $("sessionTimer").classList.add("hidden");
      $("encBadge").classList.add("hidden");
      $("loginCard").classList.remove("hidden");
      if (reasonMsg) $("loginErr").textContent = reasonMsg;
    }

    async function apiFetch(url, opts) {
      const res = await fetch(url, Object.assign({ headers: authHeaders() }, opts || {}));
      const data = await res.json().catch(() => ({}));
      if (res.status === 401) {
        doLogout(data.error || "Sesja wygasła — zaloguj się ponownie.");
        return null;
      }
      return { res, data };
    }

    async function loadAppealsAndWhitelist() {
      const out = await apiFetch("/api/admin/appeals");
      if (!out) return;
      const { res, data } = out;
      if (!res.ok || !data.ok) { notify(data.error || "Błąd ładowania apelacji.", true); return; }

      const appeals = Array.isArray(data.appeals) ? data.appeals : [];
      const whitelist = Array.isArray(data.whitelist) ? data.whitelist : [];
      $("appealsCount").textContent = String(appeals.length);
      $("whitelistCount").textContent = String(whitelist.length);

      if (appeals.length === 0) {
        $("appealsList").innerHTML = '<div class="empty">Brak apelacji i zablokowanych plików.</div>';
      } else {
        $("appealsList").innerHTML = appeals.map((a) => {
          const dt = fmtDateTime(a.createdAtUtc);
          let stBadge = '<span class="badge badge-warn">OCZEKUJE</span>';
          if (a.status === "approved") stBadge = '<span class="badge badge-ok">ZATWIERDZONO</span>';
          else if (a.status === "rejected") stBadge = '<span class="badge badge-danger">ODRZUCONO</span>';
          const noteId = "note_" + esc(a.id);
          return '<div class="appeal-box">' +
            '<div class="between" style="margin-bottom:8px;">' +
              '<div><strong>' + esc(a.fileName) + '</strong> ' + stBadge + (a.isAppeal ? ' <span class="badge">APELACJA UCZNIA</span>' : '') + '</div>' +
              '<span class="sub mono">' + esc(dt) + '</span>' +
            '</div>' +
            '<div class="sub" style="margin-bottom:6px;">PC: <strong>' + esc(a.hostName || a.deviceId || "—") + '</strong> · Sala: <strong>' + esc(a.room || "—") + '</strong> · Konto/Nick: <strong>' + esc(a.studentName || "—") + '</strong> (' + esc(a.librusHash ? a.librusHash.slice(0, 12) : "—") + ')</div>' +
            '<div class="mono" style="margin-bottom:4px;">SHA-256: ' + esc(a.sha256 || "brak") + '</div>' +
            '<div class="mono" style="margin-bottom:6px;">Źródło: ' + esc(a.sourceOrigin || a.sourceUrl || "—") + '</div>' +
            '<div style="margin-bottom:6px;">Powód blokady: <strong>' + esc(a.reason || "—") + '</strong> <span class="sub">(' + esc(a.engine || "guard") + ')</span></div>' +
            (a.appealMessage ? '<div style="padding:8px 10px;background:var(--sheet);border:1px solid var(--rule);margin-bottom:8px;"><strong>Treść apelacji:</strong> ' + esc(a.appealMessage) + '</div>' : '') +
            '<div class="row">' +
              '<input id="' + noteId + '" type="text" placeholder="Notatka administratora (opcjonalnie)..." value="' + esc(a.note || "") + '" style="flex:1;min-width:200px;" />' +
              '<button class="btn-ok btn-sm" type="button" data-action="decide-appeal" data-id="' + esc(a.id) + '" data-decision="approve">Zatwierdź (SHA-256)</button>' +
              '<button class="btn-danger btn-sm" type="button" data-action="decide-appeal" data-id="' + esc(a.id) + '" data-decision="reject">Odrzuć</button>' +
            '</div>' +
          '</div>';
        }).join("");
      }

      if (whitelist.length === 0) {
        $("whitelistTable").innerHTML = '<div class="empty">Biała lista SHA-256 jest pusta.</div>';
      } else {
        $("whitelistTable").innerHTML = '<table><thead><tr><th>Plik</th><th>Źródło (Origin + Path)</th><th>SHA-256</th><th>Status</th><th>Zatwierdzono</th><th>Akcja</th></tr></thead><tbody>' +
          whitelist.map((w) => {
            const dt = fmtDateTime(w.approvedAtUtc);
            const statusHtml = w.tamperDetectedAtUtc
              ? '<span class="badge badge-danger">WYKRYTO ZMIANĘ HASH</span><div class="sub mono">Nowy: ' + esc((w.lastChangedSha256 || "").slice(0, 16)) + '...</div>'
              : '<span class="badge badge-ok">ZAUFANY</span>';
            return '<tr class="' + (w.tamperDetectedAtUtc ? "row-critical" : "") + '">' +
              '<td><strong>' + esc(w.fileName || "—") + '</strong>' + (w.note ? '<div class="sub">' + esc(w.note) + '</div>' : '') + '</td>' +
              '<td class="mono">' + esc(w.sourceOrigin || "—") + '</td>' +
              '<td class="mono">' + esc(w.sha256 || "—") + '</td>' +
              '<td>' + statusHtml + '</td>' +
              '<td class="sub mono" style="white-space:nowrap;">' + esc(dt) + '</td>' +
              '<td><button class="btn-danger btn-sm" type="button" data-action="revoke-wl" data-key="' + esc(w.sourceKey) + '">Unieważnij</button></td>' +
            '</tr>';
          }).join("") +
          '</tbody></table>';
      }
    }

    async function decideAppeal(appealId, decision) {
      const noteEl = document.getElementById("note_" + appealId);
      const note = noteEl ? noteEl.value.trim() : "";
      const out = await apiFetch("/api/admin/appeals/decide", {
        method: "POST",
        body: JSON.stringify({ appealId, decision, note })
      });
      if (!out) return;
      if (out.res.ok && out.data.ok) {
        notify(decision === "approve" ? "Zatwierdzono plik i dodano SHA-256 do białej listy." : "Odrzucono apelację.", false);
        await loadAppealsAndWhitelist();
      } else {
        notify(out.data.error || "Błąd zapisu decyzji.", true);
      }
    }

    async function revokeWhitelist(sourceKey) {
      const out = await apiFetch("/api/admin/whitelist", {
        method: "DELETE",
        body: JSON.stringify({ sourceKey })
      });
      if (!out) return;
      if (out.res.ok && out.data.ok) {
        notify("Usunięto wpis z białej listy SHA-256.", false);
        await loadAppealsAndWhitelist();
      } else {
        notify(out.data.error || "Błąd usuwania z białej listy.", true);
      }
    }

    async function loadRooms() {
      try {
        const res = await fetch("/api/teacher/rooms");
        const data = await res.json();
        const rooms = Array.isArray(data.rooms) ? data.rooms : [];
        if (rooms.length === 0) {
          $("roomsContainer").innerHTML = '<div class="empty" style="width:100%;">Brak zdefiniowanych sal.</div>';
          return;
        }
        $("roomsContainer").innerHTML = rooms.map((r) =>
          '<div class="room-chip"><strong>' + esc(r) + '</strong>' +
          '<button class="btn-danger btn-sm" type="button" data-action="delete-room" data-room="' + esc(r) + '">Usuń</button></div>'
        ).join("");
      } catch {}
    }

    async function addRoom() {
      const name = $("newRoomInput").value.trim();
      if (name.length < 2) { notify("Nazwa sali musi mieć co najmniej 2 znaki.", true); return; }
      const out = await apiFetch("/api/admin/rooms", { method: "POST", body: JSON.stringify({ name }) });
      if (!out) return;
      if (out.res.ok && out.data.ok) {
        $("newRoomInput").value = "";
        notify("Dodano salę: " + name, false);
        await loadRooms();
      } else {
        notify(out.data.error || "Nie udało się dodać sali.", true);
      }
    }

    async function deleteRoom(name) {
      const out = await apiFetch("/api/admin/rooms", { method: "DELETE", body: JSON.stringify({ name }) });
      if (!out) return;
      if (out.res.ok && out.data.ok) {
        notify("Usunięto salę: " + name, false);
        await loadRooms();
      } else {
        notify(out.data.error || "Nie udało się usunąć sali.", true);
      }
    }

    async function loadFleet() {
      const out = await apiFetch("/api/admin/devices");
      if (!out) return;
      if (!out.res.ok || !out.data.ok) { notify(out.data.error || "Błąd ładowania floty.", true); return; }
      const devs = Array.isArray(out.data.devices) ? out.data.devices : [];
      $("fleetCount").textContent = String(devs.length);

      const sel = $("cmdTargetSelect");
      const prev = sel.value;
      sel.innerHTML = '<option value="ALL">Wszystkie PC (ALL)</option>' +
        devs.map((d) => '<option value="' + esc(d.deviceId) + '">' + esc((d.hostName || d.deviceId) + (d.room ? " [" + d.room + "]" : "")) + '</option>').join("");
      if (prev) sel.value = prev;

      if (devs.length === 0) {
        $("fleetTable").innerHTML = '<div class="empty">Brak aktywnych komputerów we flocie.</div>';
        return;
      }
      $("fleetTable").innerHTML = '<table><thead><tr><th>Stanowisko</th><th>Sala</th><th>Uczeń</th><th>Wersja / Auth</th><th>Status</th><th>Ostatni start / sygnał</th><th>Akcje</th></tr></thead><tbody>' +
        devs.map((d) => {
          const st = d.online ? '<span class="badge badge-ok">ONLINE</span>' : '<span class="badge badge-muted">OFFLINE</span>';
          const authBadge = d.deviceAuthVerified ? '<span class="badge badge-ok">HMAC</span>' : '<span class="badge badge-muted">Legacy</span>';
          const last = d.lastSeenUtc ? new Date(d.lastSeenUtc).toLocaleTimeString("pl-PL") : "—";
          const boot = d.lastBootUtc ? fmtDateTime(d.lastBootUtc) : "—";
          return '<tr>' +
            '<td><strong>' + esc(d.hostName || d.deviceId) + '</strong><div class="mono sub">' + esc(d.deviceId) + '</div></td>' +
            '<td>' + esc(d.room || "—") + '</td>' +
            '<td>' + esc(d.studentName || "—") + '<div class="sub">' + esc(d.activeWindow || d.activeApp || "") + '</div></td>' +
            '<td class="mono">' + esc(d.version || "?") + ' ' + authBadge + '</td>' +
            '<td>' + st + '</td>' +
            '<td class="mono"><div>Start: ' + esc(boot) + '</div><div class="sub">Ping: ' + esc(last) + '</div></td>' +
            '<td><button class="btn-warn btn-sm" type="button" data-action="ota-dev" data-dev="' + esc(d.deviceId) + '">Wymuś OTA</button></td>' +
          '</tr>';
        }).join("") +
        '</tbody></table>';
    }

    async function sendAdminCommand(targetDeviceId, commandType, payload) {
      const out = await apiFetch("/api/admin/command", {
        method: "POST",
        body: JSON.stringify({ targetDeviceId, commandType, payload: payload || {} })
      });
      if (!out) return;
      if (out.res.ok && out.data.ok) {
        notify("Wysłano komendę " + commandType + " do " + targetDeviceId + ".", false);
      } else {
        notify(out.data.error || "Błąd wysyłania komendy.", true);
      }
    }

    async function loadReports() {
      const [brOut, zcOut] = await Promise.all([
        apiFetch("/api/admin/block-reports"),
        apiFetch("/api/admin/zcord-reports")
      ]);
      if (brOut && brOut.res.ok && brOut.data.ok) {
        const list = Array.isArray(brOut.data.reports) ? brOut.data.reports : [];
        $("blockReportsCount").textContent = String(list.length);
        $("blockReportsTable").innerHTML = list.length === 0
          ? '<div class="empty">Brak zgłoszeń bloklisty.</div>'
          : '<table><thead><tr><th>Data</th><th>Kategoria</th><th>Domena / URL</th><th>Opis</th><th>Urządzenie</th></tr></thead><tbody>' +
            list.map((r) => '<tr><td class="mono">' + esc(fmtDateTime(r.createdAtUtc)) + '</td>' +
              '<td><span class="badge">' + esc(r.category || "OTHER") + '</span></td>' +
              '<td class="mono">' + esc(r.domain || r.url || r.serviceName || "—") + '</td>' +
              '<td>' + esc(r.note || r.reason || "—") + '</td>' +
              '<td class="mono sub">' + esc(r.deviceId || r.reporterStation || r.ip || "—") + '</td></tr>').join("") +
            '</tbody></table>';
      }
      if (zcOut && zcOut.res.ok && zcOut.data.ok) {
        const list = Array.isArray(zcOut.data.reports) ? zcOut.data.reports : [];
        $("zcordReportsCount").textContent = String(list.length);
        $("zcordReportsTable").innerHTML = list.length === 0
          ? '<div class="empty">Brak zgłoszeń ZCord.</div>'
          : '<table><thead><tr><th>Data</th><th>Kanał</th><th>Zgłaszający</th><th>Powód</th><th>ID wiadomości</th></tr></thead><tbody>' +
            list.map((r) => '<tr><td class="mono">' + esc(fmtDateTime(r.createdAtUtc)) + '</td>' +
              '<td class="mono">' + esc(r.channelId || "—") + '</td>' +
              '<td>' + esc(r.reporterNick || "—") + '</td>' +
              '<td>' + esc(r.reason || "—") + '</td>' +
              '<td class="mono sub">' + esc(r.messageId || "—") + '</td></tr>').join("") +
            '</tbody></table>';
      }
    }

    function renderAuditTable() {
      let list = lastAuditEntries;
      if (auditFilter === "critical") {
        list = list.filter((e) => e.severity === "critical" || String(e.action || "").includes("TAMPER") || String(e.action || "").includes("SUSPICIOUS"));
      } else if (auditFilter === "auth") {
        list = list.filter((e) => String(e.action || "").includes("LOGIN") || String(e.action || "").includes("LOGOUT"));
      } else if (auditFilter === "admin") {
        list = list.filter((e) => ["APPEAL_APPROVED", "APPEAL_REJECTED", "WHITELIST_REVOKED", "ROOM_ADDED", "ROOM_DELETED", "ADMIN_COMMAND", "ADMIN_GRANT"].includes(String(e.action || "")));
      } else if (auditFilter === "exams_fleet") {
        list = list.filter((e) => String(e.action || "").includes("EXAM") || String(e.action || "").includes("DEVICE"));
      }

      if (list.length === 0) {
        $("auditTable").innerHTML = '<div class="empty">Brak wpisów w dzienniku audytu dla wybranego filtra.</div>';
        return;
      }

      $("auditTable").innerHTML = '<table><thead><tr><th>Czas UTC/Lokalny</th><th>Poziom</th><th>Akcja</th><th>Aktor</th><th>Cel</th><th>IP</th><th>Szczegóły</th></tr></thead><tbody>' +
        list.map((e) => {
          const isTamper = String(e.action || "").includes("TAMPER");
          const sev = String(e.severity || "info").toLowerCase();
          const rowCls = (sev === "critical" || isTamper) ? "row-critical" : (sev === "warn" ? "row-warn" : "");
          const sevBadge = (sev === "critical" || isTamper)
            ? '<span class="badge badge-danger">' + (isTamper ? "TAMPER" : "CRITICAL") + '</span>'
            : (sev === "warn" ? '<span class="badge badge-warn">WARN</span>' : '<span class="badge badge-ok">INFO</span>');
          return '<tr class="' + rowCls + '">' +
            '<td class="mono" style="white-space:nowrap;">' + esc(fmtDateTime(e.timestampUtc)) + '</td>' +
            '<td>' + sevBadge + '</td>' +
            '<td class="mono"><strong>' + esc(e.action || "EVENT") + '</strong></td>' +
            '<td>' + esc(e.actor || "system") + '</td>' +
            '<td class="mono">' + esc(e.target || "—") + '</td>' +
            '<td class="mono sub">' + esc(e.ip || "—") + '</td>' +
            '<td>' + esc(e.detail || "") + '</td>' +
          '</tr>';
        }).join("") +
        '</tbody></table>';
    }

    async function loadAuditLog() {
      const out = await apiFetch("/api/admin/audit-log");
      if (!out) return;
      if (!out.res.ok || !out.data.ok) { notify(out.data.error || "Błąd ładowania dziennika audytu.", true); return; }
      const encLabel = String(out.data.encryption || "AES-256-GCM (ENC1)");
      const isEnc = Boolean(out.data.dbEncryptedAtRest);
      $("encBadge").textContent = "D1 " + encLabel;
      $("encBadge").className = "badge " + (isEnc ? "badge-ok" : "badge-warn");
      $("auditEncBadge").textContent = "D1 " + encLabel;
      $("auditEncBadge").className = "badge " + (isEnc ? "badge-ok" : "badge-warn");
      $("auditKpiEnc").textContent = encLabel;

      const entries = Array.isArray(out.data.entries) ? out.data.entries : [];
      lastAuditEntries = entries;
      $("auditKpiTotal").textContent = String(entries.length);
      $("auditKpiTamper").textContent = String(entries.filter((e) => String(e.action || "").includes("TAMPER")).length);
      $("auditKpiFails").textContent = String(entries.filter((e) => String(e.action || "").includes("FAIL") || String(e.action || "").includes("BLOCKED") || String(e.action || "").includes("REPLAY")).length);
      renderAuditTable();
    }

    // Delegated click handler (zero inline onclick XSS/escaping issues)
    document.addEventListener("click", (ev) => {
      const btn = ev.target.closest("button[data-action]");
      if (!btn) return;
      const act = btn.getAttribute("data-action");
      if (act === "decide-appeal") {
        decideAppeal(btn.getAttribute("data-id") || "", btn.getAttribute("data-decision") || "reject");
      } else if (act === "revoke-wl") {
        revokeWhitelist(btn.getAttribute("data-key") || "");
      } else if (act === "delete-room") {
        deleteRoom(btn.getAttribute("data-room") || "");
      } else if (act === "ota-dev") {
        sendAdminCommand(btn.getAttribute("data-dev") || "", "admin_ota_update", {});
      }
    });

    document.querySelectorAll(".tab-btn").forEach((b) => {
      b.addEventListener("click", () => switchTab(b.getAttribute("data-tab")));
    });
    document.querySelectorAll("#auditFilterPills .pill-btn").forEach((b) => {
      b.addEventListener("click", () => {
        auditFilter = b.getAttribute("data-audit-filter") || "all";
        document.querySelectorAll("#auditFilterPills .pill-btn").forEach((x) => x.classList.toggle("active", x === b));
        renderAuditTable();
      });
    });

    $("loginBtn").addEventListener("click", doLogin);
    $("totpInput").addEventListener("keydown", (e) => { if (e.key === "Enter") doLogin(); });
    $("logoutBtn").addEventListener("click", () => doLogout());
    $("refreshAppealsBtn").addEventListener("click", loadAppealsAndWhitelist);
    $("refreshWhitelistBtn").addEventListener("click", loadAppealsAndWhitelist);
    $("addRoomBtn").addEventListener("click", addRoom);
    $("newRoomInput").addEventListener("keydown", (e) => { if (e.key === "Enter") addRoom(); });
    $("refreshFleetBtn").addEventListener("click", loadFleet);
    $("otaAllBtn").addEventListener("click", () => sendAdminCommand("ALL", "admin_ota_update", {}));
    $("sendCmdBtn").addEventListener("click", () => {
      const target = $("cmdTargetSelect").value || "ALL";
      const type = $("cmdTypeSelect").value;
      const text = $("cmdTextInput").value.trim();
      const payload = type === "admin_open" ? { url: text } : (type === "admin_message" ? { message: text, title: "Administrator ZSA" } : {});
      sendAdminCommand(target, type, payload);
      $("cmdTextInput").value = "";
    });
    $("refreshReportsBtn").addEventListener("click", loadReports);
    $("refreshAuditBtn").addEventListener("click", loadAuditLog);
  </script>
</body>
</html>`;
}

// ============================================================================
// 4. Cloud Account Database + Avatar + Unlink + Per-User 2FA
// ============================================================================

async function handleAccountSync(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash || body.accountHash);
  const deviceId = String(body.deviceId || "").trim();
  const deviceName = String(body.deviceName || "Stanowisko ZSA").trim();
  if (!librusHash || !deviceId) {
    return jsonResponse(
      { ok: false, error: "Wymagane prawidłowe pola: librusHash (hex 16-64 znaków) oraz deviceId." },
      400
    );
  }

  const acct = await getCloudAccount(env, librusHash);
  if (typeof body.optIn === "boolean") {
    acct.optIn = body.optIn;
  }
  if (body.studentName) {
    acct.studentName = String(body.studentName).trim().slice(0, 120);
  }
  if (body.className) {
    acct.className = String(body.className).trim().slice(0, 40);
  }
  if (body.nickname !== undefined) {
    const rawNick = String(body.nickname ?? "").trim();
    if (rawNick === "") {
      acct.nickname = "";
    } else {
      const cleanedNick = sanitizeNickname(rawNick);
      if (cleanedNick) {
        acct.nickname = cleanedNick;
      }
    }
  }

  // Merge local coins (never decrease)
  if (Number.isFinite(Number(body.localCoins))) {
    acct.coins = Math.max(acct.coins || 0, Math.floor(Number(body.localCoins)));
  }

  // Merge local inventory (union of strings/items)
  if (Array.isArray(body.localInventory)) {
    const merged = new Set([...(acct.inventory || [])]);
    for (const item of body.localInventory) {
      if (typeof item === "string" && item.trim()) {
        merged.add(item.trim());
      }
    }
    acct.inventory = Array.from(merged).slice(0, 200);
  }

  // Server KV is the sole source of truth for subscription, zsendPro, trialUsed and serverGrants.
  // Never allow client payload to overwrite paid tiers, zsendPro, trialUsed, or grants upward.

  const planId = PLAN_LIMITS[acct.planId] ? acct.planId : "free";
  const limits = PLAN_LIMITS[planId];
  const nowIso = new Date().toISOString();

  const existing = acct.boundDevices.find((d) => d.deviceId === deviceId);
  if (existing) {
    existing.deviceName = deviceName;
    existing.lastSeenAt = nowIso;
  } else {
    if (acct.boundDevices.length >= limits.maxDevices) {
      return jsonResponse(
        {
          ok: false,
          limitExceeded: true,
          planId,
          maxDevices: limits.maxDevices,
          boundDevices: acct.boundDevices,
          devices: acct.boundDevices,
          message: `Przekroczono limit urządzeń dla planu ${planId.toUpperCase()} (${limits.maxDevices}). Odepnij stare stanowisko w zakładce Moje Urządzenia.`
        },
        409
      );
    }
    acct.boundDevices.push({
      deviceId,
      deviceName,
      firstSeenAt: nowIso,
      lastSeenAt: nowIso
    });
  }

  const grantedCoins = acct.bonusCoins || 0;
  const grantedOne = acct.bonusTrollOneCredits || 0;
  const grantedAll = acct.bonusTrollAllCredits || 0;
  if (grantedCoins > 0) {
    acct.coins = (acct.coins || 0) + grantedCoins;
  }
  acct.bonusCoins = 0;
  acct.bonusTrollOneCredits = 0;
  acct.bonusTrollAllCredits = 0;

  await saveCloudAccount(env, librusHash, acct);

  const twoFa = await getUser2faRecord(env, librusHash);
  const twoFactorEnabled = Boolean(twoFa && twoFa.enabled);
  const verifiedDevices = Array.isArray(twoFa?.verifiedDevices) ? twoFa.verifiedDevices : [];
  const requiresTwoFactor = twoFactorEnabled && !verifiedDevices.includes(deviceId);

  const standaloneZsendProActive = Boolean(
    acct.zsendPro &&
      (!acct.zsendProExpiresAtUtc || Date.parse(acct.zsendProExpiresAtUtc) > Date.now())
  );
  const hasZsendPro = Boolean(limits.zsendPro || standaloneZsendProActive);
  const effectiveZsendProPlan = limits.zsendPro ? planId : (standaloneZsendProActive ? (acct.zsendProPlan || "zsend_pro_monthly") : null);
  const effectiveZsendProExpires = limits.zsendPro
    ? (acct.subscriptionExpiresAtUtc || null)
    : (standaloneZsendProActive ? (acct.zsendProExpiresAtUtc || null) : null);

  const effectiveZcord = computeEffectiveZcordTier(acct);

  return jsonResponse({
    ok: true,
    account: {
      librusHash: acct.librusHash,
      studentName: acct.studentName,
      nickname: acct.nickname || "",
      className: acct.className,
      planId,
      zsendPro: hasZsendPro,
      zsendProPlan: effectiveZsendProPlan,
      zsendProExpiresAtUtc: effectiveZsendProExpires,
      zcordTier: effectiveZcord.tier,
      zcordExpiresAt: effectiveZcord.expiresAt,
      trialUsed: Boolean(acct.trialUsed),
      trialExpiresAt: acct.trialExpiresAt || null,
      coins: acct.coins,
      inventory: acct.inventory,
      optIn: acct.optIn,
      updatedAtUtc: acct.updatedAtUtc
    },
    nickname: acct.nickname || "",
    zcordTier: effectiveZcord.tier,
    zcordExpiresAt: effectiveZcord.expiresAt,
    trialUsed: Boolean(acct.trialUsed),
    trialExpiresAt: acct.trialExpiresAt || null,
    twoFactorEnabled,
    requiresTwoFactor,
    avatarDataUrl: acct.avatarDataUrl || null,
    boundDevices: acct.boundDevices,
    serverSubscription: {
      planId,
      maxDevices: limits.maxDevices,
      hasTrollImmunity: limits.immunity,
      zsendPro: hasZsendPro,
      zsendProPlan: effectiveZsendProPlan,
      zsendProExpiresAtUtc: effectiveZsendProExpires,
      zcordTier: effectiveZcord.tier,
      zcordExpiresAt: effectiveZcord.expiresAt,
      expiresAtUtc: acct.subscriptionExpiresAtUtc || null
    },
    serverGrants: acct.serverGrants || [],
    // v8 backwards-compatible fields
    planId,
    maxDevices: limits.maxDevices,
    hasTrollImmunity: limits.immunity,
    zsendPro: hasZsendPro,
    devices: acct.boundDevices,
    grantedCoins,
    grantedTrollOneCredits: grantedOne,
    grantedTrollAllCredits: grantedAll
  });
}

async function handleAccountTrial(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash || body.accountHash);
  if (!librusHash) {
    return jsonResponse(
      { ok: false, error: "Wymagane prawidłowe pole librusHash (hex 16-64 znaków)." },
      400
    );
  }

  const acct = await getCloudAccount(env, librusHash);
  if (acct.trialUsed) {
    return jsonResponse(
      {
        ok: false,
        error: "Jednorazowy okres próbny 10 min został już wykorzystany na tym koncie."
      },
      409
    );
  }

  const nowMs = Date.now();
  acct.trialUsed = true;
  acct.trialStartedAt = new Date(nowMs).toISOString();
  acct.trialExpiresAt = new Date(nowMs + 10 * 60_000).toISOString();
  await saveCloudAccount(env, librusHash, acct);

  return jsonResponse({
    ok: true,
    trialExpiresAt: acct.trialExpiresAt
  });
}

async function handleAccountAvatar(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash);
  const avatarDataUrl = body.avatarDataUrl == null ? "" : String(body.avatarDataUrl).trim();
  if (!librusHash) {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole librusHash (hex 16-64 znaków)." }, 400);
  }

  if (avatarDataUrl) {
    if (!/^data:image\/(png|jpeg|jpg|webp|gif);base64,[A-Za-z0-9+/=]+$/i.test(avatarDataUrl)) {
      return jsonResponse({ ok: false, error: "Nieprawidłowy format avatarDataUrl (wymagany data:image/...;base64,...)." }, 400);
    }
    const byteLen = new TextEncoder().encode(avatarDataUrl).length;
    if (byteLen > MAX_AVATAR_BYTES) {
      return jsonResponse({ ok: false, error: "Awatar przekracza maksymalny rozmiar 90 KB." }, 413);
    }
  }

  const acct = await getCloudAccount(env, librusHash);
  acct.avatarDataUrl = avatarDataUrl || null;
  await saveCloudAccount(env, librusHash, acct);

  return jsonResponse({
    ok: true,
    avatarDataUrl: acct.avatarDataUrl
  });
}

async function handleAccountUnlinkDevice(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash);
  const deviceId = String(body.deviceId || "").trim();
  if (!librusHash || !deviceId) {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pola: librusHash (hex 16-64 znaków) oraz deviceId." }, 400);
  }

  const acct = await getCloudAccount(env, librusHash);
  const before = acct.boundDevices.length;
  acct.boundDevices = acct.boundDevices.filter((d) => d.deviceId !== deviceId);
  const removed = acct.boundDevices.length < before;
  await saveCloudAccount(env, librusHash, acct);

  const twoFa = await getUser2faRecord(env, librusHash);
  if (twoFa && Array.isArray(twoFa.verifiedDevices) && twoFa.verifiedDevices.includes(deviceId)) {
    twoFa.verifiedDevices = twoFa.verifiedDevices.filter((id) => id !== deviceId);
    await saveUser2faRecord(env, librusHash, twoFa);
  }

  return jsonResponse({
    ok: true,
    removed,
    boundDevices: acct.boundDevices
  });
}

function generateRecoveryCodes(count = 4) {
  const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
  const codes = [];
  for (let i = 0; i < count; i++) {
    const bytes = new Uint8Array(8);
    crypto.getRandomValues(bytes);
    let raw = "";
    for (let j = 0; j < 8; j++) {
      raw += alphabet[bytes[j] % alphabet.length];
    }
    codes.push(`${raw.slice(0, 4)}-${raw.slice(4, 8)}`);
  }
  return codes;
}

async function handleAccount2faSetup(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash);
  if (!librusHash) {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole librusHash (hex 16-64 znaków)." }, 400);
  }

  const existing = await getUser2faRecord(env, librusHash);
  const secret = generateBase32Secret(20); // 160-bit Base32
  const recoveryCodes = generateRecoveryCodes(4);
  const recoveryHashes = await Promise.all(
    recoveryCodes.map((c) => sha256Hex(c.replace(/[^A-Z0-9]/gi, "").toUpperCase()))
  );

  const record = {
    enabled: Boolean(existing?.enabled),
    secret: existing?.secret || null,
    recoveryHashes: Array.isArray(existing?.recoveryHashes) ? existing.recoveryHashes : [],
    verifiedDevices: Array.isArray(existing?.verifiedDevices) ? existing.verifiedDevices : [],
    pendingSecret: secret,
    pendingRecoveryHashes: recoveryHashes,
    updatedAtUtc: new Date().toISOString()
  };
  await saveUser2faRecord(env, librusHash, record);

  const labelName = String(body.studentName || librusHash.slice(0, 12)).trim();
  const otpauthUrl = `otpauth://totp/ZSA_OS:${encodeURIComponent(labelName)}?secret=${secret}&issuer=ZSA_OS&algorithm=SHA1&digits=6&period=30`;

  return jsonResponse({
    ok: true,
    secret,
    otpauthUrl,
    otpAuthUri: otpauthUrl,
    recoveryCodes
  });
}

async function handleAccount2faConfirm(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash);
  const code = String(body.code || "").replace(/\s+/g, "");
  const deviceId = String(body.deviceId || "").trim();
  if (!librusHash || !code) {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pola: librusHash (hex 16-64 znaków) oraz code." }, 400);
  }

  const rlKey = `ratelimit:user_2fa:${librusHash}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    return jsonResponse(
      { ok: false, error: `Zbyt wiele nieudanych prób 2FA. Spróbuj ponownie za ${rl.retryAfterSec}s.` },
      429
    );
  }

  const record = await getUser2faRecord(env, librusHash);
  if (!record || !record.pendingSecret) {
    return jsonResponse({ ok: false, error: "Brak oczekującej konfiguracji 2FA. Wywołaj najpierw /api/account/2fa/setup." }, 400);
  }

  const check = await verifyTotpCode(record.pendingSecret, code);
  if (!check.valid) {
    const fail = await recordFailedAttempt(env, rlKey);
    return jsonResponse(
      { ok: false, error: fail.blocked ? "Zbyt wiele błędnych kodów. Blokada 15 min." : "Nieprawidłowy kod TOTP." },
      fail.blocked ? 429 : 401
    );
  }

  const replayKey = `used_totp:user:${librusHash}:${check.step}`;
  const replay = await checkAndMarkTotpReplay(env, replayKey, 120);
  if (replay.replayed) {
    return jsonResponse({ ok: false, error: "Ten kod TOTP został już użyty." }, 401);
  }

  const verifiedDevices = new Set(Array.isArray(record.verifiedDevices) ? record.verifiedDevices : []);
  if (deviceId) verifiedDevices.add(deviceId);

  const updated = {
    enabled: true,
    secret: record.pendingSecret,
    recoveryHashes: record.pendingRecoveryHashes || [],
    verifiedDevices: Array.from(verifiedDevices),
    pendingSecret: null,
    pendingRecoveryHashes: null,
    enabledAtUtc: new Date().toISOString(),
    updatedAtUtc: new Date().toISOString()
  };
  await saveUser2faRecord(env, librusHash, updated);
  await clearRateLimit(env, rlKey, rl);

  return jsonResponse({
    ok: true,
    twoFactorEnabled: true
  });
}

async function verifyUser2faCredential(env, librusHash, record, codeRaw, recoveryRaw) {
  const code = String(codeRaw || "").trim();
  const recoveryCandidate = String(recoveryRaw || (code.includes("-") ? code : "")).trim();

  if (recoveryCandidate) {
    const norm = recoveryCandidate.replace(/[^A-Z0-9]/gi, "").toUpperCase();
    const hash = await sha256Hex(norm);
    const hashes = Array.isArray(record.recoveryHashes) ? record.recoveryHashes : [];
    const idx = hashes.findIndex((h) => timingSafeEqualStr(h, hash));
    if (idx !== -1) {
      hashes.splice(idx, 1);
      record.recoveryHashes = hashes;
      return { ok: true, usedRecoveryCode: true };
    }
    return { ok: false, error: "Nieprawidłowy kod zapasowy." };
  }

  const check = await verifyTotpCode(record.secret, code);
  if (!check.valid) {
    return { ok: false, error: "Nieprawidłowy 6-cyfrowy kod TOTP." };
  }

  const replayKey = `used_totp:user:${librusHash}:${check.step}`;
  const replay = await checkAndMarkTotpReplay(env, replayKey, 120);
  if (replay.replayed) {
    return { ok: false, error: "Ten kod TOTP został już użyty. Poczekaj na następny kod." };
  }
  return { ok: true, usedRecoveryCode: false };
}

async function handleAccount2faVerify(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash);
  const deviceId = String(body.deviceId || "").trim();
  if (!librusHash) {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole librusHash (hex 16-64 znaków)." }, 400);
  }

  const rlKey = `ratelimit:user_2fa:${librusHash}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    return jsonResponse(
      { ok: false, error: `Zbyt wiele nieudanych prób 2FA. Spróbuj ponownie za ${rl.retryAfterSec}s.` },
      429
    );
  }

  const record = await getUser2faRecord(env, librusHash);
  if (!record || !record.enabled || !record.secret) {
    return jsonResponse({ ok: false, error: "2FA nie jest włączone dla tego konta." }, 400);
  }

  const result = await verifyUser2faCredential(env, librusHash, record, body.code, body.recoveryCode);
  if (!result.ok) {
    const fail = await recordFailedAttempt(env, rlKey);
    return jsonResponse(
      { ok: false, error: fail.blocked ? "Zbyt wiele błędnych prób 2FA. Blokada 15 min." : result.error },
      fail.blocked ? 429 : 401
    );
  }

  if (deviceId) {
    const set = new Set(Array.isArray(record.verifiedDevices) ? record.verifiedDevices : []);
    set.add(deviceId);
    record.verifiedDevices = Array.from(set);
  }
  record.updatedAtUtc = new Date().toISOString();
  await saveUser2faRecord(env, librusHash, record);
  await clearRateLimit(env, rlKey, rl);

  return jsonResponse({
    ok: true,
    verified: true,
    usedRecoveryCode: result.usedRecoveryCode,
    remainingRecoveryCodes: (record.recoveryHashes || []).length
  });
}

async function handleAccount2faDisable(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body.librusHash);
  if (!librusHash) {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole librusHash (hex 16-64 znaków)." }, 400);
  }

  const rlKey = `ratelimit:user_2fa:${librusHash}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    return jsonResponse(
      { ok: false, error: `Zbyt wiele nieudanych prób 2FA. Spróbuj ponownie za ${rl.retryAfterSec}s.` },
      429
    );
  }

  const record = await getUser2faRecord(env, librusHash);
  if (!record || !record.enabled || !record.secret) {
    return jsonResponse({ ok: true, twoFactorEnabled: false });
  }

  const result = await verifyUser2faCredential(env, librusHash, record, body.code, body.recoveryCode);
  if (!result.ok) {
    const fail = await recordFailedAttempt(env, rlKey);
    return jsonResponse(
      { ok: false, error: fail.blocked ? "Zbyt wiele błędnych prób 2FA. Blokada 15 min." : result.error },
      fail.blocked ? 429 : 401
    );
  }

  if (env.ZSA_KV) {
    await env.ZSA_KV.delete(`account_2fa:${librusHash}`);
  }
  await clearRateLimit(env, rlKey, rl);

  return jsonResponse({
    ok: true,
    twoFactorEnabled: false
  });
}

// ============================================================================
// Existing v8 Handlers (Stripe Webhook, License Verify, Troll Send/Poll)
// ============================================================================

function extractStripePriceIds(obj, meta) {
  const ids = [];
  if (meta && typeof meta === "object") {
    if (meta.priceId) ids.push(String(meta.priceId).trim());
    if (meta.price_id) ids.push(String(meta.price_id).trim());
  }
  const addItems = (arr) => {
    if (!Array.isArray(arr)) return;
    for (const item of arr) {
      if (!item || typeof item !== "object") continue;
      if (item.price?.id) ids.push(String(item.price.id).trim());
      if (typeof item.price === "string") ids.push(item.price.trim());
      if (item.pricing?.price_details?.price) ids.push(String(item.pricing.price_details.price).trim());
      if (item.plan?.id) ids.push(String(item.plan.id).trim());
    }
  };
  if (obj && typeof obj === "object") {
    addItems(obj.line_items?.data);
    addItems(obj.lines?.data);
    addItems(obj.items?.data);
    if (obj.plan?.id) ids.push(String(obj.plan.id).trim());
  }
  return ids;
}

function resolveZcordPlanFromStripe(meta, obj) {
  const metaPlan = String(meta?.planId || meta?.plan || "").trim().toLowerCase();
  if (metaPlan && ZCORD_PLAN_MAP[metaPlan]) {
    return ZCORD_PLAN_MAP[metaPlan];
  }
  const priceIds = extractStripePriceIds(obj, meta);
  for (const pid of priceIds) {
    if (STRIPE_ZCORD_PRICE_MAP[pid]) {
      return STRIPE_ZCORD_PRICE_MAP[pid];
    }
  }
  return null;
}

async function handleStripeWebhook(request, env) {
  const rawBody = await request.text();
  const sigHeader = request.headers.get("Stripe-Signature") || "";
  const validSig = await verifyStripeSignature(rawBody, sigHeader, env.STRIPE_WEBHOOK_SECRET || "");
  if (!validSig) {
    return jsonResponse({ ok: false, error: "Nieprawidłowy podpis Stripe-Signature." }, 400);
  }

  let evt;
  try {
    evt = JSON.parse(rawBody);
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON zdarzenia Stripe." }, 400);
  }

  const eventType = evt.type || "";
  const obj = evt.data?.object || {};
  const meta = obj.metadata || {};
  const accountHash = String(meta.account_hash || obj.client_reference_id || "").trim();

  if (eventType === "checkout.session.completed" || eventType === "invoice.paid") {
    const productKind = String(meta.kind || "plan").toLowerCase();

    if (productKind === "coins") {
      const coins = Number(meta.coins || 500);
      if (accountHash) {
        const acct = await getCloudAccount(env, accountHash);
        acct.bonusCoins = (acct.bonusCoins || 0) + coins;
        await saveCloudAccount(env, accountHash, acct);
      }
      return jsonResponse({ ok: true, grantedCoins: coins });
    }

    if (productKind === "troll") {
      const targetMode = String(meta.target_mode || "one").toLowerCase();
      if (accountHash) {
        const acct = await getCloudAccount(env, accountHash);
        if (targetMode === "all") {
          acct.bonusTrollAllCredits = (acct.bonusTrollAllCredits || 0) + 1;
        } else {
          acct.bonusTrollOneCredits = (acct.bonusTrollOneCredits || 0) + 1;
        }
        await saveCloudAccount(env, accountHash, acct);
      }
      return jsonResponse({ ok: true, grantedTrollCredit: targetMode });
    }

    const zcordPlan = resolveZcordPlanFromStripe(meta, obj);
    if (zcordPlan) {
      const zcordExpiresAt = new Date(Date.now() + zcordPlan.days * 86400_000).toISOString();
      if (accountHash) {
        const acct = await getCloudAccount(env, accountHash);
        acct.zcordTier = zcordPlan.tier;
        acct.zcordPlan = zcordPlan.planId;
        acct.zcordExpiresAt = zcordExpiresAt;
        await saveCloudAccount(env, accountHash, acct);
      }
      return jsonResponse({
        ok: true,
        planId: zcordPlan.planId,
        zcordTier: zcordPlan.tier,
        zcordExpiresAt
      });
    }

    const rawPlan = String(meta.planId || meta.plan || "").trim().toLowerCase();
    if (rawPlan === "zsend_pro_monthly" || rawPlan === "zsend_pro_annual") {
      const days = rawPlan === "zsend_pro_annual" ? 365 : 30;
      const expiresAtUtc = new Date(Date.now() + days * 86400_000).toISOString();
      if (accountHash) {
        const acct = await getCloudAccount(env, accountHash);
        acct.zsendPro = true;
        acct.zsendProPlan = rawPlan;
        acct.zsendProExpiresAtUtc = expiresAtUtc;
        await saveCloudAccount(env, accountHash, acct);
      }
      return jsonResponse({ ok: true, planId: rawPlan, zsendPro: true, expiresAtUtc });
    }

    const planId = [
      "monthly",
      "annual",
      "max",
      "max_monthly",
      "max_annual",
      "ultra_monthly",
      "ultra_annual",
      "ultra"
    ].includes(rawPlan)
      ? (rawPlan === "ultra" ? "ultra_annual" : rawPlan === "max" ? "max_annual" : rawPlan)
      : "monthly";
    const days = ["annual", "max_annual", "ultra_annual"].includes(planId) ? 365 : 30;
    const expiryToken = formatExpiryYyyyMmDd(days);

    let issuedKey = null;
    if (env.ZSA_ECDSA_PRIVATE_KEY_PEM) {
      issuedKey = await signZsaLicenseKey(planId.toUpperCase(), expiryToken, env.ZSA_ECDSA_PRIVATE_KEY_PEM);
      if (env.ZSA_KV) {
        await env.ZSA_KV.put(
          `lic:${issuedKey}`,
          JSON.stringify({
            planId,
            accountHash,
            stripeEventId: evt.id,
            issuedAt: new Date().toISOString(),
            revoked: false
          })
        );
      }
    }

    if (accountHash) {
      const acct = await getCloudAccount(env, accountHash);
      acct.planId = planId;
      acct.subscriptionExpiresAtUtc = new Date(Date.now() + days * 86400_000).toISOString();
      await saveCloudAccount(env, accountHash, acct);
    }

    return jsonResponse({ ok: true, planId, licenseIssued: Boolean(issuedKey) });
  }

  if (eventType === "customer.subscription.deleted" && accountHash) {
    const acct = await getCloudAccount(env, accountHash);
    const deletedZcord = resolveZcordPlanFromStripe(meta, obj);
    if (deletedZcord) {
      acct.zcordTier = "free";
      acct.zcordPlan = null;
      acct.zcordExpiresAt = null;
      await saveCloudAccount(env, accountHash, acct);
      return jsonResponse({ ok: true, zcordDowngraded: true });
    }
    if (acct.planId !== "ultra") {
      acct.planId = "free";
      acct.subscriptionExpiresAtUtc = null;
      await saveCloudAccount(env, accountHash, acct);
    }
    return jsonResponse({ ok: true, downgraded: acct.planId === "free" });
  }

  return jsonResponse({ ok: true, ignored: eventType });
}

async function handleLicenseVerify(url, env) {
  const key = (url.searchParams.get("key") || "").trim();
  if (!key) {
    return jsonResponse({ valid: false, message: "Brak parametru key." }, 400);
  }

  if (env.ZSA_KV) {
    const stored = await env.ZSA_KV.get(`lic:${key}`);
    if (stored) {
      try {
        const parsed = JSON.parse(stored);
        if (parsed.revoked) {
          return jsonResponse({ valid: false, message: "Klucz licencyjny został unieważniony." }, 403);
        }
      } catch {
        // ignore
      }
    }
  }

  const result = await verifyZsaLicenseKey(key, env.ZSA_ECDSA_PUBLIC_KEY_PEM || "");
  return jsonResponse(result, result.valid ? 200 : 400);
}

async function handleTrollSend(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const senderHash = String(body.senderHash || "").trim();
  const targetMode = String(body.targetMode || "one").toLowerCase();
  const trollType = String(body.trollType || "meme_5m").trim();
  const requestedTargetHash = String(body.targetHash || "").trim();

  if (!senderHash) {
    return jsonResponse({ ok: false, error: "Brak senderHash." }, 400);
  }

  const sender = await getCloudAccount(env, senderHash);
  const planId = PLAN_LIMITS[sender.planId] ? sender.planId : "free";
  const limits = PLAN_LIMITS[planId];

  const nowMs = Date.now();
  const fiveHoursAgo = nowMs - 5 * 3600_000;
  const weekAgo = nowMs - 7 * 86400_000;
  sender.trollTimestamps = (sender.trollTimestamps || []).filter((ts) => ts >= weekAgo);
  const used5h = sender.trollTimestamps.filter((ts) => ts >= fiveHoursAgo).length;
  const usedWeekly = sender.trollTimestamps.length;

  let usedPaidCredit = false;
  if (targetMode === "all") {
    if (sender.bonusTrollAllCredits > 0) {
      sender.bonusTrollAllCredits--;
      usedPaidCredit = true;
    } else if (!limits.canAll || used5h >= limits.troll5h || usedWeekly >= limits.trollWeekly) {
      return jsonResponse(
        {
          ok: false,
          error: "Masowy trolling wszystkich PC wymaga pakietu ZSA ULTRA lub jednorazowego kredytu Troll ALL."
        },
        403
      );
    }
  } else {
    if (used5h >= limits.troll5h || usedWeekly >= limits.trollWeekly) {
      if (sender.bonusTrollOneCredits > 0) {
        sender.bonusTrollOneCredits--;
        usedPaidCredit = true;
      } else {
        return jsonResponse(
          {
            ok: false,
            error: "Wyczerpano limit trollingów (5h/tydzień). Dokup kredyt w ZSA Pay lub przejdź na wyższy pakiet."
          },
          429
        );
      }
    }
  }

  let candidateHashes = [];
  if (requestedTargetHash) {
    candidateHashes = [requestedTargetHash];
  } else if (env.ZSA_KV) {
    const idxRaw = await env.ZSA_KV.get("accounts:index");
    try {
      candidateHashes = idxRaw ? JSON.parse(idxRaw) : [];
    } catch {
      candidateHashes = [];
    }
  }

  const deliveredTo = [];
  let skippedImmune = 0;
  let skippedOptOut = 0;

  for (const hash of candidateHashes) {
    if (!hash || hash === senderHash) continue;
    const target = await getCloudAccount(env, hash);
    const targetLimits = PLAN_LIMITS[target.planId] || PLAN_LIMITS.free;
    if (targetLimits.immunity) {
      skippedImmune++;
      continue;
    }
    if (target.optIn === false) {
      skippedOptOut++;
      continue;
    }

    const trollEvent = {
      id: `troll_${nowMs}_${Math.floor(Math.random() * 100000)}`,
      trollType,
      senderLabel: String(body.senderLabel || "Anonimowy Uczeń ZSA"),
      payload: body.payload || {},
      createdAt: new Date(nowMs).toISOString()
    };

    if (env.ZSA_KV) {
      const qKey = `trollq:${hash}`;
      const existingRaw = await env.ZSA_KV.get(qKey);
      let queue = [];
      try {
        queue = existingRaw ? JSON.parse(existingRaw) : [];
      } catch {
        queue = [];
      }
      queue.push(trollEvent);
      await env.ZSA_KV.put(qKey, JSON.stringify(queue.slice(-20)), { expirationTtl: 3600 });
    }

    deliveredTo.push(hash);
    if (targetMode !== "all") {
      break;
    }
  }

  if (!usedPaidCredit) {
    sender.trollTimestamps.push(nowMs);
  }
  await saveCloudAccount(env, senderHash, sender);

  return jsonResponse({
    ok: true,
    deliveredCount: deliveredTo.length,
    skippedImmune,
    skippedOptOut
  });
}

async function handleTrollPoll(url, env) {
  const accountHash = (url.searchParams.get("accountHash") || "").trim();
  if (!accountHash) {
    return jsonResponse({ ok: false, error: "Brak parametru accountHash." }, 400);
  }

  const acct = await getCloudAccount(env, accountHash);
  const limits = PLAN_LIMITS[acct.planId] || PLAN_LIMITS.free;

  if (limits.immunity) {
    return jsonResponse({ ok: true, immune: true, events: [] });
  }
  if (acct.optIn === false) {
    return jsonResponse({ ok: true, optIn: false, events: [] });
  }

  let events = [];
  if (env.ZSA_KV) {
    const qKey = `trollq:${accountHash}`;
    const raw = await env.ZSA_KV.get(qKey);
    if (raw) {
      try {
        events = JSON.parse(raw);
      } catch {
        events = [];
      }
      await env.ZSA_KV.delete(qKey);
    }
  }

  return jsonResponse({ ok: true, immune: false, events });
}

// ============================================================================
// 5. ZET — Cross-Device File Relay (PC <-> PC & Phone <-> PC)
// ============================================================================

function sanitizeZsendFileName(rawName) {
  const base = String(rawName || "")
    .replace(/\\/g, "/")
    .split("/")
    .pop()
    .replace(/[\x00-\x1f\x7f<>:"|?*]/g, "_")
    .trim();
  return base.slice(0, 200);
}

function asciiFallbackFileName(name) {
  const safe = String(name || "plik")
    .replace(/[^\x20-\x7e]/g, "_")
    .replace(/["\\]/g, "_")
    .trim();
  return safe || "plik";
}

function generateSixDigitCode() {
  const buf = new Uint32Array(1);
  crypto.getRandomValues(buf);
  return String(100000 + (buf[0] % 900000));
}

async function handleZsendCreate(request, env) {
  if (!env.ZSA_KV) {
    return jsonResponse({ ok: false, error: "Magazyn ZSA_KV jest niedostępny." }, 500);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const fileName = sanitizeZsendFileName(body.fileName);
  if (!fileName) {
    return jsonResponse({ ok: false, error: "Wymagane pole fileName." }, 400);
  }

  const dataBase64 = typeof body.dataBase64 === "string" ? body.dataBase64.trim() : "";
  if (!dataBase64) {
    return jsonResponse({ ok: false, error: "Wymagane pole dataBase64." }, 400);
  }

  let bytes;
  try {
    bytes = base64ToBytes(dataBase64);
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowe kodowanie Base64 w polu dataBase64." }, 400);
  }

  const actualSize = bytes.byteLength;
  if (actualSize <= 0) {
    return jsonResponse({ ok: false, error: "Przesyłany plik nie może być pusty." }, 400);
  }

  const isPro = Boolean(body.isPro);
  const maxBytes = isPro ? ZSEND_PRO_MAX_BYTES : ZSEND_FREE_MAX_BYTES;
  if (actualSize > maxBytes) {
    return jsonResponse(
      {
        ok: false,
        error: isPro
          ? "Plik przekracza maksymalny rozmiar 24 MB dla pakietu ZSend PRO."
          : "Plik przekracza maksymalny rozmiar 10 MB dla wersji darmowej. Przejdź na ZSend PRO (do 24 MB)."
      },
      413
    );
  }

  const maxTtlSeconds = isPro ? ZSEND_PRO_TTL_SECONDS : ZSEND_FREE_TTL_SECONDS;
  let ttlSeconds = maxTtlSeconds;
  if (body.ttlMinutes !== undefined && body.ttlMinutes !== null && body.ttlMinutes !== "") {
    const reqMinutes = Number(body.ttlMinutes);
    if (Number.isFinite(reqMinutes) && reqMinutes > 0) {
      ttlSeconds = Math.max(60, Math.min(maxTtlSeconds, Math.floor(reqMinutes * 60)));
    }
  }

  let code = null;
  for (let attempt = 0; attempt < 12; attempt++) {
    const candidate = generateSixDigitCode();
    const existing = await env.ZSA_KV.get(`zsend_meta:${candidate}`);
    if (!existing) {
      code = candidate;
      break;
    }
  }
  if (!code) {
    return jsonResponse({ ok: false, error: "Nie udało się wygenerować unikalnego kodu. Spróbuj ponownie." }, 503);
  }

  const nowMs = Date.now();
  const createdAtUtc = new Date(nowMs).toISOString();
  const expiresAtUtc = new Date(nowMs + ttlSeconds * 1000).toISOString();
  const contentType = String(body.contentType || "application/octet-stream").trim().slice(0, 120) || "application/octet-stream";
  const senderStation = String(body.senderStation || "Urządzenie ZSA").trim().slice(0, 80);
  const encrypted = Boolean(body.encrypted);

  const meta = {
    code,
    fileName,
    contentType,
    sizeBytes: actualSize,
    encrypted,
    isPro,
    senderStation,
    createdAtUtc,
    expiresAtUtc,
    ttlSeconds
  };

  const dataSaved = await env.ZSA_KV.put(`zsend_data:${code}`, bytes.buffer, { expirationTtl: ttlSeconds });
  if (dataSaved === false) {
    return jsonResponse({ ok: false, error: "Nie udało się zapisać pliku na serwerze ZET. Spróbuj ponownie." }, 503);
  }
  const metaSaved = await env.ZSA_KV.put(`zsend_meta:${code}`, JSON.stringify(meta), { expirationTtl: ttlSeconds });
  if (metaSaved === false) {
    return jsonResponse({ ok: false, error: "Nie udało się zapisać metadanych pliku ZET. Spróbuj ponownie." }, 503);
  }

  return jsonResponse({
    ok: true,
    code,
    expiresAtUtc,
    ttlSeconds,
    shareUrl: `${new URL(request.url).origin}/send?code=${code}`
  });
}

async function handleZsendInfo(url, env) {
  if (!env.ZSA_KV) {
    return jsonResponse({ ok: false, error: "Magazyn ZSA_KV jest niedostępny." }, 500);
  }

  const code = String(url.searchParams.get("code") || "").replace(/\s+/g, "");
  if (!/^\d{6}$/.test(code)) {
    return jsonResponse({ ok: false, error: "Wymagany poprawny 6-cyfrowy kod." }, 400);
  }

  const raw = await env.ZSA_KV.get(`zsend_meta:${code}`);
  if (!raw) {
    return jsonResponse({ ok: false, error: "Nie znaleziono pliku lub kod wygasł." }, 404);
  }

  let meta;
  try {
    meta = JSON.parse(raw);
  } catch {
    return jsonResponse({ ok: false, error: "Uszkodzone metadane pliku." }, 500);
  }

  return jsonResponse({
    ok: true,
    code: meta.code,
    fileName: meta.fileName,
    contentType: meta.contentType || "application/octet-stream",
    sizeBytes: Number(meta.sizeBytes || 0),
    encrypted: Boolean(meta.encrypted),
    isPro: Boolean(meta.isPro),
    senderStation: meta.senderStation || "",
    expiresAtUtc: meta.expiresAtUtc
  });
}

async function handleZsendDownload(url, env) {
  if (!env.ZSA_KV) {
    return jsonResponse({ ok: false, error: "Magazyn ZSA_KV jest niedostępny." }, 500);
  }

  const code = String(url.searchParams.get("code") || "").replace(/\s+/g, "");
  if (!/^\d{6}$/.test(code)) {
    return jsonResponse({ ok: false, error: "Wymagany poprawny 6-cyfrowy kod." }, 400);
  }

  const metaRaw = await env.ZSA_KV.get(`zsend_meta:${code}`);
  if (!metaRaw) {
    return jsonResponse({ ok: false, error: "Nie znaleziono pliku lub kod wygasł." }, 404);
  }

  let meta;
  try {
    meta = JSON.parse(metaRaw);
  } catch {
    return jsonResponse({ ok: false, error: "Uszkodzone metadane pliku." }, 500);
  }

  const dataBuf = await env.ZSA_KV.get(`zsend_data:${code}`, "arrayBuffer");
  if (!dataBuf) {
    return jsonResponse({ ok: false, error: "Zawartość pliku wygasła lub nie istnieje." }, 404);
  }

  const format = String(url.searchParams.get("format") || "").toLowerCase();
  if (format === "json") {
    return jsonResponse({
      ok: true,
      dataBase64: bytesToBase64(new Uint8Array(dataBuf)),
      fileName: meta.fileName,
      contentType: meta.contentType || "application/octet-stream",
      sizeBytes: dataBuf.byteLength,
      encrypted: Boolean(meta.encrypted)
    });
  }

  const asciiName = asciiFallbackFileName(meta.fileName);
  const encodedName = encodeURIComponent(meta.fileName || "plik");
  return new Response(dataBuf, {
    status: 200,
    headers: corsHeaders({
      "Content-Type": meta.contentType || "application/octet-stream",
      "Content-Disposition": `attachment; filename="${asciiName}"; filename*=UTF-8''${encodedName}`,
      "Content-Length": String(dataBuf.byteLength),
      "Cache-Control": "no-store"
    })
  });
}

function renderZsendPageHtml() {
  return `<!DOCTYPE html>
<html lang="pl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1, minimum-scale=1" />
  <title>ZET — Przesyłanie plików ZSA OS 9.4.0</title>
  <style>
    :root {
      --bg: #090d1a;
      --bg2: #11182c;
      --card: #141d36;
      --border: #25335a;
      --text: #edf2ff;
      --muted: #94a6cf;
      --accent: #3b82f6;
      --accent2: #6366f1;
      --ok: #10b981;
      --warn: #f59e0b;
      --danger: #ef4444;
    }
    * { box-sizing: border-box; }
    body {
      margin: 0;
      font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif;
      background: radial-gradient(circle at top center, #18254a 0%, var(--bg) 62%);
      color: var(--text);
      min-height: 100vh;
      display: flex;
      justify-content: center;
      padding: 18px 14px 44px;
    }
    .app { width: 100%; max-width: 560px; }
    header {
      text-align: center;
      margin-bottom: 18px;
    }
    .badge {
      display: inline-flex; align-items: center; gap: 7px;
      font-size: 0.78rem; font-weight: 700; letter-spacing: 0.04em;
      padding: 5px 12px; border-radius: 999px;
      background: rgba(59,130,246,0.16); color: #93c5fd;
      border: 1px solid rgba(59,130,246,0.32);
      margin-bottom: 10px;
    }
    .dot { width: 8px; height: 8px; border-radius: 50%; background: var(--ok); box-shadow: 0 0 10px var(--ok); }
    h1 { font-size: 1.4rem; margin: 0 0 6px; letter-spacing: -0.01em; }
    .subtitle { color: var(--muted); font-size: 0.9rem; margin: 0; }
    .tabs {
      display: grid; grid-template-columns: 1fr 1fr; gap: 8px;
      background: var(--bg2); padding: 6px; border-radius: 14px;
      border: 1px solid var(--border); margin-bottom: 16px;
    }
    .tab-btn {
      border: none; border-radius: 10px; padding: 12px 10px;
      font: inherit; font-weight: 700; font-size: 0.9rem;
      background: transparent; color: var(--muted); cursor: pointer;
      transition: background .15s ease, color .15s ease;
    }
    .tab-btn.active {
      background: linear-gradient(135deg, var(--accent), var(--accent2));
      color: #ffffff;
      box-shadow: 0 6px 18px rgba(59,130,246,0.32);
    }
    .card {
      background: var(--card); border: 1px solid var(--border);
      border-radius: 18px; padding: 20px;
      box-shadow: 0 14px 36px rgba(0,0,0,0.38);
    }
    label { display: block; font-size: 0.85rem; color: var(--muted); margin-bottom: 7px; font-weight: 600; }
    input[type="text"], input[type="password"] {
      width: 100%; font: inherit; border-radius: 12px;
      border: 1px solid var(--border); background: #0c1326;
      color: var(--text); padding: 13px 14px; outline: none;
    }
    input:focus { border-color: var(--accent); box-shadow: 0 0 0 3px rgba(59,130,246,0.2); }
    .code-input {
      text-align: center; font-size: 2rem; font-weight: 800;
      letter-spacing: 0.35em; padding: 14px 10px !important;
      font-variant-numeric: tabular-nums;
    }
    .btn {
      width: 100%; border: none; border-radius: 12px; padding: 14px 16px;
      font: inherit; font-weight: 700; font-size: 1rem; cursor: pointer;
      background: linear-gradient(135deg, var(--accent), var(--accent2));
      color: #fff; margin-top: 12px;
      transition: transform .08s ease, opacity .15s ease;
    }
    .btn:hover { opacity: 0.94; }
    .btn:active { transform: scale(0.99); }
    .btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .btn-ok { background: linear-gradient(135deg, #10b981, #059669); color: #032217; }
    .btn-ghost {
      background: transparent; border: 1px solid var(--border);
      color: var(--text); font-size: 0.9rem; padding: 11px 14px;
    }
    .file-box {
      margin-top: 16px; padding: 16px; border-radius: 14px;
      background: #0d152b; border: 1px solid #22325c;
    }
    .file-name { font-weight: 700; font-size: 1.05rem; word-break: break-word; margin-bottom: 8px; }
    .meta-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; font-size: 0.84rem; color: var(--muted); }
    .meta-item strong { color: var(--text); display: block; font-size: 0.9rem; margin-top: 2px; }
    .pill {
      display: inline-block; padding: 4px 10px; border-radius: 999px;
      font-size: 0.78rem; font-weight: 700; margin-top: 10px;
    }
    .pill-enc { background: rgba(245,158,11,0.18); color: #fcd34d; }
    .pill-plain { background: rgba(16,185,129,0.16); color: #6ee7b7; }
    .dropzone {
      border: 2px dashed var(--border); border-radius: 16px;
      padding: 26px 16px; text-align: center; cursor: pointer;
      background: #0c1326; transition: border-color .15s ease, background .15s ease;
    }
    .dropzone.drag { border-color: var(--accent); background: rgba(59,130,246,0.1); }
    .dropzone-title { font-weight: 700; font-size: 1rem; margin-bottom: 4px; }
    .dropzone-sub { color: var(--muted); font-size: 0.84rem; }
    .check-row {
      display: flex; align-items: center; gap: 10px;
      margin-top: 14px; font-size: 0.9rem; color: var(--text); cursor: pointer;
    }
    .check-row input { width: 18px; height: 18px; accent-color: var(--accent); }
    .big-code-box {
      text-align: center; padding: 22px 14px; border-radius: 16px;
      background: #0b1328; border: 1px solid rgba(16,185,129,0.45);
      margin-top: 16px;
    }
    .big-code {
      font-size: 2.8rem; font-weight: 900; letter-spacing: 0.18em;
      color: #6ee7b7; font-variant-numeric: tabular-nums; margin: 8px 0;
    }
    .row2 { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; margin-top: 10px; }
    .msg { margin-top: 12px; font-size: 0.9rem; border-radius: 10px; padding: 10px 12px; }
    .msg-err { background: rgba(239,68,68,0.15); color: #fca5a5; border: 1px solid rgba(239,68,68,0.3); }
    .msg-ok { background: rgba(16,185,129,0.15); color: #6ee7b7; border: 1px solid rgba(16,185,129,0.3); }
    .field { margin-top: 12px; }
    .hidden { display: none !important; }
    footer { text-align: center; color: var(--muted); font-size: 0.78rem; margin-top: 18px; }

    ${pageStyle}
  </style>
</head>
<body>
  <div class="app">
    <header>
      <div class="brand"><span class="indeks-symbol">${zetMark}</span> ZET</div>
      <h1>Prześlij plik</h1>
      <p class="subtitle">Między telefonem a komputerem</p>
    </header>

    <div class="tabs" role="tablist">
      <button id="tabRecvBtn" class="tab-btn active" type="button">Odbierz plik</button>
      <button id="tabSendBtn" class="tab-btn" type="button">Wyślij plik</button>
    </div>

    <section id="tabRecv" class="card">
      <label for="codeInput">Wpisz 6-cyfrowy kod odbioru</label>
      <input id="codeInput" class="code-input" type="text" inputmode="numeric" maxlength="6" placeholder="000000" autocomplete="one-time-code" />
      <button id="checkBtn" class="btn" type="button">Sprawdź plik</button>

      <div id="recvMsg" class="msg hidden"></div>

      <div id="fileInfoBox" class="file-box hidden">
        <div id="fiName" class="file-name"></div>
        <div class="meta-grid">
          <div class="meta-item">Rozmiar<strong id="fiSize"></strong></div>
          <div class="meta-item">Nadawca<strong id="fiSender"></strong></div>
          <div class="meta-item">Wygasa<strong id="fiExpires"></strong></div>
          <div class="meta-item">Kod<strong id="fiCode"></strong></div>
        </div>
        <div id="fiBadge"></div>

        <div id="decryptBox" class="field hidden">
          <label for="decryptPass">Hasło szyfrowania AES-256</label>
          <input id="decryptPass" type="password" placeholder="Wpisz hasło, aby odszyfrować plik" autocomplete="off" />
        </div>

        <button id="downloadBtn" class="btn btn-ok" type="button">Pobierz plik</button>
      </div>
    </section>

    <section id="tabSend" class="card hidden">
      <div id="dropzone" class="dropzone">
        <div class="dropzone-title">Kliknij, aby wybrać plik z telefonu lub PC</div>
        <div class="dropzone-sub">Maksymalny rozmiar: 10 MB (ważność kodu: 10 minut)</div>
        <input id="fileInput" type="file" class="hidden" />
      </div>

      <div id="selectedFileBox" class="file-box hidden">
        <div id="sfName" class="file-name"></div>
        <div class="dropzone-sub" id="sfSize"></div>
      </div>

      <div class="field">
        <label for="senderName">Nazwa nadawcy (opcjonalnie)</label>
        <input id="senderName" type="text" maxlength="60" value="Telefon" placeholder="np. Telefon ucznia" />
      </div>

      <label class="check-row">
        <input id="encryptToggle" type="checkbox" />
        <span>Zaszyfruj plik hasłem w przeglądarce (AES-256-GCM)</span>
      </label>

      <div id="encryptPassBox" class="field hidden">
        <label for="encryptPass">Hasło szyfrowania AES-256</label>
        <input id="encryptPass" type="password" placeholder="Ustaw hasło dla odbiorcy" autocomplete="new-password" />
      </div>

      <button id="uploadBtn" class="btn" type="button">Wyślij i wygeneruj kod</button>

      <div id="sendMsg" class="msg hidden"></div>

      <div id="resultBox" class="big-code-box hidden">
        <div class="dropzone-sub">Wpisz ten 6-cyfrowy kod w ZSA OS na komputerze:</div>
        <div id="resultCode" class="big-code">000 000</div>
        <div id="resultExpiry" class="dropzone-sub">Kod ważny przez 10 minut</div>
        <div class="row2">
          <button id="copyCodeBtn" class="btn btn-ok" type="button" style="margin-top:0;">Kopiuj kod</button>
          <button id="copyLinkBtn" class="btn btn-ghost" type="button" style="margin-top:0;">Kopiuj link</button>
        </div>
        <button id="sendAnotherBtn" class="btn btn-ghost" type="button">Wyślij kolejny plik</button>
      </div>
    </section>

    <footer>Pliki są usuwane po wygaśnięciu kodu.</footer>
  </div>

  <script>
    const $ = (id) => document.getElementById(id);
    const MAX_FREE_BYTES = 10 * 1024 * 1024;
    let currentMeta = null;
    let selectedFile = null;
    let lastUpload = null;

    function formatBytes(bytes) {
      if (!Number.isFinite(bytes) || bytes < 1024) return (bytes || 0) + " B";
      if (bytes < 1024 * 1024) return (bytes / 1024).toFixed(1) + " KB";
      return (bytes / (1024 * 1024)).toFixed(2) + " MB";
    }

    function showMsg(el, text, isErr) {
      el.textContent = text;
      el.className = "msg " + (isErr ? "msg-err" : "msg-ok");
      el.classList.remove("hidden");
    }

    function hideMsg(el) {
      el.classList.add("hidden");
      el.textContent = "";
    }

    function switchTab(mode) {
      const recv = mode === "recv";
      $("tabRecv").classList.toggle("hidden", !recv);
      $("tabSend").classList.toggle("hidden", recv);
      $("tabRecvBtn").classList.toggle("active", recv);
      $("tabSendBtn").classList.toggle("active", !recv);
    }

    $("tabRecvBtn").addEventListener("click", () => switchTab("recv"));
    $("tabSendBtn").addEventListener("click", () => switchTab("send"));

    async function deriveAesKey(password, salt) {
      const enc = new TextEncoder();
      const baseKey = await crypto.subtle.importKey("raw", enc.encode(password), "PBKDF2", false, ["deriveKey"]);
      return crypto.subtle.deriveKey(
        { name: "PBKDF2", salt, iterations: 100000, hash: "SHA-256" },
        baseKey,
        { name: "AES-GCM", length: 256 },
        false,
        ["encrypt", "decrypt"]
      );
    }

    async function encryptBytesAes256(plainBytes, password) {
      const salt = crypto.getRandomValues(new Uint8Array(16));
      const iv = crypto.getRandomValues(new Uint8Array(12));
      const key = await deriveAesKey(password, salt);
      const cipherBuf = await crypto.subtle.encrypt({ name: "AES-GCM", iv }, key, plainBytes);
      const cipher = new Uint8Array(cipherBuf);
      const magic = new Uint8Array([0x5a, 0x53, 0x41, 0x31]); // ZSA1
      const out = new Uint8Array(4 + 16 + 12 + cipher.length);
      out.set(magic, 0);
      out.set(salt, 4);
      out.set(iv, 20);
      out.set(cipher, 32);
      return out;
    }

    async function decryptBytesAes256(packedBytes, password) {
      let offset = 0;
      if (
        packedBytes.length >= 4 &&
        packedBytes[0] === 0x5a &&
        packedBytes[1] === 0x53 &&
        packedBytes[2] === 0x41 &&
        packedBytes[3] === 0x31
      ) {
        offset = 4;
      } else if (packedBytes[0] === 0x5a && packedBytes[1] === 0x53 && packedBytes[2] === 0x4e &&
                 packedBytes[3] === 0x44 && packedBytes[4] === 1) {
        offset = 5;
      }
      if (packedBytes.length < offset + 16 + 12 + 16) {
        throw new Error("Nieprawidłowy format zaszyfrowanego pliku.");
      }
      const salt = packedBytes.slice(offset, offset + 16);
      const iv = packedBytes.slice(offset + 16, offset + 28);
      const cipher = packedBytes.slice(offset + 28);
      const key = await deriveAesKey(password, salt);
      const plainBuf = await crypto.subtle.decrypt({ name: "AES-GCM", iv }, key, cipher);
      return new Uint8Array(plainBuf);
    }

    function bytesToBase64(bytes) {
      const CHUNK = 0x8000;
      let bin = "";
      for (let i = 0; i < bytes.length; i += CHUNK) {
        bin += String.fromCharCode.apply(null, bytes.subarray(i, Math.min(i + CHUNK, bytes.length)));
      }
      return btoa(bin);
    }

    async function checkCode() {
      hideMsg($("recvMsg"));
      $("fileInfoBox").classList.add("hidden");
      currentMeta = null;

      const code = $("codeInput").value.replace(/\\D/g, "").slice(0, 6);
      $("codeInput").value = code;
      if (code.length !== 6) {
        showMsg($("recvMsg"), "Wpisz pełny 6-cyfrowy kod.", true);
        return;
      }

      $("checkBtn").disabled = true;
      $("checkBtn").textContent = "Sprawdzanie...";
      try {
        const res = await fetch("/api/zsend/info?code=" + encodeURIComponent(code));
        const data = await res.json();
        if (!res.ok || !data.ok) {
          showMsg($("recvMsg"), data.error || "Nie znaleziono pliku lub kod wygasł.", true);
          return;
        }
        currentMeta = data;
        $("fiName").textContent = data.fileName;
        $("fiSize").textContent = formatBytes(data.sizeBytes);
        $("fiSender").textContent = data.senderStation || "Urządzenie ZSA";
        $("fiCode").textContent = data.code;
        const expDate = new Date(data.expiresAtUtc);
        $("fiExpires").textContent = isNaN(expDate.getTime())
          ? data.expiresAtUtc
          : expDate.toLocaleTimeString("pl-PL", { hour: "2-digit", minute: "2-digit" });

        if (data.encrypted) {
          $("fiBadge").innerHTML = '<span class="pill pill-enc">🔒 Plik zaszyfrowany (AES-256)</span>';
          $("decryptBox").classList.remove("hidden");
          $("downloadBtn").textContent = "Odszyfruj i pobierz plik";
        } else {
          $("fiBadge").innerHTML = '<span class="pill pill-plain">✓ Gotowy do pobrania</span>';
          $("decryptBox").classList.add("hidden");
          $("downloadBtn").textContent = "Pobierz plik";
        }
        $("fileInfoBox").classList.remove("hidden");
      } catch {
        showMsg($("recvMsg"), "Błąd połączenia z serwerem ZET.", true);
      } finally {
        $("checkBtn").disabled = false;
        $("checkBtn").textContent = "Sprawdź plik";
      }
    }

    async function downloadCurrentFile() {
      if (!currentMeta) return;
      hideMsg($("recvMsg"));

      if (!currentMeta.encrypted) {
        window.location.href = "/api/zsend/download?code=" + encodeURIComponent(currentMeta.code);
        return;
      }

      const pass = $("decryptPass").value;
      if (!pass) {
        showMsg($("recvMsg"), "Wpisz hasło, aby odszyfrować plik.", true);
        return;
      }

      $("downloadBtn").disabled = true;
      $("downloadBtn").textContent = "Pobieranie i odszyfrowywanie...";
      try {
        const res = await fetch("/api/zsend/download?code=" + encodeURIComponent(currentMeta.code));
        if (!res.ok) {
          showMsg($("recvMsg"), "Nie udało się pobrać pliku (kod mógł wygasnąć).", true);
          return;
        }
        const buf = await res.arrayBuffer();
        const plain = await decryptBytesAes256(new Uint8Array(buf), pass);
        const blob = new Blob([plain], { type: currentMeta.contentType || "application/octet-stream" });
        const a = document.createElement("a");
        a.href = URL.createObjectURL(blob);
        a.download = currentMeta.fileName || "plik";
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(a.href), 5000);
        showMsg($("recvMsg"), "Plik został odszyfrowany i pobrany.", false);
      } catch {
        showMsg($("recvMsg"), "Nieprawidłowe hasło lub uszkodzony plik zaszyfrowany.", true);
      } finally {
        $("downloadBtn").disabled = false;
        $("downloadBtn").textContent = "Odszyfruj i pobierz plik";
      }
    }

    $("checkBtn").addEventListener("click", checkCode);
    $("codeInput").addEventListener("keydown", (e) => { if (e.key === "Enter") checkCode(); });
    $("downloadBtn").addEventListener("click", downloadCurrentFile);

    // Send tab logic
    function setSelectedFile(file) {
      hideMsg($("sendMsg"));
      $("resultBox").classList.add("hidden");
      if (!file) {
        selectedFile = null;
        $("selectedFileBox").classList.add("hidden");
        return;
      }
      if (file.size > MAX_FREE_BYTES) {
        selectedFile = null;
        $("selectedFileBox").classList.add("hidden");
        showMsg($("sendMsg"), "Wybrany plik jest za duży (maksymalnie 10 MB).", true);
        return;
      }
      selectedFile = file;
      $("sfName").textContent = file.name;
      $("sfSize").textContent = "Rozmiar: " + formatBytes(file.size);
      $("selectedFileBox").classList.remove("hidden");
    }

    $("dropzone").addEventListener("click", () => $("fileInput").click());
    $("fileInput").addEventListener("change", (e) => setSelectedFile(e.target.files[0]));
    $("dropzone").addEventListener("dragover", (e) => { e.preventDefault(); $("dropzone").classList.add("drag"); });
    $("dropzone").addEventListener("dragleave", () => $("dropzone").classList.remove("drag"));
    $("dropzone").addEventListener("drop", (e) => {
      e.preventDefault();
      $("dropzone").classList.remove("drag");
      if (e.dataTransfer.files && e.dataTransfer.files[0]) setSelectedFile(e.dataTransfer.files[0]);
    });

    $("encryptToggle").addEventListener("change", () => {
      $("encryptPassBox").classList.toggle("hidden", !$("encryptToggle").checked);
    });

    $("uploadBtn").addEventListener("click", async () => {
      hideMsg($("sendMsg"));
      if (!selectedFile) {
        showMsg($("sendMsg"), "Najpierw wybierz plik do wysłania.", true);
        return;
      }
      const encrypted = $("encryptToggle").checked;
      const pass = $("encryptPass").value;
      if (encrypted && !pass) {
        showMsg($("sendMsg"), "Wpisz hasło szyfrowania AES-256 lub wyłącz szyfrowanie.", true);
        return;
      }

      $("uploadBtn").disabled = true;
      $("uploadBtn").textContent = "Wysyłanie pliku...";
      try {
        const rawBuf = await selectedFile.arrayBuffer();
        let payloadBytes = new Uint8Array(rawBuf);
        if (encrypted) {
          payloadBytes = await encryptBytesAes256(payloadBytes, pass);
        }
        const dataBase64 = bytesToBase64(payloadBytes);
        const res = await fetch("/api/zsend/create", {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            fileName: selectedFile.name,
            contentType: selectedFile.type || "application/octet-stream",
            dataBase64,
            sizeBytes: payloadBytes.byteLength,
            isPro: false,
            encrypted,
            ttlMinutes: 10,
            senderStation: $("senderName").value.trim() || "Telefon"
          })
        });
        const data = await res.json();
        if (!res.ok || !data.ok) {
          showMsg($("sendMsg"), data.error || "Nie udało się wysłać pliku.", true);
          return;
        }
        lastUpload = data;
        $("resultCode").textContent = data.code.slice(0, 3) + " " + data.code.slice(3);
        const expDate = new Date(data.expiresAtUtc);
        $("resultExpiry").textContent = "Kod ważny 10 minut (do " + expDate.toLocaleTimeString("pl-PL", { hour: "2-digit", minute: "2-digit" }) + ")";
        $("resultBox").classList.remove("hidden");
        showMsg($("sendMsg"), "Plik wysłany! Wpisz kod na komputerze.", false);
      } catch {
        showMsg($("sendMsg"), "Błąd podczas wysyłania pliku.", true);
      } finally {
        $("uploadBtn").disabled = false;
        $("uploadBtn").textContent = "Wyślij i wygeneruj kod";
      }
    });

    $("copyCodeBtn").addEventListener("click", async () => {
      if (!lastUpload) return;
      try {
        await navigator.clipboard.writeText(lastUpload.code);
        showMsg($("sendMsg"), "Skopiowano kod: " + lastUpload.code, false);
      } catch {
        showMsg($("sendMsg"), "Kod: " + lastUpload.code, false);
      }
    });

    $("copyLinkBtn").addEventListener("click", async () => {
      if (!lastUpload) return;
      try {
        await navigator.clipboard.writeText(lastUpload.shareUrl);
        showMsg($("sendMsg"), "Skopiowano link do odbioru pliku.", false);
      } catch {
        showMsg($("sendMsg"), lastUpload.shareUrl, false);
      }
    });

    $("sendAnotherBtn").addEventListener("click", () => {
      $("fileInput").value = "";
      setSelectedFile(null);
      $("encryptPass").value = "";
      $("resultBox").classList.add("hidden");
      hideMsg($("sendMsg"));
    });

    // Auto-fill ?code= from URL (when scanned via QR code on phone)
    (function initFromQuery() {
      const params = new URLSearchParams(window.location.search);
      const qCode = (params.get("code") || "").replace(/\\D/g, "").slice(0, 6);
      if (qCode) {
        $("codeInput").value = qCode;
        switchTab("recv");
        if (qCode.length === 6) {
          checkCode();
        }
      }
    })();
  </script>
</body>
</html>`;
}

// ============================================================================
// 6. ZSA Store Reviews DB (ZSA_KV key: store_reviews:<appId>)
// ============================================================================

function computeAverageRating(reviews) {
  if (!Array.isArray(reviews) || reviews.length === 0) return 0;
  let sum = 0;
  for (const r of reviews) {
    sum += Number(r.rating || 0);
  }
  return Math.round((sum / reviews.length) * 100) / 100;
}

async function readStoreReviews(env, appId) {
  if (!env.ZSA_KV) return [];
  const raw = await env.ZSA_KV.get(`store_reviews:${appId}`);
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw);
    if (!Array.isArray(parsed)) return [];
    return parsed
      .sort((a, b) => {
        const ta = Date.parse(a.updatedAtUtc || a.createdAtUtc || "") || 0;
        const tb = Date.parse(b.updatedAtUtc || b.createdAtUtc || "") || 0;
        return tb - ta;
      })
      .slice(0, STORE_REVIEWS_MAX_ITEMS);
  } catch {
    return [];
  }
}

function isAccountPremiumTier(acct) {
  if (!acct) return false;
  const planId = String(acct.planId || "free").toLowerCase();
  const limits = PLAN_LIMITS[planId];
  if (!limits || limits.rank <= 0) return false;
  if (acct.subscriptionExpiresAtUtc) {
    const exp = Date.parse(acct.subscriptionExpiresAtUtc);
    if (Number.isFinite(exp) && exp <= Date.now()) {
      return false;
    }
  }
  return true;
}

function sanitizeReviewAvatar(raw) {
  if (raw == null) return { ok: true, value: "" };
  const s = String(raw).trim();
  if (!s) return { ok: true, value: "" };
  if (/^[a-z0-9_-]{1,32}$/i.test(s)) {
    return { ok: true, value: s };
  }
  if (/^data:image\/(png|jpeg|jpg|webp|gif);base64,[A-Za-z0-9+/=]+$/i.test(s)) {
    const byteLen = new TextEncoder().encode(s).length;
    if (byteLen > MAX_REVIEW_AVATAR_BYTES) {
      return { ok: false, status: 413, error: "Awatar opinii przekracza maksymalny rozmiar 40 KB." };
    }
    return { ok: true, value: s };
  }
  return { ok: true, value: "" };
}

function formatReviewForViewer(r, viewerHash) {
  const internalHash = String(r.authorHash || r.librusHash || "").trim().toLowerCase();
  const isMine = Boolean(viewerHash && internalHash && internalHash === viewerHash);
  const isAnon = Boolean(r.isAnonymous);
  return {
    id: r.id,
    appId: r.appId,
    authorName: isAnon ? "Anonimowy uczeń ZSA" : (r.authorName || "Uczeń ZSA"),
    authorClass: isAnon ? "" : (r.authorClass || ""),
    avatarDataUrl: isAnon ? "" : (r.avatarDataUrl || ""),
    isAnonymous: isAnon,
    isMine,
    rating: Number(r.rating || 0),
    text: r.text || "",
    createdAtUtc: r.createdAtUtc,
    updatedAtUtc: r.updatedAtUtc
  };
}

async function handleStoreReviewsGet(url, env) {
  const appId = String(url.searchParams.get("appId") || "").trim().toLowerCase();
  if (!ALLOWED_STORE_APP_IDS.has(appId)) {
    return jsonResponse(
      { ok: false, error: "Nieprawidłowy parametr appId (dozwolone: zet, ztv, zas, zcord)." },
      400
    );
  }

  const viewerHash = normalizeLibrusHash(url.searchParams.get("viewerHash")) || "";
  const reviews = await readStoreReviews(env, appId);
  const count = reviews.length;
  const averageRating = computeAverageRating(reviews);
  const publicReviews = reviews.map((r) => formatReviewForViewer(r, viewerHash));
  return jsonResponse({
    ok: true,
    appId,
    averageRating,
    count,
    reviewCount: count,
    reviews: publicReviews
  });
}

async function handleStoreReviewsPost(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const appId = String(body?.appId || "").trim().toLowerCase();
  if (!ALLOWED_STORE_APP_IDS.has(appId)) {
    return jsonResponse(
      { ok: false, error: "Nieprawidłowe appId (dozwolone: zet, ztv, zas, zcord)." },
      400
    );
  }

  const librusHash = normalizeLibrusHash(body?.librusHash);
  if (!librusHash) {
    return jsonResponse(
      { ok: false, error: "Wymagane logowanie Librus (prawidłowy librusHash)." },
      401
    );
  }

  const rating = Number(body?.rating);
  if (!Number.isInteger(rating) || rating < 1 || rating > 5) {
    return jsonResponse(
      { ok: false, error: "Ocena (rating) musi być liczbą całkowitą od 1 do 5." },
      400
    );
  }

  const text = String(body?.text || "").trim();
  if (text.length < 3 || text.length > 500) {
    return jsonResponse(
      { ok: false, error: "Treść opinii musi mieć od 3 do 500 znaków." },
      400
    );
  }

  const avatarCheck = sanitizeReviewAvatar(body?.avatarDataUrl);
  if (!avatarCheck.ok) {
    return jsonResponse({ ok: false, error: avatarCheck.error }, avatarCheck.status || 400);
  }

  const acct = await getCloudAccount(env, librusHash);
  const canBeAnonymous = isAccountPremiumTier(acct);
  const isAnonymous = Boolean(body?.isAnonymous) && canBeAnonymous;

  const authorName = String(body?.authorName || acct.nickname || acct.studentName || "").trim().slice(0, 80) || "Uczeń ZSA";
  const authorClass = String(body?.authorClass || acct.className || "").trim().slice(0, 24);
  const nowIso = new Date().toISOString();

  const reviews = await readStoreReviews(env, appId);
  const existingIdx = reviews.findIndex(
    (r) => r && String(r.authorHash || r.librusHash || "").trim().toLowerCase() === librusHash
  );

  let savedReview;
  if (existingIdx !== -1) {
    const prev = reviews[existingIdx];
    savedReview = {
      id: prev.id || `rev_${randomHex(8)}`,
      appId,
      authorHash: librusHash,
      authorName,
      authorClass,
      avatarDataUrl: avatarCheck.value,
      isAnonymous,
      rating,
      text,
      createdAtUtc: prev.createdAtUtc || nowIso,
      updatedAtUtc: nowIso
    };
    reviews[existingIdx] = savedReview;
  } else {
    savedReview = {
      id: `rev_${randomHex(8)}`,
      appId,
      authorHash: librusHash,
      authorName,
      authorClass,
      avatarDataUrl: avatarCheck.value,
      isAnonymous,
      rating,
      text,
      createdAtUtc: nowIso,
      updatedAtUtc: nowIso
    };
    reviews.unshift(savedReview);
  }

  const trimmed = reviews.slice(0, STORE_REVIEWS_MAX_ITEMS);
  if (env.ZSA_KV) {
    await env.ZSA_KV.put(`store_reviews:${appId}`, JSON.stringify(trimmed));
  }

  const count = trimmed.length;
  const averageRating = computeAverageRating(trimmed);
  return jsonResponse({
    ok: true,
    appId,
    averageRating,
    count,
    reviewCount: count,
    review: formatReviewForViewer(savedReview, librusHash),
    reviews: trimmed.map((r) => formatReviewForViewer(r, librusHash))
  });
}

async function handleStoreReviewsDelete(request, env) {
  const url = new URL(request.url);
  let body = {};
  try {
    const rawText = await request.text();
    if (rawText && rawText.trim()) {
      body = JSON.parse(rawText);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const appId = String(body?.appId || url.searchParams.get("appId") || "").trim().toLowerCase();
  if (!ALLOWED_STORE_APP_IDS.has(appId)) {
    return jsonResponse(
      { ok: false, error: "Nieprawidłowe appId (dozwolone: zet, ztv, zas, zcord)." },
      400
    );
  }

  const librusHash = normalizeLibrusHash(body?.librusHash || url.searchParams.get("librusHash"));
  if (!librusHash) {
    return jsonResponse(
      { ok: false, error: "Wymagane logowanie Librus (prawidłowy librusHash)." },
      401
    );
  }

  const reviews = await readStoreReviews(env, appId);
  const before = reviews.length;
  const remaining = reviews.filter(
    (r) => !(r && String(r.authorHash || r.librusHash || "").trim().toLowerCase() === librusHash)
  );
  const deleted = remaining.length < before;

  if (env.ZSA_KV && deleted) {
    await env.ZSA_KV.put(`store_reviews:${appId}`, JSON.stringify(remaining));
  }

  const count = remaining.length;
  const averageRating = computeAverageRating(remaining);
  return jsonResponse({
    ok: true,
    appId,
    deleted,
    averageRating,
    count,
    reviewCount: count,
    reviews: remaining.map((r) => formatReviewForViewer(r, librusHash))
  });
}

// ============================================================================
// 7. Confidential Blocklist Report Queue (ZSA_KV key: block_reports)
// ============================================================================

async function readBlockReports(env) {
  if (!env.ZSA_KV) return [];
  const raw = await env.ZSA_KV.get("block_reports");
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.slice(0, BLOCK_REPORTS_MAX_ITEMS) : [];
  } catch {
    return [];
  }
}

async function handleBlockReportPost(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const serviceName = String(body?.serviceName || "").trim().slice(0, 120);
  if (!serviceName) {
    return jsonResponse({ ok: false, error: "Wymagana nazwa serwisu (serviceName)." }, 400);
  }

  const category = String(body?.category || "").trim().toUpperCase();
  if (!ALLOWED_BLOCK_REPORT_CATEGORIES.has(category)) {
    return jsonResponse(
      { ok: false, error: "Nieprawidłowa kategoria (dozwolone: AI, GAME, TORRENT, BYPASS, OTHER)." },
      400
    );
  }

  const reason = String(body?.reason || "").trim().slice(0, 500);
  const reporterStation = String(body?.reporterStation || "").trim().slice(0, 80) || "Nieznane stanowisko";
  const librusHash = String(body?.librusHash || "").trim().slice(0, 128);
  const reportId = `blk_${randomHex(8)}`;
  const nowIso = new Date().toISOString();

  const report = {
    reportId,
    serviceName,
    category,
    reason,
    reporterStation,
    librusHash,
    ip: getClientIp(request),
    createdAtUtc: nowIso
  };

  const reports = await readBlockReports(env);
  reports.unshift(report);
  const trimmed = reports.slice(0, BLOCK_REPORTS_MAX_ITEMS);
  if (env.ZSA_KV) {
    await env.ZSA_KV.put("block_reports", JSON.stringify(trimmed));
  }

  return jsonResponse({ ok: true, reportId });
}

async function handleAdminBlockReportsGet(request, env) {
  const auth = await verifyAdminToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }

  const reports = await readBlockReports(env);
  return jsonResponse({
    ok: true,
    count: reports.length,
    reports
  });
}

// ============================================================================
// 8. Confidential ZAS AI Assistant Proxy (POST /api/ai/chat)
// ============================================================================

async function handleAiChat(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const message = String(body?.message || "").trim();
  if (!message) {
    return jsonResponse({ ok: false, error: "Wiadomość nie może być pusta." }, 400);
  }
  const safeMessage = message.slice(0, 2000);

  const apiKey = String(env.ZSA_AI_API_KEY || "").trim();
  if (!apiKey) {
    return jsonResponse({
      ok: false,
      notConfigured: true,
      reply:
        "Tryb AI nie ma jeszcze skonfigurowanego klucza na serwerze ZSA. Przełącz na tryb Offline lub poproś administratora o dodanie klucza ZSA_AI_API_KEY."
    });
  }

  const studentName = String(body?.studentName || "").trim().slice(0, 80);
  const activeClass = String(body?.activeClass || "").trim().slice(0, 24);

  const studentContext =
    studentName || activeClass
      ? ` Uczeń: ${studentName || "nieznany"}${activeClass ? ` (klasa ${activeClass})` : ""}.`
      : "";

  const systemPrompt =
    "Jesteś ZAS — pomocnym, zwięzłym polskim asystentem szkolnym w systemie ZSA OS (technikum informatyczne / przedmioty szkolne / egzaminy INF.03 i INF.04)." +
    studentContext +
    " Odpowiadaj po polsku, konkretnie, zrozumiale i bezpiecznie. Pomagaj w nauce (HTML/CSS/JS, PHP, SQL, C#, Python, matematyka, sieci, systemy operacyjne), podawaj krótkie przykłady kodu gdy to pomocne.";

  const sanitizedHistory = [];
  if (Array.isArray(body?.history)) {
    const recent = body.history.slice(-AI_HISTORY_MAX_ITEMS);
    for (const item of recent) {
      if (!item || typeof item !== "object") continue;
      const rawRole = String(item.role || "").trim().toLowerCase();
      const role = rawRole === "assistant" || rawRole === "model" ? "assistant" : rawRole === "user" ? "user" : null;
      const content = String(item.content || "").trim().slice(0, 1500);
      if (role && content) {
        sanitizedHistory.push({ role, content });
      }
    }
  }

  const provider = String(env.ZSA_AI_PROVIDER || "groq").trim().toLowerCase();

  try {
    if (provider === "gemini") {
      const model = String(env.ZSA_AI_MODEL || "gemini-2.0-flash").trim();
      const endpoint = `https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(model)}:generateContent?key=${encodeURIComponent(apiKey)}`;
      const contents = [
        ...sanitizedHistory.map((h) => ({
          role: h.role === "assistant" ? "model" : "user",
          parts: [{ text: h.content }]
        })),
        { role: "user", parts: [{ text: safeMessage }] }
      ];

      const upstream = await fetch(endpoint, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          systemInstruction: { parts: [{ text: systemPrompt }] },
          contents,
          generationConfig: {
            temperature: 0.6,
            maxOutputTokens: 700
          }
        })
      });

      if (!upstream.ok) {
        return jsonResponse(
          {
            ok: false,
            error: "Usługa AI chwilowo nie odpowiada. Spróbuj ponownie lub przełącz na tryb Offline."
          },
          502
        );
      }

      const data = await upstream.json();
      const parts = data?.candidates?.[0]?.content?.parts;
      const reply = Array.isArray(parts)
        ? parts
            .map((p) => (p && typeof p.text === "string" ? p.text : ""))
            .filter(Boolean)
            .join("\n")
            .trim()
        : "";

      if (!reply) {
        return jsonResponse(
          { ok: false, error: "Model AI zwrócił pustą odpowiedź. Spróbuj ponownie." },
          502
        );
      }

      return jsonResponse({ ok: true, reply, mode: "ai" });
    }

    // Default: Groq / OpenAI-compatible
    const model = String(env.ZSA_AI_MODEL || "llama-3.3-70b-versatile").trim();
    const messages = [
      { role: "system", content: systemPrompt },
      ...sanitizedHistory.map((h) => ({
        role: h.role === "assistant" ? "assistant" : "user",
        content: h.content
      })),
      { role: "user", content: safeMessage }
    ];

    const upstream = await fetch("https://api.groq.com/openai/v1/chat/completions", {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Authorization: `Bearer ${apiKey}`
      },
      body: JSON.stringify({
        model,
        messages,
        temperature: 0.6,
        max_tokens: 700
      })
    });

    if (!upstream.ok) {
      return jsonResponse(
        {
          ok: false,
          error: "Usługa AI chwilowo nie odpowiada. Spróbuj ponownie lub przełącz na tryb Offline."
        },
        502
      );
    }

    const data = await upstream.json();
    const reply = String(data?.choices?.[0]?.message?.content || "").trim();
    if (!reply) {
      return jsonResponse(
        { ok: false, error: "Model AI zwrócił pustą odpowiedź. Spróbuj ponownie." },
        502
      );
    }

    return jsonResponse({ ok: true, reply, mode: "ai" });
  } catch {
    return jsonResponse(
      {
        ok: false,
        error: "Błąd połączenia z usługą AI. Spróbuj ponownie lub przełącz na tryb Offline."
      },
      502
    );
  }
}

// ============================================================================
// 9. ZCord Real-Time Messenger Backend API (Maximum Security, D1-Backed)
// ============================================================================

const ZCORD_TOKEN_TTL_SECONDS = 3600; // 1 hour
const ZCORD_MAX_MESSAGES_PER_CHANNEL = 120;
const ZCORD_MAX_PINS_PER_CHANNEL = 12;
const ZCORD_MAX_REPORTS = 200;
const ZCORD_MAX_CUSTOM_CHANNELS = 500;
const ZCORD_DUPLICATE_WINDOW_MS = 10_000;
const ZCORD_IP_FLOOD_WINDOW_MS = 15_000;
const ZCORD_IP_FLOOD_MAX_MESSAGES = 25;
const ZCORD_AUTH_IP_WINDOW_MS = 60_000;
const ZCORD_AUTH_IP_MAX_ATTEMPTS = 30;

const ZCORD_TIER_LIMITS = Object.freeze({
  free: Object.freeze({
    maxOwnedChannels: 1,
    maxMsgLen: 500,
    slowmodeMs: 3000,
    maxChannelMembers: 15,
    canPoll: false,
    canReact: false,
    canE2ee: false,
    canPins: false,
    canPomodoro: false,
    canCustomInvite: false,
    mandatoryAdChannel: true
  }),
  plus: Object.freeze({
    maxOwnedChannels: 5,
    maxMsgLen: 2000,
    slowmodeMs: 600,
    maxChannelMembers: 200,
    canPoll: true,
    canReact: true,
    canE2ee: false,
    canPins: false,
    canPomodoro: false,
    canCustomInvite: false,
    mandatoryAdChannel: false
  }),
  pro: Object.freeze({
    maxOwnedChannels: 20,
    maxMsgLen: 4000,
    slowmodeMs: 600,
    maxChannelMembers: 200,
    canPoll: true,
    canReact: true,
    canE2ee: true,
    canPins: true,
    canPomodoro: false,
    canCustomInvite: false,
    mandatoryAdChannel: false
  }),
  max: Object.freeze({
    maxOwnedChannels: 100,
    maxMsgLen: 8000,
    slowmodeMs: 600,
    maxChannelMembers: 200,
    canPoll: true,
    canReact: true,
    canE2ee: true,
    canPins: true,
    canPomodoro: true,
    canCustomInvite: true,
    mandatoryAdChannel: false
  })
});

const ALLOWED_ZCORD_REACTIONS = new Set([
  "👍", "👎", "❤️", "🔥", "😂", "🎉", "🚀", "💯", "👏", "🤔",
  "👀", "⚡", "✅", "⭐", "💻", "📚", "🧠", "🙏", "😎", "😮", "😢",
  "+1", "ok", "check", "star", "heart", "fire", "code", "idea", "pin", "gg", "lol", "wow", "thanks"
]);

const ZCORD_AD_CHANNEL = Object.freeze({
  id: "zsa-oferty",
  name: "zsa-oferty",
  displayName: "#zsa-oferty",
  topic: "Oficjalne oferty ZSA OS, ZCord Plus/Pro/Max i kod rabatowy ZSA2026 (ukryj w ZCord Plus+)",
  category: "OFERTY ZSA",
  isOfficial: true,
  isPrivate: false,
  isEncrypted: false,
  readOnly: true,
  mandatory: true,
  lockedAdChannel: true,
  inviteCode: null,
  ownerHash: "system",
  ownerNick: "ZSA Market",
  ownerTier: "max",
  memberCount: 0,
  maxMembers: 0,
  createdAtUtc: "2026-01-01T00:00:00.000Z"
});

const ZCORD_OFFICIAL_CHANNELS = Object.freeze([
  Object.freeze({
    id: "ogolny",
    name: "ogolny",
    displayName: "#ogólny",
    topic: "Główny korytarz ZSA — rozmowy szkolne, ogłoszenia i aktualności",
    category: "KORYTARZE SZKOLNE",
    isOfficial: true,
    isPrivate: false,
    isEncrypted: false,
    readOnly: false,
    mandatory: false,
    lockedAdChannel: false,
    inviteCode: null,
    ownerHash: "system",
    ownerNick: "ZSA OS",
    ownerTier: "max",
    memberCount: 0,
    maxMembers: 0,
    createdAtUtc: "2026-01-01T00:00:00.000Z"
  }),
  Object.freeze({
    id: "inf03-pomoc",
    name: "inf03-pomoc",
    displayName: "#inf03-pomoc",
    topic: "Egzamin INF.03 — HTML, CSS, JavaScript, PHP, SQL i bazy danych",
    category: "KORYTARZE SZKOLNE",
    isOfficial: true,
    isPrivate: false,
    isEncrypted: false,
    readOnly: false,
    mandatory: false,
    lockedAdChannel: false,
    inviteCode: null,
    ownerHash: "system",
    ownerNick: "ZSA OS",
    ownerTier: "max",
    memberCount: 0,
    maxMembers: 0,
    createdAtUtc: "2026-01-01T00:00:00.000Z"
  }),
  Object.freeze({
    id: "inf04-projekty",
    name: "inf04-projekty",
    displayName: "#inf04-projekty",
    topic: "Egzamin INF.04 — C#, Python, aplikacje desktopowe, mobilne i testy",
    category: "KORYTARZE SZKOLNE",
    isOfficial: true,
    isPrivate: false,
    isEncrypted: false,
    readOnly: false,
    mandatory: false,
    lockedAdChannel: false,
    inviteCode: null,
    ownerHash: "system",
    ownerNick: "ZSA OS",
    ownerTier: "max",
    memberCount: 0,
    maxMembers: 0,
    createdAtUtc: "2026-01-01T00:00:00.000Z"
  }),
  Object.freeze({
    id: "notatki-i-bazy",
    name: "notatki-i-bazy",
    displayName: "#notatki-i-bazy",
    topic: "Wspólne notatki z lekcji, arkusze CKE, diagramy ER i kwerendy SQL",
    category: "KORYTARZE SZKOLNE",
    isOfficial: true,
    isPrivate: false,
    isEncrypted: false,
    readOnly: false,
    mandatory: false,
    lockedAdChannel: false,
    inviteCode: null,
    ownerHash: "system",
    ownerNick: "ZSA OS",
    ownerTier: "max",
    memberCount: 0,
    maxMembers: 0,
    createdAtUtc: "2026-01-01T00:00:00.000Z"
  }),
  Object.freeze({
    id: "memy-szkolne",
    name: "memy-szkolne",
    displayName: "#memy-szkolne",
    topic: "Kulturalny humor technikum informatycznego — bez spamu i floodu",
    category: "KORYTARZE SZKOLNE",
    isOfficial: true,
    isPrivate: false,
    isEncrypted: false,
    readOnly: false,
    mandatory: false,
    lockedAdChannel: false,
    inviteCode: null,
    ownerHash: "system",
    ownerNick: "ZSA OS",
    ownerTier: "max",
    memberCount: 0,
    maxMembers: 0,
    createdAtUtc: "2026-01-01T00:00:00.000Z"
  })
]);

const ZCORD_OFFICIAL_CHANNEL_MAP = new Map(ZCORD_OFFICIAL_CHANNELS.map((c) => [c.id, c]));
const ZCORD_RESERVED_CHANNEL_IDS = new Set([ZCORD_AD_CHANNEL.id, ...ZCORD_OFFICIAL_CHANNEL_MAP.keys()]);

const ZCORD_PROMO_MESSAGES = Object.freeze([
  Object.freeze({
    id: "promo_zcord_plus",
    channelId: "zsa-oferty",
    authorNick: "ZSA Market",
    authorName: "ZSA Market",
    authorTier: "plus",
    authorIsUltra: false,
    authorAvatar: "",
    isMine: false,
    canDelete: false,
    isPromoCard: true,
    promoBadge: "ZCORD PLUS",
    promoPlan: "zcord_plus_monthly",
    promoAnnualPlan: "zcord_plus_annual",
    promoPrice: "7,99 zł/m · 57,48 zł/rok (-40%)",
    promoCtaLabel: "Odblokuj ZCord Plus",
    promoCode: "ZSA2026",
    content:
      "ZCord Plus — ZERO reklam i ukrycie kanału #zsa-oferty! Otrzymujesz brak slowmode (0s), do 5 własnych kanałów (200 osób), wiadomości do 2 000 znaków, reakcje, ankiety w czacie oraz odznakę PLUS. Już od 7,99 zł/m lub 57,48 zł/rok (-40%).",
    e2ee: false,
    poll: null,
    reactions: {},
    createdAtUtc: "2026-01-01T00:00:01.000Z",
    updatedAtUtc: "2026-01-01T00:00:01.000Z",
    createdAtMs: 1767225601000
  }),
  Object.freeze({
    id: "promo_zcord_pro",
    channelId: "zsa-oferty",
    authorNick: "ZSA Market",
    authorName: "ZSA Market",
    authorTier: "pro",
    authorIsUltra: false,
    authorAvatar: "",
    isMine: false,
    canDelete: false,
    isPromoCard: true,
    promoBadge: "ZCORD PRO",
    promoPlan: "zcord_pro_monthly",
    promoAnnualPlan: "zcord_pro_annual",
    promoPrice: "14,99 zł/m · 107,88 zł/rok (-40%)",
    promoCtaLabel: "Przejdź na ZCord Pro",
    promoCode: "ZSA2026",
    content:
      "ZCord Pro — prywatne pokoje szyfrowane E2EE (AES-256-GCM po stronie klienta), Tablica Klasy (przypięte notatki i wzory), eksport notatek do Markdown, 20 własnych kanałów i 4 000 znaków na wiadomość. 14,99 zł/m lub 107,88 zł/rok (-40%).",
    e2ee: false,
    poll: null,
    reactions: {},
    createdAtUtc: "2026-01-01T00:00:02.000Z",
    updatedAtUtc: "2026-01-01T00:00:02.000Z",
    createdAtMs: 1767225602000
  }),
  Object.freeze({
    id: "promo_zcord_max",
    channelId: "zsa-oferty",
    authorNick: "ZSA Market",
    authorName: "ZSA Market",
    authorTier: "max",
    authorIsUltra: false,
    authorAvatar: "",
    isMine: false,
    canDelete: false,
    isPromoCard: true,
    promoBadge: "ZCORD MAX",
    promoPlan: "zcord_max_monthly",
    promoAnnualPlan: "zcord_max_annual",
    promoPrice: "24,99 zł/m · 179,88 zł/rok (-40%)",
    promoCtaLabel: "Wybierz ZCord Max",
    promoCode: "ZSA2026",
    content:
      "ZCord Max — wbudowany asystent AI /zas bezpośrednio w czacie, zsynchronizowany Pokój Nauki Pomodoro (25/5), własne kody zaproszeń, 100 kanałów, 8 000 znaków oraz herb MAX. 24,99 zł/m lub 179,88 zł/rok (-40%).",
    e2ee: false,
    poll: null,
    reactions: {},
    createdAtUtc: "2026-01-01T00:00:03.000Z",
    updatedAtUtc: "2026-01-01T00:00:03.000Z",
    createdAtMs: 1767225603000
  }),
  Object.freeze({
    id: "promo_zsa_ultra",
    channelId: "zsa-oferty",
    authorNick: "ZSA Market",
    authorName: "ZSA Market",
    authorTier: "max",
    authorIsUltra: true,
    authorAvatar: "",
    isMine: false,
    canDelete: false,
    isPromoCard: true,
    promoBadge: "ZSA ULTRA ALL-IN-ONE",
    promoPlan: "ultra_monthly",
    promoAnnualPlan: "ultra_annual",
    promoPrice: "59,99 zł/m · 431,88 zł/rok",
    promoCtaLabel: "Aktywuj ZSA ULTRA",
    promoCode: "ZSA2026",
    content:
      "ZSA ULTRA All-in-One — jeden pakiet odblokowuje WSZYSTKO: ZCord Max + ZET Premium (24 MB / 24h) + ZSA OS ULTRA (10 urządzeń, immunitet, pełny pakiet funkcji bez reklam). 59,99 zł/m lub 431,88 zł/rok.",
    e2ee: false,
    poll: null,
    reactions: {},
    createdAtUtc: "2026-01-01T00:00:04.000Z",
    updatedAtUtc: "2026-01-01T00:00:04.000Z",
    createdAtMs: 1767225604000
  }),
  Object.freeze({
    id: "promo_zet_and_code",
    channelId: "zsa-oferty",
    authorNick: "ZSA Market",
    authorName: "ZSA Market",
    authorTier: "pro",
    authorIsUltra: false,
    authorAvatar: "",
    isMine: false,
    canDelete: false,
    isPromoCard: true,
    promoBadge: "ZET PREMIUM + KOD ZSA2026",
    promoPlan: "zsend_pro_monthly",
    promoAnnualPlan: "zsend_pro_annual",
    promoPrice: "Kod rabatowy: ZSA2026",
    promoCtaLabel: "Użyj kodu ZSA2026",
    promoCode: "ZSA2026",
    content:
      "ZET Premium — błyskawiczny transfer plików PC <-> telefon do 24 MB, 24h ważności i szyfrowanie AES-256. Pamiętaj: wpisz kod promocyjny ZSA2026 podczas płatności Stripe w ZSA Market lub ZCord!",
    e2ee: false,
    poll: null,
    reactions: {},
    createdAtUtc: "2026-01-01T00:00:05.000Z",
    updatedAtUtc: "2026-01-01T00:00:05.000Z",
    createdAtMs: 1767225605000
  })
]);

function getZcordUserRateMem() {
  if (!(globalThis.__zcordUserRateMem instanceof Map)) {
    globalThis.__zcordUserRateMem = new Map();
  }
  return globalThis.__zcordUserRateMem;
}

function getZcordIpFloodMem() {
  if (!(globalThis.__zcordIpFloodMem instanceof Map)) {
    globalThis.__zcordIpFloodMem = new Map();
  }
  return globalThis.__zcordIpFloodMem;
}

function getZcordAuthIpMem() {
  if (!(globalThis.__zcordAuthIpMem instanceof Map)) {
    globalThis.__zcordAuthIpMem = new Map();
  }
  return globalThis.__zcordAuthIpMem;
}

function getZcordAvatarMem() {
  if (!(globalThis.__zcordAvatarMem instanceof Map)) {
    globalThis.__zcordAvatarMem = new Map();
  }
  return globalThis.__zcordAvatarMem;
}

function checkZcordSlidingWindow(map, key, windowMs, maxCount, nowMs = Date.now()) {
  let entry = map.get(key);
  const cutoff = nowMs - windowMs;
  const stamps = entry && Array.isArray(entry.timestamps)
    ? entry.timestamps.filter((t) => t > cutoff)
    : [];
  if (stamps.length >= maxCount) {
    const retryAfterSec = Math.max(1, Math.ceil((stamps[0] + windowMs - nowMs) / 1000));
    map.set(key, { timestamps: stamps, expiresAtMs: nowMs + windowMs });
    return { allowed: false, retryAfterSec };
  }
  stamps.push(nowMs);
  map.set(key, { timestamps: stamps, expiresAtMs: nowMs + windowMs });
  pruneExpiryMap(map, nowMs, 2000);
  return { allowed: true, retryAfterSec: 0 };
}

function hasDangerousUriScheme(text) {
  const s = String(text || "");
  if (/(?:^|[\s"'(<\[])(?:j\s*a\s*v\s*a\s*s\s*c\s*r\s*i\s*p\s*t|v\s*b\s*s\s*c\s*r\s*i\s*p\s*t)\s*:/i.test(s)) {
    return true;
  }
  if (/data\s*:\s*text\s*\/\s*html/i.test(s)) {
    return true;
  }
  return false;
}

function sanitizeZcordText(raw, maxLen) {
  return String(raw || "")
    .replace(/[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]/g, "")
    .trim()
    .slice(0, maxLen);
}

function sanitizeZcordChannelName(raw) {
  const cleaned = String(raw || "")
    .replace(/<[^>]*>/g, "")
    .replace(/[\x00-\x1f\x7f<>`"'\\/#]/g, "")
    .replace(/\s+/g, "-")
    .replace(/-+/g, "-")
    .replace(/^-+|-+$/g, "")
    .trim()
    .slice(0, 32);
  if (cleaned.length < 2) return null;
  return cleaned;
}

function generateZcordInviteCode() {
  const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
  const bytes = new Uint8Array(6);
  crypto.getRandomValues(bytes);
  let suffix = "";
  for (let i = 0; i < bytes.length; i++) {
    suffix += alphabet[bytes[i] % alphabet.length];
  }
  return `ZCORD-${suffix}`;
}

async function getZcordTokenSigningKey(env) {
  const totpSecret = String(env.ZSA_ADMIN_TOTP_SECRET || "");
  const stripeSecret = String(env.STRIPE_WEBHOOK_SECRET || "");
  if (!totpSecret && !stripeSecret) {
    throw new Error("Brak skonfigurowanych sekretów podpisujących ZCord na serwerze.");
  }
  const combined = `${totpSecret}${stripeSecret}zcord-v920`;
  return crypto.subtle.importKey(
    "raw",
    new TextEncoder().encode(combined),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign", "verify"]
  );
}

async function signZcordToken(env, { librusHash, nick, tier, isUltra, deviceId }) {
  const nowSec = Math.floor(Date.now() / 1000);
  const expSec = nowSec + ZCORD_TOKEN_TTL_SECONDS;
  const headerB64 = toBase64Url(new TextEncoder().encode(JSON.stringify({ alg: "HS256", typ: "ZCORD" })));
  const payloadObj = {
    typ: "ZCORD",
    sub: librusHash,
    nick,
    tier,
    isUltra: Boolean(isUltra),
    dev: deviceId,
    iat: nowSec,
    exp: expSec
  };
  const payloadB64 = toBase64Url(new TextEncoder().encode(JSON.stringify(payloadObj)));
  const signingInput = `${headerB64}.${payloadB64}`;
  const key = await getZcordTokenSigningKey(env);
  const mac = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(signingInput));
  const sigB64 = toBase64Url(new Uint8Array(mac));
  return {
    token: `${signingInput}.${sigB64}`,
    expiresAtUtc: new Date(expSec * 1000).toISOString()
  };
}

async function verifyZcordToken(request, env) {
  const auth = request.headers.get("Authorization") || "";
  if (!auth.startsWith("Bearer ")) {
    return { ok: false, status: 401, error: "Wymagany nagłówek Authorization: Bearer <token> (ZCord)." };
  }
  const token = auth.slice(7).trim();
  const parts = token.split(".");
  if (parts.length !== 3) {
    return { ok: false, status: 401, error: "Nieprawidłowy format tokena ZCord." };
  }

  let key;
  try {
    key = await getZcordTokenSigningKey(env);
  } catch {
    return { ok: false, status: 500, error: "Brak konfiguracji sekretów ZCord na serwerze." };
  }

  const signingInput = `${parts[0]}.${parts[1]}`;
  const expectedMac = await crypto.subtle.sign("HMAC", key, new TextEncoder().encode(signingInput));
  const expectedSigB64 = toBase64Url(new Uint8Array(expectedMac));
  if (!timingSafeEqualStr(parts[2], expectedSigB64)) {
    return { ok: false, status: 401, error: "Nieprawidłowy podpis tokena ZCord." };
  }

  let header;
  let payload;
  try {
    header = JSON.parse(new TextDecoder().decode(fromBase64Url(parts[0])));
    payload = JSON.parse(new TextDecoder().decode(fromBase64Url(parts[1])));
  } catch {
    return { ok: false, status: 401, error: "Uszkodzony token ZCord." };
  }

  const nowSec = Math.floor(Date.now() / 1000);
  const sub = normalizeLibrusHash(payload?.sub);
  const tier = normalizeZcordTier(payload?.tier);
  if (
    !header ||
    header.typ !== "ZCORD" ||
    !payload ||
    payload.typ !== "ZCORD" ||
    !sub ||
    !payload.nick ||
    !payload.dev ||
    !ZCORD_TIER_LIMITS[tier] ||
    typeof payload.exp !== "number" ||
    typeof payload.iat !== "number" ||
    payload.exp <= nowSec ||
    payload.exp - payload.iat > ZCORD_TOKEN_TTL_SECONDS + 5
  ) {
    return { ok: false, status: 401, error: "Sesja ZCord wygasła lub jest nieprawidłowa. Zaloguj się ponownie." };
  }

  return {
    ok: true,
    session: {
      sub,
      nick: String(payload.nick),
      tier,
      isUltra: Boolean(payload.isUltra),
      dev: String(payload.dev),
      exp: payload.exp
    }
  };
}

async function readZcordChannelIndex(env) {
  if (!env.ZSA_KV) return [];
  const raw = await env.ZSA_KV.get("zcord_channels:index");
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.filter((x) => typeof x === "string" && x) : [];
  } catch {
    return [];
  }
}

async function saveZcordChannelIndex(env, ids) {
  if (!env.ZSA_KV) return;
  const unique = Array.from(new Set(ids.filter((x) => typeof x === "string" && x))).slice(-ZCORD_MAX_CUSTOM_CHANNELS);
  await env.ZSA_KV.put("zcord_channels:index", JSON.stringify(unique));
}

async function getZcordCustomChannel(env, channelId) {
  if (!env.ZSA_KV || !channelId) return null;
  const raw = await env.ZSA_KV.get(`zcord_ch:${channelId}`);
  if (!raw) return null;
  try {
    const parsed = JSON.parse(raw);
    if (!parsed || typeof parsed !== "object" || !parsed.id) return null;
    parsed.members = Array.isArray(parsed.members) ? parsed.members : [];
    return parsed;
  } catch {
    return null;
  }
}

async function saveZcordCustomChannel(env, channel) {
  if (!env.ZSA_KV || !channel?.id) return;
  await env.ZSA_KV.put(`zcord_ch:${channel.id}`, JSON.stringify(channel));
}

function formatZcordChannelForViewer(ch, viewerHash) {
  const isOfficial = Boolean(ch.isOfficial);
  const members = Array.isArray(ch.members) ? ch.members : [];
  const isOwner = Boolean(!isOfficial && viewerHash && ch.ownerHash === viewerHash);
  const isMember = Boolean(isOfficial || isOwner || (viewerHash && members.includes(viewerHash)));
  const canSeeInvite = Boolean(!isOfficial && (isOwner || isMember || !ch.isPrivate));
  return {
    id: ch.id,
    name: ch.name,
    displayName: ch.displayName || `#${ch.name}`,
    topic: ch.topic || "",
    category: ch.category || (ch.isPrivate ? "KANAŁY PRYWATNE" : "KANAŁY SPOŁECZNOŚCI"),
    isOfficial,
    isPrivate: Boolean(ch.isPrivate),
    isEncrypted: Boolean(ch.isEncrypted),
    readOnly: Boolean(ch.readOnly),
    mandatory: Boolean(ch.mandatory),
    lockedAdChannel: Boolean(ch.lockedAdChannel),
    inviteCode: canSeeInvite ? (ch.inviteCode || null) : null,
    ownerNick: ch.ownerNick || "ZSA OS",
    isOwner,
    isMember,
    memberCount: isOfficial ? 0 : members.length,
    maxMembers: Number(ch.maxMembers || 0),
    createdAtUtc: ch.createdAtUtc
  };
}

async function resolveZcordChannelAccess(env, channelId, session) {
  const cid = String(channelId || "").trim();
  if (!cid || cid.length > 64) {
    return { ok: false, status: 400, error: "Wymagany prawidłowy parametr channelId." };
  }
  if (cid === ZCORD_AD_CHANNEL.id) {
    return { ok: true, channel: ZCORD_AD_CHANNEL, isAdChannel: true };
  }
  if (ZCORD_OFFICIAL_CHANNEL_MAP.has(cid)) {
    return { ok: true, channel: ZCORD_OFFICIAL_CHANNEL_MAP.get(cid), isAdChannel: false };
  }
  const ch = await getZcordCustomChannel(env, cid);
  if (!ch) {
    return { ok: false, status: 404, error: "Nie znaleziono kanału ZCord." };
  }
  const isOwner = ch.ownerHash === session.sub;
  const isMember = isOwner || (Array.isArray(ch.members) && ch.members.includes(session.sub));
  if (ch.isPrivate && !isMember) {
    return { ok: false, status: 403, error: "Brak dostępu do tego prywatnego kanału. Dołącz kodem zaproszenia." };
  }
  return { ok: true, channel: ch, isAdChannel: false };
}

async function readZcordMessages(env, channelId) {
  if (!env.ZSA_KV) return [];
  const raw = await env.ZSA_KV.get(`zcord_msgs:${channelId}`);
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.slice(-ZCORD_MAX_MESSAGES_PER_CHANNEL) : [];
  } catch {
    return [];
  }
}

async function saveZcordMessages(env, channelId, messages) {
  if (!env.ZSA_KV) return;
  await env.ZSA_KV.put(`zcord_msgs:${channelId}`, JSON.stringify(messages.slice(-ZCORD_MAX_MESSAGES_PER_CHANNEL)));
}

async function readZcordPins(env, channelId) {
  if (!env.ZSA_KV) return [];
  const raw = await env.ZSA_KV.get(`zcord_pins:${channelId}`);
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.slice(0, ZCORD_MAX_PINS_PER_CHANNEL) : [];
  } catch {
    return [];
  }
}

async function saveZcordPins(env, channelId, pins) {
  if (!env.ZSA_KV) return;
  await env.ZSA_KV.put(`zcord_pins:${channelId}`, JSON.stringify(pins.slice(0, ZCORD_MAX_PINS_PER_CHANNEL)));
}

async function readZcordPomodoro(env, channelId) {
  if (!env.ZSA_KV) return null;
  const raw = await env.ZSA_KV.get(`zcord_pomo:${channelId}`);
  if (!raw) return null;
  try {
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === "object" ? parsed : null;
  } catch {
    return null;
  }
}

function formatZcordPomodoro(pomo, nowMs = Date.now()) {
  if (!pomo) return null;
  const minutes = Number(pomo.minutes || 25);
  const durationSec = Number(pomo.durationSec || minutes * 60);
  let state = String(pomo.state || "idle");
  let remainingSec = Number(pomo.remainingSec ?? durationSec);
  let endsAtUtc = null;

  if (state === "running" && Number.isFinite(Number(pomo.endsAtMs))) {
    const diffMs = Number(pomo.endsAtMs) - nowMs;
    if (diffMs <= 0) {
      state = "idle";
      remainingSec = 0;
    } else {
      remainingSec = Math.ceil(diffMs / 1000);
      endsAtUtc = new Date(Number(pomo.endsAtMs)).toISOString();
    }
  }

  return {
    state,
    minutes,
    durationSec,
    remainingSec: Math.max(0, remainingSec),
    startedAtUtc: pomo.startedAtUtc || null,
    endsAtUtc,
    startedByNick: pomo.startedByNick || "",
    updatedAtUtc: pomo.updatedAtUtc || null
  };
}

function formatZcordPoll(poll, viewerHash) {
  if (!poll || !Array.isArray(poll.options)) return null;
  let totalVotes = 0;
  let myVote = -1;
  const options = poll.options.map((opt, idx) => {
    const voters = Array.isArray(opt.votes) ? opt.votes : [];
    const count = voters.length;
    totalVotes += count;
    const voted = Boolean(viewerHash && voters.includes(viewerHash));
    if (voted) myVote = idx;
    return {
      index: idx,
      label: opt.label,
      text: opt.label,
      votes: count,
      count,
      voted
    };
  });
  return {
    question: poll.question,
    totalVotes,
    myVote,
    options
  };
}

function formatZcordReactions(reactionsMap, viewerHash) {
  const out = {};
  if (!reactionsMap || typeof reactionsMap !== "object") return out;
  for (const [emoji, voters] of Object.entries(reactionsMap)) {
    if (!Array.isArray(voters) || voters.length === 0) continue;
    const reacted = Boolean(viewerHash && voters.includes(viewerHash));
    out[emoji] = {
      count: voters.length,
      reacted,
      mine: reacted
    };
  }
  return out;
}

function formatZcordPin(pin, viewerHash, channel) {
  return {
    id: pin.id,
    title: pin.title,
    body: pin.body,
    authorNick: pin.authorNick || "Uczeń ZSA",
    canDelete: Boolean(
      viewerHash &&
      (pin.authorHash === viewerHash || (!channel?.isOfficial && channel?.ownerHash === viewerHash))
    ),
    createdAtUtc: pin.createdAtUtc
  };
}

function formatZcordMessage(msg, viewerHash, channel) {
  const isMine = Boolean(viewerHash && msg.authorHash === viewerHash);
  const canDelete = Boolean(
    isMine || (viewerHash && !channel?.isOfficial && channel?.ownerHash === viewerHash)
  );
  const out = {
    id: msg.id,
    channelId: msg.channelId,
    authorNick: msg.authorNick || "Uczeń ZSA",
    authorName: msg.authorNick || "Uczeń ZSA",
    authorTier: msg.authorTier || "free",
    authorIsUltra: Boolean(msg.authorIsUltra),
    authorAvatar: msg.authorAvatar || "",
    isMine,
    canDelete,
    content: msg.e2ee ? "" : (msg.content || ""),
    e2ee: Boolean(msg.e2ee),
    replyToId: msg.replyToId || null,
    replyPreview: msg.replyPreview || null,
    poll: msg.poll ? formatZcordPoll(msg.poll, viewerHash) : null,
    reactions: formatZcordReactions(msg.reactions, viewerHash),
    createdAtUtc: msg.createdAtUtc,
    updatedAtUtc: msg.updatedAtUtc || msg.createdAtUtc
  };
  if (msg.e2ee) {
    out.iv = msg.iv;
    out.ciphertext = msg.ciphertext;
  }
  return out;
}

async function handleZcordAuth(request, env) {
  const ip = getClientIp(request);
  const ipCheck = checkZcordSlidingWindow(
    getZcordAuthIpMem(),
    `auth:${ip}`,
    ZCORD_AUTH_IP_WINDOW_MS,
    ZCORD_AUTH_IP_MAX_ATTEMPTS
  );
  if (!ipCheck.allowed) {
    return jsonResponse(
      { ok: false, error: `Zbyt wiele prób logowania ZCord. Spróbuj za ${ipCheck.retryAfterSec}s.` },
      429
    );
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const librusHash = normalizeLibrusHash(body?.librusHash || body?.accountHash);
  if (!librusHash) {
    return jsonResponse(
      { ok: false, error: "Wymagane prawidłowe pole librusHash (hex 16-64 znaków)." },
      400
    );
  }

  const nick = sanitizeNickname(body?.nickname);
  if (!nick) {
    return jsonResponse(
      { ok: false, error: "Wymagane prawidłowe pole nickname (2–24 znaki, bez HTML)." },
      400
    );
  }

  const deviceId = String(body?.deviceId || "").trim().slice(0, 80);
  if (!deviceId) {
    return jsonResponse({ ok: false, error: "Wymagane pole deviceId." }, 400);
  }

  const avatarCheck = sanitizeReviewAvatar(body?.avatarDataUrl);
  if (!avatarCheck.ok) {
    return jsonResponse({ ok: false, error: avatarCheck.error }, avatarCheck.status || 400);
  }

  const acct = await getCloudAccount(env, librusHash);
  const effective = computeEffectiveZcordTier(acct);
  const avatarDataUrl = avatarCheck.value || acct.avatarDataUrl || "";
  if (avatarDataUrl) {
    const avatarMem = getZcordAvatarMem();
    avatarMem.set(librusHash, { avatarDataUrl, expiresAtMs: Date.now() + ZCORD_TOKEN_TTL_SECONDS * 1000 });
    pruneExpiryMap(avatarMem, Date.now(), 2000);
  }

  let issued;
  try {
    issued = await signZcordToken(env, {
      librusHash,
      nick,
      tier: effective.tier,
      isUltra: effective.isUltra,
      deviceId
    });
  } catch (err) {
    console.error("ZCord auth token sign error:", err?.message || err);
    return jsonResponse({ ok: false, error: "Błąd generowania sesji ZCord." }, 500);
  }

  return jsonResponse({
    ok: true,
    token: issued.token,
    expiresAtUtc: issued.expiresAtUtc,
    tier: effective.tier,
    isUltra: effective.isUltra,
    zcordExpiresAt: effective.expiresAt,
    limits: ZCORD_TIER_LIMITS[effective.tier],
    user: {
      librusHash,
      nickname: nick,
      tier: effective.tier,
      isUltra: effective.isUltra,
      className: acct.className || "",
      avatarDataUrl
    }
  });
}

async function handleZcordChannelsGet(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;
  const channels = [];

  if (session.tier === "free") {
    channels.push(formatZcordChannelForViewer(ZCORD_AD_CHANNEL, session.sub));
  }
  for (const official of ZCORD_OFFICIAL_CHANNELS) {
    channels.push(formatZcordChannelForViewer(official, session.sub));
  }

  const indexIds = await readZcordChannelIndex(env);
  if (indexIds.length > 0) {
    const loaded = await Promise.all(indexIds.map((id) => getZcordCustomChannel(env, id)));
    for (const ch of loaded) {
      if (!ch) continue;
      const isOwner = ch.ownerHash === session.sub;
      const isMember = isOwner || (Array.isArray(ch.members) && ch.members.includes(session.sub));
      if (!ch.isPrivate || isMember) {
        channels.push(formatZcordChannelForViewer(ch, session.sub));
      }
    }
  }

  return jsonResponse({
    ok: true,
    tier: session.tier,
    isUltra: session.isUltra,
    limits: ZCORD_TIER_LIMITS[session.tier],
    channels
  });
}

async function handleZcordChannelsPost(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;
  const limits = ZCORD_TIER_LIMITS[session.tier];

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const name = sanitizeZcordChannelName(body?.name);
  if (!name) {
    return jsonResponse(
      { ok: false, error: "Nazwa kanału musi mieć od 2 do 32 znaków." },
      400
    );
  }
  const lowerSlug = name.toLowerCase();
  if (ZCORD_RESERVED_CHANNEL_IDS.has(lowerSlug)) {
    return jsonResponse({ ok: false, error: "Ta nazwa kanału jest zarezerwowana przez ZSA OS." }, 400);
  }

  const topic = sanitizeZcordText(body?.topic || "", 160);
  if (hasDangerousUriScheme(topic) || hasDangerousUriScheme(name)) {
    return jsonResponse({ ok: false, error: "Wykryto niedozwoloną treść w nazwie lub opisie kanału." }, 400);
  }

  const isEncrypted = Boolean(body?.isEncrypted);
  if (isEncrypted && !limits.canE2ee) {
    return jsonResponse(
      { ok: false, error: "Prywatne pokoje szyfrowane E2EE (AES-256-GCM) wymagają pakietu ZCord Pro lub Max." },
      403
    );
  }

  const rawCustomInvite = String(body?.customInviteCode || "").trim().toUpperCase();
  let inviteCode = "";
  if (rawCustomInvite) {
    if (!limits.canCustomInvite) {
      return jsonResponse(
        { ok: false, error: "Własne kody zaproszeń wymagają pakietu ZCord Max lub ZSA ULTRA." },
        403
      );
    }
    if (!/^[A-Z0-9-]{4,24}$/.test(rawCustomInvite)) {
      return jsonResponse(
        { ok: false, error: "Własny kod zaproszenia musi mieć 4–24 znaki (A-Z, 0-9, myślnik)." },
        400
      );
    }
    const taken = env.ZSA_KV ? await env.ZSA_KV.get(`zcord_invite:${rawCustomInvite}`) : null;
    if (taken) {
      return jsonResponse({ ok: false, error: "Ten kod zaproszenia jest już zajęty." }, 409);
    }
    inviteCode = rawCustomInvite;
  } else {
    for (let i = 0; i < 10; i++) {
      const cand = generateZcordInviteCode();
      const exists = env.ZSA_KV ? await env.ZSA_KV.get(`zcord_invite:${cand}`) : null;
      if (!exists) {
        inviteCode = cand;
        break;
      }
    }
    if (!inviteCode) {
      return jsonResponse({ ok: false, error: "Nie udało się wygenerować unikalnego kodu zaproszenia." }, 503);
    }
  }

  const indexIds = await readZcordChannelIndex(env);
  const existingChannels = await Promise.all(indexIds.map((id) => getZcordCustomChannel(env, id)));
  let ownedCount = 0;
  for (const ch of existingChannels) {
    if (ch && ch.ownerHash === session.sub) ownedCount++;
  }
  if (ownedCount >= limits.maxOwnedChannels) {
    return jsonResponse(
      {
        ok: false,
        error: `Osiągnięto limit własnych kanałów (${limits.maxOwnedChannels}) dla pakietu ZCord ${session.tier.toUpperCase()}.`
      },
      403
    );
  }

  const isPrivate = isEncrypted ? true : Boolean(body?.isPrivate);
  const id = `ch_${randomHex(6)}`;
  const nowIso = new Date().toISOString();
  const channel = {
    id,
    name,
    displayName: `#${name}`,
    topic,
    isOfficial: false,
    isPrivate,
    isEncrypted,
    readOnly: false,
    mandatory: false,
    lockedAdChannel: false,
    inviteCode,
    ownerHash: session.sub,
    ownerNick: session.nick,
    ownerTier: session.tier,
    maxMembers: limits.maxChannelMembers,
    members: [session.sub],
    createdAtUtc: nowIso
  };

  await saveZcordCustomChannel(env, channel);
  if (env.ZSA_KV) {
    await env.ZSA_KV.put(`zcord_invite:${inviteCode}`, id);
  }
  indexIds.push(id);
  await saveZcordChannelIndex(env, indexIds);

  return jsonResponse({
    ok: true,
    channel: formatZcordChannelForViewer(channel, session.sub)
  });
}

async function handleZcordChannelsJoin(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const code = String(body?.inviteCode || "").trim().toUpperCase();
  if (!/^[A-Z0-9-]{4,24}$/.test(code)) {
    return jsonResponse({ ok: false, error: "Nieprawidłowy format kodu zaproszenia." }, 400);
  }

  let channelId = env.ZSA_KV ? await env.ZSA_KV.get(`zcord_invite:${code}`) : null;
  let channel = channelId ? await getZcordCustomChannel(env, channelId) : null;

  if (!channel) {
    const indexIds = await readZcordChannelIndex(env);
    const loaded = await Promise.all(indexIds.map((id) => getZcordCustomChannel(env, id)));
    channel = loaded.find((c) => c && String(c.inviteCode || "").toUpperCase() === code) || null;
  }

  if (!channel) {
    return jsonResponse({ ok: false, error: "Nie znaleziono kanału dla podanego kodu zaproszenia." }, 404);
  }

  const members = Array.isArray(channel.members) ? channel.members : [];
  if (channel.ownerHash === session.sub || members.includes(session.sub)) {
    return jsonResponse({
      ok: true,
      alreadyMember: true,
      channel: formatZcordChannelForViewer(channel, session.sub)
    });
  }

  const cap = Number(channel.maxMembers || (channel.ownerTier === "free" ? 15 : 200));
  if (members.length >= cap) {
    return jsonResponse(
      { ok: false, error: `Kanał osiągnął maksymalny limit członków (${cap}).` },
      403
    );
  }

  members.push(session.sub);
  channel.members = members;
  await saveZcordCustomChannel(env, channel);

  return jsonResponse({
    ok: true,
    channel: formatZcordChannelForViewer(channel, session.sub)
  });
}

async function handleZcordChannelsDelete(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;

  const url = new URL(request.url);
  let body = {};
  try {
    const rawText = await request.text();
    if (rawText && rawText.trim()) {
      body = JSON.parse(rawText);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || url.searchParams.get("channelId") || "").trim();
  if (!channelId) {
    return jsonResponse({ ok: false, error: "Wymagane pole channelId." }, 400);
  }
  if (ZCORD_RESERVED_CHANNEL_IDS.has(channelId)) {
    return jsonResponse({ ok: false, error: "Nie można usunąć oficjalnego kanału ZSA." }, 403);
  }

  const ch = await getZcordCustomChannel(env, channelId);
  if (!ch) {
    return jsonResponse({ ok: false, error: "Nie znaleziono kanału." }, 404);
  }
  if (ch.ownerHash !== session.sub) {
    return jsonResponse({ ok: false, error: "Tylko właściciel kanału może go usunąć." }, 403);
  }

  if (env.ZSA_KV) {
    await env.ZSA_KV.delete(`zcord_ch:${channelId}`);
    await env.ZSA_KV.delete(`zcord_msgs:${channelId}`);
    await env.ZSA_KV.delete(`zcord_pins:${channelId}`);
    await env.ZSA_KV.delete(`zcord_pomo:${channelId}`);
    if (ch.inviteCode) {
      await env.ZSA_KV.delete(`zcord_invite:${ch.inviteCode}`);
    }
  }
  const indexIds = await readZcordChannelIndex(env);
  await saveZcordChannelIndex(
    env,
    indexIds.filter((id) => id !== channelId)
  );

  return jsonResponse({ ok: true, deleted: true, channelId });
}

async function handleZcordMessagesGet(request, url, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;

  const channelId = String(url.searchParams.get("channelId") || "").trim();
  const sinceRaw = String(url.searchParams.get("since") || "").trim();

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok) {
    return jsonResponse({ ok: false, error: access.error }, access.status);
  }

  if (access.isAdChannel) {
    let promos = Array.from(ZCORD_PROMO_MESSAGES);
    if (sinceRaw) {
      const idxById = promos.findIndex((m) => m.id === sinceRaw);
      if (idxById !== -1) {
        promos = promos.slice(idxById + 1);
      } else {
        const sinceMs = /^\d+$/.test(sinceRaw) ? Number(sinceRaw) : Date.parse(sinceRaw);
        if (Number.isFinite(sinceMs)) {
          promos = promos.filter((m) => m.createdAtMs > sinceMs);
        }
      }
    }
    return jsonResponse({
      ok: true,
      channelId,
      readOnly: true,
      messages: promos,
      pins: [],
      pomodoro: null
    });
  }

  const [rawMessages, rawPins, rawPomo] = await Promise.all([
    readZcordMessages(env, channelId),
    readZcordPins(env, channelId),
    readZcordPomodoro(env, channelId)
  ]);

  let filtered = rawMessages;
  if (sinceRaw) {
    const idxById = rawMessages.findIndex((m) => m.id === sinceRaw);
    if (idxById !== -1) {
      filtered = rawMessages.slice(idxById + 1);
    } else {
      const sinceMs = /^\d+$/.test(sinceRaw) ? Number(sinceRaw) : Date.parse(sinceRaw);
      if (Number.isFinite(sinceMs)) {
        filtered = rawMessages.filter((m) => {
          const ts = Number(m.updatedAtMs || m.createdAtMs || Date.parse(m.createdAtUtc || "") || 0);
          return ts > sinceMs;
        });
      }
    }
  }

  return jsonResponse({
    ok: true,
    channelId,
    readOnly: false,
    messages: filtered.map((m) => formatZcordMessage(m, session.sub, access.channel)),
    pins: rawPins.map((p) => formatZcordPin(p, session.sub, access.channel)),
    pomodoro: formatZcordPomodoro(rawPomo)
  });
}

async function handleZcordMessagesPost(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;
  const limits = ZCORD_TIER_LIMITS[session.tier];

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || "").trim();
  if (channelId === ZCORD_AD_CHANNEL.id) {
    return jsonResponse({ ok: false, error: "Kanał #zsa-oferty jest tylko do odczytu." }, 403);
  }

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok) {
    return jsonResponse({ ok: false, error: access.error }, access.status);
  }
  const channel = access.channel;

  const nowMs = Date.now();
  const ip = getClientIp(request);
  const ipFlood = checkZcordSlidingWindow(
    getZcordIpFloodMem(),
    `msg:${ip}`,
    ZCORD_IP_FLOOD_WINDOW_MS,
    ZCORD_IP_FLOOD_MAX_MESSAGES,
    nowMs
  );
  if (!ipFlood.allowed) {
    return jsonResponse(
      { ok: false, error: `Zbyt wiele wiadomości (ochrona przed floodem). Spróbuj za ${ipFlood.retryAfterSec}s.` },
      429
    );
  }

  // Sliding-window per-user slowmode + duplicate spam check (memory + D1)
  const userRateMem = getZcordUserRateMem();
  let lastRate = userRateMem.get(session.sub);
  if (lastRate && lastRate.expiresAtMs <= nowMs) {
    userRateMem.delete(session.sub);
    lastRate = null;
  }
  if (!lastRate && env.ZSA_KV) {
    try {
      const rawRl = await env.ZSA_KV.get(`zcord_rl:${session.sub}`);
      if (rawRl) lastRate = JSON.parse(rawRl);
    } catch {
      // fall through
    }
  }
  if (lastRate && Number.isFinite(Number(lastRate.lastSentMs))) {
    const elapsed = nowMs - Number(lastRate.lastSentMs);
    if (elapsed < limits.slowmodeMs) {
      const waitSec = ((limits.slowmodeMs - elapsed) / 1000).toFixed(1);
      return jsonResponse(
        {
          ok: false,
          error:
            session.tier === "free"
              ? `Slowmode ZCord Free (3s): poczekaj jeszcze ${waitSec}s (ZCord Plus usuwa slowmode).`
              : `Ochrona antyspamowa: poczekaj ${waitSec}s.`,
          retryAfterMs: limits.slowmodeMs - elapsed
        },
        429
      );
    }
  }

  const isE2ee = Boolean(body?.e2ee);
  let content = "";
  let iv = null;
  let ciphertext = null;
  let pollObj = null;

  if (isE2ee) {
    if (!channel.isEncrypted) {
      return jsonResponse(
        { ok: false, error: "Wiadomości E2EE są obsługiwane wyłącznie na szyfrowanych kanałach." },
        400
      );
    }
    if (!limits.canE2ee) {
      return jsonResponse(
        { ok: false, error: "Wysyłanie wiadomości E2EE wymaga pakietu ZCord Pro lub Max." },
        403
      );
    }
    iv = String(body?.iv || "").trim();
    ciphertext = String(body?.ciphertext || "").trim();
    if (!/^[A-Za-z0-9+/=_-]{8,64}$/.test(iv) || !/^[A-Za-z0-9+/=_-]{16,24000}$/.test(ciphertext)) {
      return jsonResponse(
        { ok: false, error: "Nieprawidłowe pola kryptograficzne E2EE (iv / ciphertext)." },
        400
      );
    }
    content = "";
  } else {
    if (channel.isEncrypted) {
      return jsonResponse(
        { ok: false, error: "Ten kanał wymaga szyfrowania E2EE (e2ee: true, iv, ciphertext)." },
        400
      );
    }
    content = sanitizeZcordText(body?.content || "", limits.maxMsgLen + 1);
    if (content.length > limits.maxMsgLen) {
      return jsonResponse(
        {
          ok: false,
          error: `Wiadomość przekracza limit ${limits.maxMsgLen} znaków dla pakietu ZCord ${session.tier.toUpperCase()}.`
        },
        400
      );
    }
    if (hasDangerousUriScheme(content)) {
      return jsonResponse(
        { ok: false, error: "Wykryto niedozwolony link (javascript:/vbscript:/data:text/html). Wiadomość zablokowana." },
        400
      );
    }

    if (body?.poll && typeof body.poll === "object") {
      if (!limits.canPoll) {
        return jsonResponse(
          { ok: false, error: "Tworzenie ankiet w czacie wymaga pakietu ZCord Plus lub wyższego." },
          403
        );
      }
      const question = sanitizeZcordText(body.poll.question || "", 200);
      if (question.length < 3) {
        return jsonResponse({ ok: false, error: "Pytanie ankiety musi mieć co najmniej 3 znaki." }, 400);
      }
      if (hasDangerousUriScheme(question)) {
        return jsonResponse({ ok: false, error: "Wykryto niedozwolony link w pytaniu ankiety." }, 400);
      }
      const rawOptions = Array.isArray(body.poll.options) ? body.poll.options : [];
      const cleanOptions = [];
      for (const opt of rawOptions.slice(0, 5)) {
        const label = sanitizeZcordText(typeof opt === "string" ? opt : (opt?.label || opt?.text || ""), 80);
        if (!label) continue;
        if (hasDangerousUriScheme(label)) {
          return jsonResponse({ ok: false, error: "Wykryto niedozwolony link w opcji ankiety." }, 400);
        }
        cleanOptions.push(label);
      }
      if (cleanOptions.length < 2 || cleanOptions.length > 5) {
        return jsonResponse({ ok: false, error: "Ankieta musi zawierać od 2 do 5 opcji." }, 400);
      }
      pollObj = {
        question,
        options: cleanOptions.map((label, idx) => ({ index: idx, label, votes: [] }))
      };
      if (!content) {
        content = question;
      }
    }

    if (!content && !pollObj) {
      return jsonResponse({ ok: false, error: "Wiadomość nie może być pusta." }, 400);
    }
  }

  // Duplicate spam filter (10s window for identical consecutive message)
  const fingerprint = isE2ee
    ? `e2ee:${ciphertext.slice(0, 128)}`
    : `txt:${content.toLowerCase()}|${pollObj ? pollObj.question.toLowerCase() : ""}`;
  if (
    lastRate &&
    lastRate.lastChannelId === channelId &&
    lastRate.lastFingerprint === fingerprint &&
    nowMs - Number(lastRate.lastSentMs || 0) < ZCORD_DUPLICATE_WINDOW_MS
  ) {
    return jsonResponse(
      { ok: false, error: "Wykryto duplikat wiadomości (filtr antyspamowy 10s)." },
      429
    );
  }

  const messages = await readZcordMessages(env, channelId);

  let replyToId = null;
  let replyPreview = null;
  const rawReplyId = String(body?.replyToId || "").trim().slice(0, 64);
  if (rawReplyId) {
    const targetMsg = messages.find((m) => m.id === rawReplyId);
    if (targetMsg) {
      replyToId = targetMsg.id;
      replyPreview = {
        id: targetMsg.id,
        authorNick: targetMsg.authorNick || "Uczeń ZSA",
        snippet: targetMsg.e2ee ? "[Wiadomość zaszyfrowana E2EE]" : String(targetMsg.content || "").slice(0, 80)
      };
    }
  }

  const avatarEntry = getZcordAvatarMem().get(session.sub);
  const authorAvatar = avatarEntry && avatarEntry.expiresAtMs > nowMs ? avatarEntry.avatarDataUrl : "";
  const nowIso = new Date(nowMs).toISOString();
  const msg = {
    id: `msg_${nowMs}_${randomHex(5)}`,
    channelId,
    authorHash: session.sub,
    authorNick: session.nick,
    authorTier: session.tier,
    authorIsUltra: session.isUltra,
    authorAvatar,
    content,
    e2ee: isE2ee,
    ...(isE2ee ? { iv, ciphertext } : {}),
    replyToId,
    replyPreview,
    poll: pollObj,
    reactions: {},
    createdAtMs: nowMs,
    updatedAtMs: nowMs,
    createdAtUtc: nowIso,
    updatedAtUtc: nowIso
  };

  messages.push(msg);
  await saveZcordMessages(env, channelId, messages);

  const nextRate = {
    lastSentMs: nowMs,
    lastChannelId: channelId,
    lastFingerprint: fingerprint,
    expiresAtMs: nowMs + 60_000
  };
  userRateMem.set(session.sub, nextRate);
  pruneExpiryMap(userRateMem, nowMs, 2000);
  if (env.ZSA_KV) {
    try {
      await env.ZSA_KV.put(`zcord_rl:${session.sub}`, JSON.stringify(nextRate), { expirationTtl: 60 });
    } catch {
      // isolate Map above already tracks slowmode
    }
  }

  return jsonResponse({
    ok: true,
    message: formatZcordMessage(msg, session.sub, channel)
  });
}

async function handleZcordMessagesDelete(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;

  const url = new URL(request.url);
  let body = {};
  try {
    const rawText = await request.text();
    if (rawText && rawText.trim()) {
      body = JSON.parse(rawText);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || url.searchParams.get("channelId") || "").trim();
  const messageId = String(body?.messageId || url.searchParams.get("messageId") || "").trim();
  if (!channelId || !messageId) {
    return jsonResponse({ ok: false, error: "Wymagane pola: channelId oraz messageId." }, 400);
  }
  if (channelId === ZCORD_AD_CHANNEL.id) {
    return jsonResponse({ ok: false, error: "Nie można usuwać kart w kanale #zsa-oferty." }, 403);
  }

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok) {
    return jsonResponse({ ok: false, error: access.error }, access.status);
  }

  const messages = await readZcordMessages(env, channelId);
  const idx = messages.findIndex((m) => m.id === messageId);
  if (idx === -1) {
    return jsonResponse({ ok: false, error: "Nie znaleziono wiadomości." }, 404);
  }

  const target = messages[idx];
  const isAuthor = target.authorHash === session.sub;
  const isChannelOwner = !access.channel.isOfficial && access.channel.ownerHash === session.sub;
  if (!isAuthor && !isChannelOwner) {
    return jsonResponse(
      { ok: false, error: "Możesz usunąć tylko własną wiadomość lub wiadomość na własnym kanale." },
      403
    );
  }

  messages.splice(idx, 1);
  await saveZcordMessages(env, channelId, messages);
  return jsonResponse({ ok: true, deleted: true, messageId });
}

async function handleZcordPollVote(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || "").trim();
  const messageId = String(body?.messageId || "").trim();
  const optionIndex = Number(body?.optionIndex);
  if (!channelId || !messageId || !Number.isInteger(optionIndex) || optionIndex < 0) {
    return jsonResponse({ ok: false, error: "Wymagane pola: channelId, messageId oraz optionIndex." }, 400);
  }

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok || access.isAdChannel) {
    return jsonResponse({ ok: false, error: access.error || "Brak dostępu do kanału." }, access.status || 403);
  }

  const messages = await readZcordMessages(env, channelId);
  const msg = messages.find((m) => m.id === messageId);
  if (!msg || !msg.poll || !Array.isArray(msg.poll.options)) {
    return jsonResponse({ ok: false, error: "Nie znaleziono ankiety." }, 404);
  }
  if (optionIndex >= msg.poll.options.length) {
    return jsonResponse({ ok: false, error: "Nieprawidłowy indeks opcji ankiety." }, 400);
  }

  for (const opt of msg.poll.options) {
    opt.votes = Array.isArray(opt.votes) ? opt.votes.filter((h) => h !== session.sub) : [];
  }
  msg.poll.options[optionIndex].votes.push(session.sub);
  msg.updatedAtMs = Date.now();
  msg.updatedAtUtc = new Date(msg.updatedAtMs).toISOString();
  await saveZcordMessages(env, channelId, messages);

  return jsonResponse({
    ok: true,
    poll: formatZcordPoll(msg.poll, session.sub)
  });
}

async function handleZcordReactions(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;
  if (!ZCORD_TIER_LIMITS[session.tier].canReact) {
    return jsonResponse(
      { ok: false, error: "Reakcje w czacie wymagają pakietu ZCord Plus lub wyższego." },
      403
    );
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || "").trim();
  const messageId = String(body?.messageId || "").trim();
  const emoji = String(body?.emoji || "").trim();
  if (!channelId || !messageId || !ALLOWED_ZCORD_REACTIONS.has(emoji)) {
    return jsonResponse(
      { ok: false, error: "Wymagane prawidłowe pola: channelId, messageId oraz dozwolony symbol reakcji." },
      400
    );
  }

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok || access.isAdChannel) {
    return jsonResponse({ ok: false, error: access.error || "Brak dostępu do kanału." }, access.status || 403);
  }

  const messages = await readZcordMessages(env, channelId);
  const msg = messages.find((m) => m.id === messageId);
  if (!msg) {
    return jsonResponse({ ok: false, error: "Nie znaleziono wiadomości." }, 404);
  }

  if (!msg.reactions || typeof msg.reactions !== "object") {
    msg.reactions = {};
  }
  const current = Array.isArray(msg.reactions[emoji]) ? msg.reactions[emoji] : [];
  if (current.includes(session.sub)) {
    const next = current.filter((h) => h !== session.sub);
    if (next.length === 0) {
      delete msg.reactions[emoji];
    } else {
      msg.reactions[emoji] = next;
    }
  } else {
    if (!msg.reactions[emoji] && Object.keys(msg.reactions).length >= 12) {
      return jsonResponse({ ok: false, error: "Osiągnięto limit 12 różnych reakcji pod wiadomością." }, 400);
    }
    msg.reactions[emoji] = [...current, session.sub];
  }

  msg.updatedAtMs = Date.now();
  msg.updatedAtUtc = new Date(msg.updatedAtMs).toISOString();
  await saveZcordMessages(env, channelId, messages);

  return jsonResponse({
    ok: true,
    reactions: formatZcordReactions(msg.reactions, session.sub)
  });
}

async function handleZcordPins(request, env, defaultAction = "add") {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;
  if (!ZCORD_TIER_LIMITS[session.tier].canPins) {
    return jsonResponse(
      { ok: false, error: "Tablica Klasy (przypięte notatki) wymaga pakietu ZCord Pro lub Max." },
      403
    );
  }

  const url = new URL(request.url);
  let body = {};
  try {
    const rawText = await request.text();
    if (rawText && rawText.trim()) {
      body = JSON.parse(rawText);
    }
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || url.searchParams.get("channelId") || "").trim();
  const action = String(body?.action || defaultAction).trim().toLowerCase();
  if (!channelId) {
    return jsonResponse({ ok: false, error: "Wymagane pole channelId." }, 400);
  }

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok || access.isAdChannel) {
    return jsonResponse({ ok: false, error: access.error || "Brak dostępu do kanału." }, access.status || 403);
  }

  const pins = await readZcordPins(env, channelId);

  if (action === "delete" || action === "remove") {
    const pinId = String(body?.pinId || body?.id || url.searchParams.get("pinId") || "").trim();
    if (!pinId) {
      return jsonResponse({ ok: false, error: "Wymagane pole pinId do usunięcia notatki." }, 400);
    }
    const idx = pins.findIndex((p) => p.id === pinId);
    if (idx === -1) {
      return jsonResponse({ ok: false, error: "Nie znaleziono przypiętej notatki." }, 404);
    }
    const target = pins[idx];
    const isAuthor = target.authorHash === session.sub;
    const isChannelOwner = !access.channel.isOfficial && access.channel.ownerHash === session.sub;
    if (!isAuthor && !isChannelOwner) {
      return jsonResponse({ ok: false, error: "Możesz usunąć tylko własną notatkę lub notatkę na własnym kanale." }, 403);
    }
    pins.splice(idx, 1);
    await saveZcordPins(env, channelId, pins);
    return jsonResponse({
      ok: true,
      pins: pins.map((p) => formatZcordPin(p, session.sub, access.channel))
    });
  }

  if (pins.length >= ZCORD_MAX_PINS_PER_CHANNEL) {
    return jsonResponse(
      { ok: false, error: `Tablica Klasy może zawierać maksymalnie ${ZCORD_MAX_PINS_PER_CHANNEL} przypiętych notatek na kanał.` },
      400
    );
  }

  const title = sanitizeZcordText(body?.title || "", 100);
  const noteBody = sanitizeZcordText(body?.body ?? body?.content ?? body?.text ?? "", 1000);
  if (title.length < 2 || noteBody.length < 1) {
    return jsonResponse({ ok: false, error: "Wymagane pola title (min. 2 znaki) oraz body." }, 400);
  }
  if (hasDangerousUriScheme(title) || hasDangerousUriScheme(noteBody)) {
    return jsonResponse({ ok: false, error: "Wykryto niedozwolony link w treści notatki." }, 400);
  }

  const pin = {
    id: `pin_${randomHex(6)}`,
    title,
    body: noteBody,
    authorHash: session.sub,
    authorNick: session.nick,
    createdAtUtc: new Date().toISOString()
  };
  pins.unshift(pin);
  await saveZcordPins(env, channelId, pins);

  return jsonResponse({
    ok: true,
    pins: pins.map((p) => formatZcordPin(p, session.sub, access.channel))
  });
}

async function handleZcordPomodoro(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;
  if (!ZCORD_TIER_LIMITS[session.tier].canPomodoro) {
    return jsonResponse(
      { ok: false, error: "Pokój Nauki Pomodoro wymaga pakietu ZCord Max lub ZSA ULTRA." },
      403
    );
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = String(body?.channelId || "").trim();
  const action = String(body?.action || "").trim().toLowerCase();
  if (!channelId || !["start", "pause", "reset"].includes(action)) {
    return jsonResponse(
      { ok: false, error: "Wymagane pola: channelId oraz action (start | pause | reset)." },
      400
    );
  }

  const access = await resolveZcordChannelAccess(env, channelId, session);
  if (!access.ok || access.isAdChannel) {
    return jsonResponse({ ok: false, error: access.error || "Brak dostępu do kanału." }, access.status || 403);
  }

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const existing = await readZcordPomodoro(env, channelId);
  const reqMinutes = Number(body?.minutes);
  const minutes = Number.isFinite(reqMinutes) && reqMinutes > 0
    ? Math.max(1, Math.min(90, Math.floor(reqMinutes)))
    : Number(existing?.minutes || 25);

  let next;
  if (action === "start") {
    const resumeSec =
      existing && existing.state === "paused" && Number(existing.remainingSec) > 0 && !Number.isFinite(reqMinutes)
        ? Number(existing.remainingSec)
        : minutes * 60;
    const durationSec = minutes * 60;
    next = {
      state: "running",
      minutes,
      durationSec,
      remainingSec: resumeSec,
      startedAtUtc: nowIso,
      endsAtMs: nowMs + resumeSec * 1000,
      startedByNick: session.nick,
      updatedAtUtc: nowIso
    };
  } else if (action === "pause") {
    const currentFormatted = formatZcordPomodoro(existing, nowMs);
    const remainingSec = currentFormatted ? currentFormatted.remainingSec : minutes * 60;
    next = {
      state: remainingSec > 0 ? "paused" : "idle",
      minutes: existing?.minutes || minutes,
      durationSec: existing?.durationSec || minutes * 60,
      remainingSec,
      startedAtUtc: existing?.startedAtUtc || null,
      endsAtMs: null,
      startedByNick: session.nick,
      updatedAtUtc: nowIso
    };
  } else {
    next = {
      state: "idle",
      minutes,
      durationSec: minutes * 60,
      remainingSec: minutes * 60,
      startedAtUtc: null,
      endsAtMs: null,
      startedByNick: session.nick,
      updatedAtUtc: nowIso
    };
  }

  if (env.ZSA_KV) {
    await env.ZSA_KV.put(`zcord_pomo:${channelId}`, JSON.stringify(next), { expirationTtl: 86400 });
  }

  return jsonResponse({
    ok: true,
    pomodoro: formatZcordPomodoro(next, nowMs)
  });
}

async function handleZcordReport(request, env) {
  const auth = await verifyZcordToken(request, env);
  if (!auth.ok) {
    return jsonResponse({ ok: false, error: auth.error }, auth.status);
  }
  const { session } = auth;

  const rlKey = `ratelimit:zcord_report:${session.sub}`;
  const rl = await checkRateLimit(env, rlKey);
  if (rl.blocked) {
    return jsonResponse(
      { ok: false, error: `Przekroczono limit zgłoszeń. Spróbuj ponownie za ${rl.retryAfterSec}s.` },
      429
    );
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const channelId = sanitizeZcordText(body?.channelId || "", 64);
  const messageId = sanitizeZcordText(body?.messageId || "", 64);
  const reason = sanitizeZcordText(body?.reason || "", 400).replace(/<[^>]*>/g, "");
  if (!channelId || !messageId || reason.length < 3) {
    return jsonResponse(
      { ok: false, error: "Wymagane pola: channelId, messageId oraz reason (min. 3 znaki)." },
      400
    );
  }

  const report = {
    id: `zrep_${randomHex(8)}`,
    channelId,
    messageId,
    reason,
    reporterHash: session.sub,
    reporterNick: session.nick,
    ip: getClientIp(request),
    createdAtUtc: new Date().toISOString()
  };

  if (env.ZSA_KV) {
    let reports = [];
    const raw = await env.ZSA_KV.get("zcord_reports");
    if (raw) {
      try {
        const parsed = JSON.parse(raw);
        if (Array.isArray(parsed)) reports = parsed;
      } catch {
        reports = [];
      }
    }
    reports.unshift(report);
    await env.ZSA_KV.put("zcord_reports", JSON.stringify(reports.slice(0, ZCORD_MAX_REPORTS)));
  }

  await recordFailedAttempt(env, rlKey);
  return jsonResponse({ ok: true, reportId: report.id });
}

// ============================================================================
// Main Router
// ============================================================================

async function routeRequest(request, env) {
  const url = new URL(request.url);
  const path = url.pathname;

  // Health, Admin Portal, Teacher Web Dashboard, ZET Web UI & ISP Info
  if (request.method === "GET" && path === "/health") {
    return jsonResponse({
      ok: true,
      service: "zsa-os-billing-v8",
      version: "9.4.0",
      dbEncryption: Boolean(env?.ZSA_KV?.encryptionActive || isDbEncryptionActive(env))
    });
  }
  if (request.method === "GET" && path === "/admin") {
    return htmlResponse(renderAdminPortalHtml());
  }
  if (request.method === "GET" && path === "/teacher") {
    return htmlResponse(renderTeacherDashboardHtml());
  }
  if (request.method === "GET" && path === "/send") {
    return htmlResponse(renderZsendPageHtml());
  }
  if (request.method === "GET" && path === "/api/net/info") {
    return handleNetInfo(request);
  }

  // 12. Security Audit Log, Device Enrollment, Boot Events & Teacher Exams (9.4.0)
  if (request.method === "GET" && path === "/api/admin/audit-log") {
    return await handleAdminAuditLogGet(request, env);
  }
  if (request.method === "POST" && path === "/api/fleet/enroll") {
    return await handleFleetEnroll(request, env);
  }
  if (request.method === "POST" && path === "/api/fleet/boot-event") {
    return await handleFleetBootEvent(request, env);
  }
  if (request.method === "POST" && path === "/api/teacher/login") {
    return await handleTeacherLogin(request, env);
  }
  if (request.method === "POST" && path === "/api/teacher/logout") {
    return await handleTeacherLogout(request, env);
  }
  if (request.method === "POST" && path === "/api/teacher/exams/create") {
    return await handleTeacherExamsCreate(request, env);
  }
  if (request.method === "GET" && path === "/api/teacher/exams") {
    return await handleTeacherExamsGet(request, url, env);
  }
  if (request.method === "POST" && path === "/api/exams/progress") {
    return await handleExamsProgress(request, env);
  }
  if (request.method === "POST" && path === "/api/exams/result") {
    return await handleExamsResult(request, env);
  }

  // 10. Download Security Whitelist (SHA-256 Anti-Tamper) & Student Appeals
  if (request.method === "GET" && path === "/api/security/file-check") {
    return await handleSecurityFileCheck(url, env);
  }
  if (request.method === "POST" && path === "/api/security/blocked-file") {
    return await handleSecurityAppealOrBlocked(request, env, false);
  }
  if (request.method === "POST" && path === "/api/security/appeal") {
    return await handleSecurityAppealOrBlocked(request, env, true);
  }
  if (request.method === "GET" && path === "/api/admin/appeals") {
    return await handleAdminAppealsGet(request, env);
  }
  if (request.method === "POST" && path === "/api/admin/appeals/decide") {
    return await handleAdminAppealsDecide(request, env);
  }
  if (request.method === "DELETE" && path === "/api/admin/whitelist") {
    return await handleAdminWhitelistDelete(request, url, env);
  }
  if (request.method === "GET" && path === "/api/admin/zcord-reports") {
    return await handleAdminZcordReportsGet(request, env);
  }

  // 11. Classrooms / Labs, PC Activity History & Teacher Download Decision
  if (request.method === "GET" && path === "/api/teacher/rooms") {
    return await handleTeacherRoomsGet(env);
  }
  if (request.method === "POST" && path === "/api/admin/rooms") {
    return await handleAdminRoomsPost(request, env);
  }
  if (request.method === "DELETE" && path === "/api/admin/rooms") {
    return await handleAdminRoomsDelete(request, url, env);
  }
  if (request.method === "POST" && path === "/api/fleet/history") {
    return await handleFleetHistoryPost(request, env);
  }
  if (request.method === "GET" && path === "/api/teacher/history") {
    return await handleTeacherHistoryGet(request, url, env);
  }
  if (request.method === "GET" && path === "/api/teacher/devices") {
    return await handleTeacherDevicesGet(request, url, env);
  }
  if (request.method === "POST" && path === "/api/teacher/download-decision") {
    return await handleTeacherDownloadDecision(request, env);
  }

  // 9. ZCord Real-Time Messenger API
  if (request.method === "POST" && path === "/api/zcord/auth") {
    return await handleZcordAuth(request, env);
  }
  if (request.method === "GET" && path === "/api/zcord/channels") {
    return await handleZcordChannelsGet(request, env);
  }
  if (request.method === "POST" && path === "/api/zcord/channels") {
    return await handleZcordChannelsPost(request, env);
  }
  if (request.method === "POST" && path === "/api/zcord/channels/join") {
    return await handleZcordChannelsJoin(request, env);
  }
  if (request.method === "DELETE" && path === "/api/zcord/channels") {
    return await handleZcordChannelsDelete(request, env);
  }
  if (request.method === "GET" && path === "/api/zcord/messages") {
    return await handleZcordMessagesGet(request, url, env);
  }
  if (request.method === "POST" && path === "/api/zcord/messages") {
    return await handleZcordMessagesPost(request, env);
  }
  if (request.method === "DELETE" && path === "/api/zcord/messages") {
    return await handleZcordMessagesDelete(request, env);
  }
  if (request.method === "POST" && path === "/api/zcord/polls/vote") {
    return await handleZcordPollVote(request, env);
  }
  if (request.method === "POST" && path === "/api/zcord/reactions") {
    return await handleZcordReactions(request, env);
  }
  if (request.method === "POST" && path === "/api/zcord/pins") {
    return await handleZcordPins(request, env, "add");
  }
  if (request.method === "DELETE" && path === "/api/zcord/pins") {
    return await handleZcordPins(request, env, "delete");
  }
  if (request.method === "POST" && path === "/api/zcord/pomodoro") {
    return await handleZcordPomodoro(request, env);
  }
  if (request.method === "POST" && path === "/api/zcord/report") {
    return await handleZcordReport(request, env);
  }

  // 6. ZSA Store Reviews DB
  if (request.method === "GET" && path === "/api/store/reviews") {
    return await handleStoreReviewsGet(url, env);
  }
  if (request.method === "POST" && path === "/api/store/reviews") {
    return await handleStoreReviewsPost(request, env);
  }
  if (request.method === "DELETE" && path === "/api/store/reviews") {
    return await handleStoreReviewsDelete(request, env);
  }

  // 7. Confidential Blocklist Report Queue
  if (request.method === "POST" && path === "/api/reports/block") {
    return await handleBlockReportPost(request, env);
  }
  if (request.method === "GET" && path === "/api/admin/block-reports") {
    return await handleAdminBlockReportsGet(request, env);
  }

  // 8. Confidential ZAS AI Assistant Proxy
  if (request.method === "POST" && path === "/api/ai/chat") {
    return await handleAiChat(request, env);
  }

  // 5. ZET API
  if (request.method === "POST" && path === "/api/zsend/create") {
    return await handleZsendCreate(request, env);
  }
  if (request.method === "GET" && path === "/api/zsend/info") {
    return await handleZsendInfo(url, env);
  }
  if (request.method === "GET" && path === "/api/zsend/download") {
    return await handleZsendDownload(url, env);
  }

  // 1. Admin Auth
  if (request.method === "POST" && path === "/api/admin/login") {
    return await handleAdminLogin(request, env);
  }
  if (request.method === "POST" && path === "/api/admin/logout") {
    return await handleAdminLogout(request, env);
  }

  // 2. Fleet Monitoring, Admin Commands & Signed Grants
  if (request.method === "POST" && path === "/api/fleet/heartbeat") {
    return await handleFleetHeartbeat(request, env);
  }
  if (request.method === "GET" && path === "/api/admin/devices") {
    return await handleAdminDevices(request, env);
  }
  if (request.method === "POST" && path === "/api/admin/command") {
    return await handleAdminCommand(request, env);
  }
  if (request.method === "POST" && path === "/api/admin/grant") {
    return await handleAdminGrant(request, env);
  }

  // 3. Silent Teacher / Veyon Dashboard API
  if (request.method === "POST" && path === "/api/teacher/alert") {
    return await handleTeacherAlert(request, env);
  }
  if (request.method === "GET" && path === "/api/teacher/alerts") {
    return await handleTeacherAlertsList(request, env);
  }
  if (request.method === "POST" && path === "/api/teacher/allow") {
    return await handleTeacherAllow(request, env);
  }

  // 4. Cloud Accounts & Per-User 2FA
  if (request.method === "POST" && path === "/api/account/sync") {
    return await handleAccountSync(request, env);
  }
  if (request.method === "POST" && path === "/api/account/trial") {
    return await handleAccountTrial(request, env);
  }
  if (request.method === "POST" && path === "/api/account/avatar") {
    return await handleAccountAvatar(request, env);
  }
  if (request.method === "POST" && path === "/api/account/unlink-device") {
    return await handleAccountUnlinkDevice(request, env);
  }
  if (request.method === "POST" && path === "/api/account/2fa/setup") {
    return await handleAccount2faSetup(request, env);
  }
  if (request.method === "POST" && path === "/api/account/2fa/confirm") {
    return await handleAccount2faConfirm(request, env);
  }
  if (request.method === "POST" && path === "/api/account/2fa/verify") {
    return await handleAccount2faVerify(request, env);
  }
  if (request.method === "POST" && path === "/api/account/2fa/disable") {
    return await handleAccount2faDisable(request, env);
  }

  // Legacy v8 Billing & Troll endpoints
  if (request.method === "POST" && path === "/webhook/stripe") {
    return await handleStripeWebhook(request, env);
  }
  if (request.method === "GET" && path === "/api/license/verify") {
    return await handleLicenseVerify(url, env);
  }
  if (request.method === "POST" && path === "/api/troll/send") {
    return await handleTrollSend(request, env);
  }
  if (request.method === "GET" && path === "/api/troll/poll") {
    return await handleTrollPoll(url, env);
  }

  return jsonResponse({ ok: false, error: "Nie znaleziono zasobu." }, 404);
}

const LARGE_POST_EXEMPT_PATHS = new Set([
  "/api/zsend/create",
  "/api/account/avatar",
  "/webhook/stripe"
]);

export default {
  async fetch(request, env) {
    let path = "/";
    try {
      const url = new URL(request.url);
      path = url.pathname;

      if (request.method === "OPTIONS") {
        const allowOrigin = resolveCorsOrigin(request, path);
        return new Response(null, { status: 204, headers: corsHeaders({}, allowOrigin) });
      }

      if (request.method === "POST") {
        const rl = checkPublicPostRateLimit(request, path);
        if (!rl.allowed) {
          return applyResponseSecurityHeaders(
            request,
            jsonResponse(
              { ok: false, error: `Zbyt wiele żądań. Spróbuj ponownie za ${rl.retryAfterSec}s.`, retryAfterSec: rl.retryAfterSec },
              429
            ),
            path
          );
        }
      }

      let rawBody;
      if (request.method === "POST" && !LARGE_POST_EXEMPT_PATHS.has(path)) {
        const clHeader = request.headers.get("Content-Length");
        if (clHeader !== null && Number.isFinite(Number(clHeader)) && Number(clHeader) > MAX_JSON_BODY_BYTES) {
          return applyResponseSecurityHeaders(
            request,
            jsonResponse({ ok: false, error: "Żądanie przekracza maksymalny rozmiar 64 KB." }, 413),
            path
          );
        }
        try {
          rawBody = await request.clone().text();
          if (new TextEncoder().encode(rawBody).byteLength > MAX_JSON_BODY_BYTES) {
            return applyResponseSecurityHeaders(
              request,
              jsonResponse({ ok: false, error: "Żądanie przekracza maksymalny rozmiar 64 KB." }, 413),
              path
            );
          }
        } catch {
          rawBody = undefined;
        }
      }

      const store = createStore(env);
      const envWithStore = Object.assign(Object.create(null), env || {}, {
        ZSA_KV: store,
        _RAW_KV: env ? env.ZSA_KV : undefined,
        ...(typeof rawBody === "string" ? { _rawBody: rawBody } : {})
      });

      const response = await routeRequest(request, envWithStore);
      return applyResponseSecurityHeaders(request, response, path);
    } catch (err) {
      console.error("ZSA Worker unhandled error:", path, err?.stack || err?.message || err);
      return applyResponseSecurityHeaders(
        request,
        jsonResponse({ ok: false, error: "Błąd wewnętrzny serwera ZSA." }, 500),
        path
      );
    }
  }
};
