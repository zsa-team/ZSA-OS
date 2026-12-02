import { bookmark, zetMark, pageStyle } from "./indeks-web.mjs";

/**
 * ZSA OS 9.1.2 — Billing, Fleet Admin, Silent Teacher Dashboard, Cloud Accounts, 2FA, ZET, Store Reviews, Block Reports & ZAS AI Proxy Worker
 *
 * Magazyn danych: Cloudflare D1 (ZSA_DB, tabela kv_store — 100 000 zapisów/dzień Free) + ZSA_KV dla dużych plików binarnych ZET (> 500 KB).
 *
 * Endpointy v8 (zachowana pełna kompatybilność wsteczna):
 *   GET  /health
 *   POST /webhook/stripe        — Weryfikacja podpisu Stripe HMAC-SHA256 + wystawienie klucza ZSA8-... / kredytów
 *   GET  /api/license/verify    — Weryfikacja podpisu ECDSA P-256 klucza ZSA8-... + status w magazynie
 *   POST /api/troll/send        — Wysyłka trollingu z weryfikacją limitów, opt-in i immunitetu ULTRA
 *   GET  /api/troll/poll        — Pobieranie kolejki trollingów dla podłączonego PC (opt-in, bez ULTRA)
 *
 * Endpointy v9 / v9.0.1 / v9.1.0 / v9.1.1 / v9.1.2:
 *   POST /api/admin/login       — RFC 6238 TOTP (6 cyfr, 30s, ±1 krok, anti-replay, rate-limit) -> 15-min HMAC token
 *   POST /api/admin/logout      — Unieważnienie tokena admina w ZSA_KV (revoked_token:<jti>, TTL 900s)
 *   POST /api/fleet/heartbeat   — Heartbeat PC ucznia + odbiór oczekujących komend (KV write throttled 10 min / zmiana stanu)
 *   GET  /api/admin/devices     — Lista aktywnych urządzeń floty (fleet:*)
 *   POST /api/admin/command     — Kolejkowanie komend administracyjnych dla urządzenia lub ALL
 *   POST /api/admin/grant       — Podpisane ECDSA P-256 (IEEE P1363) nadanie pakietu/monet/przepustki/ZSend PRO
 *   POST /api/teacher/alert     — Cichy alert nauczyciela (ZERO popupu u ucznia; ULTRA ignorowane)
 *   GET  /api/teacher/alerts    — Lista alertów dla panelu nauczyciela (Admin Token lub X-Teacher-Pin)
 *   POST /api/teacher/allow     — Zezwolenie nauczyciela (teacher_allow) dla PC (Admin Token lub X-Teacher-Pin)
 *   GET  /teacher               — Responsywny ciemny panel WWW dla nauczyciela (100% PL, bez instalacji)
 *   POST /api/account/sync      — Chmurowa baza konta (account:<librusHash>), nickname, limity urządzeń, 2FA, granty, ZSend PRO
 *   POST /api/account/trial     — Jednorazowy okres próbny 10 min (weryfikowany serwerowo w ZSA_KV)
 *   POST /api/account/avatar    — Zapis awatara konta (max 90 KB)
 *   POST /api/account/unlink-device — Odpięcie urządzenia od konta
 *   POST /api/account/2fa/setup     — Konfiguracja TOTP ucznia + 4 kody zapasowe SHA-256
 *   POST /api/account/2fa/confirm   — Potwierdzenie i aktywacja 2FA ucznia
 *   POST /api/account/2fa/verify    — Weryfikacja kodu TOTP lub kodu zapasowego
 *   POST /api/account/2fa/disable   — Wyłączenie 2FA ucznia
 *   POST /api/zsend/create          — ZET: wysłanie pliku i wygenerowanie 6-cyfrowego kodu
 *   GET  /api/zsend/info            — ZET: metadane pliku po 6-cyfrowym kodzie
 *   GET  /api/zsend/download        — ZET: pobranie pliku (binarnie lub ?format=json)
 *   GET  /send                      — ZET: mobilny panel WWW (100% PL, QR, AES-256 WebCrypto)
 *   GET  /api/store/reviews         — ZSA Store: pobranie opinii i średniej oceny (appId: zet|ztv|zas)
 *   POST /api/store/reviews         — ZSA Store: dodanie/aktualizacja opinii (wymagany librusHash)
 *   DELETE /api/store/reviews       — ZSA Store: usunięcie własnej opinii (wymagany librusHash)
 *   POST /api/reports/block         — Zgłoszenie serwisu do bloklisty (kolejka 200 zgłoszeń w ZSA_KV)
 *   GET  /api/admin/block-reports   — Pobranie kolejki zgłoszeń bloklisty (wymagany Admin Bearer token)
 *   POST /api/ai/chat               — Poufne proxy AI dla asystenta ZAS (Groq lub Gemini, sekret ZSA_AI_API_KEY)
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
  "admin_ota_update"
]);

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
  "troll_one",
  "troll_all",
  "coins",
  "ai_pass",
  "games_pass"
]);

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
const ALLOWED_STORE_APP_IDS = new Set(["zet", "ztv", "zas"]);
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
  "X-Content-Type-Options": "nosniff",
  "Referrer-Policy": "no-referrer"
};

const HTML_CSP =
  "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'; font-src 'self' data:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'; form-action 'self'";

function corsHeaders(extra = {}) {
  return {
    "Access-Control-Allow-Origin": "*",
    "Access-Control-Allow-Methods": "GET, POST, DELETE, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type, Authorization, Stripe-Signature, X-Teacher-Pin",
    ...SECURITY_HEADERS,
    ...extra
  };
}

function jsonResponse(data, status = 200) {
  return new Response(JSON.stringify(data), {
    status,
    headers: corsHeaders({
      "Content-Type": "application/json; charset=utf-8"
    })
  });
}

function htmlResponse(html, status = 200) {
  return new Response(html, {
    status,
    headers: {
      "Content-Type": "text/html; charset=utf-8",
      "Cache-Control": "no-store",
      ...SECURITY_HEADERS,
      "Content-Security-Policy": HTML_CSP
    }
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

// ============================================================================
// Drop-In Cloudflare D1 Storage Adapter (100,000 writes/day Free Tier)
// Keeps raw ZSA_KV for large binary ZET payloads (> 500 KB up to 24 MB).
// ============================================================================

const MAX_D1_BINARY_BYTES = 500 * 1024; // 500 KB -> ~683 KB Base64 (< 1 MB D1 SQLite limit)

function createStore(env) {
  const db = env && env.ZSA_DB ? env.ZSA_DB : null;
  const rawKv = env && env.ZSA_KV ? env.ZSA_KV : null;
  if (!db && !rawKv) return null;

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
          if (type === "json") {
            try {
              return JSON.parse(row.v);
            } catch {
              return null;
            }
          }
          return String(row.v);
        } catch (dbErr) {
          console.error("D1 get failed:", k, dbErr?.message || dbErr);
          return null;
        }
      }

      if (rawKv) {
        try {
          return await rawKv.get(k, opts);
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

      const strVal = typeof val === "string" ? val : String(val ?? "");
      if (db) {
        try {
          await db
            .prepare("INSERT OR REPLACE INTO kv_store (k, v, exp) VALUES (?, ?, ?)")
            .bind(k, strVal, exp)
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
          await rawKv.put(k, strVal, opts);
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

async function verifyTeacherOrAdminAuth(request, env) {
  const authHeader = request.headers.get("Authorization") || "";
  if (authHeader.startsWith("Bearer ")) {
    const adminCheck = await verifyAdminToken(request, env);
    if (adminCheck.ok) {
      return { ok: true, mode: "admin" };
    }
  }

  const pinHeader = String(request.headers.get("X-Teacher-Pin") || "").trim();
  const expectedPin = String(env.ZSA_TEACHER_PIN || "").trim();
  if (!pinHeader) {
    return { ok: false, status: 401, error: "Wymagany token Admina lub nagłówek X-Teacher-Pin." };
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
    return jsonResponse(
      { ok: false, error: "Ten kod TOTP został już użyty. Poczekaj na następny 30-sekundowy kod." },
      401
    );
  }

  await clearRateLimit(env, rlKey, rl);
  const issued = await signAdminToken(env);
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
  return jsonResponse({ ok: true, revoked: true });
}

// ============================================================================
// 2. Admin Fleet Monitoring, Commands & Signed Grants
// ============================================================================

async function handleFleetHeartbeat(request, env) {
  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse({ ok: false, error: "Nieprawidłowy JSON." }, 400);
  }

  const deviceId = String(body.deviceId || "").trim();
  if (!deviceId || deviceId === "ALL") {
    return jsonResponse({ ok: false, error: "Wymagane prawidłowe pole deviceId." }, 400);
  }

  const nowMs = Date.now();
  const nowIso = new Date(nowMs).toISOString();
  const userName = String(body.studentName || body.userName || "").trim();
  const stationName = String(body.hostName || body.stationName || "").trim();
  const plan = String(body.plan || "free").trim();
  const status = String(body.status || "online").trim();
  const record = {
    deviceId,
    hostName: stationName,
    studentName: userName,
    activeApp: String(body.activeApp || "").trim(),
    plan,
    status,
    isUltra: Boolean(body.isUltra),
    points: Number(body.points || 0),
    strikes: Number(body.strikes || 0),
    version: String(body.version || "9.1.2").trim(),
    librusHash: String(body.librusHash || "").trim(),
    lastSeenUtc: nowIso
  };

  if (env.ZSA_KV) {
    if (!(globalThis.__fleetKvWriteAt instanceof Map)) {
      globalThis.__fleetKvWriteAt = new Map();
    }
    const fingerprint = `${userName}|${plan}|${stationName}|${status}`;
    const prev = globalThis.__fleetKvWriteAt.get(deviceId);
    const shouldWrite = !prev || nowMs - prev.ts >= FLEET_KV_WRITE_INTERVAL_MS || prev.fp !== fingerprint;
    if (shouldWrite) {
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
    return jsonResponse({ ok: false, error: String(err.message || err) }, 500);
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
    } else if (grantType === "coins" && amount > 0) {
      acct.bonusCoins = (acct.bonusCoins || 0) + amount;
    } else if (grantType === "troll_one" && amount > 0) {
      acct.bonusTrollOneCredits = (acct.bonusTrollOneCredits || 0) + amount;
    } else if (grantType === "troll_all" && amount > 0) {
      acct.bonusTrollAllCredits = (acct.bonusTrollAllCredits || 0) + amount;
    }
    await saveCloudAccount(env, librusHash, acct);
  }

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

  if (body.isUltra === true) {
    return jsonResponse({ ok: true, ignored: "ultra" }, 200);
  }

  const nowIso = new Date().toISOString();
  const alert = {
    id: `alert_${Date.now()}_${randomHex(4)}`,
    deviceId: String(body.deviceId || "").trim(),
    hostName: String(body.hostName || "").trim(),
    studentName: String(body.studentName || "Nieznany uczeń").trim(),
    violationType: String(body.violationType || "unknown").trim(),
    targetName: String(body.targetName || "").trim(),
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

function renderTeacherDashboardHtml() {
  return `<!DOCTYPE html>
<html lang="pl">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width, initial-scale=1" />
  <title>Panel nauczyciela</title>
  <style>
    :root {
      --bg: #0b1020;
      --card: #141c33;
      --card-border: #243154;
      --text: #e6ecff;
      --muted: #93a4cc;
      --accent: #3b82f6;
      --ok: #10b981;
      --warn: #f59e0b;
      --danger: #ef4444;
    }
    * { box-sizing: border-box; }
    body {
      margin: 0;
      font-family: system-ui, -apple-system, Segoe UI, Roboto, sans-serif;
      background: radial-gradient(circle at top right, #162244 0%, var(--bg) 60%);
      color: var(--text);
      min-height: 100vh;
    }
    .wrap { max-width: 1040px; margin: 0 auto; padding: 20px 16px 48px; }
    header {
      display: flex; flex-wrap: wrap; gap: 12px; align-items: center; justify-content: space-between;
      margin-bottom: 20px; padding-bottom: 14px; border-bottom: 1px solid var(--card-border);
    }
    .brand { display: flex; align-items: center; gap: 10px; }
    .dot { width: 12px; height: 12px; border-radius: 50%; background: var(--ok); box-shadow: 0 0 12px var(--ok); }
    h1 { font-size: 1.25rem; margin: 0; }
    .sub { color: var(--muted); font-size: 0.85rem; }
    .card {
      background: var(--card); border: 1px solid var(--card-border); border-radius: 14px;
      padding: 18px; margin-bottom: 16px; box-shadow: 0 10px 30px rgba(0,0,0,0.3);
    }
    .row { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    input, select, button {
      font: inherit; border-radius: 10px; border: 1px solid var(--card-border);
      padding: 10px 14px; color: var(--text); background: #0d1428;
    }
    input { min-width: 210px; }
    button {
      cursor: pointer; font-weight: 600; border: none; background: var(--accent);
      transition: transform .08s ease, opacity .15s ease;
    }
    button:hover { opacity: 0.92; }
    button:active { transform: scale(0.98); }
    .btn-ok { background: var(--ok); color: #041b13; }
    .btn-ghost { background: transparent; border: 1px solid var(--card-border); color: var(--muted); }
    .btn-warn { background: var(--warn); color: #1f1402; }
    .status-bar { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 10px; margin-bottom: 14px; }
    .pill {
      display: inline-flex; align-items: center; gap: 6px; font-size: 0.8rem; font-weight: 600;
      padding: 4px 10px; border-radius: 999px; background: rgba(59,130,246,0.16); color: #93c5fd;
    }
    .pill-ok { background: rgba(16,185,129,0.18); color: #6ee7b7; }
    .pill-danger { background: rgba(239,68,68,0.18); color: #fca5a5; }
    .alert-item {
      display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 12px;
      padding: 14px; border-radius: 12px; background: #0f172d; border: 1px solid #1f2c4d; margin-bottom: 10px;
    }
    .alert-item.allowed { opacity: 0.68; border-color: rgba(16,185,129,0.35); }
    .alert-title { font-weight: 700; font-size: 1rem; margin-bottom: 4px; }
    .alert-meta { color: var(--muted); font-size: 0.85rem; }
    .err { color: #fca5a5; margin-top: 8px; font-size: 0.9rem; }
    .empty { text-align: center; color: var(--muted); padding: 36px 12px; }
    .hidden { display: none !important; }

    ${pageStyle}
  </style>
</head>
<body>
  <div class="wrap">
    <header>
      <div class="brand">
        <span class="indeks-symbol">${bookmark}</span>
        <div>
          <h1 id="t-title">Panel nauczyciela</h1>
          <div class="sub" id="t-sub">ZSA OS · Stanowiska klasy</div>
        </div>
      </div>
      <div class="row">
        <button class="btn-ghost hidden" id="logoutBtn" type="button">Wyloguj</button>
      </div>
    </header>

    <section id="loginCard" class="card">
      <h2 id="t-login-h" style="margin-top:0;font-size:1.05rem;">Logowanie nauczyciela</h2>
      <p class="sub" id="t-login-desc">Wpisz 6-cyfrowy PIN nauczyciela lub jednorazowy kod Admin TOTP (Google Authenticator).</p>
      <div class="row">
        <select id="authMode">
          <option value="pin">PIN nauczyciela (6 cyfr)</option>
          <option value="totp">Admin TOTP (Authenticator)</option>
        </select>
        <input id="secretInput" type="password" inputmode="numeric" maxlength="6" placeholder="000000" autocomplete="one-time-code" />
        <button id="loginBtn" type="button">Zaloguj</button>
      </div>
      <div id="loginErr" class="err"></div>
    </section>

    <section id="dashCard" class="hidden">
      <div class="card">
        <div class="status-bar">
          <div class="row">
            <span class="pill pill-ok" id="liveBadge">LIVE • odświeżanie co 5s</span>
            <span class="pill" id="countBadge">0 alertów</span>
          </div>
          <div class="row">
            <button class="btn-warn" id="allowAllBtn" type="button">Zezwól całej klasie (15 min)</button>
            <button class="btn-ghost" id="refreshBtn" type="button">Odśwież teraz</button>
          </div>
        </div>
        <div id="dashErr" class="err"></div>
        <div id="alertsList"></div>
      </div>
    </section>
  </div>

  <script>
    const TEXT = {
      title: "Panel nauczyciela",
      sub: "ZSA OS · Stanowiska klasy",
      loginH: "Logowanie nauczyciela",
      loginDesc: "Wpisz 6-cyfrowy PIN nauczyciela lub kod Admin TOTP (Google Authenticator).",
      loginBtn: "Zaloguj",
      logout: "Wyloguj",
      live: "LIVE • odświeżanie co 5s",
      allow15: "Wszystko OK — zezwól 15 min",
      allowAll: "Zezwól całej klasie (15 min)",
      refresh: "Odśwież teraz",
      empty: "Brak naruszeń w klasie — wszystko w porządku.",
      allowedBadge: "Zezwolono",
      alertsCount: (n) => n + " alertów"
    };

    let authType = null; // "pin" | "totp"
    let authValue = null; // pin string or bearer token
    let timer = null;

    const $ = (id) => document.getElementById(id);

    function applyLang() {
      $("t-title").textContent = TEXT.title;
      $("t-sub").textContent = TEXT.sub;
      $("t-login-h").textContent = TEXT.loginH;
      $("t-login-desc").textContent = TEXT.loginDesc;
      $("loginBtn").textContent = TEXT.loginBtn;
      $("logoutBtn").textContent = TEXT.logout;
      $("liveBadge").textContent = TEXT.live;
      $("allowAllBtn").textContent = TEXT.allowAll;
      $("refreshBtn").textContent = TEXT.refresh;
    }

    function authHeaders() {
      const h = { "Content-Type": "application/json" };
      if (authType === "totp") h["Authorization"] = "Bearer " + authValue;
      else if (authType === "pin") h["X-Teacher-Pin"] = authValue;
      return h;
    }

    function esc(s) {
      return String(s || "").replace(/[&<>"']/g, (c) => ({ "&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;" }[c]));
    }

    async function doLogin() {
      $("loginErr").textContent = "";
      const mode = $("authMode").value;
      const val = $("secretInput").value.trim();
      if (!val) { $("loginErr").textContent = "Wpisz 6-cyfrowy kod."; return; }

      try {
        if (mode === "totp") {
          const res = await fetch("/api/admin/login", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ code: val })
          });
          const text = await res.text();
          let data = {};
          try { data = text ? JSON.parse(text) : {}; } catch {}
          if (!res.ok || !data.ok) {
            $("loginErr").textContent = data.error || ("Błąd serwera (HTTP " + res.status + ").");
            return;
          }
          authType = "totp";
          authValue = data.token;
        } else {
          authType = "pin";
          authValue = val;
          const res = await fetch("/api/teacher/alerts", { headers: authHeaders() });
          const text = await res.text();
          let data = {};
          try { data = text ? JSON.parse(text) : {}; } catch {}
          if (!res.ok || !data.ok) {
            authType = null; authValue = null;
            $("loginErr").textContent = data.error || ("Błąd serwera (HTTP " + res.status + ").");
            return;
          }
        }
        $("loginCard").classList.add("hidden");
        $("dashCard").classList.remove("hidden");
        $("logoutBtn").classList.remove("hidden");
        $("secretInput").value = "";
        $("dashErr").textContent = "";
        await loadAlerts();
        if (timer) clearInterval(timer);
        timer = setInterval(loadAlerts, 5000);
      } catch (e) {
        $("loginErr").textContent = "Błąd połączenia z serwerem.";
      }
    }

    async function loadAlerts() {
      if (!authType) return;
      try {
        const res = await fetch("/api/teacher/alerts", { headers: authHeaders() });
        const text = await res.text();
        let data = {};
        try { data = text ? JSON.parse(text) : {}; } catch {}
        if (res.status === 401) {
          doLogout();
          $("loginErr").textContent = data.error || "Sesja wygasła — zaloguj się ponownie.";
          return;
        }
        if (!res.ok || !data.ok) {
          $("dashErr").textContent = data.error || ("Błąd serwera (HTTP " + res.status + ").");
          return;
        }
        $("dashErr").textContent = "";
        const list = data.alerts || [];
        $("countBadge").textContent = TEXT.alertsCount(list.length);
        const container = $("alertsList");
        if (list.length === 0) {
          container.innerHTML = '<div class="empty">' + esc(TEXT.empty) + "</div>";
          return;
        }
        container.innerHTML = list.map((a) => {
          const timeStr = new Date(a.timestamp || a.receivedAtUtc).toLocaleTimeString("pl-PL");
          const badge = a.allowed
            ? '<span class="pill pill-ok">' + esc(TEXT.allowedBadge) + "</span>"
            : '<span class="pill pill-danger">' + esc(a.violationType) + "</span>";
          return '<div class="alert-item ' + (a.allowed ? "allowed" : "") + '">' +
            '<div>' +
              '<div class="alert-title">' + esc(a.studentName) + ' <span class="sub">(' + esc(a.hostName || a.deviceId) + ')</span> ' + badge + '</div>' +
              '<div class="alert-meta">' + esc(a.targetName || a.violationType) + ' • ' + esc(timeStr) + ' • ID: ' + esc(a.deviceId) + '</div>' +
            '</div>' +
            '<div class="row">' +
              '<button class="btn-ok" type="button" onclick="allowDevice(\\'' + esc(a.deviceId) + '\\', 15)">' + esc(TEXT.allow15) + '</button>' +
            '</div>' +
          '</div>';
        }).join("");
      } catch {
        // retry on next interval
      }
    }

    window.allowDevice = async function(deviceId, minutes) {
      try {
        await fetch("/api/teacher/allow", {
          method: "POST",
          headers: authHeaders(),
          body: JSON.stringify({ targetDeviceId: deviceId, durationMinutes: minutes })
        });
        await loadAlerts();
      } catch {
        // ignore
      }
    };

    async function doLogout() {
      if (timer) { clearInterval(timer); timer = null; }
      if (authType === "totp" && authValue) {
        try { await fetch("/api/admin/logout", { method: "POST", headers: authHeaders() }); } catch {}
      }
      authType = null; authValue = null;
      $("dashErr").textContent = "";
      $("dashCard").classList.add("hidden");
      $("logoutBtn").classList.add("hidden");
      $("loginCard").classList.remove("hidden");
    }

    $("loginBtn").addEventListener("click", doLogin);
    $("secretInput").addEventListener("keydown", (e) => { if (e.key === "Enter") doLogin(); });
    $("logoutBtn").addEventListener("click", doLogout);
    $("refreshBtn").addEventListener("click", loadAlerts);
    $("allowAllBtn").addEventListener("click", () => window.allowDevice("ALL", 15));
    applyLang();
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
      trialUsed: Boolean(acct.trialUsed),
      trialExpiresAt: acct.trialExpiresAt || null,
      coins: acct.coins,
      inventory: acct.inventory,
      optIn: acct.optIn,
      updatedAtUtc: acct.updatedAtUtc
    },
    nickname: acct.nickname || "",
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

    const rawPlan = String(meta.plan || "").toLowerCase();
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
  <title>ZET — Przesyłanie plików ZSA OS 9.1.2</title>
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
      { ok: false, error: "Nieprawidłowy parametr appId (dozwolone: zet, ztv, zas)." },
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
      { ok: false, error: "Nieprawidłowe appId (dozwolone: zet, ztv, zas)." },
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
      { ok: false, error: "Nieprawidłowe appId (dozwolone: zet, ztv, zas)." },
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
// Main Router
// ============================================================================

async function routeRequest(request, env) {
  const url = new URL(request.url);
  const path = url.pathname;

  // Health, Teacher Web Dashboard & ZET Web UI
  if (request.method === "GET" && path === "/health") {
    return jsonResponse({ ok: true, service: "zsa-os-billing-v8", version: "9.1.2" });
  }
  if (request.method === "GET" && path === "/teacher") {
    return htmlResponse(renderTeacherDashboardHtml());
  }
  if (request.method === "GET" && path === "/send") {
    return htmlResponse(renderZsendPageHtml());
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

export default {
  async fetch(request, env) {
    try {
      if (request.method === "OPTIONS") {
        return new Response(null, { status: 204, headers: corsHeaders() });
      }

      const store = createStore(env);
      const envWithStore = Object.assign(Object.create(null), env || {}, {
        ZSA_KV: store,
        _RAW_KV: env ? env.ZSA_KV : undefined
      });

      return await routeRequest(request, envWithStore);
    } catch (err) {
      return jsonResponse(
        { ok: false, error: "Błąd wewnętrzny serwera ZSA: " + (err?.message || "unknown") },
        500
      );
    }
  }
};
