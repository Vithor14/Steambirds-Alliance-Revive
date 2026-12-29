namespace SteambirdsShared;

// The default server\network.json (the reader skips the comments): the file the server writes when there is none, and the keys, with
// their comments, that NetworkFileKeys adds to an older file. Compiled into the server (Server\Network\ServerNetworkSettings.cs) and the
// launcher (Launcher\UI\NetworkPage.cs). It is Server\network.json, built into both: a new key goes there, with its comment.
public static class NetworkFileDefaults
{
    public const string FileName = "network.json";

    public static string Text => DefaultFiles.Text(FileName);
}
