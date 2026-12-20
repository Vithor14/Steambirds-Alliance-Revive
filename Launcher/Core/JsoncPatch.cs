using System.Text;
using System.Text.Json;

namespace SteambirdsLauncher.Core;

// Changes one property at the top level of a JSON file (comments and trailing commas allowed) without writing the file again:
// what a person put around it (comments, layout, order) stays. For the small edits a list page makes on a file somebody wrote by
// hand (Settings > Units marks an AI as finished).
internal static class JsoncPatch
{
    // literal: the JSON of the new value ("true", "\"hand\""). A property that is missing is added after the first of "after" the
    // object has, else as the first one. Throws JsonException when the text is not a JSON object.
    public static string Set(string text, string name, string literal, params string[] after)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new JsonException("not a JSON object");
        int open = (int)reader.BytesConsumed;
        int firstProperty = -1;
        int anchorEnd = -1;
        int anchorRank = int.MaxValue;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (firstProperty < 0) firstProperty = (int)reader.TokenStartIndex;
            string property = reader.GetString() ?? "";
            reader.Read();
            int start = (int)reader.TokenStartIndex;
            reader.Skip();
            int end = (int)reader.BytesConsumed;
            if (property == name) return Splice(bytes, start, end, literal);
            int rank = Array.IndexOf(after, property);
            if (rank >= 0 && rank < anchorRank)
            {
                anchorRank = rank;
                anchorEnd = end;
            }
        }

        string added = "\"" + name + "\": " + literal;
        string lead = LeadBefore(bytes, firstProperty, text);
        if (anchorEnd >= 0) return Splice(bytes, anchorEnd, anchorEnd, "," + lead + added);
        if (firstProperty < 0) return Splice(bytes, open, open, lead + added);
        return Splice(bytes, open, open, lead + added + ",");
    }

    // The line break and indentation in front of the first property: a new one is laid out the same way.
    private static string LeadBefore(byte[] bytes, int firstProperty, string text)
    {
        string newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        if (firstProperty < 0) return newline + "  ";
        int at = firstProperty;
        while (at > 0 && (bytes[at - 1] == ' ' || bytes[at - 1] == '\t')) at--;
        if (at == 0 || bytes[at - 1] != '\n') return " ";
        return newline + Encoding.UTF8.GetString(bytes, at, firstProperty - at);
    }

    private static string Splice(byte[] bytes, int start, int end, string put) =>
        Encoding.UTF8.GetString(bytes, 0, start) + put + Encoding.UTF8.GetString(bytes, end, bytes.Length - end);
}
