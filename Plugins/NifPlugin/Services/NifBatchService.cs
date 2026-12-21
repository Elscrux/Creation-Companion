using CreationEditor;
using CreationEditor.Services.DataSource;
using NiflySharp;
using Serilog;
namespace NifPlugin.Services;

public sealed class NifBatchService(
    ILogger logger,
    NifEditVertexColorService nifEditVertexColorService,
    NifEditCollisionService nifEditCollisionService) {

    public void EditVertexColors(IReadOnlyList<DataSourceFileLink> nifFiles, double hueShift, double saturationShift, double lightnessShift) {
        ProcessNifs(nifFiles,
            nif => {
                foreach (var block in nif.Blocks) {
                    if (!nifEditVertexColorService.HasVertexColor(block)) continue;

                    nifEditVertexColorService.VertexColorHueShift(block, hueShift);
                    nifEditVertexColorService.VertexColorSaturationBoost(block, saturationShift);
                    nifEditVertexColorService.VertexColorLightness(block, lightnessShift);
                }
            });
    }

    public void SetCollisionRadius(IReadOnlyList<DataSourceFileLink> nifFiles, float radius) {
        ProcessNifs(nifFiles,
            nif => {
                foreach (var block in nif.Blocks) {
                    if (!nifEditCollisionService.HasCollisionBlock(block)) continue;

                    nifEditCollisionService.SetRadius(block, radius);
                }
            });
    }

    private void ProcessNifs(IReadOnlyList<DataSourceFileLink> nifFiles, Action<NifFile> process) {
        foreach (var nifFileLink in nifFiles) {
            try {
                using var readStream = nifFileLink.ReadFileStream();
                if (readStream is null) {
                    logger.Here().Warning("Could not read nif file {File}", nifFileLink.FullPath);
                    continue;
                }

                var nif = new NifFile(readStream);
                process(nif);
                nif.Save(nifFileLink.FullPath);
            } catch (Exception e) {
                logger.Here().Error(e, "Failed to batch process nif {File}: {Exception}", nifFileLink.FullPath, e);
            }
        }
    }
}
