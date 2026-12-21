using System.Drawing;
using System.Numerics;
using CreationEditor.Avalonia.Services.Viewport.SkyRender;
using CreationEditor.Services.Environment;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using Serilog;
using SkyRender;
using SkyRender.World;
using TK = OpenTK.Mathematics.Vector3;

namespace CreationEditor.Skyrim.Avalonia.Services.Viewport.SkyRender;

/// <summary>
/// Reads one cell selection out of the load order into a <see cref="SceneData"/> for SkyRender.
/// <list type="bullet">
/// <item><b>References.</b> The placed objects (REFR) of the cell (and, for an exterior, of its
/// 3x3 ring and the worldspace's persistent references standing in those squares). NPCs and other
/// non-object references are not read. References that start disabled, or whose enable parent hides
/// them, are left out, as are editor markers.</item>
/// <item><b>Base objects</b> come from the link cache (the winning record): their model, a light's
/// colour and radius.</item>
/// <item><b>Terrain and water</b> (exteriors): the cell's landscape with its texture layers
/// (LTEX -> TXST) and the cell's water (its own height and type).</item>
/// <item><b>Light.</b> An exterior takes a weather: the most likely one of the cell's region, else
/// of the worldspace's climate, else SkyrimClear, in its day colours and image space. An interior
/// takes its own lighting (XCLL, with what it inherits from its lighting template), its image space
/// and its placed lights.</item>
/// </list>
/// </summary>
public sealed class SkyRenderCellWalk(ILinkCacheProvider linkCacheProvider, ILogger logger) {
    // Record header flags (the CK's names): Initially Disabled 0x800, Is Marker 0x800000.
    private const int InitiallyDisabledFlag = 0x800;
    private const int IsMarkerFlag = 0x00800000;
    /// <summary>The engine's default landscape texture (sDefaultLandDiffuseTexture): what it draws
    /// for a quadrant with no base layer and for a layer whose texture is zero.</summary>
    private const string DefaultLandDiffuse = @"textures\landscape\dirt02.dds";
    /// <summary>The weather used when neither region nor climate names one.</summary>
    private const string FallbackWeather = "SkyrimClear";
    /// <summary>The hour the sun is placed for.</summary>
    private const float GameHour = 12f;
    /// <summary>The adapted luminance the image space's contrast pivots on: one frame has no eye
    /// adaptation history, so the value read at SkyrimClear noon stands in.</summary>
    private const float AdaptedLuminance = 0.367f;
    /// <summary>The vertical field of view the game draws with at its default 80 degrees (16:9).</summary>
    public const float GameFieldOfView = 50.534f;

    private const int TerrainSide = TerrainCell.Side;

    private ILinkCache LinkCache => linkCacheProvider.LinkCache;

    /// <summary>One placed reference's values as its winning copy states them.</summary>
    private sealed record RefCopy(
        FormKey Key,
        FormKey Base,
        Vector3 Position,
        Vector3 Rotation,
        float Scale,
        bool InitiallyDisabled,
        FormKey? EnableParent,
        bool OppositeOfParent,
        bool HasTeleport,
        float FadeOffset,
        float RadiusOffset);

    public SceneData BuildInterior(ICellGetter cell) {
        var scene = new SceneData {
            Title = cell.EditorID ?? cell.FormKey.ToString(),
            Interior = true,
            Environment = SceneEnvironment.VanillaClearDay,
        };

        var refs = new Dictionary<FormKey, RefCopy>();
        foreach (var placed in cell.GetAllPlaced(LinkCache)) {
            TakeRef(placed, refs);
        }

        var lights = new List<(RefCopy Ref, ILightGetter Light)>();
        (Vector3 Position, float Heading)? entry = null, doorEntry = null;
        foreach (var r in refs.Values) {
            if (!IsEnabled(r, refs, 0)) {
                scene.Skip("disabled at start");
                continue;
            }
            if (!LinkCache.TryResolve<IPlaceableObjectGetter>(r.Base, out var baseRec)) {
                scene.Skip("base object not found");
                continue;
            }
            if ((baseRec.MajorRecordFlagsRaw & IsMarkerFlag) != 0) {
                // The marker "coc" puts the player at: the best place to start an interior's view.
                if (string.Equals(baseRec.EditorID, "COCMarkerHeading", StringComparison.OrdinalIgnoreCase)) entry ??= (r.Position, r.Rotation.Z);
                scene.Skip("editor marker");
                continue;
            }
            if (baseRec is IDoorGetter && doorEntry is null && r.HasTeleport) doorEntry = (r.Position, r.Rotation.Z);
            if (baseRec is ILightGetter light) lights.Add((r, light));
            if (baseRec is not IModeledGetter modeled || modeled.Model?.File.DataRelativePath.Path is not { Length: > 0 } model) {
                if (baseRec is not ILightGetter) scene.Skip("no model");
                continue;
            }
            scene.Models.Add(new PlacedModel(model.ToLower(), r.Position, r.Rotation, r.Scale, baseRec.EditorID ?? baseRec.FormKey.ToString()));
        }

        InteriorLight(scene, cell, lights);
        scene.Camera = InteriorCamera(scene, entry, doorEntry);
        return scene;
    }

    public SceneData BuildExterior(FormKey worldspaceKey, ICellGetter cell) {
        if (!LinkCache.TryResolve<IWorldspaceGetter>(worldspaceKey, out var worldspace)) {
            throw new ArgumentException($"Worldspace {worldspaceKey} could not be resolved", nameof(worldspaceKey));
        }

        var grid = cell.Grid?.Point ?? P2Int.Origin;
        var scene = new SceneData {
            Title = $"{cell.EditorID ?? cell.FormKey.ToString()} ({grid.X}, {grid.Y})",
            Interior = false,
            Environment = SceneEnvironment.VanillaClearDay,
        };

        // The cell and its ring: every neighbour the worldspace files.
        var cells = new List<ICellGetter> { cell };
        for (var dy = -1; dy <= 1; dy++) {
            for (var dx = -1; dx <= 1; dx++) {
                if (dx == 0 && dy == 0) continue;

                if (worldspace.GetCell(new P2Int(grid.X + dx, grid.Y + dy)) is {} neighbour) cells.Add(neighbour);
            }
        }

        // References: the cells' placed objects, then the worldspace's persistent ones standing in
        // the drawn squares (a cell's own reference wins over a persistent one).
        var refs = new Dictionary<FormKey, RefCopy>();
        foreach (var c in cells) {
            foreach (var placed in c.GetAllPlaced(LinkCache)) {
                TakeRef(placed, refs);
            }
        }
        foreach (var c in cells) {
            if (c.Grid is null) continue;

            foreach (var placed in worldspace.GetPersistentPlacedInExteriorCell(c.Grid.Point)) {
                TakeRef(placed, refs, true);
            }
        }

        var lights = new List<(RefCopy Ref, ILightGetter Light)>();
        foreach (var r in refs.Values) {
            if (!IsEnabled(r, refs, 0)) {
                scene.Skip("disabled at start");
                continue;
            }
            if (!LinkCache.TryResolve<IPlaceableObjectGetter>(r.Base, out var baseRec)) {
                scene.Skip("base object not found");
                continue;
            }
            if ((baseRec.MajorRecordFlagsRaw & IsMarkerFlag) != 0) {
                scene.Skip("editor marker");
                continue;
            }
            if (baseRec is ILightGetter light) lights.Add((r, light));
            if (baseRec is not IModeledGetter modeled || modeled.Model?.File.DataRelativePath.Path is not { Length: > 0 } model) {
                if (baseRec is not ILightGetter) scene.Skip("no model");
                continue;
            }
            scene.Models.Add(new PlacedModel(model.ToLower(), r.Position, r.Rotation, r.Scale, baseRec.EditorID ?? baseRec.FormKey.ToString()));
        }

        // Terrain and water of every drawn cell, then the weather, the placed lights and the camera.
        foreach (var c in cells) {
            Terrain(scene, c);
        }
        ExteriorLight(scene, cell, worldspace);
        AddPlacedLights(scene, lights);
        scene.SunShadows = true;
        scene.Camera = ExteriorCamera(scene, grid);
        return scene;
    }

    // ---- references -----------------------------------------------------------------------------

    private static void TakeRef(IPlacedGetter placed, Dictionary<FormKey, RefCopy> refs, bool onlyIfMissing = false) {
        if (placed is not IPlacedObjectGetter po) return; // NPCs, hazards, projectiles: not drawn
        if (onlyIfMissing && refs.ContainsKey(po.FormKey)) return;

        if (po.IsDeleted || po.Placement is null || po.Base.FormKeyNullable is not { IsNull: false } baseKey) {
            refs.Remove(po.FormKey);
            return;
        }
        var p = po.Placement;
        var parent = po.EnableParent;
        refs[po.FormKey] = new RefCopy(
            po.FormKey,
            baseKey,
            new Vector3(p.Position.X, p.Position.Y, p.Position.Z),
            new Vector3(p.Rotation.X, p.Rotation.Y, p.Rotation.Z),
            po.Scale ?? 1f,
            (po.MajorRecordFlagsRaw & InitiallyDisabledFlag) != 0,
            parent is not null && !parent.Reference.IsNull ? parent.Reference.FormKey : null,
            parent is not null && parent.Flags.HasFlag(EnableParent.Flag.SetEnableStateToOppositeOfParent),
            po.TeleportDestination is not null,
            po.LightData?.FadeOffset ?? 0f,
            po.Radius ?? 0f);
    }

    /// <summary>Whether a reference is enabled when the game starts: not flagged initially disabled,
    /// and its enable parent (when it is one of the references read here) enabled, or disabled for a
    /// reference set to the opposite of its parent. A parent this walk did not read counts as enabled.</summary>
    private static bool IsEnabled(RefCopy r, Dictionary<FormKey, RefCopy> refs, int depth) {
        if (r.InitiallyDisabled) return false;
        if (r.EnableParent is not {} parentKey || depth > 8 || !refs.TryGetValue(parentKey, out var parent)) return true;

        var parentEnabled = IsEnabled(parent, refs, depth + 1);
        return r.OppositeOfParent ? !parentEnabled : parentEnabled;
    }

    // ---- terrain, water -------------------------------------------------------------------------

    private void Terrain(SceneData scene, ICellGetter cell) {
        if (cell.Grid is not {} g) return;

        var land = cell.Landscape;
        WaterFor(scene, cell, g.Point);
        if (land?.VertexHeightMap is not {} vh) return;

        var gradients = new sbyte[TerrainSide * TerrainSide];
        var counter = 0;
        foreach (var entry in vh.HeightMap) {
            gradients[counter++] = entry.Value;
        }
        var terrain = new TerrainCell(g.Point.X, g.Point.Y, LandHeightDecoder.Decode(vh.Offset, gradients)) {
            Normals = land.VertexNormals is {} vn ? DecodeNormals(vn.Values()) : null,
            Colors = land.VertexColors is {} vc ? DecodeColors(vc.Values()) : null,
        };

        // Each quadrant: its base layer (BTXT) and its alpha layers (ATXT + VTXT) in layer order.
        var baseTex = new FormKey?[4];
        var hasBase = new bool[4];
        var alpha = new List<(int Quadrant, int Layer, FormKey? Tex, float[] Opacity)>();
        try {
            foreach (var layer in land.Layers) {
                if (layer.Header is not {} h) continue;

                var q = (int) h.Quadrant;
                if (q is < 0 or > 3) continue;

                FormKey? tex = h.Texture.IsNull ? null : h.Texture.FormKey;
                if (layer is IAlphaLayerGetter al) {
                    var opacity = new float[TerrainCell.QuadrantSide * TerrainCell.QuadrantSide];
                    // An ATXT with no VTXT reads back without data: it paints nothing.
                    foreach (var point in al.AlphaLayerData ?? []) {
                        if (point.Position < opacity.Length) opacity[point.Position] = point.Opacity;
                    }
                    alpha.Add((q, h.LayerNumber, tex, opacity));
                } else if (!hasBase[q]) {
                    hasBase[q] = true;
                    baseTex[q] = tex;
                }
            }
        } catch (Exception ex) {
            // A damaged layer changes paint, not ground: keep the layers read before it.
            logger.Here().Error(ex, "Terrain layers of cell ({GridX}, {GridY}) could not all be read", g.Point.X, g.Point.Y);
        }

        for (var q = 0; q < 4; q++) {
            terrain.Quadrants[q] = new TerrainQuadrant {
                Base = Texture(baseTex[q]),
                Layers = alpha.Where(a => a.Quadrant == q).OrderBy(a => a.Layer)
                    .Select(a => new TerrainLayer(Texture(a.Tex), a.Opacity))
                    .ToList(),
            };
        }
        scene.Terrain.Add(terrain);
    }

    /// <summary>A flat 33x33 grid of normals, [x, y] with x fastest, as sbyte triples.</summary>
    private static Vector3[] DecodeNormals(IEnumerable<P3UInt8> values) {
        var triples = new sbyte[TerrainSide * TerrainSide * 3];
        var counter = 0;
        foreach (var point in values) {
            triples[counter++] = (sbyte) point.X;
            triples[counter++] = (sbyte) point.Y;
            triples[counter++] = (sbyte) point.Z;
        }
        return TerrainCell.DecodeNormals(triples);
    }

    /// <summary>A flat 33x33 grid of vertex colours, [x, y] with x fastest, as byte triples.</summary>
    private static Vector3[] DecodeColors(IEnumerable<P3UInt8> values) {
        var triples = new byte[TerrainSide * TerrainSide * 3];
        var counter = 0;
        foreach (var point in values) {
            triples[counter++] = point.X;
            triples[counter++] = point.Y;
            triples[counter++] = point.Z;
        }
        return TerrainCell.DecodeColors(triples);
    }

    private readonly Dictionary<FormKey, TerrainTexture> _landTextures = [];
    private readonly Dictionary<FormKey, GrassType?> _grasses = [];

    /// <summary>A landscape texture (LTEX) as its diffuse, normal map and grasses; a missing or zero
    /// reference is the engine's default ground.</summary>
    private TerrainTexture Texture(FormKey? ltex) {
        if (ltex is not {} key) return new TerrainTexture(DefaultLandDiffuse);
        if (_landTextures.TryGetValue(key, out var cached)) return cached;

        var textureSet = LinkCache.TryResolve<ILandscapeTextureGetter>(key, out var landscapeTexture)
            ? landscapeTexture.TextureSet.TryResolve(LinkCache)
            : null;
        var diffuse = textureSet?.Diffuse?.DataRelativePath.Path ?? DefaultLandDiffuse;
        var normal = textureSet?.NormalOrGloss?.DataRelativePath.Path;

        var grasses = new List<GrassType>();
        if (landscapeTexture is not null) {
            foreach (var link in landscapeTexture.Grasses) {
                if (link.IsNull) continue;

                if (Grass(link.FormKey) is {} grassType) grasses.Add(grassType);
            }
        }
        var texture = new TerrainTexture(diffuse, normal) { Grasses = grasses.Count > 0 ? grasses : null };
        _landTextures[key] = texture;
        return texture;
    }

    private GrassType? Grass(FormKey key) {
        if (_grasses.TryGetValue(key, out var cached)) return cached;

        GrassType? type = null;
        if (LinkCache.TryResolve<IGrassGetter>(key, out var grass) && grass.Model?.File.DataRelativePath.Path is { Length: > 0 } model) {
            type = new GrassType {
                Id = StableId(key),
                ModelPath = model.ToLower(),
                Density = grass.Density,
                MinSlope = grass.MinSlope,
                MaxSlope = grass.MaxSlope,
                UnitsFromWater = grass.UnitsFromWater,
                WaterRule = (GrassWaterRule) (int) grass.UnitsFromWaterType,
                PositionRange = grass.PositionRange,
                HeightRange = grass.HeightRange,
                ColorRange = grass.ColorRange,
                WavePeriod = grass.WavePeriod,
                Flags = (grass.Flags.HasFlag(Mutagen.Bethesda.Skyrim.Grass.Flag.VertexLighting) ? GrassFlags.VertexLighting : 0)
                  | (grass.Flags.HasFlag(Mutagen.Bethesda.Skyrim.Grass.Flag.UniformScaling) ? GrassFlags.UniformScaling : 0)
                  | (grass.Flags.HasFlag(Mutagen.Bethesda.Skyrim.Grass.Flag.FitToSlope) ? GrassFlags.FitToSlope : 0),
            };
        }
        _grasses[key] = type;
        return type;
    }

    /// <summary>A FormKey as a 32-bit seed for the grass placement: its ID mixed with its plugin's name.</summary>
    private static uint StableId(FormKey key) {
        var hash = 2166136261u;
        foreach (var c in key.ModKey.FileName.String.ToLowerInvariant()) {
            hash ^= c;
            hash *= 16777619u;
        }
        return hash ^ key.ID;
    }

    private void WaterFor(SceneData scene, ICellGetter cell, P2Int g) {
        if ((cell.Flags & Cell.Flag.HasWater) == 0) return;
        if (SurfaceHeight(cell.WaterHeight) is not {} z) return;

        var material = cell.Water.TryResolve(LinkCache) is {} water ? WaterMaterialOf(water) : null;
        material ??= new WaterMaterial(new Vector3(0.14f, 0.25f, 0.25f),
            new Vector3(0.03f, 0.13f, 0.13f),
            new Vector3(0.3f, 0.3f, 0.3f),
            0.4f,
            0.07f) { ReflectsSky = true };
        float x0 = g.X * TerrainCell.CellSize, y0 = g.Y * TerrainCell.CellSize;
        scene.Water.Add(new WaterSurface(z, x0, y0, x0 + TerrainCell.CellSize, y0 + TerrainCell.CellSize, material) {
            Label = $"water ({g.X}, {g.Y})",
        });
    }

    /// <summary>
    /// The engine's reading of a cell's water height: a real height is used; unset (or the
    /// float-max / wrapped sentinels) draws no surface here (the worldspace default is not read in
    /// this pass). Sentinel behaviour measured in game; the CK writes them for "no water height".
    /// </summary>
    private static float? SurfaceHeight(float? height) {
        if (height is not {} h) return null;
        if (float.IsNaN(h) || MathF.Abs(h) >= 100_000f) return null;

        return h;
    }

    /// <summary>A water type (WATR) as SkyRender's water material: colours, Fresnel, noise layer one
    /// as the wave normal map, the above-water fog, the sun specular. The sky is reflected.</summary>
    private static WaterMaterial WaterMaterialOf(IWaterGetter water) =>
        new(Rgb(water.ShallowColor), Rgb(water.DeepColor), Rgb(water.ReflectionColor), water.WaterReflectivity, water.WaterFresnel) {
            NoiseTexturePath = water.NoiseLayerOneTexture?.DataRelativePath.Path,
            NoiseUvScale = water.NoiseLayerOneUvScale,
            ReflectsSky = true,
            NoiseFalloff = water.NoiseFalloff,
            DepthFog = water.FogAboveWaterDistanceFarPlane > 0f
                ? new WaterDepthFog(water.FogAboveWaterDistanceNearPlane, water.FogAboveWaterDistanceFarPlane, water.FogAboveWaterAmount)
                : null,
            SunSpecularPower = water.SpecularSunPower,
            SunSpecularMagnitude = water.SpecularSunSpecularMagnitude,
            DepthSpecularLighting = water.DepthSpecularLighting,
        };

    // ---- light ----------------------------------------------------------------------------------

    private void ExteriorLight(SceneData scene, ICellGetter cell, IWorldspaceGetter worldspace) {
        // The weather: the cell's highest-priority region that has weather, its most likely entry;
        // else the climate's most likely weather; else SkyrimClear.
        var weather = LinkCache.TryResolve<IWeatherGetter>(FallbackWeather, out var fallbackWeather)
            ? fallbackWeather
            : null;
        var why = weather is null ? "" : "the fallback weather";
        var region = cell.Regions?
            .Select(r => r.TryResolve(LinkCache))
            .Where(r => r?.Weather?.Weathers is { Count: > 0 })
            .OrderByDescending(r => r!.Weather!.Priority)
            .FirstOrDefault();
        if (region is { Weather.Weathers.Count: > 0 }) {
            foreach (var entry in region.Weather.Weathers.OrderByDescending(e => e.Chance)) {
                if (entry.Weather.TryResolve(LinkCache) is not {} regionWeather) continue;

                weather = regionWeather;
                why = $"region {region.EditorID}'s most likely weather";
                break;
            }
        }
        var climateWorld = DataSource(worldspace, WorldspaceParent.Flag.UseClimateData);
        var climate = climateWorld?.Climate.TryResolve(LinkCache);
        if (climate is { WeatherTypes.Count: > 0 }) {
            foreach (var entry in climate.WeatherTypes.OrderByDescending(e => e.Chance)) {
                if (entry.Weather.TryResolve(LinkCache) is not {} climateWeather) continue;

                weather = climateWeather;
                why = $"climate {climate.EditorID}'s most likely weather";
                break;
            }
        }

        (float Azimuth, float Elevation)? sun = null;
        if (climate is not null) {
            static float H(TimeOnly t) => t.Hour + t.Minute / 60f;
            sun = SceneEnvironment.SunDirection(H(climate.SunriseBegin),
                H(climate.SunriseEnd),
                H(climate.SunsetBegin),
                H(climate.SunsetEnd),
                GameHour);
        }
        var clear = SceneEnvironment.VanillaClearDay;
        sun ??= (clear.SunAzimuthDegrees, clear.SunElevationDegrees);
        if (weather is null) {
            scene.Environment = clear with { SunAzimuthDegrees = sun.Value.Azimuth, SunElevationDegrees = sun.Value.Elevation };
            scene.EnvironmentText = "no weather found: vanilla clear day";
            return;
        }

        var image = weather.ImageSpaces is {} imageSpaces && !imageSpaces.Day.IsNull
            ? imageSpaces.Day.TryResolve(LinkCache)
            : null;
        var skyScale = image?.Hdr?.SkyScale ?? 0f;
        var fogMax = weather.FogDistanceDayMax;
        var gradient = SkyGradient.FromSkyDome(Tk(weather.HorizonColor.Day),
            Tk(weather.SkyLowerColor.Day),
            Tk(weather.SkyUpperColor.Day),
            Tk(weather.FogFarColor.Day),
            fogMax,
            skyScale);
        // The ambient on an up-facing surface: the directional ambient's Z- colour (the light
        // travelling from the sky down).
        var ambient = weather.DirectionalAmbientLightingColors?.Day is {} dayAmbient
            ? Tk(dayAmbient.DirectionalZMinus)
            : clear.AmbientColor;
        scene.Environment = new SceneEnvironment(
            gradient.At(20f),
            Tk(weather.SkyUpperColor.Day),
            gradient,
            sun.Value.Azimuth,
            sun.Value.Elevation,
            Tk(weather.SunlightColor.Day),
            image?.Hdr?.SunlightScale ?? 1f,
            ambient,
            weather.FogDistanceDayFar > weather.FogDistanceDayNear
                ? new DistanceFog(Tk(weather.FogNearColor.Day),
                    Tk(weather.FogFarColor.Day),
                    weather.FogDistanceDayNear,
                    weather.FogDistanceDayFar,
                    weather.FogDistanceDayPower,
                    fogMax)
                : null,
            ImageSpaceOf(image));
        scene.EnvironmentText = $"weather {weather.EditorID} (day; {why}), image space {image?.EditorID ?? "none"}, " +
            $"sun at azimuth {sun.Value.Azimuth:0.#} elevation {sun.Value.Elevation:0.#}" +
            (climate is null ? " (no climate: the clear-day sun)" : $" ({climate.EditorID} at {GameHour:0}:00)");
    }

    /// <summary>A worldspace, or its parent when it takes the parent's data of a kind
    /// (<paramref name="flag"/>), followed up to four steps.</summary>
    private IWorldspaceGetter? DataSource(IWorldspaceGetter? worldspace, WorldspaceParent.Flag flag) {
        for (var i = 0; i < 4 && worldspace is not null; i++) {
            if (worldspace.Parent is {} parent
             && parent.Flags.HasFlag(flag)
             && !parent.Worldspace.IsNull
             && parent.Worldspace.TryResolve<IWorldspaceGetter>(linkCacheProvider.LinkCache) is {} parentWorld) {
                worldspace = parentWorld;
                continue;
            }
            return worldspace;
        }
        return worldspace;
    }

    private static ImageSpaceFinish? ImageSpaceOf(IImageSpaceGetter? imageSpace) {
        if (imageSpace is null) return null;

        var hdr = imageSpace.Hdr;
        var cinematic = imageSpace.Cinematic;
        var tint = imageSpace.Tint;
        return new ImageSpaceFinish(
            hdr?.White ?? 1f,
            cinematic?.Saturation ?? 1f,
            cinematic?.Brightness ?? 1f,
            cinematic?.Contrast ?? 1f,
            tint is null ? TK.One : Tk(tint.Color),
            tint?.Amount ?? 0f,
            AdaptedLuminance);
    }

    /// <summary>One XCLL or lighting template's values.</summary>
    private sealed record Lighting(
        TK Ambient,
        TK Directional,
        int RotXY,
        int RotZ,
        float Fade,
        TK FogNear,
        TK FogFar,
        float FogNearDistance,
        float FogFarDistance,
        float FogPower,
        float FogMax);

    private void InteriorLight(SceneData scene, ICellGetter cell, List<(RefCopy Ref, ILightGetter Light)> lights) {
        var template = cell.LightingTemplate.TryResolve(LinkCache);
        var t = template is null ? null : new Lighting(
            Tk(template.AmbientColor),
            Tk(template.DirectionalColor),
            template.DirectionalRotationXY,
            template.DirectionalRotationZ,
            template.DirectionalFade,
            Tk(template.FogNearColor),
            Tk(template.FogFarColor),
            template.FogNear,
            template.FogFar,
            template.FogPower,
            template.FogMax);
        Lighting? v = null;
        if (cell.Lighting is {} x) {
            v = new Lighting(
                Tk(x.AmbientColor),
                Tk(x.DirectionalColor),
                x.DirectionalRotationXY,
                x.DirectionalRotationZ,
                x.DirectionalFade,
                Tk(x.FogNearColor),
                Tk(x.FogFarColor),
                x.FogNear,
                x.FogFar,
                x.FogPower,
                x.FogMax);
            if (t is not null) {
                // Each value the cell marks as inherited comes from its lighting template.
                var inherits = x.Inherits;
                v = v with {
                    Ambient = inherits.HasFlag(CellLighting.Inherit.AmbientColor) ? t.Ambient : v.Ambient,
                    Directional = inherits.HasFlag(CellLighting.Inherit.DirectionalColor) ? t.Directional : v.Directional,
                    RotXY = inherits.HasFlag(CellLighting.Inherit.DirectionalRotation) ? t.RotXY : v.RotXY,
                    RotZ = inherits.HasFlag(CellLighting.Inherit.DirectionalRotation) ? t.RotZ : v.RotZ,
                    Fade = inherits.HasFlag(CellLighting.Inherit.DirectionalFade) ? t.Fade : v.Fade,
                    FogNear = inherits.HasFlag(CellLighting.Inherit.FogColor) ? t.FogNear : v.FogNear,
                    FogFar = inherits.HasFlag(CellLighting.Inherit.FogColor) ? t.FogFar : v.FogFar,
                    FogNearDistance = inherits.HasFlag(CellLighting.Inherit.FogNear) ? t.FogNearDistance : v.FogNearDistance,
                    FogFarDistance = inherits.HasFlag(CellLighting.Inherit.FogFar) ? t.FogFarDistance : v.FogFarDistance,
                    FogPower = inherits.HasFlag(CellLighting.Inherit.FogPower) ? t.FogPower : v.FogPower,
                    FogMax = inherits.HasFlag(CellLighting.Inherit.FogMax) ? t.FogMax : v.FogMax,
                };
            }
        }
        v ??= t;
        var image = cell.ImageSpace.TryResolve(LinkCache);
        if (v is null) {
            scene.Environment = new SceneEnvironment(new TK(0.05f),
                new TK(0.05f),
                null,
                135f,
                55f,
                new TK(0.5f),
                0.5f,
                new TK(0.35f),
                null,
                ImageSpaceOf(image));
            scene.EnvironmentText = "the cell has no lighting data: a neutral dim light";
        } else {
            scene.Environment = new SceneEnvironment(
                v.FogFar,
                v.FogFar,
                null,
                v.RotXY,
                v.RotZ,
                v.Directional,
                v.Fade,
                v.Ambient,
                v.FogFarDistance > v.FogNearDistance
                    ? new DistanceFog(v.FogNear,
                        v.FogFar,
                        v.FogNearDistance,
                        v.FogFarDistance,
                        v.FogPower > 0f ? v.FogPower : 1f,
                        v.FogMax > 0f ? v.FogMax : 1f)
                    : null,
                ImageSpaceOf(image));
            scene.EnvironmentText = $"cell lighting: ambient {v.Ambient * 255f:0}, directional {v.Directional * 255f:0} x {v.Fade:0.##}" +
                $"{(template is null ? "" : $", template {template.EditorID}")}; image space {image?.EditorID ?? "none"}";
        }

        AddPlacedLights(scene, lights);
    }

    /// <summary>Placed lights: the base's colour times its fade (plus the reference's fade offset),
    /// its radius plus the reference's radius offset; negative lights subtract.</summary>
    private static void AddPlacedLights(SceneData scene, List<(RefCopy Ref, ILightGetter Light)> lights) {
        foreach (var (r, l) in lights) {
            var fade = MathF.Max(l.FadeValue + r.FadeOffset, 0f);
            var radius = MathF.Max(l.Radius + r.RadiusOffset, 0f);
            if (radius <= 0f || fade <= 0f) continue;

            var color = Rgb(l.Color) * fade * (l.Flags.HasFlag(Light.Flag.Negative) ? -1f : 1f);
            var shadow = (l.Flags & (Light.Flag.ShadowSpotlight | Light.Flag.ShadowHemisphere | Light.Flag.ShadowOmnidirectional)) != 0;
            scene.Lights.Add(new PlacedLight(r.Position, color, radius, shadow, l.EditorID ?? l.FormKey.ToString()));
        }
    }

    // ---- camera ---------------------------------------------------------------------------------

    private static CameraStart ExteriorCamera(SceneData scene, P2Int grid) {
        float cx = (grid.X + 0.5f) * TerrainCell.CellSize, cy = (grid.Y + 0.5f) * TerrainCell.CellSize;
        var ground = new TerrainHeightField(scene.Terrain).HeightAt(cx, cy) ?? 0f;
        // A three-quarter view from the south-south-west, the whole ring in frame.
        return new CameraStart(new Vector3(cx, cy, ground), 20f, 40f, 11000f, GameFieldOfView);
    }

    private static CameraStart InteriorCamera(SceneData scene, (Vector3 Position, float Heading)? coc, (Vector3 Position, float Heading)? door) {
        // Where the player would stand: the coc marker, looking along its heading; else just inside
        // a load door, looking toward the middle of the room (a door's own heading depends on how
        // its model is authored, so it does not say which way the room is).
        if (coc is {} at) {
            return FirstPerson(at.Position + new Vector3(0f, 0f, 120f), new Vector3(MathF.Sin(at.Heading), MathF.Cos(at.Heading), 0f), 65f);
        }
        if (door is {} d && scene.Models.Count > 0) {
            var middle = Middle(scene);
            var toward = new Vector3(middle.X - d.Position.X, middle.Y - d.Position.Y, 0f);
            if (toward.LengthSquared() > 1f) {
                toward = Vector3.Normalize(toward);
                return FirstPerson(d.Position + new Vector3(0f, 0f, 120f) + toward * 120f, toward, 65f);
            }
        }
        if (scene.Models.Count == 0) return new CameraStart(Vector3.Zero, 0f, 10f, 300f, 65f);

        return new CameraStart(Middle(scene), 0f, 15f, 60f, 65f);
    }

    /// <summary>The middle of the placed objects (medians, which a stray far-off object does not
    /// drag), at least eye height above the lowest one.</summary>
    private static Vector3 Middle(SceneData scene) {
        static float Median(IEnumerable<float> values) {
            var sorted = values.OrderBy(x => x).ToArray();
            return sorted[sorted.Length / 2];
        }
        var positions = scene.Models.Select(m => m.Position).ToList();
        var z = positions.Min(q => q.Z);
        return new Vector3(Median(positions.Select(q => q.X)), Median(positions.Select(q => q.Y)), MathF.Max(Median(positions.Select(q => q.Z)), z + 120f));
    }

    /// <summary>An orbit that puts the eye at <paramref name="eye"/> looking along <paramref name="forward"/>
    /// (Z-up): the target a short way ahead, the orbit angles from the eye's offset.</summary>
    private static CameraStart FirstPerson(Vector3 eye, Vector3 forward, float fov) {
        const float d = 40f;
        var target = eye + Vector3.Normalize(forward) * d;
        var offset = ReferencePlacement.ToMeshSpace(eye) - ReferencePlacement.ToMeshSpace(target);
        var elevation = MathF.Asin(Math.Clamp(offset.Y / d, -1f, 1f)) * 180f / MathF.PI;
        var azimuth = MathF.Atan2(offset.X, offset.Z) * 180f / MathF.PI;
        return new CameraStart(target, azimuth, elevation, d, fov);
    }

    // ---- small helpers --------------------------------------------------------------------------

    private static Vector3 Rgb(Color color) => new(color.R / 255f, color.G / 255f, color.B / 255f);
    private static TK Tk(Color color) => new(color.R / 255f, color.G / 255f, color.B / 255f);
}
