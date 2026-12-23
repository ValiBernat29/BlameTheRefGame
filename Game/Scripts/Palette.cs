namespace BlameTheRef.Game;

/// <summary>Colours from ART_DIRECTION.md. Yellow belongs to the referee.</summary>
internal static class Palette
{
    public static readonly Color Ink = new("#120f1c"), Paper = new("#fbf0d6"), Yellow = new("#ffd21a"), Red = new("#e0263c");
    public static readonly Color Green = new("#52cda0"), Orange = new("#ff8440"), Faint = new("#a89fb8");
    private static readonly Color Home = new("#ff5a3c"), Away = new("#3fb6ff");

    public static Color Kit(Side side) => side == Side.Home ? Home : Away;
}
