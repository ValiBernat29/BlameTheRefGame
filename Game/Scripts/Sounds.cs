namespace BlameTheRef.Game;

/// <summary>Placeholder sounds, made from numbers.</summary>
internal static class Sounds
{
    private const int Rate = 22050;

    /// <summary>A pea whistle: two close notes with a rattle.</summary>
    public static AudioStreamWav Whistle(float seconds) => Make(seconds, (t, _) =>
    {
        var rattle = 0.6f + 0.4f * Mathf.Sin(t * Mathf.Tau * 38);
        return (Mathf.Sin(t * Mathf.Tau * 2850) + Mathf.Sin(t * Mathf.Tau * 3010)) * 0.16f * rattle * Edge(t, seconds, 0.02f);
    });

    /// <summary>A crowd is mostly noise. This one swells and dies away.</summary>
    public static AudioStreamWav Crowd(float seconds, float anger)
    {
        var low = 0f;
        return Make(seconds, (t, noise) =>
        {
            low += (noise - low) * (0.05f + 0.10f * anger);
            return low * (0.7f + 0.9f * anger) * Edge(t, seconds, seconds * 0.4f);
        });
    }

    private static float Edge(float t, float length, float fade) => Mathf.Clamp(Mathf.Min(t, length - t) / fade, 0, 1);

    private static AudioStreamWav Make(float seconds, Func<float, float, float> wave)
    {
        var noise = new Random(1); // Only for sound: the match never sees it.
        var data = new byte[(int)(seconds * Rate) * 2];
        for (var i = 0; i < data.Length / 2; i++)
        {
            var sample = (short)(Mathf.Clamp(wave((float)i / Rate, noise.NextSingle() * 2 - 1), -1, 1) * 32000);
            (data[2 * i], data[2 * i + 1]) = ((byte)sample, (byte)(sample >> 8));
        }
        return new() { Data = data, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate };
    }
}
