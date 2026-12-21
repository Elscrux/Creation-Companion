using System.IO.Abstractions;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Skyrim.Tests.AutoData;
using Noggog.Testing.IO;
namespace CreationEditor.Skyrim.Tests.Asset;

public sealed class AssetTreeSourceTests {
    private static readonly string DataDirectory = Path.Combine(PathingUtil.DrivePrefix, "GameDirectory", "Data");
    private static readonly string ExtraSource = Path.Combine(Path.GetTempPath(), "TreeBuilderExtraSource");

    [Theory] [CreationEditorAutoData]
    public void GetRoots_CombinesSources_HigherPriorityWins(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(Path.Combine(DataDirectory, "meshes"));
        fileSystem.Directory.CreateDirectory(Path.Combine(ExtraSource, "meshes"));
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "meshes", "data.nif"), "data");
        fileSystem.File.WriteAllText(Path.Combine(ExtraSource, "meshes", "extra.nif"), "extra");
        fileSystem.File.WriteAllText(Path.Combine(ExtraSource, "meshes", "data.nif"), "extra duplicate");

        var extraSource = new FileSystemDataSource(fileSystem, ExtraSource);
        dataSourceService.UpdateDataSources(
            [dataSourceService.DataDirectoryDataSource, extraSource],
            dataSourceService.DataDirectoryDataSource);

        using var treeSource = new AssetTreeBuilder(dataSourceService).Build(new AssetTreeOptions());

        var roots = treeSource.GetRoots();

        var meshes = roots.OfType<DataSourceDirectoryLink>().Single(x => x.Name == "meshes");
        var children = treeSource.GetChildren(meshes).ToList();

        // The duplicate data.nif resolves to the higher priority extra source
        var dataFile = children.OfType<DataSourceFileLink>().Single(x => x.Name == "data.nif");
        Assert.Equal(ExtraSource, dataFile.DataSource.Path);
        Assert.Contains(children, x => x.Name == "extra.nif");
        Assert.Equal(2, children.Count);
    }

    [Theory] [CreationEditorAutoData]
    public void GetRoots_DataSourceFilter_ExcludesSource(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(DataDirectory);
        fileSystem.Directory.CreateDirectory(ExtraSource);
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "test.nif"), "data");
        fileSystem.File.WriteAllText(Path.Combine(ExtraSource, "other.nif"), "extra");

        var extraSource = new FileSystemDataSource(fileSystem, ExtraSource);
        dataSourceService.UpdateDataSources(
            [dataSourceService.DataDirectoryDataSource, extraSource],
            dataSourceService.DataDirectoryDataSource);

        var options = new AssetTreeOptions {
            DataSourceFilter = source => source.Path == DataDirectory,
        };
        using var treeSource = new AssetTreeBuilder(dataSourceService).Build(options);

        var roots = treeSource.GetRoots();

        Assert.Contains(roots, x => x.Name == "test.nif");
        Assert.DoesNotContain(roots, x => x.Name == "other.nif");
    }

    [Theory] [CreationEditorAutoData]
    public void GetRoots_SearchPattern_FiltersFiles(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(DataDirectory);
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "model.nif"), "nif");
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "texture.dds"), "dds");

        var options = new AssetTreeOptions {
            SearchPattern = "*.nif",
        };
        using var treeSource = new AssetTreeBuilder(dataSourceService).Build(options);

        var roots = treeSource.GetRoots();

        Assert.Contains(roots, x => x.Name == "model.nif");
        Assert.DoesNotContain(roots, x => x.Name == "texture.dds");
    }

    [Theory] [CreationEditorAutoData]
    public void DataSourcesChanged_RefreshesTree(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(DataDirectory);
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "test.nif"), "data");

        using var treeSource = new AssetTreeBuilder(dataSourceService).Build(new AssetTreeOptions());
        Assert.Contains(treeSource.GetRoots(), x => x.Name == "test.nif");

        fileSystem.Directory.CreateDirectory(ExtraSource);
        fileSystem.File.WriteAllText(Path.Combine(ExtraSource, "added.nif"), "extra");
        var extraSource = new FileSystemDataSource(fileSystem, ExtraSource);
        dataSourceService.UpdateDataSources(
            [dataSourceService.DataDirectoryDataSource, extraSource],
            dataSourceService.DataDirectoryDataSource);

        var roots = treeSource.GetRoots();

        Assert.Contains(roots, x => x.Name == "added.nif");
        Assert.Contains(roots, x => x.Name == "test.nif");
    }

    [Theory] [CreationEditorAutoData]
    public void GetChildren_SortsDirectoriesFirst_CaseInsensitive(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(DataDirectory);
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "zeta.nif"), "nif");
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "Alpha.nif"), "nif");
        fileSystem.Directory.CreateDirectory(Path.Combine(DataDirectory, "sub"));
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "sub", "inner.nif"), "nif");

        using var treeSource = new AssetTreeBuilder(dataSourceService).Build(new AssetTreeOptions());

        var roots = treeSource.GetRoots().ToList();

        // Directories come first, then files in case insensitive order
        // (the fake file system pre-contains Mod0-2.esp in the Data directory)
        Assert.Equal(
            ["sub", "Alpha.nif", "Mod0.esp", "Mod1.esp", "Mod2.esp", "zeta.nif"],
            roots.Select(x => x.Name).ToList());
    }

    [Theory] [CreationEditorAutoData]
    public void InvalidateChildren_RemovesCachedChildren(
        IDataSourceService dataSourceService,
        IFileSystem fileSystem) {
        fileSystem.Directory.CreateDirectory(Path.Combine(DataDirectory, "meshes"));
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "meshes", "old.nif"), "data");

        using var treeSource = new AssetTreeBuilder(dataSourceService).Build(new AssetTreeOptions());

        var root = treeSource.GetRoots().OfType<DataSourceDirectoryLink>().Single(x => x.Name == "meshes");
        Assert.Single(treeSource.GetChildren(root));

        // Write a new file and invalidate the cache so it is picked up
        fileSystem.File.WriteAllText(Path.Combine(DataDirectory, "meshes", "new.nif"), "data");
        treeSource.InvalidateChildren("meshes");

        Assert.Equal(2, treeSource.GetChildren(root).Count());
    }
}
