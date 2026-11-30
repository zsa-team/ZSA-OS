#!/usr/bin/env node
/**
 * ZSA OS 8.0 — Narzędzie właściciela do generowania par kluczy ECDSA P-256
 * oraz podpisywania kluczy licencyjnych w formacie:
 *   ZSA8-<PLAN>-<EXPIRY_YYYYMMDD|LIFE>-<RAND>-<B64URL_SIG>
 *
 * Użycie:
 *   node keygen.mjs --generate-keypair
 *   node keygen.mjs --sign --plan ULTRA --expiry LIFE --private-key ./zsa-private.pem
 *   node keygen.mjs --verify --key ZSA8-... --public-key ./zsa-public.pem
 */

import crypto from "node:crypto";
import fs from "node:fs";

const VALID_PLANS = new Set(["MONTHLY", "ANNUAL", "ULTRA"]);

function toBase64Url(buf) {
  return buf
    .toString("base64")
    .replace(/\+/g, "-")
    .replace(/\//g, "_")
    .replace(/=+$/g, "");
}

function fromBase64Url(str) {
  const padded = str.replace(/-/g, "+").replace(/_/g, "/") + "===".slice((str.length + 3) % 4);
  return Buffer.from(padded, "base64");
}

function randomToken(len = 8) {
  const alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
  const bytes = crypto.randomBytes(len);
  let out = "";
  for (let i = 0; i < len; i++) {
    out += alphabet[bytes[i] % alphabet.length];
  }
  return out;
}

function parseArgs(argv) {
  const opts = {};
  for (let i = 0; i < argv.length; i++) {
    const token = argv[i];
    if (!token.startsWith("--")) continue;
    const key = token.slice(2);
    const next = argv[i + 1];
    if (next && !next.startsWith("--")) {
      opts[key] = next;
      i++;
    } else {
      opts[key] = true;
    }
  }
  return opts;
}

export function generateKeyPair() {
  return crypto.generateKeyPairSync("ec", {
    namedCurve: "prime256v1",
    publicKeyEncoding: { type: "spki", format: "pem" },
    privateKeyEncoding: { type: "pkcs8", format: "pem" }
  });
}

export function signLicenseKey({ plan, expiry, privateKeyPem, rand }) {
  const normalizedPlan = String(plan || "").trim().toUpperCase();
  if (!VALID_PLANS.has(normalizedPlan)) {
    throw new Error(`Nieprawidłowy plan: ${plan}. Dozwolone: MONTHLY, ANNUAL, ULTRA.`);
  }

  const normalizedExpiry = String(expiry || (normalizedPlan === "ULTRA" ? "LIFE" : "20271231"))
    .trim()
    .toUpperCase();
  if (normalizedExpiry !== "LIFE" && !/^\d{8}$/.test(normalizedExpiry)) {
    throw new Error(`Nieprawidłowa data wygaśnięcia: ${expiry}. Użyj YYYYMMDD lub LIFE.`);
  }

  const token = (rand ? String(rand).toUpperCase() : randomToken(8)).replace(/[^A-Z0-9]/g, "");
  const payload = `ZSA8-${normalizedPlan}-${normalizedExpiry}-${token}`;
  const signature = crypto.sign("sha256", Buffer.from(payload, "utf8"), {
    key: privateKeyPem,
    dsaEncoding: "ieee-p1363"
  });

  return `${payload}-${toBase64Url(signature)}`;
}

export function verifyLicenseKey(licenseKey, publicKeyPem) {
  const match = String(licenseKey || "").trim().match(/^([^-]+)-([^-]+)-([^-]+)-([^-]+)-(.+)$/);
  if (!match || match[1].toUpperCase() !== "ZSA8") {
    return { valid: false, reason: "Nieprawidłowy format klucza." };
  }
  const [, prefix, plan, expiry, rand, sigB64Url] = match;
  const payload = `${prefix.toUpperCase()}-${plan.toUpperCase()}-${expiry.toUpperCase()}-${rand.toUpperCase()}`;
  const sigBytes = fromBase64Url(sigB64Url);
  const ok = crypto.verify(
    "sha256",
    Buffer.from(payload, "utf8"),
    { key: publicKeyPem, dsaEncoding: "ieee-p1363" },
    sigBytes
  );
  return { valid: ok, plan: plan.toUpperCase(), expiry: expiry.toUpperCase() };
}

function main() {
  const args = parseArgs(process.argv.slice(2));

  if (args["generate-keypair"]) {
    const { publicKey, privateKey } = generateKeyPair();
    if (args["out-public"]) {
      fs.writeFileSync(args["out-public"], publicKey, "utf8");
    }
    if (args["out-private"]) {
      fs.writeFileSync(args["out-private"], privateKey, "utf8");
    }
    console.log("=== KLUCZ PUBLICZNY ECDSA P-256 (wklej do LicenseService.cs i wrangler.toml) ===");
    console.log(publicKey.trim());
    console.log("");
    console.log("=== KLUCZ PRYWATNY ECDSA P-256 (TYLKO lokalnie lub `wrangler secret put`) ===");
    console.log(privateKey.trim());
    return;
  }

  if (args["sign"]) {
    if (!args["private-key"]) {
      throw new Error("Podaj ścieżkę do klucza prywatnego przez --private-key <plik.pem>.");
    }
    const privateKeyPem = fs.readFileSync(args["private-key"], "utf8");
    const key = signLicenseKey({
      plan: args["plan"] || "MONTHLY",
      expiry: args["expiry"],
      privateKeyPem,
      rand: args["rand"]
    });
    const publicKeyPem = crypto
      .createPublicKey(privateKeyPem)
      .export({ type: "spki", format: "pem" });
    const check = verifyLicenseKey(key, publicKeyPem);
    if (!check.valid) {
      throw new Error("Autotest podpisu nie powiódł się.");
    }
    console.log(key);
    return;
  }

  if (args["verify"]) {
    if (!args["key"] || !args["public-key"]) {
      throw new Error("Podaj --key <ZSA8-...> oraz --public-key <plik.pem>.");
    }
    const publicKeyPem = fs.readFileSync(args["public-key"], "utf8");
    const res = verifyLicenseKey(args["key"], publicKeyPem);
    console.log(JSON.stringify(res, null, 2));
    process.exit(res.valid ? 0 : 1);
  }

  console.log("ZSA OS 8.0 Keygen — dostępne flagi: --generate-keypair | --sign | --verify");
}

const entryArg = (process.argv[1] || "").replace(/\\/g, "/");
if (entryArg && (import.meta.url === `file://${entryArg}` || entryArg.endsWith("keygen.mjs"))) {
  main();
}
