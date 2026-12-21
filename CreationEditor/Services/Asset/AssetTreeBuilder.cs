using CreationEditor.Services.DataSource;
namespace CreationEditor.Services.Asset;

public sealed class AssetTreeBuilder(IDataSourceService dataSourceService) : IAssetTreeBuilder {
    public IAssetTreeSource Build(AssetTreeOptions options) => new AssetTreeSource(dataSourceService, options);
}
