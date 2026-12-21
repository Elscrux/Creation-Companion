using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Services.DataSource;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Skyrim.Assets;
using NifPlugin.Views;
using Noggog;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace NifPlugin.Services.Record.Actions;

public sealed partial class NifActionsProvider : IContextActionsProvider {
    private static readonly ContextActionParent NifParent = new("Nif", 9, FASymbol.Home);

    private readonly NifVMFactory _nifVMFactory;
    private readonly NifBatchService _nifBatchService;
    private readonly IMainWindowProvider _mainWindowProvider;
    private readonly ITaskDialogProvider _taskDialogProvider;
    private readonly IList<ContextAction> _actions;

    public NifActionsProvider(
        NifVMFactory nifVMFactory,
        NifBatchService nifBatchService,
        IMainWindowProvider mainWindowProvider,
        ITaskDialogProvider taskDialogProvider,
        IMenuItemProvider menuItemProvider) {
        _nifVMFactory = nifVMFactory;
        _nifBatchService = nifBatchService;
        _mainWindowProvider = mainWindowProvider;
        _taskDialogProvider = taskDialogProvider;

        _actions = [
            new ContextAction(context =>
                    context is { SelectedAssets: [{ ReferencedAsset.AssetLink.AssetTypeInstance: var assetType }] }
                 && assetType == SkyrimModelAssetType.Instance,
                10,
                ContextActionGroup.Modification,
                OpenEditMenuCommand,
                context => menuItemProvider.Edit(OpenEditMenuCommand, context, "Edit Nif")),
            new ContextAction(AllSelectedAssetsAreMeshes,
                49,
                ContextActionGroup.Modification,
                EditVertexColorsCommand,
                context => menuItemProvider.Custom(EditVertexColorsCommand, "Edit Vertex Color", context),
                Parent: NifParent),
            new ContextAction(AllSelectedAssetsAreMeshes,
                48,
                ContextActionGroup.Modification,
                SetCollisionRadiusCommand,
                context => menuItemProvider.Custom(SetCollisionRadiusCommand, "Set Collision Radius", context),
                Parent: NifParent),
        ];
    }

    [ReactiveCommand]
    private void OpenEditMenu(SelectedListContext context) {
        if (_mainWindowProvider.Current is not {} mainWindow) return;

        foreach (var asset in context.SelectedAssets) {
            var nifWindow = new NifWindow {
                DataContext = _nifVMFactory.Create(asset.DataSourceLink),
            };

            nifWindow.Show(mainWindow);
        }
    }

    [ReactiveCommand]
    private async Task EditVertexColors(SelectedListContext context) {
        var nifFiles = GetAllModels(context);
        if (nifFiles.Count == 0) return;

        var hueSlider = new Slider {
            Value = 0,
            Minimum = -360,
            Maximum = 360,
        };
        var saturationSlider = new Slider {
            Value = 0,
            Minimum = -255,
            Maximum = 255,
        };
        var lightnessSlider = new Slider {
            Value = 0,
            Minimum = -255,
            Maximum = 255,
        };

        var stackPanel = new StackPanel {
            Spacing = 4,
            Children = {
                new TextBlock {
                    [!TextBlock.TextProperty] = hueSlider
                        .GetObservable(RangeBase.ValueProperty)
                        .Select(value => $"Hue Shift ({value.Round()})")
                        .ToBinding(),
                },
                hueSlider,
                new TextBlock {
                    [!TextBlock.TextProperty] = saturationSlider
                        .GetObservable(RangeBase.ValueProperty)
                        .Select(value => $"Saturation Shift ({value.Round()})")
                        .ToBinding(),
                },
                saturationSlider,
                new TextBlock {
                    [!TextBlock.TextProperty] = lightnessSlider
                        .GetObservable(RangeBase.ValueProperty)
                        .Select(value => $"Lightness Shift ({value.Round()})")
                        .ToBinding(),
                },
                lightnessSlider,
            },
        };

        var taskDialog = _taskDialogProvider.CreateTaskDialog("Edit Vertex Color", stackPanel);
        if (await taskDialog.ShowAsync() is not FATaskDialogStandardResult.OK) return;

        await Task.Run(() => _nifBatchService.EditVertexColors(
            nifFiles,
            hueSlider.Value,
            saturationSlider.Value,
            lightnessSlider.Value));
    }

    private static List<DataSourceFileLink> GetAllModels(SelectedListContext context) {
        return context.SelectedAssets.SelectMany(x => x.DataSourceLink.EnumerateAllFileLinks())
            .Where(fileLink => SkyrimModelAssetType.Instance.FileExtensions.Contains(fileLink.Extension, StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    [ReactiveCommand]
    private async Task SetCollisionRadius(SelectedListContext context) {
        var nifFiles = GetAllModels(context);
        if (nifFiles.Count == 0) return;

        var numberBox = new FANumberBox {
            Value = 0,
            Minimum = 0,
            SmallChange = 0.0001,
            LargeChange = 0.001,
            Maximum = 1,
        };

        var stackPanel = new StackPanel {
            Spacing = 4,
            Children = {
                new TextBlock { Text = "Collision Radius" },
                numberBox,
            },
        };

        var taskDialog = _taskDialogProvider.CreateTaskDialog("Set Collision Radius", stackPanel);
        if (await taskDialog.ShowAsync() is not FATaskDialogStandardResult.OK) return;

        await Task.Run(() => _nifBatchService.SetCollisionRadius(nifFiles, (float) numberBox.Value));
    }

    private static bool AllSelectedAssetsAreMeshes(SelectedListContext context) {
        return context.SelectedAssets.Count > 0
         && context.SelectedAssets.All(asset => asset.DataSourceLink
                .EnumerateAllFileLinks()
                .Any(fileLink => SkyrimModelAssetType.Instance.FileExtensions.Contains(fileLink.Extension, StringComparer.OrdinalIgnoreCase)));
    }

    public IEnumerable<ContextAction> GetActions() => _actions;
}
