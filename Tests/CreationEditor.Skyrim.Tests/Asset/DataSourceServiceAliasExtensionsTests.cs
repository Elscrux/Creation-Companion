using System.IO.Abstractions;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Skyrim.Services.Asset;
using CreationEditor.Skyrim.Tests.AutoData;
using Mutagen.Bethesda.Assets;
using Noggog.Testing.IO;
namespace CreationEditor.Skyrim.Tests.Asset;

public sealed class DataSourceServiceAliasExtensionsTests {
    private static readonly string DataDirectory = Path.Combine(PathingUtil.DrivePrefix, "GameDirectory", "Data");

    static DataSourceServiceAliasExtensionsTests() {
        AssetAliasRegistry.Configure(new SkyrimAssetTypeProvider());
    }

    [Theory] [CreationEditorAutoData]
    public void FileExistsWithAliases_AliasFileExists_ReturnsTrue(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(Path.Combine(DataDirectory, "sound", "fx"));
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "sound", "fx", "test.wav"), "content");

        Assert.True(dataSourceService.FileExistsOrAlias(new DataRelativePath("sound/fx/test.wav")).HasValue);
        Assert.True(dataSourceService.FileExistsOrAlias(new DataRelativePath("sound/fx/test.xwm")).HasValue);
        Assert.False(dataSourceService.FileExistsOrAlias(new DataRelativePath("sound/fx/missing.xwm")).HasValue);
    }

    [Theory] [CreationEditorAutoData]
    public void FileExistsWithAliases_NoFileExists_ReturnsFalse(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(DataDirectory);

        Assert.False(dataSourceService.FileExistsOrAlias(new DataRelativePath("sound/test.xwm")).HasValue);
    }
}
