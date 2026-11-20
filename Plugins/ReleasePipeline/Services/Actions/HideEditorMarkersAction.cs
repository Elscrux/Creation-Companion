using CreationEditor;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using NiflySharp;
using NiflySharp.Blocks;
using ReleasePipeline.Models;
using ReleasePipeline.Models.Actions;
using Serilog;
namespace ReleasePipeline.Services.Actions;

public sealed class HideEditorMarkersConfig : IConfigDefinition {
    public static TextConfigOption MarkerNameOption { get; } = new(
        "Marker Name",
        "Block name that identifies editor marker blocks. All blocks with this name are set to hidden",
        "EditorMarker"
    );

    public IReadOnlyList<IConfigOption> Options { get; } = [
        MarkerNameOption,
    ];
}

/// <summary>
/// Pipeline action that hides editor marker blocks from all NIFs in the release folder.
/// Console builds cannot hide editor markers at runtime, so they have to be hidden in the meshes.
/// Should run after the NIFs have been copied into the release folder.
/// </summary>
public sealed class HideEditorMarkersAction(ILogger logger) : IPipelineAction {
    public Guid Id { get; } = new("7c1e2f4a-9b3d-4e68-a5c7-2d8f0b6e9a41");
    public string DisplayName => "Hide Editor Markers";
    public string Description =>
        "Hides editor marker blocks from all NIFs in the release folder. Required for console builds, which cannot hide editor markers at runtime.";
    public bool RequiresInPlaceModification => true;
    public IConfigDefinition ConfigDefinition { get; } = new HideEditorMarkersConfig();
    public ConfigValues ConfigValues { get; set; } = new();

    public Task<PipelineActionResult> Execute(PipelineContext context, CancellationToken token) {
        var markerNamePrefix = ConfigValues.Get(HideEditorMarkersConfig.MarkerNameOption);

        var modifiedFiles = 0;
        var hidMarkerBlocks = 0;
        var failedFiles = 0;

        var nifFiles = context.FileSystem.Directory.GetFiles(context.WorkingDirectory, "*.nif", SearchOption.AllDirectories);
        Parallel.ForEach(nifFiles,
            new ParallelOptions { CancellationToken = token },
            (file, state) => {
                if (state.ShouldExitCurrentIteration) return;

                var relativePath = context.FileSystem.Path.GetRelativePath(context.ReleaseFolder, file);

                try {
                    var nif = new NifFile();
                    if (nif.Load(file) != 0) {
                        logger.Here().Warning("Couldn't load nif {File}, skipping", file);
                        failedFiles++;
                        return;
                    }

                    var markerBlocks = nif.Blocks
                        .OfType<NiAVObject>()
                        .Where(block => block.Name?.String?.Equals(markerNamePrefix, StringComparison.OrdinalIgnoreCase) ?? false)
                        .ToList();

                    if (markerBlocks.Count == 0) return;

                    foreach (var markerBlock in markerBlocks) {
                        // Set the Hidden flag to true, so the marker is not rendered.
                        markerBlock.Flags_ui |= 1;

                        hidMarkerBlocks++;
                        logger.Here().Verbose("Set editor marker block {BlockName} from {File} to hidden", markerBlock.Name?.String, relativePath);
                    }

                    if (nif.Save(file) != 0) {
                        logger.Here().Error("Couldn't save modified nif {File}", relativePath);
                        failedFiles++;
                        return;
                    }

                    modifiedFiles++;
                } catch (Exception e) {
                    logger.Here().Error(e, "Error removing editor markers from nif {File}: {Exception}", relativePath, e.Message);
                    failedFiles++;
                }
            });

        var message = hidMarkerBlocks == 0
            ? $"No editor marker blocks found in {nifFiles.Length} NIFs."
            : $"Hid {hidMarkerBlocks} editor marker blocks from {modifiedFiles} of {nifFiles.Length} NIFs.";
        if (failedFiles > 0) {
            message += $" Failed to process {failedFiles} NIFs.";
            return Task.FromResult(PipelineActionResult.Fail(message));
        }

        return Task.FromResult(PipelineActionResult.Pass(message));
    }
}
