using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Mutagen.References.Parser;
using CreationEditor.Skyrim.Services.Asset;
using Serilog.Core;
namespace CreationEditor.Skyrim.Tests.Asset;

public sealed class NifServiceTests {
    private static NifService CreateService() {
        // NIF files are read via the native nifly library, which bypasses System.IO.Abstractions,
        // so the service has to run against the real file system
        var fileSystem = new System.IO.Abstractions.FileSystem();
        var parser = new NifTextureParser(Logger.None, new AssetTypeService(Logger.None, fileSystem, new SkyrimAssetTypeProvider()));
        return new NifService(Logger.None, parser);
    }

    private static DataSourceFileLink CreateLink(string relativePath) {
        var dataSource = new FileSystemDataSource(new System.IO.Abstractions.FileSystem(), AppContext.BaseDirectory);
        return new DataSourceFileLink(dataSource, relativePath);
    }

    [Fact]
    public void GetBounds_ReturnsCubeBounds() {
        var service = CreateService();
        var link = CreateLink("TestAssets/testcube.nif");

        var bounds = service.GetBounds(link);

        Assert.NotNull(bounds);
        Assert.True(float.IsFinite(bounds.Value.Min.X) && float.IsFinite(bounds.Value.Max.X));
        Assert.True(float.IsFinite(bounds.Value.Min.Y) && float.IsFinite(bounds.Value.Max.Y));
        Assert.True(float.IsFinite(bounds.Value.Min.Z) && float.IsFinite(bounds.Value.Max.Z));

        // The bounding box must be ordered and non-degenerate on every axis
        Assert.True(bounds.Value.Min.X < bounds.Value.Max.X);
        Assert.True(bounds.Value.Min.Y < bounds.Value.Max.Y);
        Assert.True(bounds.Value.Min.Z < bounds.Value.Max.Z);
    }

    [Fact]
    public void GetBounds_MissingFile_ReturnsNull() {
        var service = CreateService();
        var link = CreateLink("TestAssets/missing.nif");

        Assert.Null(service.GetBounds(link));
    }

    [Fact]
    public void GetBounds_InvalidNif_ReturnsNull() {
        var fileSystem = new System.IO.Abstractions.FileSystem();
        var invalidPath = Path.Combine(AppContext.BaseDirectory, "TestAssets", "invalid_bounds.nif");
        fileSystem.File.WriteAllText(invalidPath, "this is not a nif file");

        try {
            var service = CreateService();
            var link = CreateLink("TestAssets/invalid_bounds.nif");

            Assert.Null(service.GetBounds(link));
        } finally {
            fileSystem.File.Delete(invalidPath);
        }
    }
}
