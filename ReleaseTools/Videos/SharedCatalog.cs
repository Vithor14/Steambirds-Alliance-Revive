using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// The videos and analyses everybody gets: VideoData\ in the project, shared\ in a release, and the folder "Get new
// analyses" downloads into (SharedDownload.cs). videos.json lists the videos; readings\, reference\ and closeups\ hold
// what was read of them; index.json names every file with its hash and says when the set was written. The maintainer's
// program writes it (SharedExport.cs) and every program brings it into its own videos when it opens (SharedSync.cs).
internal static partial class SharedCatalog
{
    public const string ListFile = "videos.json", IndexFile = "index.json";
    public static readonly string[] Folders = ["readings", "reference", "closeups"];

    public static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,   // short lines: false, 0 and null are left out
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    // A file of the set: the list, or one analysis. Anything else an index names is not taken.
    [GeneratedRegex(@"\A(videos\.json|(readings|reference|closeups)/[A-Za-z0-9_-]{1,64}\.json)\z")]
    private static partial Regex Named();

    public static bool IsFile(string path) => Named().IsMatch(path);

    public static string Full(string folder, string path) => Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar));

    // The hash of a text, the same whatever its line endings are.
    public static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")))).ToLowerInvariant();

    // The hash of what an analysis says, without what only the program that made it needs. Empty values and the order of the
    // fields do not count, so a file saved again by this program or a later one hashes as before.
    public static string ContentHash(string text)
    {
        try
        {
            if (Parse(text) is { } root)
            {
                foreach (var key in new[] { "usage", "warnings", "numbers", "nextEdit" }) root.Remove(key);
                return Hash(Canonical(root)?.ToJsonString(Format) ?? "");
            }
        }
        catch (JsonException) { }
        return Hash(text);
    }

    // A text as an import keeps it (ReceivedInbox): words in a page, never tags or a way out of an attribute.
    public static string Words(string text) => new(text.Where(c => c == '\n' || !char.IsControl(c))
        .Select(c => c switch { '<' => '‹', '>' => '›', '"' => '”', '`' => '’', _ => c }).ToArray());

    private static JsonNode? Canonical(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject map:
                var fields = map.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => KeyValuePair.Create(x.Key, Canonical(x.Value)))
                    .Where(x => x.Value != null).ToList();
                return fields.Count > 0 ? new JsonObject(fields) : null;
            case JsonArray list:
                // Places in a list count, so an empty item stays as null there.
                return list.Count > 0 ? new JsonArray(list.Select(Canonical).ToArray()) : null;
            case JsonValue value:
                return value.GetValueKind() switch
                {
                    JsonValueKind.False or JsonValueKind.Null => null,
                    JsonValueKind.String => Words(value.GetValue<string>()) is { Length: > 0 } text ? JsonValue.Create(text) : null,
                    JsonValueKind.Number when value.ToJsonString() == "0" => null,
                    _ => value.DeepClone(),
                };
            default: return null;
        }
    }

    public static JsonObject? Parse(string text) =>
        JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject;

    public static T? Load<T>(string folder, string path) where T : class
    {
        var file = Full(folder, path);
        if (!File.Exists(file)) return null;
        try { return JsonSerializer.Deserialize<T>(TextFiles.ReadShared(file), Format); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    // The set written last among the folders that hold one, or null.
    public static string? Newest(IEnumerable<string> folders) => folders
        .Select(folder => (Folder: folder, Index: Load<SharedIndex>(folder, IndexFile)))
        .Where(x => x.Index != null && File.Exists(Path.Combine(x.Folder, ListFile)))
        .OrderByDescending(x => x.Index!.Written)
        .Select(x => x.Folder).FirstOrDefault();

    // One item of each list on its own line, so that git shows what changed.
    public static string Lines(JsonObject root)
    {
        static string Json(JsonNode? node) => node?.ToJsonString(Format) ?? "null";
        static string Block(char open, IEnumerable<string> lines, char close) => open + "\n    " + string.Join(",\n    ", lines) + "\n  " + close;
        var parts = root.Select(p => $"  {JsonSerializer.Serialize(p.Key, Format)}: " + p.Value switch
        {
            JsonArray { Count: > 0 } list => Block('[', list.Select(Json), ']'),
            JsonObject { Count: > 0 } map => Block('{', map.Select(x => JsonSerializer.Serialize(x.Key, Format) + ": " + Json(x.Value)), '}'),
            var value => Json(value),
        });
        return "{\n" + string.Join(",\n", parts) + "\n}\n";
    }

    // Why a video is left out, as the shared list says it. The words of lists brought in before are put in English.
    public static string? Off(string? off) => off switch
    {
        null or "" => null,
        VideoEntry.ByYou => "left out of the project",
        "outro jogo da série" => "another game of the series",
        "música ou trailer" => "music or a trailer",
        "não é o jogo" => "not the game",
        _ => off,
    };
}

internal sealed class SharedList
{
    public List<SharedVideo> Videos { get; set; } = [];
    public List<string> Retired { get; set; } = [];   // taken off the list: a program drops those it did nothing with
}

internal sealed class SharedIndex
{
    public DateTime Written { get; set; }
    public Dictionary<string, string> Files { get; set; } = new(StringComparer.Ordinal);   // path with /, hash of the text
}

internal sealed record SharedCuts(bool Cuts, string Talk, DateTime At);

// What the shared list says of a video: nothing about files, quota or what was heard in it.
internal sealed class SharedVideo
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Channel { get; set; } = "";
    public int Duration { get; set; }
    public long Views { get; set; }
    public DateTime? Published { get; set; }
    public double AgeYears { get; set; }
    public string? Off { get; set; }
    public string? Top { get; set; }
    public bool Revive { get; set; }
    public bool Boss { get; set; }
    public bool Keep { get; set; }
    public SharedCuts? Cuts { get; set; }

    // What your list says of it; what it does not say stays as it was.
    public void Take(VideoEntry video)
    {
        if (video.Title.Length > 0 && video.Title != video.Id) Title = video.Title;
        if (video.Channel.Length > 0) Channel = video.Channel;
        if (video.Duration > 0) Duration = video.Duration;
        if (video.Views > 0) Views = video.Views;
        Published = video.Published?.ToUniversalTime() ?? Published;
        if (video.AgeYears > 0) AgeYears = video.AgeYears;
        Off = SharedCatalog.Off(video.Off);
        Top = video.Top ?? Top;
        Revive = video.Revive;
        Boss = video.Boss;
        Keep = video.Keep;
        if (video.Cuts is { } cuts) Cuts = new SharedCuts(cuts.Cuts, cuts.Talk, cuts.At.ToUniversalTime());
    }
}
