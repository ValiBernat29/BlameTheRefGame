using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlameTheRef.Rules;

/// <summary>Every number the rules use, loaded from the files in Data/.</summary>
public sealed record GameData(
    CallTable Calls, IncidentTable Incidents, MatchSettings Match, ToolBox Tools, Referee Referee, Teams Teams,
    SightSettings Sight, SceneTable Scenes)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public static GameData LoadDefault()
    {
        var data = new GameData(
            CallTable.Parse(ReadFile("calls.json")),
            IncidentTable.Parse(ReadFile("incidents.json")),
            Parse<MatchSettings>(ReadFile("match.json")),
            ToolBox.Parse(ReadFile("tools.json")),
            Parse<Referee>(ReadFile("brenda.json")),
            Teams.Parse(ReadFile("teams.json")),
            Parse<SightSettings>(ReadFile("sight.json")),
            SceneTable.Parse(ReadFile("scenes.json")));
        // Fails here, rather than mid-match, if a referee is given a tool that doesn't exist.
        foreach (var id in data.Referee.StartingTools.Concat(data.Referee.Pool)) _ = data.Tools[id];
        return data;
    }

    public static string ReadFile(string name)
    {
        using var stream = typeof(GameData).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing from the Rules library.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static T Parse<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, JsonOptions) ?? throw new JsonException("The data file is empty.");
}
