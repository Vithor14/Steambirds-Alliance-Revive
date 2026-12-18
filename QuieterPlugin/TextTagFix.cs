using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using HarmonyLib;

// 1.38.0: rich text tags of the game's translated texts that TextMesh Pro cannot read.
// The Spanish and French texts of the Mission Transport sign (Texts/es-ES/ui buildings, the line that says "Go here to dive into the
// action") were written as "<size = 100%>" (spaces around the "="), so the sign showed the tag itself, "<size = 100%> Go aqui para
// sumergirse en la accion", over the picture. The English text has "<size=100%>". Every text the game reads from its config goes
// through TextMachine.TryGetStringForLocale, so the tags are put right there, once per text (the answer is kept).
//  - "<size = 100%>", "< font=Candara SDF >", "</ color>"  ->  "<size=100%>", "<font=Candara SDF>", "</color>" (the font name keeps its own space).
//  - Spaces between a font tag and the size tag that follows it are dropped.
// Texts without a tag, and every tag that is already right, are returned as they were.
public static class TextTagFix
{
    private static readonly Regex TagWithSpaces = new Regex(
        @"<\s*(/?)\s*(font|size|color|b|i|u|s|sub|sup|align|alpha|cspace|indent|line-height|margin|mark|mspace|pos|rotate|space|voffset|width|style|material)\s*(?:=\s*([^<>]*?))?\s*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex SpaceBetweenFontTags = new Regex(
        @"(<(?:font|size)=[^<>]*>)[ \t]+(?=<(?:font|size)=)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);
    private static ManualLogSource log;
    private static int fixedTexts;

    public static void Apply(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Type machine = AccessTools.TypeByName("TextMachine");
        if (machine == null)
        {
            logger.LogWarning("Text tag fix off: TextMachine not found.");
            return;
        }

        int patched = 0;
        foreach (MethodInfo method in machine.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
        {
            if (method.Name != "TryGetStringForLocale") continue;
            try
            {
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(TextTagFix), nameof(AfterTryGetString)));
                patched++;
            }
            catch (Exception e)
            {
                logger.LogWarning("Text tag fix: " + method + " not patched: " + e.GetType().Name + " " + e.Message);
            }
        }
        if (patched == 0) logger.LogWarning("Text tag fix off: TextMachine.TryGetStringForLocale not found.");
        else logger.LogInfo("Text tag fix on (" + patched + " lookups).");
    }

    // result is the "out string result" of the game's lookup.
    private static void AfterTryGetString(bool __result, ref string result)
    {
        if (!__result || result == null || result.IndexOf('<') < 0) return;
        try
        {
            result = Fix(result);
        }
        catch (Exception e)
        {
            if (log != null) log.LogWarning("Text tag fix failed: " + e.GetType().Name + " " + e.Message);
        }
    }

    // The text with its tags put right (the same text when nothing needs it).
    public static string Fix(string text)
    {
        if (text == null || text.IndexOf('<') < 0) return text;
        string fixedText;
        if (cache.TryGetValue(text, out fixedText)) return fixedText;

        fixedText = TagWithSpaces.Replace(text, match =>
        {
            string value = match.Groups[3].Success ? "=" + match.Groups[3].Value : "";
            return "<" + match.Groups[1].Value + match.Groups[2].Value.ToLowerInvariant() + value + ">";
        });
        fixedText = SpaceBetweenFontTags.Replace(fixedText, "$1");

        if (!string.Equals(fixedText, text, StringComparison.Ordinal))
        {
            fixedTexts++;
            if (log != null && fixedTexts <= 20) log.LogInfo("Text tag fix: " + Shorten(text) + "  ->  " + Shorten(fixedText));
        }
        cache[text] = fixedText;
        return fixedText;
    }

    private static string Shorten(string text)
    {
        string oneLine = text.Replace("\n", "\\n").Replace("\r", "");
        return oneLine.Length <= 80 ? oneLine : oneLine.Substring(0, 80) + "...";
    }
}
