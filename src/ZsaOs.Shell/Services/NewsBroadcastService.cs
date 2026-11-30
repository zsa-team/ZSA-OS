using System.Windows.Threading;
using ZsaOs.Core.Content;
using ZsaOs.Core.Models;
using ZsaOs.Core.Services;

namespace ZsaOs.Shell.Services;

public sealed class NewsBroadcastService : IDisposable
{
    private readonly EconomyService _economy;
    private readonly DispatcherTimer _timer;
    private readonly Queue<NewsItem> _rssCache = new();
    private DateTimeOffset _lastRssFetch = DateTimeOffset.MinValue;
    private int _rotationCounter;
    private bool _disposed;

    public NewsItem CurrentNews { get; private set; }
    public event Action<NewsItem, YearlyContractStats>? NewsBroadcasted;

    public NewsBroadcastService(EconomyService economy)
    {
        _economy = economy;
        CurrentNews = NewsBank.GetRandomSatiricalNews();

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(25)
        };
        _timer.Tick += async (_, _) => await BroadcastNextScheduledAsync();
    }

    public void Start()
    {
        _economy.AddNewsToHistory(CurrentNews);
        _timer.Start();
        _ = PrefetchRssIfEnabledAsync();
    }

    public void PushLiveEvent(NewsItem item)
    {
        if (_disposed || item is null) return;

        CurrentNews = item;
        _economy.AddNewsToHistory(item);
        var snapshot = _economy.GetSnapshot(item);
        NewsBroadcasted?.Invoke(item, snapshot.YearlyContractStats);
    }

    public async Task ForceNextAsync()
    {
        await BroadcastNextScheduledAsync();
    }

    private async Task BroadcastNextScheduledAsync()
    {
        if (_disposed) return;

        _rotationCounter++;
        var snapshot = _economy.GetSnapshot();
        NewsItem next;

        if (_rotationCounter % 6 == 0)
        {
            next = NewsBank.CreateContractStatsNews(snapshot.YearlyContractStats, increased: false);
        }
        else if (snapshot.Settings.OnlineRssEnabled && _rotationCounter % 5 == 0)
        {
            await PrefetchRssIfEnabledAsync();
            if (_rssCache.Count > 0)
            {
                next = _rssCache.Dequeue();
            }
            else
            {
                next = NewsBank.GetRandomSatiricalNews();
            }
        }
        else
        {
            next = NewsBank.GetRandomSatiricalNews();
        }

        CurrentNews = next;
        _economy.AddNewsToHistory(next);
        NewsBroadcasted?.Invoke(next, snapshot.YearlyContractStats);
    }

    private async Task PrefetchRssIfEnabledAsync()
    {
        if (_disposed) return;

        var snapshot = _economy.GetSnapshot();
        if (!snapshot.Settings.OnlineRssEnabled) return;
        if (_rssCache.Count >= 3 && DateTimeOffset.Now - _lastRssFetch < TimeSpan.FromMinutes(15)) return;

        _lastRssFetch = DateTimeOffset.Now;
        try
        {
            var items = await NewsBank.FetchGoogleNewsPlAsync();
            foreach (var item in items)
            {
                if (!item.IsFiction)
                {
                    _rssCache.Enqueue(item);
                }
            }
        }
        catch
        {
            // Offline or RSS unavailable — fall back to satirical news
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
    }
}
