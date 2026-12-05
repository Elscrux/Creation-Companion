using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Mutagen.Bethesda.Assets;
namespace CreationEditor.Services.Asset;

/// <summary>
/// Static registry of interchangeable file extension groups (see <see cref="IAssetTypeProvider.ExtensionAliasGroups"/>).
/// Configured once from the asset type provider, e.g. by <see cref="AssetTypeService"/>.
/// </summary>
public static class AssetAliasRegistry {
    private static readonly ConcurrentDictionary<string, IReadOnlyList<string>> AliasGroupsByExtension = new(DataRelativePath.PathComparer);
    private static readonly ConcurrentDictionary<string, IAssetType> AssetTypesByExtension = new(DataRelativePath.PathComparer);

    public static void Configure(IAssetTypeProvider provider) {
        foreach (var group in provider.ExtensionAliasGroups) {
            if (group.Count == 0) continue;

            foreach (var extension in group) {
                AliasGroupsByExtension[extension] = group;
            }
        }

        foreach (var assetType in provider.AllAssetTypes) {
            foreach (var extension in assetType.FileExtensions) {
                AssetTypesByExtension.TryAdd(extension, assetType);
            }
        }
    }

    /// <summary>
    /// Returns all alias paths for the given path, starting with the original path.
    /// Alias paths have the same file name but a different, interchangeable file extension.
    /// </summary>
    /// <param name="filePath">File path to get alias paths of</param>
    /// <returns>The original path followed by all valid alias paths</returns>
    public static IEnumerable<DataRelativePath> GetAliasPaths(DataRelativePath filePath) {
        yield return filePath;

        var extension = Path.GetExtension(filePath.Path);
        if (extension.Length == 0) yield break;
        if (!AliasGroupsByExtension.TryGetValue(extension, out var aliasGroup)) yield break;

        // Only treat as alias if both extensions resolve to the same asset type
        if (!AssetTypesByExtension.TryGetValue(extension, out var originalType)) yield break;

        foreach (var aliasExtension in aliasGroup) {
            if (aliasExtension.Equals(extension, DataRelativePath.PathComparison)) continue;
            if (!AssetTypesByExtension.TryGetValue(aliasExtension, out var aliasType) || aliasType != originalType) continue;

            yield return new DataRelativePath(filePath.Path[..^extension.Length] + aliasExtension);
        }
    }

    /// <summary>
    /// Gets the canonical extension of an alias group, which is the first extension of the group.
    /// </summary>
    /// <param name="extension">Extension to get the canonical extension of</param>
    /// <param name="canonicalExtension">Canonical extension of the alias group, if the extension is part of one</param>
    /// <returns>True if the extension is part of an alias group, false otherwise</returns>
    public static bool TryGetCanonicalExtension(string extension, [NotNullWhen(true)] out string? canonicalExtension) {
        canonicalExtension = null;
        if (!AliasGroupsByExtension.TryGetValue(extension, out var group)) return false;

        canonicalExtension = group[0];
        return true;
    }
}
