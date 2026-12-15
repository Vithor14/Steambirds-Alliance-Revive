using System.Text;

namespace SteambirdsShared;

// Maps a release renamed. dungeons.json is a host setting and keeps the old name, while the update removes the old file
// (ReleaseContent): without this the dungeon would name a map that is not there.
//
// An entry is changed only when the file it names is gone and the new one is there, so a host who keeps a map of their own under
// the old name is left alone. Only the value of "map" is replaced, as text (DungeonListDefaults.cs says why).
public static partial class DungeonListDefaults
{
    private static readonly (string Old, string New)[] RenamedMaps =
    {
        ("dungeon_rescue", "dungeon_rescue_by_ulisesvolador")     // 0.17.1
    };

    // Returns one text per entry changed, for the logs. Never throws.
    public static List<string> FollowRenames(string serverFolder)
    {
        var result = new List<string>();
        try
        {
            string target = Path.Combine(serverFolder, FileName);
            if (!File.Exists(target)) return result;
            string maps = Path.Combine(serverFolder, "maps");
            byte[] host = StripBom(File.ReadAllBytes(target), out bool bom);

            foreach ((string old, string name) in RenamedMaps)
            {
                if (File.Exists(Path.Combine(maps, old + ".json")) || !File.Exists(Path.Combine(maps, name + ".json"))) continue;
                List<Element>? list = ReadList(host, out _, out _);
                if (list == null) return result;    // the host's file does not read: the server says why

                // From the last one, so that the positions of the others stay right.
                foreach (Element entry in list.Where(e => e.Map.Equals(old, StringComparison.OrdinalIgnoreCase)).Reverse())
                {
                    byte[] value = Encoding.UTF8.GetBytes("\"" + name + "\"");
                    host = host.Take(entry.MapStart).Concat(value).Concat(host.Skip(entry.MapEnd)).ToArray();
                    result.Add(FileName + ": " + entry.Type + " now plays " + name);
                }
            }

            if (result.Count > 0) WriteAtomic(target, host, bom);
        }
        catch (IOException)
        {
            result.Clear();
        }
        catch (UnauthorizedAccessException)
        {
            result.Clear();
        }
        return result;
    }
}
