using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Core.GameData;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// "Map" page: name, terrain and floor look (AppearanceBox), dungeon settings (key, exit rule, tier), spawn and floor settings.
internal sealed class MapSettingsPage : EditorPage
{
    private JsonForm? form;
    private bool builtForDungeon;
    private readonly Label summary;
    private readonly Button centerButton;
    private readonly Panel formHost;
    private AppearanceBox? appearance;

    public MapSettingsPage(EditorContext context) : base(context)
    {
        summary = Ui.Wrapping("", 420, true);
        centerButton = Ui.Button(L.T("Center map on the grid"), (_, _) => CenterMap());
        Context.Tip.SetToolTip(centerButton, L.T("Moves the whole map (floor and everything on it) so it is centered on the client's grid."));

        formHost = new Panel { Dock = DockStyle.Fill };
        FlowLayoutPanel buttons = Ui.WrapFlow(centerButton);
        buttons.MaximumSize = new Size(430, 0);
        Controls.Add(Stack((formHost, true), (summary, false), (buttons, false)));
        Reload();
    }

    // The entrance (spawn) is edited in this page.
    public override bool ShowObject(MapObject item) => item.Kind == ObjectKind.Entrance;

    public override void Reload()
    {
        bool dungeon = Document.IsDungeon;
        if (form == null || dungeon != builtForDungeon)
        {
            if (form != null)
            {
                formHost.Controls.Remove(form);
                form.Dispose();
            }
            builtForDungeon = dungeon;
            form = new JsonForm(Fields(dungeon), Session.Checkpoint, FieldChanged);
            formHost.Controls.Add(form);
        }
        form.Bind(Document.Root);
        UpdateSummary();
    }

    private IEnumerable<FieldSpec> Fields(bool dungeon)
    {
        yield return FieldSpec.Header("Map");
        yield return new FieldSpec("id", "Id (file name)", FieldKind.Text)
        {
            ReadOnly = true,
            Help = "The id is the name of the file. It is set when the map is saved."
        };
        yield return new FieldSpec("name", "Name", FieldKind.Text) { Help = "Shown in the server log and in messages." };

        yield return FieldSpec.Header("Appearance");
        yield return new FieldSpec("appearance", "Appearance", FieldKind.Custom)
        {
            Create = CreateAppearance,
            Load = (editor, _) => ((AppearanceBox)editor).Show(Document)
        };

        yield return FieldSpec.Header("Spawn (nascimento)");
        yield return new FieldSpec("spawn.u", "u", FieldKind.OptionalNumber)
        {
            Help = "Where the plane appears. In dungeons the last checkpoint is used when the map has any."
        };
        yield return new FieldSpec("spawn.v", "v", FieldKind.OptionalNumber) { Help = "Where the plane appears (v axis)." };
        yield return new FieldSpec("spawn.rot", "Rotation", FieldKind.OptionalNumber) { Help = "Direction the plane faces when it appears, in degrees clockwise from +y. 315 faces +v (the back of the dungeon)." };

        yield return FieldSpec.Header("Floor edge");
        yield return new FieldSpec("floor.wallsOnEdges", "Automatic walls on the edges", FieldKind.Bool)
        {
            DefaultBool = true,
            Help = "A wall is added on the edge of a tile with floor when the tile next to it has no floor."
        };
        yield return new FieldSpec("floor.voidMargin", "Void ring (tiles)", FieldKind.Int)
        {
            Min = 0,
            Max = 20,
            Default = 4,
            Help = "Ring of tiles without floor (dark abyss) around the floor. 0 = none."
        };
        yield return new FieldSpec("floor.voidTerritory", "Void territory", FieldKind.Int)
        {
            Min = 0,
            Max = 255,
            Default = 74,
            Help = "Only picks the \"floor\" of the abyss (74 = dungeonsky, no floor)."
        };

        if (dungeon)
        {
            yield return FieldSpec.Header("Dungeon");
            yield return new FieldSpec("key", "Key item", FieldKind.Text) { Help = "Item that opens the dungeon." };
            yield return new FieldSpec("portalItem", "Portal item", FieldKind.Text) { Help = "Id in Items/Consumables/dungeon." };
            yield return new FieldSpec("quest", "Quest", FieldKind.Text) { Help = "Quest of the dungeon." };
            yield return new FieldSpec("values.tier", "Tier", FieldKind.Int) { Min = 1, Max = 10, Default = 5, DefaultBool = false, Help = "Difficulty tier of the dungeon (1 to 10). It sets the level of the loot and of the enemies the dungeon uses." };
            yield return new FieldSpec("values.bossTerritory", "Boss room territory", FieldKind.OptionalNumber)
            {
                Help = "Only when the boss room used another territory in the original dungeon."
            };

            yield return FieldSpec.Header("The Dig");
            yield return DigValue("values.drillSecondsToBreakOneRock", "Seconds to dig one block", "How long one stone of a barricade would last under the drill alone. The drill breaks every block inside its head reach at eight times this rate.");
            yield return DigValue("values.drillHeadReach", "Head reach", "How far from the drill's nose a block is still chewed, in world units. Every block inside it takes the same damage, so the one in front breaks first. Empty on the server means 6.");
            yield return DigValue("values.drillSameWallDistance", "Same wall distance", "How far along the route two blocks can be and still count as one wall. A block further than this is the next wall and is left alone. Empty on the server means 3.2.");
            yield return DigValue("values.drillDistanceBeforeItStarts", "Start radius", "A pilot has to be this close to the drill, in world units, before it starts moving.");
            yield return DigValue("values.drillSecondsBeforeItStarts", "Start delay (s)", "Seconds after the dungeon starts before the drill may move, once a pilot is close.");
            yield return DigValue("values.drillHealthRestoredEachSecond", "Heal per second", "Health a repair drone gives the drill each second while it is inside the drill's circle.");
            yield return DigValue("values.drillGreenCircleOnTheDrill", "Heal radius", "The drill's green circle. The drone heals only while it stays inside this. detectionZoneFriendly_1 is about 4, _2 about 7, _3 about 11. Set the drill's Visual effect to the same ring.");
            yield return DigValue("values.drillGreenCircleOnTheDrone", "Call radius", "A repair drone's green circle. A pilot entering it sends the drone to the drill. Use the same size as the drone's Visual effect.");
            yield return DigValue("values.drillDroneHealthSpentPerHealPoint", "Heal cost", "Health the drone spends for each point it restores. 1 = it can heal only as much as it has.");
            yield return DigValue("values.drillTurretBallSpeed", "Missile speed", "How fast a turret ball flies at the drill, in world units a second. Empty on the server means 1.");
            yield return DigValue("values.drillSecondsBetweenTurretBalls", "Missile gap (s)", "Seconds between balls from one turret. Empty on the server means 3.2.");
            yield return DigValue("values.drillFlyInSpeed", "Fly-in speed", "How fast grunts and spotters fly from an end of the route to their point. Empty on the server means 10.");
            yield return DigValue("values.drillMineRiseSpeed", "Mine pop speed", "How fast a mine rises out of the floor to its point. Empty on the server means 14.");
            yield return DigValue("values.drillMineExplosionDistance", "Mine radius", "How close the drill has to be before a planted mine blows up.");
            yield return DigValue("values.drillMineShareOfDrillHealth", "Mine damage (fraction)", "Share of the drill's health one planted mine takes. 0.05 = 5 percent. The game data has no number for this.");

            yield return FieldSpec.Header("Exit and ending");
            yield return new FieldSpec("exit.point", "Exit point", FieldKind.EditableChoice)
            {
                Choices = Context.PointNames,
                Help = "Point where the exit carrier appears. Default: the point named \"portal\"."
            };
            yield return new FieldSpec("exit.when", "Exit opens when", FieldKind.Condition)
            {
                Condition = Context.EndConditions,
                Help = "What opens the exit portal: a room is cleared, a unit type dies or a quest is done. With several conditions all of them must be true. Empty = every boss room cleared."
            };

            yield return FieldSpec.Header("Next dungeon (not available yet)");
            yield return new FieldSpec("nextDungeon.map", "Map", FieldKind.EditableChoice) { Choices = Context.MapIds, Disabled = true, Help = "Map the players go to after this dungeon. Not available yet: the server does not use it." };
            yield return new FieldSpec("nextDungeon.point", "Point", FieldKind.Text) { Disabled = true, Help = "Point of the next map where the players appear. Not available yet: the server does not use it." };
            yield return new FieldSpec("nextDungeon.when", "When", FieldKind.Text) { Disabled = true, Help = "Condition that sends the players to the next map. Not available yet: the server does not use it." };
        }

        yield return FieldSpec.Header("Notes");
        yield return new FieldSpec("source", "Source", FieldKind.MultiText) { Help = "Where the map comes from (free text)." };
        yield return new FieldSpec("note", "Note", FieldKind.MultiText) { Help = "Free text. The server ignores it." };
    }

    private static FieldSpec DigValue(string key, string label, string help)
    {
        return new FieldSpec(key, label, FieldKind.OptionalNumber) { Help = help };
    }

    private Control CreateAppearance()
    {
        appearance = new AppearanceBox();
        appearance.Changing += Session.Checkpoint;
        appearance.Changed += () =>
        {
            Session.Touch();
            UpdateSummary();
        };
        return appearance;
    }

    private void FieldChanged(FieldSpec spec)
    {
        if (spec.Key == "floor.wallsOnEdges") Document.Floor.AutoBorders = Json.Bool(Document.FloorJson, "wallsOnEdges", true);
        Session.Touch();
        UpdateSummary();
    }

    private void CenterMap()
    {
        Session.Checkpoint();
        if (!MapTransforms.CenterOnGrid(Document))
        {
            Ui.ShowInfo(this, L.T("The map has no floor yet, or it is already centered."));
            return;
        }
        Session.Touch();
        Canvas.FitToMap();
    }

    private void UpdateSummary()
    {
        FloorGrid floor = Document.Floor;
        if (floor.GetBounds(out int minA, out int maxA, out int minB, out int maxB))
        {
            summary.Text = L.F("Floor: {0} tiles ({1} x {2}), {3} extra wall cells. Tiles from {4} to {5} (a) and {6} to {7} (b); the client keeps {8} to {9}.",
                floor.TileCount, maxA - minA + 1, maxB - minB + 1, floor.WallCount, minA, maxA, minB, maxB, MapCoords.MinTile, MapCoords.MaxTile);
        }
        else
        {
            summary.Text = L.T("Floor: empty. Pick the Floor tool and paint on the map.");
        }
    }
}
