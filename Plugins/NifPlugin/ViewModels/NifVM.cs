using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using CreationEditor;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.ViewModels;
using CreationEditor.Services.DataSource;
using DynamicData.Binding;
using FluentAvalonia.UI.Controls;
using NiflySharp;
using NifPlugin.Models;
using NifPlugin.Services;
using Noggog;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
using Serilog;
namespace NifPlugin.ViewModels;

public sealed partial class NifVM : ViewModel {
    private readonly ILogger _logger;
    private readonly NifEditVertexColorService _nifEditVertexColorService;
    private readonly NifEditCollisionService _nifEditCollisionService;
    public ITaskDialogProvider TaskDialogProvider { get; }
    public DataSourceFileLink NifFileLink { get; }
    public NifFile NifFile { get; }
    public IObservableCollection<NifBlock> Blocks { get; }
    public HierarchicalTreeDataGridSource<NifBlock> BlocksTreeSource { get; }

    public NifVM(
        ILogger logger,
        ITaskDialogProvider taskDialogProvider,
        NifEditVertexColorService nifEditVertexColorService,
        NifEditCollisionService nifEditCollisionService,
        DataSourceFileLink nifFileLink) {
        _logger = logger;
        _nifEditVertexColorService = nifEditVertexColorService;
        _nifEditCollisionService = nifEditCollisionService;
        TaskDialogProvider = taskDialogProvider;
        NifFileLink = nifFileLink;

        using var readFileStream = NifFileLink.ReadFileStream();
        if (readFileStream is null) {
            throw new FileNotFoundException($"Could not read nif file {nifFileLink.FullPath}");
        }

        var nif = new NifFile(readFileStream);
        NifFile = nif;

        Blocks = new ObservableCollectionExtended<NifBlock>(GetBlocks(nif));

        BlocksTreeSource = new HierarchicalTreeDataGridSource<NifBlock>(Blocks) {
            Columns = {
                new HierarchicalExpanderColumn<NifBlock>(
                    new TemplateColumn<NifBlock>(
                        "Id",
                        new FuncDataTemplate<NifBlock>((block, _) => {
                            if (block is null) return null;

                            return new TextBlock { Text = block.Id + ": " + block.NiObject.GetType().Name };
                        })),
                    b => b.Children
                ),
                new TemplateColumn<NifBlock>(
                    "Name",
                    new FuncDataTemplate<NifBlock>((block, _) => {
                        if (block is null) return null;

                        var stringRef = block.NiObject.StringRefs.FirstOrDefault();
                        if (stringRef is null) return null;

                        return new TextBlock { Text = stringRef.String };
                    })),
            },
        };
    }

    public static IReadOnlyList<NifBlock> GetBlocks(NifFile nif) {
        var blocks = new Dictionary<int, NifBlock>();

        foreach (var nifBlock in nif.Blocks) {
            if (!nif.GetBlockIndex(nifBlock, out var blockId)) continue;

            if (!blocks.TryGetValue(blockId, out var block)) {
                block = new NifBlock(blockId, nifBlock);
            }

            foreach (var reference in block.NiObject.References) {
                if (reference.Index == int.MinValue) continue;

                if (!blocks.TryGetValue(reference.Index, out var childBlock)) {
                    var niObject = nif.GetBlock(reference.Index);
                    if (niObject is null) continue;

                    childBlock = new NifBlock(reference.Index, niObject);
                }

                block.Children.Add(childBlock);
                blocks.TryAdd(reference.Index, childBlock);
            }

            blocks.TryAdd(blockId, block);
        }

        var blockList = new List<NifBlock>();
        var topLevelBlocks = blocks.Keys.ToList();
        foreach (var (_, block) in blocks) {
            foreach (var childBlock in block.Children) {
                topLevelBlocks.Remove(childBlock.Id);
            }
        }

        foreach (var topLevelBlock in topLevelBlocks) {
            if (blocks.TryGetValue(topLevelBlock, out var block)) {
                blockList.Add(block);
            }
        }

        return blockList;
    }

    public IEnumerable<MenuItem> GetMenuItems(NifBlock nifBlock, Control xamlRoot) {
        if (_nifEditVertexColorService.HasVertexColor(nifBlock.NiObject)) {
            yield return ShiftMenuItem("Edit Vertex Color", ShiftHue, ShiftSaturation, ShiftLightness);
        }

        if (_nifEditCollisionService.HasCollisionBlock(nifBlock.NiObject)) {
            yield return new MenuItem {
                Header = "Set Collision Radius",
                Command = ReactiveCommand.Create(async () => {
                    var numberBox = new FANumberBox {
                        Value = _nifEditCollisionService.GetRadius(nifBlock.NiObject),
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

                    var taskDialog = TaskDialogProvider.CreateTaskDialog("Set Collision Radius", stackPanel, xamlRoot: xamlRoot);
                    if (await taskDialog.ShowAsync() is FATaskDialogStandardResult.OK) {
                        SetCollisionRadius(nifBlock.NiObject, (float) numberBox.Value);
                    }
                }),
            };
        }

        MenuItem ShiftMenuItem(
            string header,
            Action<INiObject, double> shiftHueFunc,
            Action<INiObject, double> shiftSaturationFunc,
            Action<INiObject, double> shiftLightnessFunc) {
            return new MenuItem {
                Header = header,
                Command = ReactiveCommand.Create(async () => {
                    var hueSlider = new Slider {
                        Name = "HueSlider",
                        Value = 0,
                        Minimum = -360,
                        Maximum = 360,
                    };
                    var saturationSlider = new Slider {
                        Name = "SaturationSlider",
                        Value = 0,
                        Minimum = -255,
                        Maximum = 255,
                    };
                    var lightnessSlider = new Slider {
                        Name = "LightnessSlider",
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

                    var taskDialog = TaskDialogProvider.CreateTaskDialog(header, stackPanel, xamlRoot: xamlRoot);
                    if (await taskDialog.ShowAsync() is FATaskDialogStandardResult.OK) {
                        shiftHueFunc(nifBlock.NiObject, hueSlider.Value);
                        shiftSaturationFunc(nifBlock.NiObject, saturationSlider.Value);
                        shiftLightnessFunc(nifBlock.NiObject, lightnessSlider.Value);
                    }
                }),
            };
        }
    }

    [ReactiveCommand]
    public void SaveNif() {
        try {
            NifFile.Save(NifFileLink.FullPath);
        } catch (Exception e) {
            _logger.Here().Error(e, "Couldn't save modified nif {File}: {Exception}", NifFileLink.FullPath, e);
        }
    }

    public void ShiftHue(INiObject block, double hue) {
        _nifEditVertexColorService.VertexColorHueShift(block, hue);
    }

    public void ShiftSaturation(INiObject block, double saturation) {
        _nifEditVertexColorService.VertexColorSaturationBoost(block, saturation);
    }

    public void ShiftLightness(INiObject block, double lightness) {
        _nifEditVertexColorService.VertexColorLightness(block, lightness);
    }

    public void SetCollisionRadius(INiObject block, float radius) {
        _nifEditCollisionService.SetRadius(block, radius);
    }
}
