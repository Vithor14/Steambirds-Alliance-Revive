using System;

// The two engine plumes of the game (particlePositions on a unit of the configBinary: darkSmoke and darkSmokeSlow).
// A state's "trail" names one. The server paints it with a unit-flag bit the client does not use, and the plugin
// (QuieterPlugin\DashTrail.cs) plays the plume while that bit is on. Compiled into the server, the launcher and the
// plugin so the three agree on the names and the bits. Written in C# 7.3 for the plugin (net46): block namespace.
namespace SteambirdsShared
{
    public static class EngineTrails
    {
        public const string DarkSmoke = "darkSmoke";
        public const string DarkSmokeSlow = "darkSmokeSlow";

        // High bits of the unit flags (FieldUpdate FIELDMASK_FLAGS). The client does not read these
        // (UnitScript.RefreshEffectAnnounceStatus stops at teleporting, 0x80000).
        public const uint FlagDarkSmoke = 0x100000;
        public const uint FlagDarkSmokeSlow = 0x200000;

        // The name as the game spells it, or "" when it is not one of the two plumes.
        public static string Canonical(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";
            string text = name.Trim();
            if (string.Equals(text, DarkSmoke, StringComparison.OrdinalIgnoreCase)) return DarkSmoke;
            if (string.Equals(text, DarkSmokeSlow, StringComparison.OrdinalIgnoreCase)) return DarkSmokeSlow;
            return "";
        }

        public static uint FlagOf(string name)
        {
            string id = Canonical(name);
            if (id == DarkSmoke) return FlagDarkSmoke;
            if (id == DarkSmokeSlow) return FlagDarkSmokeSlow;
            return 0;
        }
    }
}
