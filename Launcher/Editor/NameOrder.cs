namespace SteambirdsLauncher.Editor;

// The order of "Sort by name": letters without regard to case (a _ or a space comes before the letters) and numbers by their value, so
// "turret2" comes before "turret10".
internal sealed class NameOrder : IComparer<string>
{
    public static readonly NameOrder Instance = new NameOrder();

    public int Compare(string? a, string? b)
    {
        a ??= "";
        b ??= "";
        int i = 0;
        int j = 0;
        while (i < a.Length && j < b.Length)
        {
            if (IsDigit(a[i]) && IsDigit(b[j]))
            {
                int startA = i;
                int startB = j;
                while (i < a.Length && IsDigit(a[i])) i++;
                while (j < b.Length && IsDigit(b[j])) j++;
                string numberA = a.Substring(startA, i - startA).TrimStart('0');
                string numberB = b.Substring(startB, j - startB).TrimStart('0');
                if (numberA.Length != numberB.Length) return numberA.Length < numberB.Length ? -1 : 1;
                int byDigits = string.CompareOrdinal(numberA, numberB);
                if (byDigits != 0) return byDigits;
                continue;
            }
            int byLetter = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
            if (byLetter != 0) return byLetter;
            i++;
            j++;
        }
        int byRest = (a.Length - i).CompareTo(b.Length - j);
        // "a01" and "a1" are the same number: the text decides, so the order is always the same.
        return byRest != 0 ? byRest : string.CompareOrdinal(a, b);
    }

    private static bool IsDigit(char c) => c >= '0' && c <= '9';
}
