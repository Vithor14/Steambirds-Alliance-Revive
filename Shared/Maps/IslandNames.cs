namespace SteambirdsShared;

// Names for an open-world server, in the style of the original island list (Albatross Island, Cassin's Guyot,
// Graham Peninsula). The client never shipped that list: the original server put one name on each island, and the
// portal drew it as "Name (players/limit)". This builds a name from the same words. The same seed always gives the
// same name. Most names are a bird and a landform; a few are a place, a town or a coined word from the same list.
public static class IslandNames
{
    // The portal and the welcome keep the name short (WorldSettings trims a written name at 32).
    public const int MaxLength = 32;

    // The first word of the bird names (Cassin's, Brewer's and the other possessives lose the 's; it is added back
    // for a Guyot).
    private static readonly string[] Stems =
    {
        "Albatross", "Laysan", "Auklet", "Cassin", "Parakeet", "Avocet", "Bishop", "Bittern", "Blackbird", "Brewer",
        "Rusty", "Bluebird", "Bobolink", "Brant", "Bufflehead", "Indigo", "Lark", "Lazuli", "Canvasback", "Cardinal",
        "Catbird", "Chickadee", "Chukar", "Cormorant", "Brandt", "Crane", "Creeper", "Crossbill", "Crow", "Cuckoo",
        "Dipper", "Dove", "Duck", "Eagle", "Falcon", "Peregrine", "Finch", "Flycatcher", "Dusky", "Gnatcatcher",
        "Godwit", "Goldeneye", "Barrow", "Goldfinch", "Goose", "Grackle", "Grebe", "Grosbeak", "Pigeon", "Gull",
        "Sabine", "Hawk", "Heron", "Ibis", "Kingbird", "Limpkin", "Longspur", "Loon", "Magpie", "Mallard",
        "Meadowlark", "Merlin", "Mockingbird", "Nighthawk", "Oriole", "Altamira", "Osprey", "Owl", "Pelican",
        "Puffin", "Quail", "Razorbill", "Shrike", "Starling", "Turkey", "Warbler", "Wren"
    };

    // The names that were written with 's in the original list.
    private static readonly string[] Possessive = { "Cassin", "Brewer", "Brandt", "Barrow", "Sabine" };

    private static readonly string[] CommonFeatures = { "Island", "Rock", "Mountain" };

    // The last names of the list, the ones that are not a bird: Graham Peninsula, Cape Fray, Joonastown.
    private static readonly string[] Places =
    {
        "Graham", "Day", "Ry", "Cook", "Morris", "Grack", "Fray", "Joona", "Scott", "Bel", "Rodd", "Kobayashi", "Imperial"
    };

    // Pieces of Sebastopol, Scottland, Belvale, Roddveria, Audressa and the other single words, joined into a new one.
    private static readonly string[] Prefixes = { "Seb", "Scott", "Bel", "Rodd", "Aud", "Joo", "Ko", "Gra", "Mor", "Alt" };
    private static readonly string[] Suffixes = { "pol", "land", "vale", "veria", "dressa", "asto", "ham", "wick" };

    // The name of the world whose map was built from this seed. Seed 0 has no map yet: the caller keeps the written name.
    public static string FromSeed(int seed)
    {
        uint state = seed == 0 ? 1u : unchecked((uint)seed);
        int kind = Next(ref state, 100);
        string name;
        if (kind < 74)
            name = Pick(ref state, Stems) + " " + Pick(ref state, CommonFeatures);
        else if (kind < 82)
            name = Next(ref state, 2) == 0
                ? Pick(ref state, Possessive) + "'s Guyot"
                : Pick(ref state, Stems) + " Guyot";
        else if (kind < 90)
            name = Place(ref state);
        else if (kind < 96)
            name = Compound(ref state);
        else
            name = Pick(ref state, Prefixes) + Pick(ref state, Suffixes);

        if (name.Length > MaxLength) name = name.Substring(0, MaxLength).TrimEnd();
        return name;
    }

    private static string Place(ref uint state)
    {
        string who = Pick(ref state, Places);
        switch (Next(ref state, 5))
        {
            case 0: return "Cape " + who;
            case 1: return who + " Peninsula";
            case 2: return who + " County";
            case 3: return who + " Isle";
            default: return who + " Heights";
        }
    }

    private static string Compound(ref uint state)
    {
        string who = Pick(ref state, Places);
        switch (Next(ref state, 4))
        {
            case 0: return who + "town";
            case 1: return "Over-" + (Next(ref state, 2) == 0 ? "Town" : "Rock");
            case 2: return who + " Gambit";
            default: return who + " Control";
        }
    }

    private static string Pick(ref uint state, string[] list) => list[Next(ref state, list.Length)];

    private static int Next(ref uint state, int count)
    {
        state = Mix(state);
        return (int)(state % (uint)count);
    }

    // A fixed mix, so the server and the launcher agree on a name without depending on System.Random.
    private static uint Mix(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352d;
        x ^= x >> 15;
        x *= 0x846ca68b;
        x ^= x >> 16;
        return x == 0 ? 1u : x;
    }
}
