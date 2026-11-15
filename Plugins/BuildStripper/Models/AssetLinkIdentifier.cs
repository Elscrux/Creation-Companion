using CreationEditor.Services.Asset;
using Mutagen.Bethesda.Plugins.Assets;
namespace BuildStripper.Models;

public sealed record AssetLinkIdentifier(IAssetLinkGetter AssetLink) : ILinkIdentifier {
    public override string ToString() {
        return AssetLink.DataRelativePath.ToString();
    }

    public bool IsNull => AssetLink.IsNull;

    // Alias-aware equality: assets with interchangeable file extensions (e.g. .wav/.xwm) are the same vertex
    public bool Equals(AssetLinkIdentifier? other) {
        return other is not null && AssetLinkEqualityComparer.Instance.Equals(AssetLink, other.AssetLink);
    }

    public override int GetHashCode() {
        return AssetLinkEqualityComparer.Instance.GetHashCode(AssetLink);
    }
}
