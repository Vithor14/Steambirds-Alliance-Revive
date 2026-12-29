using SteambirdsLauncher.Core.GameData;

namespace SteambirdsReleaseTools.Videos;

// Where a unit of the game shows on the screen: the game's camera (configBinary "camera": pitched, a vertical field of view,
// following the plane without turning), the closer view of the Nexus and how far a boss pulls it back. So the truth of the
// server, which speaks in game units, can be compared with what is seen in a video.
internal sealed class GameCamera
{
    private readonly double _sideLength = 13, _mainMod = 1.15, _fov = 30, _tilt = 60, _nexus = 1;
    // unit -> how much it pulls the camera back, and from how far
    private readonly Dictionary<string, (double Times, double Radius)> _zoom = new(StringComparer.OrdinalIgnoreCase);

    public GameCamera(IReadOnlyDictionary<string, ConfigNode> config)
    {
        if (config.TryGetValue("camera", out var camera))
        {
            _sideLength = Number(camera["sideLength"], _sideLength);
            _mainMod = Number(camera["mainSideLengthMod"], _mainMod);
            _fov = Number(camera["fov"], _fov);
            _tilt = Number(camera["tiltAngle"], _tilt);
        }
        // A territory may ask for its own view size; in this build only the Nexus does.
        if (config.TryGetValue("territories", out var territories))
            foreach (var pair in territories.Pairs)
                if (!pair.Value.IsScalar && pair.Value["role"] is { IsScalar: true } role && role.AsString("") == "Nexus")
                {
                    var own = Number(pair.Value["cameraSideLengthOverride"], 0);
                    if (own > 0 && _sideLength > 0) _nexus = own / _sideLength;
                }
        // A unit file holds one unit or a list of them; templateName is the unit's name, as the server and the unit table
        // say it (the file's own name may differ: "BOS2_clockboss" holds "clockboss").
        foreach (var (file, node) in config)
        {
            if (!file.StartsWith("Units/", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var unit in node.IsList ? node.Items : new[] { node })
            {
                var name = unit["templateName"].AsString("");
                var times = Number(unit["cameraZoomMultiplier"], 1);
                if (name.Length > 0 && times > 1) _zoom[name] = (times, Number(unit["cameraZoomRadius"], 0));
            }
        }
    }

    private static double Number(ConfigNode node, double otherwise) =>
        node.IsScalar && double.TryParse(node.AsString(""), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value : otherwise;

    // How far back the camera is in this sample: the most that a unit in reach asks for, from where the place puts it.
    public double Zoom(TruthSample sample)
    {
        var zoom = 1.0;
        foreach (var unit in sample.Units)
            if (_zoom.TryGetValue(unit.Unit, out var pull) && pull.Times > zoom)
            {
                double dx = unit.X - sample.X, dy = unit.Y - sample.Y;
                if (dx * dx + dy * dy <= pull.Radius * pull.Radius) zoom = pull.Times;
            }
        return sample.Role.Equals("nexus", StringComparison.OrdinalIgnoreCase) ? zoom * _nexus : zoom;
    }

    // The place on the screen (0 to 1 from the left and from the top) of a point dx, dy of the game from the player.
    public (double X, double Y) Project(double dx, double dy, double zoom, double aspect)
    {
        var half = Math.Tan(_fov * Math.PI / 360);
        var lean = (90 - _tilt) * Math.PI / 180;
        var distance = _sideLength * zoom / (2 * half) * _mainMod;
        var depth = distance + Math.Sin(lean) * dy;
        if (depth <= 0.1) return (-1, -1);
        var right = dx / (depth * aspect * half);
        var up = Math.Cos(lean) * dy / (depth * half);
        return (0.5 + right / 2, 0.5 - up / 2);
    }
}
