namespace BlameTheRef.Game;

/// <summary>Small helpers for building the interface in code.</summary>
internal static class Ui
{
    public static readonly Font Marker = GD.Load<Font>("res://Fonts/PermanentMarker.woff2");

    public static StyleBoxFlat Box(Color fill, Color border, int width = 3, int radius = 4)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        box.SetBorderWidthAll(width);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    public static T At<T>(this T control, Node parent, float x, float y, float w, float h) where T : Control
    {
        parent.AddChild(control);
        control.Position = new(x, y);
        control.Size = new(w, h);
        return control;
    }

    /// <summary>Plain print, for anything longer than a few words.</summary>
    public static Label Text(string text, int size, Color colour, bool wrap = false, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        if (wrap) label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    /// <summary>Marker pen, for shouting.</summary>
    public static Label Pen(string text, int size, Color colour, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = Text(text, size, colour, align: align);
        label.AddThemeFontOverride("font", Marker);
        label.AddThemeConstantOverride("line_spacing", -4);
        return label;
    }

    public static Panel Sheet(Color fill, Color border)
    {
        var panel = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", Box(fill, border));
        return panel;
    }

    public static string Percent(double share) => $"{share * 100:0}%";

    public static string Signed(int number) => number > 0 ? $"+{number}" : number.ToString().Replace("-", "\u2212");
}
