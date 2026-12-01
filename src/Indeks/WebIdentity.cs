using System.IO;

namespace ZsaOs.Indeks;

public static class WebIdentity
{
    public static string Bookmark { get; } = Read("zakladka.svg");
    public static string Zet { get; } = Read("zet.svg");
    public static string PageStyle { get; } = Read("indeks-pages.css");

    private static string Read(string name)
    {
        using var resource = typeof(WebIdentity).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing Indeks resource: {name}");
        using var reader = new StreamReader(resource);
        return reader.ReadToEnd();
    }
}
