using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

// 1.39.0: the game's chat filter can be turned off.
//
// TextCensor.SanitizeString loads banned_words_<locale> from the game's config (banned_words_en-US, banned_words_es,
// banned_words_fr) and replaces every match, ignoring case, with one substitute. The substitute is chosen from the
// whole message, so one message gets the same substitute for every match in a list. English has three lists
// (squawking or quacking, squawked or quacked, squawk or quack). Spanish and French have one (squawk or quack).
// Chinese has the Options switch and no word list, so nothing is replaced. A chat line is filtered when the
// speaker's pilot rank is above 0 (ChatPanel), and the bubble over another plane is filtered either way (GameClient).
//
// The game's own switch is Options > Interface > Chat Profanity Filter. It starts on, and the player can turn it off
// there. This plugin's switch, on, leaves that alone. Off, the filter is skipped for the whole time the game is open,
// and the Options switch reads off.
public static class ChatFilter
{
    public static void Apply(Harmony harmony, ManualLogSource log)
    {
        int patched = 0;
        patched += Patch(harmony, log, AccessTools.Method(typeof(TextCensor), "SanitizeString"), nameof(LeaveRaw));
        patched += Patch(harmony, log, AccessTools.PropertyGetter(typeof(ClientPreferences), "FilterChat"), nameof(ReadOff));
        if (patched == 2)
            log.LogInfo("Chat filter off: chat lines and speech bubbles are not changed.");
        else
            log.LogWarning("Chat filter off is incomplete (" + patched + " of 2).");
    }

    private static int Patch(Harmony harmony, ManualLogSource log, MethodInfo target, string prefix)
    {
        if (target == null)
        {
            log.LogWarning("Chat filter: " + prefix + " not found.");
            return 0;
        }
        try
        {
            harmony.Patch(target, prefix: new HarmonyMethod(typeof(ChatFilter), prefix));
            return 1;
        }
        catch (Exception e)
        {
            log.LogWarning("Chat filter: " + prefix + " not patched: " + e.GetType().Name + " " + e.Message);
            return 0;
        }
    }

    // Prefix of TextCensor.SanitizeString: the words stay as they were typed.
    private static bool LeaveRaw(string rawString, ref string __result)
    {
        __result = rawString;
        return false;
    }

    // Prefix of ClientPreferences.FilterChat: the Options switch shows off and stays off.
    private static bool ReadOff(ref bool __result)
    {
        __result = false;
        return false;
    }
}
