using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;

namespace SteambirdsLauncher.UI;

// What a new map, room, AI or formation says about itself: who made it and how (AiCredits).
internal sealed class ContentInfo
{
    public string Name = "";
    public string Author = "";
    public string MadeBy = "";
    public bool Ready = true;
    public string Description = "";
    public string BasedOn = "";

    // What a file already says (a copy, a map from someone else): the window starts from it.
    public static ContentInfo From(JsonObject root) => new ContentInfo
    {
        Name = Json.Str(root, "name"),
        Author = Json.Str(root, "author"),
        MadeBy = Json.Str(root, "madeBy"),
        Ready = AiCredits.IsReady(Json.Str(root, "madeBy"), root["ready"] == null ? null : Json.Bool(root, "ready", true)),
        Description = Json.Str(root, "description"),
        BasedOn = root["basedOn"] != null ? Json.Str(root, "basedOn") : Json.Str(root, "source")
    };

    // withReady: AI and formation files. The open world reads "ready" from them; a map or a room has no such thing, and keeps
    // what it was made from in "source", the key maps already had for it.
    public void WriteTo(JsonObject root, bool withReady)
    {
        root["author"] = Author;
        root["madeBy"] = MadeBy;
        if (withReady) root["ready"] = Ready;
        root["description"] = Description;
        string from = withReady ? "basedOn" : "source";
        if (BasedOn.Length > 0) root[from] = BasedOn;
        else root.Remove(from);
    }
}

// The window of the first save of a map, a room, an AI or a formation: asks for the author, how it was made, a description and
// what it was made from. The author and the way it was made are remembered for the next file (launcher.json).
internal static class ContentInfoForm
{
    // The author the files that ship with the project carry when no person is named: not a name to suggest for a new file.
    private const string ProjectAuthor = "Steambirds Revive";

    // nameLabel = null: no name field. Null = cancelled.
    public static ContentInfo? Ask(IWin32Window? owner, LauncherSettings settings, string title, ContentInfo initial,
        string? nameLabel, bool withReady)
    {
        using var form = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            AutoScaleMode = AutoScaleMode.Dpi
        };
        const int width = 456;
        var controls = new List<Control>();
        int top = 12;

        Label Caption(string text, int height = 20)
        {
            var label = new Label { Text = text, AutoSize = false, Left = 12, Top = top, Width = width, Height = height };
            controls.Add(label);
            top += height + 2;
            return label;
        }

        T Field<T>(T control, int height = 26) where T : Control
        {
            control.Left = 12;
            control.Top = top;
            control.Width = width;
            controls.Add(control);
            top += height + 10;
            return control;
        }

        ThemedTextBox? name = null;
        if (nameLabel != null)
        {
            Caption(nameLabel);
            name = Field(new ThemedTextBox { Text = initial.Name });
        }

        Caption(L.T("Author"));
        string author = initial.Author.Trim();
        if (author.Length == 0 || author == ProjectAuthor) author = settings.CreatorName;
        var authorBox = Field(new ThemedTextBox { Text = author });

        Caption(L.T("How it was made (required)"));
        var madeBy = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        foreach ((string _, string label) in AiCredits.MadeBy) madeBy.Items.Add(L.T(label));
        // The way the last file was made is offered for a file of the same person only; else nothing is picked and Save waits.
        string given = initial.Author.Trim();
        bool own = given.Length == 0 || given == ProjectAuthor || given.Equals(settings.CreatorName, StringComparison.OrdinalIgnoreCase);
        string chosen = AiCredits.IsKnown(initial.MadeBy) ? initial.MadeBy : own ? settings.CreatorMadeBy : "";
        int at = Array.FindIndex(AiCredits.MadeBy, o => o.Id.Equals(chosen, StringComparison.OrdinalIgnoreCase));
        madeBy.SelectedIndex = at;
        Field(madeBy);

        Caption(L.T("Description (what it does, in a few words)"));
        var description = Field(new ThemedTextBox
        {
            Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Height = 84,
            Text = initial.Description.Replace("\r\n", "\n").Replace("\n", Environment.NewLine)
        }, 84);

        Caption(L.T("Based on (optional): a video, the wiki, your memory of the game"));
        var basedOn = Field(new ThemedTextBox { Text = initial.BasedOn });

        ThemedCheckBox? ready = null;
        if (withReady)
        {
            ready = new ThemedCheckBox
            {
                Text = L.T("Finished (stays in the open world when only finished units spawn)"), AutoSize = true,
                Checked = initial.MadeBy.Length > 0 ? initial.Ready : !AiCredits.IsBatch(chosen)
            };
            Field(ready, 22);
            // Follows how it was made until the box is clicked.
            bool touched = false;
            ready.Click += (_, _) => touched = true;
            madeBy.SelectedIndexChanged += (_, _) =>
            {
                if (!touched && madeBy.SelectedIndex >= 0) ready.Checked = !AiCredits.IsBatch(AiCredits.MadeBy[madeBy.SelectedIndex].Id);
            };
        }

        var ok = new ThemedButton { Text = L.T("Save"), DialogResult = DialogResult.OK, Left = 312, Top = top + 4, Width = 75 };
        var cancel = new ThemedButton { Text = L.T("Cancel"), DialogResult = DialogResult.Cancel, Left = 393, Top = top + 4, Width = 75 };
        controls.Add(ok);
        controls.Add(cancel);

        void Check() => ok.Enabled = authorBox.Text.Trim().Length > 0 && madeBy.SelectedIndex >= 0 && (name == null || name.Text.Trim().Length > 0);
        authorBox.TextChanged += (_, _) => Check();
        madeBy.SelectedIndexChanged += (_, _) => Check();
        if (name != null) name.TextChanged += (_, _) => Check();
        Check();

        form.ClientSize = new Size(width + 24, top + 44);
        form.Controls.AddRange(controls.ToArray());
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        Theme.AttachWindow(form);
        // The first field still to fill in.
        form.Shown += (_, _) => (name != null ? (Control)name : authorBox.Text.Length == 0 ? authorBox : description).Focus();
        if (form.ShowDialog(owner) != DialogResult.OK) return null;

        var result = new ContentInfo
        {
            Name = name?.Text.Trim() ?? initial.Name,
            Author = authorBox.Text.Trim(),
            MadeBy = AiCredits.MadeBy[madeBy.SelectedIndex].Id,
            Ready = ready?.Checked ?? true,
            Description = description.Text.Replace("\r\n", "\n").Trim(),
            BasedOn = basedOn.Text.Trim()
        };
        // What is remembered is this person's own: naming the origin of someone else's file does not change it.
        if (own)
        {
            settings.CreatorName = result.Author;
            settings.CreatorMadeBy = result.MadeBy;
            settings.Save(out _);
        }
        return result;
    }
}
