namespace ZsaOs.Core.Models;

public static class ZsaEdition
{
    public const string DemoFlagFileName = "demo_mode.flag";

    internal static bool? TestDemoOverride { get; set; }

    public static bool IsDemoPresentation
    {
        get
        {
            if (TestDemoOverride.HasValue)
            {
                return TestDemoOverride.Value;
            }

#if ZSA_DEMO_MODE
            return true;
#else
            try
            {
                if (File.Exists(Path.Combine(AppContext.BaseDirectory, DemoFlagFileName)))
                {
                    return true;
                }

                var installFlag = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ZSA_OS",
                    DemoFlagFileName);
                return File.Exists(installFlag);
            }
            catch
            {
                return false;
            }
#endif
        }
    }

    public static string EffectiveVersion =>
        IsDemoPresentation ? $"{ZsaVersionInfo.AppVersion}-demo" : ZsaVersionInfo.AppVersion;

    public static string EffectiveDisplayName =>
        IsDemoPresentation ? $"ZSA OS {ZsaVersionInfo.AppVersion} Demo (Prezentacja)" : ZsaVersionInfo.DisplayVersion;
}
