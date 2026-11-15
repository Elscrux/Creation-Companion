using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins.Assets;
namespace CreationEditor.Services.Asset;

public sealed class AssetLinkEqualityComparer : IEqualityComparer<IAssetLinkGetter> {
    public static readonly AssetLinkEqualityComparer Instance = new();

    public bool Equals(IAssetLinkGetter? x, IAssetLinkGetter? y) {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;

        return Normalize(x.DataRelativePath.Path).Equals(Normalize(y.DataRelativePath.Path), DataRelativePath.PathComparison);
    }

    public int GetHashCode(IAssetLinkGetter obj) {
        return Normalize(obj.DataRelativePath.Path).GetHashCode(DataRelativePath.PathComparison);
    }

    private static string Normalize(string path) {
        var extension = Path.GetExtension(path);
        if (extension.Length == 0) return path;
        if (!AssetAliasRegistry.TryGetCanonicalExtension(extension, out var canonical)) return path;
        if (canonical.Equals(extension, DataRelativePath.PathComparison)) return path;

        return path[..^extension.Length] + canonical;
    }
}
