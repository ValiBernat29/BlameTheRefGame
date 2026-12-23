namespace BlameTheRef.Game;

/// <summary>Small helpers for building the interface in code.</summary>
internal static class Ui
{
    public static StyleBoxFlat Box(Color fill, Color? border = null, int width = 2, int radius = 8, int margin = 10)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border ?? fill };
        box.SetBorderWidthAll(border is null ? 0 : width);
        box.SetCornerRadiusAll(radius);
        box.SetContentMarginAll(margin);
        return box;
    }

    public static T At<T>(this T control, Node parent, float x, float y, float w, float h) where T : Control
    {
        parent.AddChild(control);
        control.Position = new(x, y);
        control.Size = new(w, h);
        return control;
    }

    public static Label Text(string text, int size = 16, Color? colour = null, bool wrap = false, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label { Text = text, HorizontalAlignment = align, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour ?? Palette.Paper);
        if (wrap) label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    public static Panel Panel(Color fill, Color? border = null)
    {
        var panel = new Panel();
        panel.AddThemeStyleboxOverride("panel", Box(fill, border));
        return panel;
    }

    /// <summary>A dark button that turns yellow, the referee's colour, when chosen.</summary>
    public static Button Button(string text, int size = 16, bool toggle = false, bool primary = false)
    {
        var button = new Button { Text = text, ToggleMode = toggle, FocusMode = Control.FocusModeEnum.None, ClipText = false };
        button.AddThemeFontSizeOverride("font_size", size);
        var (fill, ink) = primary ? (Palette.Yellow, Palette.Ink) : (Palette.PanelLight, Palette.Paper);
        button.AddThemeStyleboxOverride("normal", Box(fill, primary ? null : Palette.Faint, 1, 8, 6));
        button.AddThemeStyleboxOverride("hover", Box(fill.Lightened(0.15f), Palette.Paper, 2, 8, 6));
        button.AddThemeStyleboxOverride("pressed", Box(Palette.Yellow, Palette.Paper, 2, 8, 6));
        button.AddThemeStyleboxOverride("hover_pressed", Box(Palette.Yellow.Lightened(0.2f), Palette.Paper, 2, 8, 6));
        button.AddThemeStyleboxOverride("disabled", Box(Palette.Panel, Palette.PanelLight, 1, 8, 6));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_focus_color" }) button.AddThemeColorOverride(state, ink);
        foreach (var state in new[] { "font_pressed_color", "font_hover_pressed_color" }) button.AddThemeColorOverride(state, Palette.Ink);
        button.AddThemeColorOverride("font_disabled_color", Palette.Faint.Darkened(0.35f));
        return button;
    }

    /// <summary>A filled circle with smooth edges.</summary>
    public static void DrawDisc(this CanvasItem on, Vector2 centre, float radius, Color colour) =>
        on.DrawCircle(centre, radius, colour, true, -1, true);

    public static string Percent(double share) => $"{share * 100:0}%";

    public static string Signed(int number) => number > 0 ? $"+{number}" : number.ToString().Replace("-", "\u2212");

    public static Vector2 Px(this Spot spot) => new((float)spot.X, (float)spot.Y);
}
