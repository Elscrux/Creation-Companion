using CreationEditor.Services.Asset;
using CreationEditor.Skyrim.Services.Asset;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Skyrim.Assets;
namespace CreationEditor.Skyrim.Tests.Asset;

public sealed class AssetLinkEqualityComparerTests {
    private static readonly AssetLinkEqualityComparer Comparer = AssetLinkEqualityComparer.Instance;

    static AssetLinkEqualityComparerTests() {
        AssetAliasRegistry.Configure(new SkyrimAssetTypeProvider());
    }

    [Fact]
    public void Equals_AliasedExtensions_AreEqual() {
        var wav = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/test.wav"));
        var xwm = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/test.xwm"));

        Assert.True(Comparer.Equals(wav, xwm));
        Assert.True(Comparer.Equals(xwm, wav));
        Assert.Equal(Comparer.GetHashCode(wav), Comparer.GetHashCode(xwm));
    }

    [Fact]
    public void Equals_DifferentExtensions_AreNotEqual() {
        var nif = new AssetLink<SkyrimModelAssetType>(new DataRelativePath("meshes/test.nif"));
        var dds = new AssetLink<SkyrimTextureAssetType>(new DataRelativePath("textures/test.dds"));

        Assert.False(Comparer.Equals(nif, dds));
    }

    [Fact]
    public void Equals_DifferentFileNames_AreNotEqual() {
        var a = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/test.wav"));
        var b = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/other.wav"));

        Assert.False(Comparer.Equals(a, b));
    }

    [Fact]
    public void Equals_CaseInsensitive() {
        var a = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/test.wav"));
        var b = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/TEST.XWM"));

        Assert.True(Comparer.Equals(a, b));
        Assert.Equal(Comparer.GetHashCode(a), Comparer.GetHashCode(b));
    }

    [Fact]
    public void Equals_NullHandling() {
        var link = new AssetLink<SkyrimSoundAssetType>(new DataRelativePath("sound/fx/test.wav"));

        Assert.False(Comparer.Equals(null, link));
        Assert.False(Comparer.Equals(link, null));
        Assert.True(Comparer.Equals(null, null));
    }
}
