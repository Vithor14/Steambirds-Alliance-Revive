using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// Undo and redo of Delete on the Rooms page. The file's text is kept in memory while the launcher runs:
// Ctrl+Z writes it back, Ctrl+Y (or Ctrl+Shift+Z) deletes it again. Closing the launcher forgets the history.
internal sealed partial class RoomSheetPanel
{
    private const int DeleteHistoryLimit = 32;

    private sealed class DeletedRoom
    {
        public required string Path { get; init; }
        public required string Text { get; init; }
        public required bool Bom { get; init; }
        public required string Dungeon { get; init; }
    }

    private readonly List<DeletedRoom> deletedUndo = new List<DeletedRoom>();
    private readonly List<DeletedRoom> deletedRedo = new List<DeletedRoom>();
    private string? selectAfterReload;

    public bool CanUndoDelete => deletedUndo.Count > 0;
    public bool CanRedoDelete => deletedRedo.Count > 0;

    // Puts back the last room Delete removed. False when there is nothing to undo, or the write failed.
    public bool UndoDelete()
    {
        if (deletedUndo.Count == 0) return false;
        DeletedRoom step = deletedUndo[^1];
        if (File.Exists(step.Path))
        {
            Ui.ShowError(FindForm(), L.F("Could not put the room back: {0} already exists.", Path.GetFileName(step.Path)));
            return false;
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(step.Path)!);
            TextFiles.WriteAtomic(step.Path, step.Text, step.Bom);
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), L.F("Could not put the room back: {0}", e.Message));
            return false;
        }
        deletedUndo.RemoveAt(deletedUndo.Count - 1);
        deletedRedo.Add(step);
        ShowRestored(step);
        return true;
    }

    // Deletes again the room Undo put back. The file as it is now is what the next Undo restores.
    public bool RedoDelete()
    {
        if (deletedRedo.Count == 0) return false;
        DeletedRoom step = deletedRedo[^1];
        if (!File.Exists(step.Path))
        {
            deletedRedo.RemoveAt(deletedRedo.Count - 1);
            RefreshUndoButtons();
            Ui.ShowError(FindForm(), L.T("Could not delete the room again: the file is gone."));
            return false;
        }
        try
        {
            string text = TextFiles.ReadKeepingBom(step.Path, out bool bom);
            File.Delete(step.Path);
            deletedRedo.RemoveAt(deletedRedo.Count - 1);
            PushDeleted(new DeletedRoom { Path = step.Path, Text = text, Bom = bom, Dungeon = step.Dungeon });
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), L.F("Could not delete the room: {0}", e.Message));
            return false;
        }
        AfterDelete(step.Dungeon);
        return true;
    }

    private void RememberDeleted(string path, string text, bool bom)
    {
        PushDeleted(new DeletedRoom { Path = path, Text = text, Bom = bom, Dungeon = dungeon });
        deletedRedo.Clear();
        RefreshUndoButtons();
    }

    private void PushDeleted(DeletedRoom step)
    {
        deletedUndo.Add(step);
        while (deletedUndo.Count > DeleteHistoryLimit) deletedUndo.RemoveAt(0);
        RefreshUndoButtons();
    }

    private void AfterDelete(string ofDungeon)
    {
        if (string.Equals(dungeon, ofDungeon, StringComparison.OrdinalIgnoreCase))
        {
            Changed?.Invoke();
            Reload();
        }
        else RefreshUndoButtons();
    }

    private void ShowRestored(DeletedRoom step)
    {
        if (string.Equals(dungeon, step.Dungeon, StringComparison.OrdinalIgnoreCase))
        {
            selectAfterReload = step.Path;
            Changed?.Invoke();
            Reload();
        }
        else RefreshUndoButtons();
    }

    private void RefreshUndoButtons()
    {
        undoButton.Enabled = CanUndoDelete;
        redoButton.Enabled = CanRedoDelete;
    }
}
