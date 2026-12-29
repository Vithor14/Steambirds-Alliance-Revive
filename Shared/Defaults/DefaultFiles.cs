namespace SteambirdsShared;

// The default text of a host settings file: the project's own Server\<name>, built into the server and the launcher as the
// embedded resource "server-defaults/<name>" (their csproj). It is what a new file gets and, for network.json, what an older
// file gets for the keys it lacks. One copy only: change a default in Server\<name>.
public static class DefaultFiles
{
    public const string ResourcePrefix = "server-defaults/";

    // Throws when the program was built without the file (a missing EmbeddedResource line in its csproj).
    public static string Text(string fileName)
    {
        using Stream? stream = typeof(DefaultFiles).Assembly.GetManifestResourceStream(ResourcePrefix + fileName);
        if (stream == null) throw new InvalidOperationException("No default " + fileName + " is built into this program.");
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }
}
