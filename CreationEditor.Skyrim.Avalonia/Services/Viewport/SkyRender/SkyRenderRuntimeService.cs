using CreationEditor.Avalonia.Services.Viewport.SkyRender;
using CreationEditor.Services.Environment;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using ReactiveUI.Primitives.Signals;
using Serilog;
namespace CreationEditor.Skyrim.Avalonia.Services.Viewport.SkyRender;

/// <summary>
/// Loads cells into the SkyRender viewport: the selected cell is walked into a
/// <see cref="SceneData"/> on a worker thread and handed to the scene controller, which parses its
/// models and publishes it to the GL thread. Every load replaces the previous scene.
/// </summary>
public sealed class SkyRenderRuntimeService(
    ILogger logger,
    ILinkCacheProvider linkCacheProvider,
    SkyRenderSceneController sceneController) : IViewportRuntimeService {
    private readonly SkyRenderCellWalk _walk = new(linkCacheProvider, logger);

    private readonly Signal<IReadOnlyList<FormKey>> _selectedReferences = new();
    public IObservable<IReadOnlyList<FormKey>> SelectedReferences => _selectedReferences;

    public void LoadInteriorCell(ICellGetter cell) {
        Task.Run(() => {
            var scene = _walk.BuildInterior(cell);
            logger.Here().Debug("Loading interior cell {Title}: {Models} model(s), {Lights} light(s)",
                scene.Title,
                scene.Models.Count,
                scene.Lights.Count);
            sceneController.LoadScene(scene);
        }).FireAndForget(e => logger.Here().Error(e, "Loading interior cell failed"));
    }

    public void LoadExteriorCell(FormKey worldspaceFormKey, ICellGetter cell) {
        Task.Run(() => {
            var scene = _walk.BuildExterior(worldspaceFormKey, cell);
            logger.Here().Debug("Loading exterior cell {Title}: {Models} model(s), {Terrain} terrain cell(s), {Water} water surface(s)",
                scene.Title,
                scene.Models.Count,
                scene.Terrain.Count,
                scene.Water.Count);
            sceneController.LoadScene(scene);
        }).FireAndForget(e => logger.Here().Error(e, "Loading exterior cell failed"));
    }
}
