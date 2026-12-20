// Writes a player's file (account, inventory, social data, store data) through a temporary file, so a crash never leaves half a file.
// Windows refuses a write or a move now and then for a moment ("Access to the path is denied": an antivirus, the search indexer or the
// launcher reading the same file): the write is tried again a few times before it is given up, because a save that is lost here is a
// player's XP and items.
public static class AtomicFile
{
    private const int Tries = 5;
    private const int WaitMilliseconds = 40;

    // Throws the last error when every try failed.
    public static void Write(string path, string text)
    {
        string temp = path + ".tmp";
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.WriteAllText(temp, text);
                File.Move(temp, path, true);
                return;
            }
            catch (Exception e) when ((e is IOException || e is UnauthorizedAccessException) && attempt < Tries)
            {
                Thread.Sleep(WaitMilliseconds * attempt);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The move keeps failing (the file is held open). Writing over the file itself could leave half a JSON
                // if the process stops in the middle, which is the case this helper exists to avoid.
                throw;
            }
        }
    }
}
