using ZsaOs.Core.Models;

namespace ZsaOs.Core.Services;

public static class GuardianRules
{
    public static readonly IReadOnlyList<string> DefaultMitmAndReverseProcesses = new[]
    {
        "fiddler", "fiddlereverywhere", "charles", "mitmproxy", "mitmdump", "mitmweb",
        "wireshark", "tshark", "processhacker", "systeminformer", "cheatengine",
        "x64dbg", "x32dbg", "dnspy", "ilspy", "burpsuite", "httpdebuggerui", "httpdebuggerpro"
    };

    public static readonly IReadOnlyList<string> DefaultMitmAndReverseKeywords = new[]
    {
        "fiddler", "fiddlereverywhere", "charles", "mitmproxy", "mitmdump", "mitmweb",
        "wireshark", "tshark", "burpsuite", "httpdebugger"
    };

    private static readonly HashSet<string> WhitelistedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "zsa_os",
        "zsa_os_setup",
        "zsa_os_uninstaller",
        "zsaos.shell",
        "zsaos.installer",
        "zsaos.uninstaller",
        "zas",
        "zet",
        "ztv",
        "zcord",
        "zsaos.zas",
        "zsaos.zet",
        "zsaos.ztv",
        "zsaos.zcord",
        "explorer",
        "devenv",
        "cmd",
        "powershell",
        "pwsh",
        "windowsterminal",
        "applicationframehost",
        "shellexperiencehost",
        "searchhost",
        "mswebview2",
        "msedgewebview2"
    };

    private static readonly HashSet<string> BrowserProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome",
        "msedge",
        "firefox",
        "opera",
        "opera_gx",
        "brave",
        "vivaldi",
        "arc",
        "waterfox",
        "yandex",
        "iexplore"
    };

    private static readonly string[] WhitelistedBrowserTitleKeywords =
    {
        "librus",
        "synergia",
        "zsa.local"
    };

    private static readonly string[] DefaultGameTitleKeywords =
    {
        "Valorant",
        "League of Legends",
        "Counter-Strike 2",
        "Counter-Strike",
        "Minecraft",
        "Roblox",
        "Fortnite",
        "Grand Theft Auto V",
        "GTA V",
        "FiveM",
        "Red Dead Redemption 2",
        "Dota 2",
        "Genshin Impact",
        "Honkai: Star Rail",
        "Steam",
        "Epic Games Launcher",
        "Battle.net",
        "Riot Client",
        "Cyberpunk 2077",
        "The Witcher 3",
        "Elden Ring",
        "Apex Legends",
        "Overwatch 2",
        "Terraria",
        "Stardew Valley",
        "Hollow Knight",
        "Geometry Dash",
        "Among Us",
        "Lethal Company",
        "Phasmophobia",
        "Balatro",
        "osu!",
        "War Thunder",
        "World of Tanks",
        "Rocket League",
        "Brawlhalla",
        "Dead by Daylight",
        "Rust",
        "Escape from Tarkov",
        "PUBG",
        "Palworld",
        "Helldivers 2",
        "Factorio",
        "RimWorld",
        "Subnautica",
        "Undertale",
        "Celeste",
        "Cuphead"
    };

    public static GuardianMatch? EvaluateWindow(
        string processName,
        string windowTitle,
        ZsaSettings settings,
        bool isPremium,
        bool hasAiPass,
        bool hasGamesPass,
        bool isUltra = false,
        bool isMax = false)
    {
        if (settings is null || !settings.GuardianEnabled)
        {
            return null;
        }

        bool isMaxOrUltra = isUltra || isMax;
        var proc = NormalizeProcessName(processName);
        var title = windowTitle ?? string.Empty;

        if (string.IsNullOrWhiteSpace(proc) && string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        // Always allow ZSA OS windows and Explorer
        if (WhitelistedProcesses.Contains(proc))
        {
            return null;
        }

        // VS Code is allowed for coding unless user explicitly opened an AI assistant title
        bool isVsCode = string.Equals(proc, "code", StringComparison.OrdinalIgnoreCase);
        bool isBrowser = BrowserProcesses.Contains(proc);
        bool isMsiExec = string.Equals(proc, "msiexec", StringComparison.OrdinalIgnoreCase);

        // Strictly whitelist official Librus / Synergia & local ZSA pages in browsers
        if (isBrowser && !string.IsNullOrWhiteSpace(title) && ContainsWhitelistedBrowserSite(title))
        {
            return null;
        }

        // -2. Check BYPASS_TOOL processes & keywords (blocked on Free, Monthly & Annual; strictly exempt on ZSA MAX & ZSA ULTRA!)
        if (!isMaxOrUltra)
        {
            if (!string.IsNullOrWhiteSpace(proc) && settings.BlockedBypassProcesses is { Count: > 0 })
            {
                foreach (var bypassProc in settings.BlockedBypassProcesses)
                {
                    if (string.IsNullOrWhiteSpace(bypassProc)) continue;
                    var normBypass = NormalizeProcessName(bypassProc);
                    if (string.Equals(proc, normBypass, StringComparison.OrdinalIgnoreCase))
                    {
                        return new GuardianMatch(
                            ViolationType: "BYPASS_TOOL",
                            TargetName: string.IsNullOrWhiteSpace(title) ? bypassProc : title,
                            IsBrowserWindow: isBrowser,
                            ProcessName: proc);
                    }
                }
            }

            if (settings.BlockedBypassKeywords is { Count: > 0 })
            {
                foreach (var bypassKw in settings.BlockedBypassKeywords)
                {
                    if (string.IsNullOrWhiteSpace(bypassKw)) continue;
                    if ((!string.IsNullOrWhiteSpace(title) && MatchesKeyword(title, bypassKw)) ||
                        (!isVsCode && !isBrowser && !isMsiExec && !string.IsNullOrWhiteSpace(proc) && MatchesKeyword(proc, bypassKw.Replace(" ", ""))))
                    {
                        return new GuardianMatch(
                            ViolationType: "BYPASS_TOOL",
                            TargetName: bypassKw,
                            IsBrowserWindow: isBrowser,
                            ProcessName: proc);
                    }
                }
            }
        }

        // -1. Check TORRENT clients & websites (blocked on Free, Monthly & Annual; exempt on ZSA MAX & ZSA ULTRA!)
        if (!isMaxOrUltra)
        {
            // Check BlockedTorrentProcesses EVEN WHEN windowTitle is empty
            if (!string.IsNullOrWhiteSpace(proc) && settings.BlockedTorrentProcesses is { Count: > 0 })
            {
                foreach (var torrentProc in settings.BlockedTorrentProcesses)
                {
                    if (string.IsNullOrWhiteSpace(torrentProc)) continue;
                    var normTorrent = NormalizeProcessName(torrentProc);
                    if (string.Equals(proc, normTorrent, StringComparison.OrdinalIgnoreCase))
                    {
                        return new GuardianMatch(
                            ViolationType: "TORRENT",
                            TargetName: string.IsNullOrWhiteSpace(title) ? torrentProc : title,
                            IsBrowserWindow: isBrowser,
                            ProcessName: proc);
                    }
                }
            }

            // Check BlockedTorrentKeywords in browser titles, installer titles, or non-VSCode process names
            if (settings.BlockedTorrentKeywords is { Count: > 0 })
            {
                foreach (var torrentKw in settings.BlockedTorrentKeywords)
                {
                    if (string.IsNullOrWhiteSpace(torrentKw)) continue;
                    if ((!string.IsNullOrWhiteSpace(title) && MatchesKeyword(title, torrentKw)) ||
                        (!isVsCode && !isBrowser && !isMsiExec && !string.IsNullOrWhiteSpace(proc) && MatchesKeyword(proc, torrentKw.Replace(" ", ""))))
                    {
                        return new GuardianMatch(
                            ViolationType: "TORRENT",
                            TargetName: torrentKw,
                            IsBrowserWindow: isBrowser,
                            ProcessName: proc);
                    }
                }
            }
        }

        // 0. Check blocked game/AI installers (works even when windowTitle is empty, unless Premium or active Pass)
        if (settings.GuardianInterceptInstallers &&
            !isPremium && !hasAiPass && !hasGamesPass &&
            !isBrowser && !isVsCode &&
            settings.BlockedInstallerKeywords is { Count: > 0 })
        {
            var matchedInstaller = FindMatchingInstallerKeyword(proc, title, settings.BlockedInstallerKeywords, titleOnly: isMsiExec);
            if (matchedInstaller is not null)
            {
                return new GuardianMatch(
                    ViolationType: "INSTALLER",
                    TargetName: matchedInstaller,
                    IsBrowserWindow: false,
                    ProcessName: proc);
            }
        }

        // msiexec is strictly whitelisted unless its window title matched a blocked torrent/game/AI installer above
        if (isMsiExec)
        {
            return null;
        }

        // 1. Check AI keywords (unless AI Pass or Premium is active)
        if (!isPremium && !hasAiPass && settings.BlockedAiKeywords is { Count: > 0 })
        {
            foreach (var keyword in settings.BlockedAiKeywords)
            {
                if (string.IsNullOrWhiteSpace(keyword)) continue;

                if ((!string.IsNullOrWhiteSpace(title) && MatchesKeyword(title, keyword)) ||
                    (!isVsCode && !isBrowser && !string.IsNullOrWhiteSpace(proc) && MatchesKeyword(proc, keyword.Replace(" ", ""))))
                {
                    return new GuardianMatch(
                        ViolationType: "AI",
                        TargetName: keyword,
                        IsBrowserWindow: isBrowser,
                        ProcessName: proc);
                }
            }
        }

        if (isVsCode)
        {
            return null;
        }

        // 2. Check non-ZSA Games & browser Game Sites (unless Games Pass or Premium is active)
        if (!isPremium && !hasGamesPass)
        {
            // 2a. Browser game sites (Poki, CrazyGames, Roblox, Friv, Kurnik, etc.)
            if (isBrowser && !string.IsNullOrWhiteSpace(title) && settings.BlockedGameSiteKeywords is { Count: > 0 })
            {
                foreach (var siteKeyword in settings.BlockedGameSiteKeywords)
                {
                    if (string.IsNullOrWhiteSpace(siteKeyword)) continue;
                    if (MatchesKeyword(title, siteKeyword))
                    {
                        return new GuardianMatch(
                            ViolationType: "GAME_SITE",
                            TargetName: siteKeyword,
                            IsBrowserWindow: true,
                            ProcessName: proc);
                    }
                }
            }

            // 2b. Desktop game processes & launchers (checked EVEN WHEN windowTitle is empty!)
            if (!string.IsNullOrWhiteSpace(proc) && settings.BlockedGameProcesses is { Count: > 0 })
            {
                foreach (var blockedProc in settings.BlockedGameProcesses)
                {
                    if (string.IsNullOrWhiteSpace(blockedProc)) continue;
                    var normBlocked = NormalizeProcessName(blockedProc);

                    if (string.Equals(proc, normBlocked, StringComparison.OrdinalIgnoreCase))
                    {
                        // Special case for javaw: only flag if Minecraft/game title is present
                        if (string.Equals(proc, "javaw", StringComparison.OrdinalIgnoreCase) &&
                            !title.Contains("Minecraft", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        return new GuardianMatch(
                            ViolationType: "GAME",
                            TargetName: string.IsNullOrWhiteSpace(title) ? blockedProc : title,
                            IsBrowserWindow: isBrowser,
                            ProcessName: proc);
                    }
                }
            }

            // 2c. Non-browser game windows matched by title
            if (!isBrowser && !string.IsNullOrWhiteSpace(title))
            {
                foreach (var gameTitle in DefaultGameTitleKeywords)
                {
                    if (MatchesKeyword(title, gameTitle))
                    {
                        return new GuardianMatch(
                            ViolationType: "GAME",
                            TargetName: gameTitle,
                            IsBrowserWindow: false,
                            ProcessName: proc);
                    }
                }
            }
        }

        return null;
    }

    public static GuardianMatch? IsUrlOrTextBlocked(
        string text,
        ZsaSettings settings,
        bool isPremium,
        bool hasAiPass,
        bool hasGamesPass,
        bool isUltra = false,
        bool isMax = false)
    {
        if (settings is null || !settings.GuardianEnabled || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (ContainsWhitelistedBrowserSite(text))
        {
            return null;
        }

        bool isMaxOrUltra = isUltra || isMax;

        if (!isMaxOrUltra && settings.BlockedBypassKeywords is { Count: > 0 })
        {
            foreach (var bypassKw in settings.BlockedBypassKeywords)
            {
                if (string.IsNullOrWhiteSpace(bypassKw)) continue;
                if (MatchesKeyword(text, bypassKw))
                {
                    return new GuardianMatch(
                        ViolationType: "BYPASS_TOOL",
                        TargetName: bypassKw,
                        IsBrowserWindow: true,
                        ProcessName: "assistant");
                }
            }
        }

        if (!isMaxOrUltra && settings.BlockedTorrentKeywords is { Count: > 0 })
        {
            foreach (var torrentKw in settings.BlockedTorrentKeywords)
            {
                if (string.IsNullOrWhiteSpace(torrentKw)) continue;
                if (MatchesKeyword(text, torrentKw))
                {
                    return new GuardianMatch(
                        ViolationType: "TORRENT",
                        TargetName: torrentKw,
                        IsBrowserWindow: true,
                        ProcessName: "assistant");
                }
            }
        }

        if (!isPremium && !hasAiPass && settings.BlockedAiKeywords is { Count: > 0 })
        {
            foreach (var keyword in settings.BlockedAiKeywords)
            {
                if (string.IsNullOrWhiteSpace(keyword)) continue;
                if (MatchesKeyword(text, keyword))
                {
                    return new GuardianMatch(
                        ViolationType: "AI",
                        TargetName: keyword,
                        IsBrowserWindow: true,
                        ProcessName: "assistant");
                }
            }
        }

        if (!isPremium && !hasGamesPass)
        {
            if (settings.BlockedGameSiteKeywords is { Count: > 0 })
            {
                foreach (var siteKeyword in settings.BlockedGameSiteKeywords)
                {
                    if (string.IsNullOrWhiteSpace(siteKeyword)) continue;
                    if (MatchesKeyword(text, siteKeyword))
                    {
                        return new GuardianMatch(
                            ViolationType: "GAME_SITE",
                            TargetName: siteKeyword,
                            IsBrowserWindow: true,
                            ProcessName: "assistant");
                    }
                }
            }

            foreach (var gameTitle in DefaultGameTitleKeywords)
            {
                if (MatchesKeyword(text, gameTitle))
                {
                    return new GuardianMatch(
                        ViolationType: "GAME",
                        TargetName: gameTitle,
                        IsBrowserWindow: false,
                        ProcessName: "assistant");
                }
            }
        }

        return null;
    }

    private static bool MatchesKeyword(string text, string keyword)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrWhiteSpace(keyword)) return false;

        // Short keywords (<= 5 chars like "udio", "suno", "kimi", "qwen", "grok", "poki", "friv")
        // require token boundaries so "Visual Studio Code" does not match "udio".
        if (keyword.Length > 5)
        {
            return text.Contains(keyword, StringComparison.OrdinalIgnoreCase);
        }

        int index = 0;
        while ((index = text.IndexOf(keyword, index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            bool leftOk = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
            int after = index + keyword.Length;
            bool rightOk = after >= text.Length || !char.IsLetterOrDigit(text[after]);
            if (leftOk && rightOk)
            {
                return true;
            }
            index += keyword.Length;
        }

        return false;
    }

    private static bool ContainsWhitelistedBrowserSite(string text)
    {
        foreach (var safe in WhitelistedBrowserTitleKeywords)
        {
            if (text.Contains(safe, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static string? FindMatchingInstallerKeyword(
        string proc,
        string title,
        List<string> keywords,
        bool titleOnly)
    {
        var compactProc = titleOnly ? string.Empty : CompactToken(proc);
        var compactTitle = CompactToken(title);

        foreach (var keyword in keywords)
        {
            if (string.IsNullOrWhiteSpace(keyword)) continue;

            if (!titleOnly && proc.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return keyword;
            }

            if (title.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return keyword;
            }

            var compactKw = CompactToken(keyword);
            if (compactKw.Length == 0) continue;

            if (!titleOnly && compactProc.Contains(compactKw, StringComparison.OrdinalIgnoreCase))
            {
                return keyword;
            }

            if (compactTitle.Contains(compactKw, StringComparison.OrdinalIgnoreCase))
            {
                return keyword;
            }
        }

        return null;
    }

    private static string CompactToken(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        return value
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty)
            .Replace("_", string.Empty)
            .Replace(".", string.Empty);
    }

    private static string NormalizeProcessName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        var trimmed = name.Trim();
        if (trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed[..^4];
        }
        return trimmed;
    }
}
