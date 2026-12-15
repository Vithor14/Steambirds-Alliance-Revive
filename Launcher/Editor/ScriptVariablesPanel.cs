using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The variables of the map (its "values"): named numbers the server reads, such as the dungeon's tier and the settings of
// The Dig's drill. In the Script tab, beside the rules: both decide how the map plays. When the selected one is known, the
// note under its form says what it does (VariableHelp).
internal sealed class ScriptVariablesPanel : Panel
{
    public ScriptVariablesPanel(EditorContext context, Action listChanged)
    {
        Dock = DockStyle.Fill;
        Label note = Ui.Wrapping("", 340, gray: true);
        var noteHost = new Panel { AutoScroll = true };
        noteHost.Controls.Add(note);
        var source = new NumberDictionarySource(() => Json.ObjOrNull(context.Root, "values"), () => Json.Obj(context.Root, "values"));
        var value = new FieldSpec("value", "Value", FieldKind.Number)
        {
            Min = -3000, Max = 3000, Increment = 0.5,
            Help = "The number the server reads under this name."
        };
        List = new CollectionPanel(context.Session, source, new[] { value }, "value", listHeight: 200, extra: noteHost, formHeight: 60)
        {
            SizeKey = "script variables"
        };
        List.ItemSelected += item => note.Text = VariableHelp.Describe(item?.Key);
        List.ListChanged += listChanged;
        List.UseRows(MapRows.Value);
        List.EmptyText = L.T("No variables. Add makes one: type the name the server reads.");
        Controls.Add(List);
    }

    public CollectionPanel List { get; }
}
