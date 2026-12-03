using System.IO;
using System.Media;

namespace ZsaOs.Zcord.Services;

public sealed class ZcordAudioService
{
    private static readonly Dictionary<string, string> SoundAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["message"] = "stamp",
        ["notify"] = "bell",
        ["bell"] = "bell",
        ["pass"] = "pass",
        ["success"] = "pass",
        ["coin"] = "coin",
        ["fail"] = "fail",
        ["error"] = "fail",
        ["stamp"] = "stamp",
        ["alarm"] = "alarm",
        ["pomodoro"] = "bell"
    };

    private readonly string[] _candidateDirs;

    public ZcordAudioService()
    {
        var baseDir = AppContext.BaseDirectory;
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        _candidateDirs = new[]
        {
            Path.Combine(baseDir, "assets", "sounds"),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "assets", "sounds")),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "assets", "sounds")),
            Path.Combine(programFiles, "ZSA OS", "assets", "sounds"),
            Path.Combine(localAppData, "ZSA_OS", "assets", "sounds")
        };
    }

    public void Play(string? soundName, bool soundEnabled)
    {
        if (!soundEnabled || string.IsNullOrWhiteSpace(soundName)) return;

        var key = Path.GetFileNameWithoutExtension(soundName.Trim());
        if (string.IsNullOrWhiteSpace(key)) return;

        var resolved = SoundAliases.TryGetValue(key, out var mapped) ? mapped : key;
        if (!resolved.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-')) return;

        string? wavPath = null;
        foreach (var dir in _candidateDirs)
        {
            var candidate = Path.Combine(dir, $"{resolved}.wav");
            if (File.Exists(candidate))
            {
                wavPath = candidate;
                break;
            }
        }

        if (wavPath is null) return;

        _ = Task.Run(() =>
        {
            try
            {
                using var player = new SoundPlayer(wavPath);
                player.Play();
            }
            catch
            {
                // Ignore audio playback errors
            }
        });
    }
}
