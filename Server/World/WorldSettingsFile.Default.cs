using System.Text.Json;
using System.Text.Json.Serialization;
using SteambirdsShared;

// World settings file: the text written as the default world.json.
public static partial class WorldSettingsFile
{
    // The default file (the reader skips the comments): Server\world.json, built into the server.
    private static string DefaultFileText => SteambirdsShared.DefaultFiles.Text("world.json");
}
