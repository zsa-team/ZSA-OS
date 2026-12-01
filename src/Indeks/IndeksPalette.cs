using System.Windows;
using System.Windows.Media;

namespace ZsaOs.Indeks;

public static class IndeksPalette
{
    private static readonly string[] Keys = ["IndeksPaper", "IndeksSheet", "IndeksInk", "IndeksMuted", "IndeksRule", "IndeksBlue", "IndeksTint", "IndeksAccentText"];
    private static readonly string[] Gold = ["#13100B","#211C13","#FAF6ED","#C6BEAA","#544833","#E8BE51","#342C1C","#13100B"];
    private static readonly string[] Matrix = ["#09130C","#112018","#E2FBE9","#A5C8B1","#375340","#62D886","#193523","#09130C"];

    public static void Apply(FrameworkElement owner, string? requested, bool premium)
    {
        var theme = requested == "gold" && premium ? "gold" : requested == "matrix" ? "matrix" : "default";
        if (Equals(owner.Resources["Indeks.CurrentTheme"], theme)) return;
        owner.Resources["Indeks.CurrentTheme"] = theme;
        for (var i = 0; i < Keys.Length; i++)
        {
            if (theme == "default") { owner.Resources.Remove(Keys[i]); continue; }
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString((theme == "gold" ? Gold : Matrix)[i]));
            brush.Freeze();
            owner.Resources[Keys[i]] = brush;
        }
    }
}
