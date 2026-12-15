namespace SteambirdsShared;

// Ports of the map test server (SteambirdsServer.exe --test-map): the launcher's map editor ("Play test") and SteambirdsGameFiles.exe
// (the export) start it. They differ from the ports of a normal server, so both can run at the same time, and they are fixed:
// network.json is not read in that mode. Compiled into the server, the launcher and the game files tool.
public static class MapTestPorts
{
    public const int Http = 6543;   // OZY_URL = http://localhost:6543/ozy
    public const int Nexus = 1511;  // only the login passes through it: the server sends the game straight to the map
    public const int Tutorial = 1512;
    public const int Dungeon = 1513;
    public const int World = 1514;
    public const int Search = 6544;
}
