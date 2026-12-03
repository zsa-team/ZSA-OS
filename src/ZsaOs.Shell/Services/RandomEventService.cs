using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Services;

namespace ZsaOs.Shell.Services;

public sealed class RandomEventService : IDisposable
{
    private readonly EconomyService _economy;
    private readonly NewsBroadcastService _news;
    private readonly AudioService _audio;
    private readonly Func<bool> _isBusy;
    private readonly Action<string, string> _mascotSay;
    private readonly Action _stateChanged;
    private readonly DispatcherTimer _timer;
    private bool _disposed;

    public RandomEventService(
        EconomyService economy,
        NewsBroadcastService news,
        AudioService audio,
        Func<bool> isBusy,
        Action<string, string> mascotSay,
        Action stateChanged)
    {
        _economy = economy;
        _news = news;
        _audio = audio;
        _isBusy = isBusy;
        _mascotSay = mascotSay;
        _stateChanged = stateChanged;

        _timer = new DispatcherTimer();
        _timer.Tick += (_, _) => OnTick();
        ScheduleNext();
    }

    public void Start() => _timer.Start();

    public void Stop() => _timer.Stop();

    public void TriggerRandomEventNow()
    {
        if (_disposed) return;

        var roll = Random.Shared.Next(4);
        switch (roll)
        {
            case 0:
                _economy.AddCoinsAndPoints(25, 10, "Dzwonek na przerwę! Bonus za wzorową postawę (+25 Coins)");
                _audio.Play("bell");
                _news.PushLiveEvent(NewsBank.CreateLiveEventNews(
                    "DZWONEK ZSA",
                    "DZWONEK NA PRZERWĘ! Wszyscy wzorowi uczniowie otrzymują +25 ZSA Coins oraz +10 punktów!"));
                _mascotSay("Dzwonek na przerwę! Zgarniasz +25 ZSA Coins! Biegnij po zapiekankę!", "happy");
                break;

            case 1:
                _economy.AddCoinsAndPoints(15, 15, "Błyskawiczna kartkówka bonusowa — zaliczona wzorowo!");
                _audio.Play("coin");
                _news.PushLiveEvent(NewsBank.CreateLiveEventNews(
                    "BONUS INF.03",
                    "BŁYSKAWICZNA KARTKÓWKA BONUSOWA: Twój kod PHP skompilował się bez ostrzeżeń! +15 pkt i +15 Coins!"));
                _mascotSay("Błyskawiczna kartkówka bonusowa! Nauczyciel wpisuje +15 pkt!", "happy");
                break;

            case 2:
                var stats = _economy.GetSnapshot().YearlyContractStats;
                _audio.Play("news_bumper");
                _news.PushLiveEvent(NewsBank.CreateContractStatsNews(stats, increased: false));
                _mascotSay($"Raport Kontraktów ZSA: w tym roku podpisano już {stats.TotalSigned} sztuk! Trzymaj gardę!", "shocked");
                break;

            default:
                _economy.AddCoinsAndPoints(20, 5, "Darmowa kawa z serwerowni MANS (+20 ZSA Coins)");
                _audio.Play("coin");
                _news.PushLiveEvent(NewsBank.CreateLiveEventNews(
                    "SERWEROWNIA MANS",
                    "KAWA Z SERWEROWNI: Administrator sieci rozdaje +20 ZSA Coins za wzorowe zaciśnięcie wtyku RJ-45!"));
                _mascotSay("Świeża kawa z serwerowni MANS! +20 ZSA Coins wpadło na konto!", "normal");
                break;
        }

        _stateChanged();
    }

    private void OnTick()
    {
        ScheduleNext();
        if (_disposed || _isBusy()) return;
        TriggerRandomEventNow();
    }

    private void ScheduleNext()
    {
        var minutes = Random.Shared.Next(4, 8);
        _timer.Interval = TimeSpan.FromMinutes(minutes);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
