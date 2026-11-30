using System.IO;
using System.Media;

namespace ZsaOs.Shell.Services;

public sealed class AudioService
{
    private readonly Func<bool> _isSoundEnabled;
    private readonly string _soundsDirectory;

    public AudioService(Func<bool> isSoundEnabled)
    {
        _isSoundEnabled = isSoundEnabled;
        _soundsDirectory = Path.Combine(AppContext.BaseDirectory, "assets", "sounds");
    }

    public void Play(string soundName)
    {
        if (string.IsNullOrWhiteSpace(soundName)) return;
        if (!_isSoundEnabled()) return;

        var safeName = Path.GetFileNameWithoutExtension(soundName.Trim());
        if (string.IsNullOrWhiteSpace(safeName)) return;

        var wavPath = Path.Combine(_soundsDirectory, $"{safeName}.wav");
        if (!File.Exists(wavPath)) return;

        _ = Task.Run(() =>
        {
            try
            {
                using var player = new SoundPlayer(wavPath);
                player.Play();
            }
            catch
            {
                // Never throw on audio playback failures
            }
        });
    }
}
