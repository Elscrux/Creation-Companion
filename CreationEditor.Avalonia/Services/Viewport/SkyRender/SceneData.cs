using System.Numerics;
using SkyRender;
using SkyRender.World;
namespace CreationEditor.Avalonia.Services.Viewport.SkyRender;

// Plain data describing one cell selection to render. No Mutagen types, no GL handles.
// Positions are Skyrim world units, Z up, unless a name says otherwise.

/// <summary>One placed reference that draws a model.</summary>
public sealed record PlacedModel(string ModelPath, Vector3 Position, Vector3 Rotation, float Scale, string BaseLabel);

/// <summary>One placed light (LIGH reference) as a point light: colour already times its fade.</summary>
public sealed record PlacedLight(Vector3 Position, Vector3 Color, float Radius, bool CastsShadow, string Label);

/// <summary>Where the camera starts: a point to look at and the orbit around it (degrees, units).</summary>
public sealed record CameraStart(Vector3 Target, float Azimuth, float Elevation, float Distance, float FieldOfView);

/// <summary>Everything one cell selection draws.</summary>
public sealed class SceneData {
    public required string Title { get; init; }
    public required bool Interior { get; init; }

    public List<PlacedModel> Models { get; } = [];
    public List<PlacedLight> Lights { get; } = [];
    public List<TerrainCell> Terrain { get; } = [];
    public List<WaterSurface> Water { get; } = [];

    public required SceneEnvironment Environment { get; set; }
    /// <summary>One line naming where the light came from (weather, cell lighting).</summary>
    public string EnvironmentText { get; set; } = "";
    /// <summary>The sun casts shadows (exteriors).</summary>
    public bool SunShadows { get; set; }

    public CameraStart Camera { get; set; } = new(Vector3.Zero, 0f, 30f, 2000f, 50.534f);

    /// <summary>What was left out and why, for the log (disabled references, editor markers, ...).</summary>
    public Dictionary<string, int> Skipped { get; } = [];

    public void Skip(string why) {
        Skipped.TryGetValue(why, out var n);
        Skipped[why] = n + 1;
    }
}
