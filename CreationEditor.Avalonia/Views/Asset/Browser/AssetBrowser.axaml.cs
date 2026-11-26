using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Constants;
using CreationEditor.Avalonia.ViewModels.Asset.Browser;
using CreationEditor.Services.DataSource;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Assets;
using ReactiveUI;
using ReactiveUI.Avalonia;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
namespace CreationEditor.Avalonia.Views.Asset.Browser;

public partial class AssetBrowser : ReactiveUserControl<IAssetBrowserVM> {
    public static readonly IReadOnlyList<TextureFormatFilter> TextureFormats = Enum.GetValues<TextureFormatFilter>();

    public AssetBrowser() {
        InitializeComponent();
    }

    public AssetBrowser(IAssetBrowserVM assetBrowserVM, IDataSourceLink? dataSourceLink = null) : this() {
        ViewModel = assetBrowserVM;
        this.WhenActivated(d => {
            AssetTree.ContextRequested += ContextRequestHandler;
            d.Add(new ActionDisposable(() => AssetTree.ContextRequested -= ContextRequestHandler));

            // Select the provided data source link if any
            if (dataSourceLink is not null && ViewModel is not null) {
                ViewModel.DataSourcePickerVM.SelectDataSource(dataSourceLink.DataSource);

                // Delay the execution to ensure the view updated to the data source before executing the command
                Task.Delay(TimeSpan.FromSeconds(1)).ContinueWith(_ => {
                    Dispatcher.Post(() => {
                        ViewModel.MoveToPathCommand.Execute(dataSourceLink.DataRelativePath).SubscribePrimitives();

                        // Reset the dataSourceLink to avoid re-selecting it on subsequent activations
                        dataSourceLink = null;
                    });
                });
            }
        });
    }

    protected override void OnLoaded(RoutedEventArgs e) {
        base.OnLoaded(e);

        if (ViewModel is null) return;

        var anyExtraSelected = ViewModel.WhenAnyValue(x => x.ShowBehaviors)
            .CombineLatest(
                ViewModel.WhenAnyValue(x => x.ShowBodyTextures),
                ViewModel.WhenAnyValue(x => x.ShowDeformedModels),
                ViewModel.WhenAnyValue(x => x.ShowInterfaces),
                ViewModel.WhenAnyValue(x => x.ShowSeq),
                ViewModel.WhenAnyValue(x => x.ShowTranslations),
                (x1, x2, x3, x4, x5, x6) => x1 || x2 || x3 || x4 || x5 || x6);

        ExtraModel[!BackgroundProperty] = anyExtraSelected
            .Select(anySelected => anySelected
                ? StandardBrushes.GetBrush("ToggleButtonBackgroundChecked")
                : StandardBrushes.GetBrush("ToggleButtonBackground"))
            .ToBinding();

        ExtraModel[!ForegroundProperty] = anyExtraSelected
            .Select(anySelected => anySelected
                ? Brushes.Black
                : Brushes.White)
            .ToBinding();

        TextureButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Texture, "Texture");
        ModelButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Model, "Model");
        ScriptSourcesButton.Content = GetControl(ViewModel.AssetTypeService.Provider.ScriptSource, "Script Source");
        ScriptsButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Script, "Script");
        SoundsButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Sound, "Sound");
        MusicButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Music, "Music");
        BehaviorButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Behavior, "Behavior");
        BodyTextureButton.Content = GetControl(ViewModel.AssetTypeService.Provider.BodyTexture, "Body Texture");
        DeformedModelButton.Content = GetControl(ViewModel.AssetTypeService.Provider.DeformedModel, "Deformed Model");
        SeqButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Seq, "Seq");
        InterfaceButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Interface, "Interface");
        TranslationButton.Content = GetControl(ViewModel.AssetTypeService.Provider.Translation, "Translation");

        Control GetControl(IAssetType assetType, string name) {
            var icon = ViewModel.AssetIconService.GetIcon(assetType);
            if (icon is FAFontIcon fontIcon) fontIcon.FontSize = 20;
            return new StackPanel {
                Height = 20,
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                Children = {
                    icon,
                    new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center },
                },
            };
        }
    }

    private void ContextRequestHandler(object? sender, ContextRequestedEventArgs e) {
        if (sender is not TreeDataGrid { RowSelection.SelectedItems: var selectedItems } || e.Source is not Control control) return;

        var contextFlyout = new MenuFlyout {
            ItemsSource = ViewModel?.GetContextMenuItems(selectedItems.OfType<IDataSourceLink>()),
        };

        contextFlyout.ShowAt(control, true);

        e.Handled = true;
    }

    private void AssetTree_OnRowDragStarted(object? sender, TreeDataGridRowDragStartedEventArgs e) {
        e.AllowedEffects = e.Models.ToArray().OfType<IDataSourceLink>().Any(x => x.DataSource.IsReadOnly)
            ? DragDropEffects.None
            : DragDropEffects.Move;
    }

    private void AssetTree_OnRowDragOver(object? sender, TreeDataGridRowDragEventArgs e) {
        e.Inner.DragEffects = CanDrop(e)
            ? DragDropEffects.Move
            : DragDropEffects.None;
    }

    private static bool CanDrop(TreeDataGridRowDragEventArgs e) {
        if (e.TargetRow?.Model is not DataSourceDirectoryLink directoryLink) return false;
        if (e.Position is TreeDataGridRowDropPosition.After or TreeDataGridRowDropPosition.Before) return false;

        if (!e.TryGetDragInfo(out var dragInfo)) return false;

        var dragLinks = dragInfo.Indexes
            .Select(indexPath => {
                var rowIndex = dragInfo.Source.Rows.ModelIndexToRowIndex(indexPath);
                var row = dragInfo.Source.Rows[rowIndex];
                return row.Model;
            })
            .OfType<IDataSourceLink>();

        if (!dragLinks.Any(dragLink => dragLink switch {
            DataSourceDirectoryLink dragDirectoryLink =>
                // Can't drop a directory into
                // Itself
                dragDirectoryLink.Equals(directoryLink)
                // Another directory it contains
             || dragDirectoryLink.Contains(directoryLink)
                // Its parent directory
             || directoryLink.Equals(dragDirectoryLink.ParentDirectory),
            DataSourceFileLink dragFileLink =>
                // Can't drop a file into the same directory it's already in
                directoryLink.Equals(dragFileLink.ParentDirectory),
            _ => false,
        })) {
            return true;
        }

        return false;
    }

    private void AssetTree_OnRowDrop(object? sender, TreeDataGridRowDragEventArgs e) {
        // Never update the tree manually, changes are handled by file system watchers
        e.Inner.DragEffects = DragDropEffects.None;

        if (!CanDrop(e)) return;

        if (e.TargetRow?.Model is not DataSourceDirectoryLink directoryLink) return;

        if (!e.TryGetDragInfo(out var dragInfo)) return;

        var draggedLinks = dragInfo.Indexes
            .Select(indexPath => {
                var rowIndex = dragInfo.Source.Rows.ModelIndexToRowIndex(indexPath);
                var row = dragInfo.Source.Rows[rowIndex];
                return row.Model;
            })
            .OfType<IDataSourceLink>()
            .ToArray();
        if (draggedLinks.Length == 0) return;

        ViewModel?.Drop(directoryLink, draggedLinks);
    }

    private async void AssetTree_OnKeyDown(object? sender, KeyEventArgs e) {
        if (AssetTree.RowSelection is null || ViewModel is null) return;
        if (e.Source is not Visual visual) return;

        var dataGridRow = visual.FindAncestorOfType<TreeDataGridRow>();
        if (dataGridRow is null) return;

        var selectedItems = AssetTree.RowSelection.SelectedItems.ToHashSet();
        if (!selectedItems.Contains(dataGridRow.Model)) {
            // We got an outdated selected items list - just use the current asset
            selectedItems = [dataGridRow.Model];
        }

        switch (e.Key) {
            // Focus search box
            case Key.F when (e.KeyModifiers & KeyModifiers.Control) != 0:
                SearchBox.Focus();
                break;
            // Open references
            case Key.R when (e.KeyModifiers & KeyModifiers.Control) != 0:
                if (dataGridRow.Model is DataSourceFileLink item) {
                    ViewModel.GenericContextActionsProvider.OpenReferences(item);
                }
                break;
            // Rename
            case Key.F2:
                if (dataGridRow.Model is IDataSourceLink dataSourceLink) {
                    await ViewModel.AssetContextActionsProvider.RenameAsset(dataSourceLink);
                }
                break;
            // Delete
            case Key.Delete:
                await ViewModel.AssetContextActionsProvider.DeleteAssets(selectedItems
                    .OfType<IDataSourceLink>()
                    .ToList());
                break;
        }
    }

    private async void AssetTree_OnDoubleTapped(object? sender, TappedEventArgs e) {
        if (AssetTree.RowSelection is null || ViewModel is null) return;
        if (e.Source is not Visual visual) return;

        // Ignore double taps on the expander chevron
        if (visual.GetVisualChildren().Any(x => x.Name == "ChevronPath")) return;

        var dataGridRow = visual.FindAncestorOfType<TreeDataGridRow>();
        if (dataGridRow is null) return;

        if (dataGridRow.Model is DataSourceFileLink fileLink) {
            // Open file
            ViewModel.AssetContextActionsProvider.OpenAssets(fileLink);
        } else {
            // Expand or collapse directory
            var expanderCell = visual.FindAncestorOfType<TreeDataGridExpanderCell>();
            if (expanderCell is not null) {
                expanderCell.IsExpanded = !expanderCell.IsExpanded;
            }
        }
    }
}
