using CreationEditor.Services.Asset;
using Mutagen.Bethesda.Assets;
namespace CreationEditor.Services.DataSource;

public static class DataSourceServiceAliasExtensions {
    extension(IDataSourceService dataSourceService) {
        /// <summary>
        /// Checks if the given data relative path or any of its alias paths (see <see cref="IAssetTypeProvider.ExtensionAliasGroups"/>) exists in any data source.
        /// </summary>
        /// <param name="path">Data relative path to check</param>
        /// <returns>The data relative path that exists in a data source, or null if none of the alias paths exist in any data source.</returns>
        public DataRelativePath? FileExistsOrAlias(DataRelativePath path) {
            if (dataSourceService.FileExists(path)) return path;

            var existingFile = AssetAliasRegistry.GetAliasPaths(path).FirstOrDefault(dataSourceService.FileExists);
            if (existingFile.IsNull) return null;

            return existingFile;
        }
    }

    extension(IDataSource dataSource) {
        /// <summary>
        /// Checks if the given data relative path or any of its alias paths (see <see cref="IAssetTypeProvider.ExtensionAliasGroups"/>) exists in the data source.
        /// </summary>
        /// <param name="path">Data relative path to check</param>
        /// <returns>The data relative path that exists in the data source, or null if none of the alias paths exist in the data source.</returns>
        public DataRelativePath? FileExistsOrAlias(DataRelativePath path) {
            if (dataSource.FileExists(path)) return path;

            var existingFile = AssetAliasRegistry.GetAliasPaths(path).FirstOrDefault(dataSource.FileExists);
            if (existingFile.IsNull) return null;

            return existingFile;
        }
    }
}
