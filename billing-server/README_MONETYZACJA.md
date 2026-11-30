# ZSA OS 8.0 — Przewodnik Monetyzacji, Licencji ECDSA P-256 i Serwera Cloudflare Worker

Ten katalog zawiera kompletny, gotowy do wdrożenia backend płatności oraz podpisów kryptograficznych dla **ZSA OS 8.0 (AT MANS Łomża Edition)**.

## 1. Architektura bezpieczeństwa (Zero sekretów w aplikacji)

- Aplikacja kliencka (`ZsaOs.Core` / `ZsaOs.Shell`) zawiera **wyłącznie publiczne linki Stripe Payment Links** oraz **klucz publiczny ECDSA P-256** w `LicenseService.cs`.
- W żadnym pliku repozytorium nie ma sekretnych kluczy Stripe ani klucza prywatnego ECDSA.
- Weryfikacja klucza `ZSA8-<PLAN>-<EXPIRY_YYYYMMDD|LIFE>-<RAND>-<B64URL_SIG>` działa w 100% offline w `LicenseService.cs` oraz opcjonalnie online przez `GET /api/license/verify`.

## 2. Publiczne pakiety i kod rabatowy `ZSA2026`

- **ZSA Premium Miesięczny** (2 urządzenia, 2 trollingi / 5h, 6 / tydzień)
- **ZSA Premium Roczny (-40%)** (3 urządzenia, 4 trollingi / 5h, 15 / tydzień)
- **ZSA ULTRA Miesięczny (`39,99 zł/mies.` lub 900 Coins) & ULTRA Roczny `-40%` (`23,99 zł/mies. = 287,88 zł/rok`, oszczędzasz 192 zł/rok lub 2 200 Coins)** (5 urządzeń, 10 trollingów / 5h, 40 / tydzień, **Immunitet na trollingi**, **Dostęp do zwykłego Windowsa**, **Zwolnienie z blokady Torrent**, **Masowy Trolling wszystkich PC**)
- **Pakiety ZSA Coins**: 500 / 1 500 / 5 000 Coins
- **Jednorazowe kredyty Trollingu**: 1 Losowy PC (`9,99 zł`) / WSZYSTKIE PC (`39,99 zł`)
- **Kod promocyjny Stripe**: `ZSA2026` (`-20%`)

## 3. Generowanie własnej pary kluczy ECDSA P-256 (`keygen.mjs`)

```powershell
node keygen.mjs --generate-keypair --out-public zsa-public.pem --out-private zsa-private.pem
```

1. Zawartość `zsa-public.pem` wklej do stałej `DefaultPublicKeyPem` w `src\ZsaOs.Core\Services\LicenseService.cs`.
2. Plik `zsa-private.pem` przechowuj wyłącznie poza repozytorium i wgraj jako sekret Cloudflare Worker (`ZSA_ECDSA_PRIVATE_KEY_PEM`).
3. Ręczne wygenerowanie klucza licencyjnego:

```powershell
node keygen.mjs --sign --plan ULTRA --expiry LIFE --private-key .\zsa-private.pem
node keygen.mjs --sign --plan ANNUAL --expiry 20271231 --private-key .\zsa-private.pem
```

## 4. Wdrożenie Cloudflare Worker (`worker.js`)

```powershell
npx wrangler kv namespace create ZSA_KV
# Wklej otrzymany id do wrangler.toml
npx wrangler secret put STRIPE_WEBHOOK_SECRET
npx wrangler secret put ZSA_ECDSA_PRIVATE_KEY_PEM
npx wrangler secret put ZSA_ECDSA_PUBLIC_KEY_PEM
npx wrangler deploy
```

Następnie w panelu Stripe skonfiguruj Webhook wskazujący na `https://<twoj-worker>.workers.dev/webhook/stripe` dla zdarzeń:
- `checkout.session.completed`
- `invoice.paid`
- `customer.subscription.deleted`

## 5. Klucze demonstracyjne (Tryb Szkolny / BLIK Demo)

Na potrzeby prezentacji w pracowni działają wbudowane klucze demonstracyjne (oznaczane jako `ActivatedVia = "blik_demo"`):
- `ZSA8-DEMO-MONTHLY`
- `ZSA8-DEMO-ANNUAL`
- `ZSA8-DEMO-ULTRA-M` (30 dni)
- `ZSA8-DEMO-ULTRA-Y` / `ZSA8-DEMO-ULTRA` (365 dni)
