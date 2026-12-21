using System.Collections.Concurrent;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Environments.DI;
using Noggog;
using OpenTK.Mathematics;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Signals;
using Serilog;
using SkyRender;
using SkyRender.World;
namespace CreationEditor.Avalonia.Services.Viewport.SkyRender;

/// <summary>One model, parsed: its shapes as NifMeshBuilder built them and its root-node transform
/// (which a placed reference does not take; see ReferencePlacement).</summary>
public sealed record PreparedModel(List<NifMeshBuilder.BuiltMesh> Shapes, Matrix4? Root);

/// <summary>A cell selection read and parsed, ready for the GL thread.</summary>
public sealed class PreparedScene {
    public required SceneData Data { get; init; }
    public required int Generation { get; init; }
    public Dictionary<string, PreparedModel> Models { get; } = new(StringComparer.OrdinalIgnoreCase);
    public int MissingModels { get; set; }
}

/// <summary>
/// Owns the GL-free half of SkyRender: the asset resolver and cache shared by every load, and the
/// prepare pipeline that turns a <see cref="SceneData"/> into a <see cref="PreparedScene"/> on a
/// worker thread. A new load cancels the previous one. The viewport subscribes to
/// <see cref="SceneReady"/> and installs scenes on the GL thread.
/// </summary>
public sealed class SkyRenderSceneController : IDisposable {
    private readonly ILogger _logger;
    private readonly RenderLogGate _logGate = new();
    private readonly IRenderLogger _renderLogger;
    private readonly GameAssetResolver _resolver;
    private readonly AssetCache _assets;
    private readonly Signal<PreparedScene> _sceneReady = new();
    private readonly MultipleDisposable _disposables = new();

    private CancellationTokenSource? _prepareCancellation;
    private int _generation;

    public SkyRenderSceneController(
        ILogger logger,
        IDataDirectoryProvider dataDirectoryProvider,
        IDataSourceService dataSourceService) {
        _logger = logger;
        _renderLogger = new RenderLogger(logger);
        _resolver = new GameAssetResolver(
            new EditorDataFolderProvider(dataDirectoryProvider),
            new EditorBsaArchiveProvider(dataSourceService, logger, _disposables),
            _logGate,
            _renderLogger);
        _assets = new AssetCache(_resolver, _renderLogger, _logGate);
    }

    /// <summary>Emits a fully prepared scene whenever a cell load finished parsing (worker thread).</summary>
    public IObservable<PreparedScene> SceneReady => _sceneReady;

    public GameAssetResolver Resolver => _resolver;
    public AssetCache Assets => _assets;
    public IRenderLogger RenderLogger => _renderLogger;

    /// <summary>Prepares the scene on a worker thread: resolves and parses every distinct model,
    /// pre-resolves the textures the scene names. Cancels the previous load.</summary>
    public void LoadScene(SceneData data) {
        _prepareCancellation?.Cancel();
        var cts = new CancellationTokenSource();
        _prepareCancellation = cts;
        var generation = ++_generation;

        Task.Run(() => Prepare(data, generation, cts.Token), cts.Token)
            .FireAndForget(e => _logger.Here().Error(e, "Preparing scene {Title} failed", data.Title));
    }

    private void Prepare(SceneData data, int generation, CancellationToken ct) {
        var prepared = new PreparedScene { Data = data, Generation = generation };

        // Models: resolve (which extracts from an archive) one at a time, then parse in parallel.
        // NifMeshBuilder's parse is thread-safe and cached by AssetCache.
        var paths = data.Models.Select(m => m.ModelPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var resolved = new List<(string Path, string Disk)>();
        foreach (var path in paths) {
            ct.ThrowIfCancellationRequested();
            if (_assets.ResolveAssetPath(path) is {} disk) {
                resolved.Add((path, disk));
            } else {
                prepared.MissingModels++;
            }
        }

        var parsed = new ConcurrentDictionary<string, PreparedModel>(StringComparer.OrdinalIgnoreCase);
        Parallel.ForEach(resolved,
            new ParallelOptions {
                CancellationToken = ct,
                MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1),
            },
            item => {
                try {
                    var shapes = _assets.MeshBuilder.BuildFromFile(item.Disk, ct: ct);
                    parsed[item.Path] = new PreparedModel(shapes, ReferencePlacement.ReadRootTransform(item.Disk, _resolver));
                } catch (OperationCanceledException) {
                    throw;
                } catch (Exception ex) {
                    _renderLogger.LogError("Could not read " + item.Path, ex);
                }
            });
        ct.ThrowIfCancellationRequested();
        foreach (var (key, value) in parsed) {
            prepared.Models[key] = value;
        }

        // Textures: resolve (extract) every path the scene names, so the GL thread only uploads.
        HashSet<string> textures = [with(StringComparer.OrdinalIgnoreCase)];
        foreach (var model in prepared.Models.Values) {
            foreach (var shape in model.Shapes) {
                foreach (var texture in shape.TexturePaths.Values) {
                    if (!texture.IsNullOrWhiteSpace()) textures.Add(texture);
                }
                if (shape.EffectGreyscaleTexture is { Length: > 0 } greyscale) textures.Add(greyscale);
            }
        }
        foreach (var land in data.Terrain) {
            foreach (var quadrant in land.Quadrants) {
                if (quadrant?.Base is {} baseLayer) {
                    if (baseLayer.DiffusePath is {} baseDiffuse) textures.Add(baseDiffuse);
                    if (baseLayer.NormalPath is {} baseNormal) textures.Add(baseNormal);
                }
                foreach (var layer in quadrant?.Layers ?? []) {
                    if (layer.Texture.DiffusePath is {} layerDiffuse) textures.Add(layerDiffuse);
                    if (layer.Texture.NormalPath is {} layerNormal) textures.Add(layerNormal);
                }
            }
        }
        foreach (var water in data.Water) {
            if (water.Material.NoiseTexturePath is {} noise) textures.Add(noise);
        }
        foreach (var texture in textures) {
            ct.ThrowIfCancellationRequested();
            _assets.ResolveAssetPath(texture);
        }

        if (prepared.MissingModels > 0) {
            _renderLogger.LogMessage($"{data.Title}: {prepared.MissingModels} model(s) not found");
        }
        _sceneReady.OnNext(prepared);
    }

    public void Dispose() {
        _disposables.Dispose();
        _sceneReady.Dispose();
        _assets.Clear();
    }
}
