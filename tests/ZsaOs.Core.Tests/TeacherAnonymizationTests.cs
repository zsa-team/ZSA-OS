using System.Text.RegularExpressions;
using Xunit;
using ZsaOs.Core.Content;

namespace ZsaOs.Core.Tests;

public sealed class TeacherAnonymizationTests
{
    private static readonly Regex ForbiddenTeacherNameRegex = new(
        @"Ernest|Wołodymyr|Wolodymyr|Włodzimierz|Wlodzimierz",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>
    /// Persisted internal IDs and JSON serialization property names kept strictly for
    /// backward compatibility with existing saved profiles and WebView2 JSON contracts.
    /// </summary>
    private static readonly Regex AllowedPersistedIdentifiersRegex = new(
        @"\b(ErnestDefeated|WolodymyrDefeated|event_ernest|event_wolodymyr|kask_ernesta)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    [Fact]
    public void ContentAndOwnedWwwroot_HaveZeroUnanonymizedTeacherNames()
    {
        string repoRoot = FindRepoRoot();
        string contentDir = Path.Combine(repoRoot, "src", "ZsaOs.Core", "Content");
        string wwwrootDir = Path.Combine(repoRoot, "src", "ZsaOs.Shell", "wwwroot");

        Assert.True(Directory.Exists(contentDir), $"Missing directory: {contentDir}");
        Assert.True(Directory.Exists(wwwrootDir), $"Missing directory: {wwwrootDir}");

        string[] extensions = [".cs", ".html", ".js", ".css", ".json"];
        var filesToScan = new List<string>();
        filesToScan.AddRange(Directory.EnumerateFiles(contentDir, "*.*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase)));

        // Scan all wwwroot assets except hub/ and admin/ (which are cleaned in Wave 2)
        string hubPrefix = Path.Combine(wwwrootDir, "hub") + Path.DirectorySeparatorChar;
        string adminPrefix = Path.Combine(wwwrootDir, "admin") + Path.DirectorySeparatorChar;
        filesToScan.AddRange(Directory.EnumerateFiles(wwwrootDir, "*.*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .Where(f => !f.StartsWith(hubPrefix, StringComparison.OrdinalIgnoreCase)
                     && !f.StartsWith(adminPrefix, StringComparison.OrdinalIgnoreCase)));

        var violations = new List<string>();
        foreach (string file in filesToScan)
        {
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                string scrubbed = AllowedPersistedIdentifiersRegex.Replace(lines[i], string.Empty);
                if (ForbiddenTeacherNameRegex.IsMatch(scrubbed))
                {
                    string rel = Path.GetRelativePath(repoRoot, file);
                    violations.Add($"{rel}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        Assert.True(
            violations.Count == 0,
            "Found unanonymized teacher name occurrences:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void RuntimeUserVisibleContent_UsesAnonymizedTeacherNames()
    {
        var userVisibleTexts = new List<string>();

        foreach (var item in CatalogData.MerchItems)
        {
            userVisibleTexts.Add(item.Name);
            userVisibleTexts.Add(item.Description);
        }

        foreach (var ad in CatalogData.Ads)
        {
            userVisibleTexts.Add(ad.Topic);
            userVisibleTexts.Add(ad.Heading);
            userVisibleTexts.Add(ad.Body);
        }

        foreach (var meme in CatalogData.MemeCatalog)
        {
            userVisibleTexts.Add(meme.Title);
            userVisibleTexts.Add(meme.Caption);
        }

        foreach (var ach in CatalogData.Achievements)
        {
            userVisibleTexts.Add(ach.Title);
            userVisibleTexts.Add(ach.Description);
        }

        foreach (var q in ExamBank.GetAllQuestions())
        {
            userVisibleTexts.Add(q.Text);
            userVisibleTexts.AddRange(q.Options);
        }

        foreach (var news in NewsBank.SatiricalBroadcasts)
        {
            userVisibleTexts.Add(news.Category);
            userVisibleTexts.Add(news.Title);
            userVisibleTexts.Add(news.LocationTag);
            if (!string.IsNullOrEmpty(news.InterviewQuote)) userVisibleTexts.Add(news.InterviewQuote);
            if (!string.IsNullOrEmpty(news.InterviewSpeaker)) userVisibleTexts.Add(news.InterviewSpeaker);
        }

        userVisibleTexts.Add(NewsBank.CreateSecretEventNews("architekt_zsa", string.Empty).Title);

        foreach (var day in SchoolScheduleData.GetWeeklySchedule())
        {
            foreach (var lesson in day.Lessons)
            {
                if (!string.IsNullOrEmpty(lesson.Note)) userVisibleTexts.Add(lesson.Note);
            }
        }

        var hits = userVisibleTexts
            .Where(t => !string.IsNullOrEmpty(t) && ForbiddenTeacherNameRegex.IsMatch(t))
            .ToList();

        Assert.True(hits.Count == 0, "Unanonymized teacher names in runtime content:\n" + string.Join("\n", hits));
        Assert.Contains(userVisibleTexts, t => t.Contains("Mister E.", StringComparison.Ordinal));
        Assert.Contains(userVisibleTexts, t => t.Contains("Mister W.", StringComparison.Ordinal));
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ZsaOs.sln")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate ZsaOs.sln walking up from " + AppContext.BaseDirectory);
    }
}
