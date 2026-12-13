using SteambirdsLauncher.Core;
using SteambirdsProcedural;

namespace SteambirdsLauncher.Editor;

// Draws the game's things of a room (floor and wall art, gates, enemies) for the Rooms page of the Room editor, with the Map editor's own
// canvas: the room is opened the way the editor opens it (RoomDocument) and the canvas, never shown, draws the layers asked, with the editor's
// floor and wall look when MapLayers.Effects is asked. One canvas serves every room of the dungeon, so the pictures of its floor and walls are
// made once.
internal sealed class RoomPainter : IDisposable
{
    private readonly Dictionary<RoomSummary, MapDocument?> documents = new Dictionary<RoomSummary, MapDocument?>();
    private readonly MapLook plain = MapLook.Plain();
    private string dungeon = "";
    private MapSession? session;
    private MapCanvas? canvas;
    private EditorAssets? assets;

    // The rooms were read again: their documents are read again too.
    public void Reset(string folder)
    {
        dungeon = folder;
        documents.Clear();
        canvas?.Dispose();
        canvas = null;
        session = null;
    }

    // False when the room cannot be opened as a map (a broken file): the caller keeps its plain drawing.
    public bool CanPaint(RoomSummary room) => DocumentOf(room) != null;

    // "pixelsPerUnit" is the zoom and "origin" is where the point u = 0, v = 0 of the room falls; "view" is the size of the target. "lineScale"
    // is how much the target is made smaller afterwards (the lines are drawn that much thicker).
    public void Paint(Graphics g, Size view, RoomSummary room, double pixelsPerUnit, PointF origin, MapLayers layers, float minUnitPixels = 0, float lineScale = 1f)
    {
        MapDocument? document = DocumentOf(room);
        if (document == null || (layers & ~MapLayers.Effects) == MapLayers.None) return;
        MapCanvas painter = CanvasFor(document);
        painter.Look = (layers & MapLayers.Effects) != 0 ? MapLook.Shared : plain;
        painter.MinUnitPixels = minUnitPixels;
        painter.LineScale = lineScale;
        painter.PaintLayers(g, view, pixelsPerUnit, origin, layers);
    }

    private MapDocument? DocumentOf(RoomSummary room)
    {
        if (documents.TryGetValue(room, out MapDocument? known)) return known;
        MapDocument? document = null;
        if (room.Room != null)
        {
            try
            {
                string text = TextFiles.ReadKeepingBom(room.Path, out _);
                document = RoomDocument.Open(dungeon, room.Type, room.Id, text, room.Path);
            }
            catch (Exception)
            {
                // the room is drawn plain
            }
        }
        documents[room] = document;
        return document;
    }

    private MapCanvas CanvasFor(MapDocument document)
    {
        // Pictures of the game read again (another game folder): a canvas made with the old ones is dropped.
        if (canvas == null || !ReferenceEquals(assets, EditorAssets.Current))
        {
            canvas?.Dispose();
            assets = EditorAssets.Current;
            session = new MapSession(document);
            canvas = new MapCanvas(session) { ShowLabels = false, ShowOverlay = false, ShowUnitRings = false };
        }
        if (!ReferenceEquals(session!.Document, document)) session.SetDocument(document, false);
        canvas.UsePictures = assets!.HasPictures;
        return canvas;
    }

    public void Dispose()
    {
        canvas?.Dispose();
        canvas = null;
        session = null;
        documents.Clear();
    }
}
