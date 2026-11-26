using Avalonia;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Plugins.Assets;
namespace CreationEditor.Avalonia.Attached.DragDrop;

public sealed record AssetDataSourceLink(IDataSourceLink DataSourceLink, IAssetLinkGetter AssetLink);

public sealed partial class AssetLinkDragDrop : AvaloniaObject, ICustomDragDropData<AssetDataSourceLink> {
    [GeneratedAttachedProperty] public static partial Func<object?, AssetDataSourceLink>? GetGetAssetLink(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial Action<AssetDataSourceLink>? GetSetAssetLink(AvaloniaObject element);
    [GeneratedAttachedProperty] public static partial Func<AssetDataSourceLink, bool>? GetCanSetAssetLink(AvaloniaObject element);

    public static string Data => "AssetLink";
    public static Func<object?, AssetDataSourceLink>? GetData(AvaloniaObject obj) => GetGetAssetLink(obj);
    public static Action<AssetDataSourceLink>? GetSetData(AvaloniaObject obj) => GetSetAssetLink(obj);
    public static Func<AssetDataSourceLink, bool>? GetCanSetData(AvaloniaObject obj) => GetCanSetAssetLink(obj);
}
