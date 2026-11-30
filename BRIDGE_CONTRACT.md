# ZSA OS 4.0 — Shared WebView2 & Core Bridge Contract

All UI inside ZSA OS 4.0 is **100% Polish (Język Polski)**, themed in ZSA MANS Navy (`#070E25`, `#0D1E4F`, `#13329A`) + Orange (`#FA771D`, `#FF9838`) + Premium Gold (`#F5C542`).

## Virtual Hosts in WebView2
- `https://zsa.local/` -> `wwwroot/`
- `https://zsa.assets/` -> `assets/` (wallpapers, cursors, sounds, `icons/*.ico`, `signatures/*.png`)

## Shared JS Helper (`wwwroot/shared/zsa-bridge.js`)
Every HTML page includes `<script src="../shared/zsa-bridge.js"></script>` (or `../../shared/zsa-bridge.js`).
- `ZsaBridge.send(type, payload)` -> calls `window.chrome.webview.postMessage(JSON.stringify({ type, payload }))`
- `ZsaBridge.on(type, fn)` -> listens for messages posted from C# (`{ type, payload }`)
- `ZsaBridge.playSound(name)` -> sends `{ type: 'play_sound', payload: { name } }` (names: `startup`, `news_bumper`, `alarm`, `stamp`, `coin`, `pass`, `fail`, `bell`)

## Exact HTML Page Entry Points (`src/ZsaOs.Shell/wwwroot/`)
1. `wwwroot/shared/zsa-theme.css` & `wwwroot/shared/zsa-bridge.js`
2. `wwwroot/tv/index.html` — ZSA NEWS TV 60fps desktop animated broadcast studio
3. `wwwroot/exam/index.html` — ZSA OS Boot Splash + INF.03 / random subject exam gate
4. `wwwroot/ads/index.html` — Animated ZSA Ad popup (NO instant stop button, 15s skip countdown!)
5. `wwwroot/contract/index.html` — 6-page ZSA Slave/Loyalty Contract lockout with HTML5 Canvas mouse signature pad & wax seal animation
6. `wwwroot/alarm/index.html` — ZSA Guardian AI/Game Violation Alarm + Redemption Quest shortcut
7. `wwwroot/bsod/index.html` — Pomarańczowy Ekran ZSA (harmless funny fake BSOD)
8. `wwwroot/mascot/index.html` — Animated "Pan ZSA" Clippy-style desktop assistant
9. `wwwroot/hub/index.html` — Unified ZSA App Hub with tabs:
   - `market` (ZSA Premium, 12+ ZSA Merch items, 5 ZSA Games catalog, My Collection)
   - `games` (Playable HTML5/Canvas games: Corridor Runner, INF.03 Bug Blaster, Flappy Kanapka, LAN Snake, ZSA Empire Clicker)
   - `dziennik` (Dziennik ZSA: Rank, Points/Coins, Uwagi i Pochwały, Signed Contracts Gallery with PNG signatures, 15+ Achievements)
   - `quest` (Redemption Quest: 3 Ads + 3 News + 1 Random Exam -> 60-min AI/Game Pass)
   - `terminal` (zsa-sh interactive retro terminal: `neofetch`, `status`, `kontrakt`, `kawa`, `hack oceny`, `inf03`, `matrix`, `help`)
   - `ustawienia` (Ustawienia ZSA OS: Fake OS specs, toggles, Guardian lists, Demo triggers, "Przywróć zwykły Windows")

## C# -> JS Message Types (`{ type, payload }`)
- `state_update`: serialized `ZsaStateSnapshot` (camelCase JSON):
  - `userName`, `points`, `coins`, `rankTitle`, `rankLevel`, `nextRankPoints`
  - `isPremium`, `premiumExpiresAt`, `activeTheme` (`"default"` | `"gold"` | `"matrix"`)
  - `aiPassRemainingSec`, `gamesPassRemainingSec`, `violationStrikes`, `maxStrikes`, `contractLockActive`
  - `redemptionQuest`: `{ adsWatched, adsRequired, newsViewed, newsRequired, examPassed, active }`
  - `yearlyContractStats`: `{ year, totalSigned, deltaPercent, trendLabel }`
  - `ownedMerch`: `string[]`, `ownedGames`: `string[]`, `achievements`: `string[]`
  - `signedContracts`: `[{ serialNumber, signedAt, reason, pointsAtSigning, signatureFile }]`
  - `remarksLog`: `[{ timestamp, type, title, deltaPoints }]`
  - `catalog`: `{ merch: [...], games: [...] }`
  - `settings`: `{ adsEnabled, adIntervalSeconds, adChaosMode, bootExamEnabled, bootExamQuestionCount, guardianEnabled, guardianCloseAiTab, onlineRssEnabled, mascotEnabled, soundEnabled, autostartEnabled, blockedAiKeywords, blockedGameProcesses }`
  - `currentNews`: `{ title, category, source, isFiction, isLiveEvent, timestamp }`
  - `recentNews`: array of last 8 news items
- `news_push`: `{ title, category, source, isFiction, isLiveEvent, tickerText, contractStats }`
- `ad_init`: `{ id, topic, heading, body, badge, accent, skipSeconds, chaosMode }`
- `exam_init`: `{ subject, title, passThreshold, isBootGate, isRedemption, questions: [{ id, subject, text, options, correctIndex }] }`
- `exam_hint_granted`: `{}`
- `alarm_init`: `{ violationType, targetName, penaltyPoints, strikes, maxStrikes, redemptionQuest }`
- `contract_init`: `{ serialNumber, userName, date, points, strikes, recentViolations, yearlyCount }`
- `hub_open_tab`: `{ tab }`
- `mascot_say`: `{ text, mood }`

## JS -> C# Message Types (`{ type, payload }`)
- `get_state`: `{}`
- `play_sound`: `{ name }`
- `exam_completed`: `{ subject, score, total, passed, isBootGate, isRedemption }`
- `exam_request_hint_ad`: `{}`
- `ad_skipped`: `{ id, watchedSeconds }`
- `ad_early_close`: `{ id, remainingSeconds }`
- `news_acknowledged`: `{ title }`
- `contract_signed`: `{ serialNumber, signaturePngBase64 }`
- `market_buy_premium`: `{ isTrial }`
- `market_buy_merch`: `{ itemId }`
- `market_buy_game`: `{ gameId }`
- `game_reward`: `{ gameId, score, coinsEarned }`
- `quest_action`: `{ step: "watch_ad" | "read_news" | "take_exam" }`
- `open_app`: `{ app: "market"|"games"|"dziennik"|"quest"|"terminal"|"ustawienia"|"tv"|"exam"|"contract_preview"|"bsod"|"restore_windows"|"lock_exam"|"emergency_exit" }`
- `settings_update`: `{ ...fields matching ZsaSettings... }`
- `theme_select`: `{ theme }`
- `trigger_demo`: `{ action: "spawn_ad"|"fake_ai"|"fake_game"|"contract"|"bsod"|"refresh_news"|"random_event"|"reset_strikes" }`
- `bsod_dismiss`: `{}`
- `alarm_dismiss`: `{}`
- `close_window`: `{}`
