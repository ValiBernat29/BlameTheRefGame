namespace BlameTheRef.Game;

/// <summary>Colours from ART_DIRECTION.md. Yellow belongs to the referee.</summary>
internal static class Palette
{
    public static readonly Color Ink = new("#120f1c"), Paper = new("#fbf0d6"), Yellow = new("#ffd21a");
    public static readonly Color Panel = new("#1d1930"), PanelLight = new("#2c2745"), Faint = new("#a89fb8");
    public static readonly Color Good = new("#52cda0"), Bad = new("#ff6b4a"), RedCard = new("#e0263c");
    private static readonly Color HomeKit = new("#ff5a3c"), AwayKit = new("#3fb6ff");

    public static Color Kit(Side side) => side == Side.Home ? HomeKit : AwayKit;

    /// <summary>Green when in control, red when boiling.</summary>
    public static Color Seen(int heat) => Warm(heat, "#1c8573", "#b5622a", "#c7252f");
    public static Color SeenStripe(int heat) => Warm(heat, "#23957f", "#c4702f", "#d93a2e");
    public static Color Unseen(int heat) => new Color("#0d2136").Lerp(new("#2a0e33"), Warmth(heat));

    /// <summary>Goes through burnt orange, because green straight to red is mud.</summary>
    private static Color Warm(int heat, string calm, string middle, string boiling)
    {
        var warmth = Warmth(heat) * 2;
        return warmth < 1 ? new Color(calm).Lerp(new(middle), warmth) : new Color(middle).Lerp(new(boiling), warmth - 1);
    }

    private static float Warmth(int heat) => Mathf.SmoothStep(35, 90, heat);
}
