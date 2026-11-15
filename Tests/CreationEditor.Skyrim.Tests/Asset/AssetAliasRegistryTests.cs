using CreationEditor.Services.Asset;
using CreationEditor.Skyrim.Services.Asset;
using Mutagen.Bethesda.Assets;
namespace CreationEditor.Skyrim.Tests.Asset;

public sealed class AssetAliasRegistryTests {
    static AssetAliasRegistryTests() {
        AssetAliasRegistry.Configure(new SkyrimAssetTypeProvider());
    }

    [Fact]
    public void GetAliasPaths_Sound_WavAndXwmAreAliases() {
        var paths = AssetAliasRegistry.GetAliasPaths(new DataRelativePath("sound/fx/test.wav")).ToList();

        Assert.Equal(2, paths.Count);
        Assert.Equal(Path.Combine("sound", "fx", "test.wav"), paths[0].Path);
        Assert.Equal(Path.Combine("sound", "fx", "test.xwm"), paths[1].Path);

        var reverse = AssetAliasRegistry.GetAliasPaths(new DataRelativePath("sound/fx/test.xwm")).ToList();

        Assert.Equal(2, reverse.Count);
        Assert.Equal(Path.Combine("sound", "fx", "test.xwm"), reverse[0].Path);
        Assert.Equal(Path.Combine("sound", "fx", "test.wav"), reverse[1].Path);
    }

    [Fact]
    public void GetAliasPaths_MusicFolder_WavAndXwmAreAliases() {
        var paths = AssetAliasRegistry.GetAliasPaths(new DataRelativePath("music/test.wav")).ToList();

        Assert.Equal(2, paths.Count);
        Assert.Equal(Path.Combine("music", "test.xwm"), paths[1].Path);
    }

    [Fact]
    public void GetAliasPaths_NonAliasedExtension_ReturnsOnlyOriginal() {
        var paths = AssetAliasRegistry.GetAliasPaths(new DataRelativePath("meshes/test.nif")).ToList();

        Assert.Equal(1, paths.Count);
        Assert.Equal(Path.Combine("meshes", "test.nif"), paths[0].Path);
    }

    [Fact]
    public void GetAliasPaths_Fuz_IsNotAliased() {
        var paths = AssetAliasRegistry.GetAliasPaths(new DataRelativePath("sound/test.fuz")).ToList();

        Assert.Equal(1, paths.Count);
        Assert.Equal(Path.Combine("sound", "test.fuz"), paths[0].Path);
    }

    [Fact]
    public void TryGetCanonicalExtension_ResolvesGroupCanonical() {
        Assert.True(AssetAliasRegistry.TryGetCanonicalExtension(".xwm", out var canonical));
        Assert.Equal(".wav", canonical);

        Assert.True(AssetAliasRegistry.TryGetCanonicalExtension(".wav", out canonical));
        Assert.Equal(".wav", canonical);

        Assert.False(AssetAliasRegistry.TryGetCanonicalExtension(".nif", out canonical));
        Assert.Null(canonical);
    }
}
