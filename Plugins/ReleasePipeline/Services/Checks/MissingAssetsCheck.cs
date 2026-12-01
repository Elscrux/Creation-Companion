using CreationEditor.Services.DataSource;
using CreationEditor.Services.Mutagen.References;
using Mutagen.Bethesda.Analyzers.SDK.Analyzers;
using Mutagen.Bethesda.Analyzers.SDK.Topics;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Skyrim.Assets;
using ReleasePipeline.Models;
using ReleasePipeline.Models.Check;
namespace ReleasePipeline.Services.Checks;

public sealed class MissingAssetsCheck(IDataSourceService dataSourceService, IReferenceService referenceService) : IReleaseCheck, IContextualAnalyzer {
    public string Name => "Missing Assets";
    public PipelineContext? Context { get; set; }

    public static readonly TopicDefinition<object, DataRelativePath> MissingAssets = CheckTopic.Custom("Missing Assets", Severity.Warning)
        .WithFormatting<object, DataRelativePath>("{0} is missing asset: {1}");

    public IEnumerable<TopicDefinition> Topics { get; } = [MissingAssets];

    public void Analyze(ContextualAnalyzerParams param) {
        if (Context is null) return;

        // Asset links in records
        foreach (var mod in param.LinkCache.PriorityOrder) {
            if (Context.Mod.ModKey != mod.ModKey) continue;

            foreach (var record in mod.EnumerateMajorRecords()) {
                foreach (var assetLink in record.EnumerateListedAssetLinks()) {
                    if (string.IsNullOrEmpty(assetLink.DataRelativePath.Path)) continue;
                    if (dataSourceService.FileExistsOrAlias(assetLink.DataRelativePath) is not {} pathOrAlias) continue;

                    // Skip body texture files references in race records, they also don't exist in vanilla
                    if (assetLink.Type == SkyrimBodyTextureAssetType.Instance) continue;

                    param.AddTopic(
                        mod.ModKey,
                        record,
                        MissingAssets.Format(record, pathOrAlias));
                }
            }
        }

        // Asset links in assets
        foreach (var dataSource in Context.AdditionalDataSources.Append(Context.DataSource)) {
            foreach (var fileLink in dataSource.EnumerateFiles(string.Empty)) {
                foreach (var assetLink in referenceService.GetAssetLinks(fileLink)) {
                    if (string.IsNullOrEmpty(assetLink.DataRelativePath.Path)) continue;
                    if (dataSourceService.FileExistsOrAlias(assetLink.DataRelativePath) is not {} pathOrAlias) continue;

                    param.AddTopic(
                        dataSource.Name,
                        null!,
                        MissingAssets.Format(assetLink.DataRelativePath, pathOrAlias));
                }
            }
        }
    }

    public IEnumerable<Func<ICellGetter, object?>> FieldsOfInterest() {
        yield break;
    }
}
