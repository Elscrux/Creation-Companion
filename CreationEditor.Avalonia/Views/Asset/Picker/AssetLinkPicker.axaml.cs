using Avalonia;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using CreationEditor.Avalonia.ViewModels.Asset.Picker;
using CreationEditor.Services.DataSource;
using Mutagen.Bethesda.Plugins.Assets;
namespace CreationEditor.Avalonia.Views.Asset.Picker;

public partial class AssetLinkPicker : ActivatableUserControl {
    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)] public partial IAssetLink? AssetLink { get; set; }
    [GeneratedStyledProperty] public partial AssetLinkPickerVM? PickerVM { get; set; }

    public AssetLinkPicker() {
        InitializeComponent();

        PickerButton.Flyout?.Opened += (_, _) => PickerVM?.Refresh();
    }

    private void AssetTree_OnDoubleTapped(object? sender, TappedEventArgs e) => PickSelected();

    private void AssetTree_OnKeyDown(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Enter) PickSelected();
    }

    private void ClearOnClick(object? sender, RoutedEventArgs e) => AssetLink = null;

    private void PickSelected() {
        if (PickerVM is null) return;

        var selected = AssetTree.RowSelection?.SelectedItem as IDataSourceLink;
        if (selected is not DataSourceFileLink fileLink) return;

        var assetLink = PickerVM.CreateAssetLink(fileLink);
        if (assetLink is null) return;

        AssetLink = assetLink;
        PickerButton.Flyout?.Hide();
    }
}
