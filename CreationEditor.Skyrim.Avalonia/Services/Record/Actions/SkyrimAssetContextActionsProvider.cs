using System.Diagnostics;
using System.IO.Abstractions;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using CreationEditor.Avalonia.Constants;
using CreationEditor.Avalonia.Services;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Avalonia.Services.Docking;
using CreationEditor.Avalonia.Services.Record.Prefix;
using CreationEditor.Avalonia.ViewModels.Asset.Browser;
using CreationEditor.Avalonia.ViewModels.Reference;
using CreationEditor.Avalonia.Views.Basic;
using CreationEditor.Avalonia.Views.Reference;
using CreationEditor.Services.Asset;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Services.Mutagen.References;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
using Key = Avalonia.Input.Key;
namespace CreationEditor.Skyrim.Avalonia.Services.Record.Actions;

public partial class SkyrimAssetContextActionsProvider : IContextActionsProvider, IAssetContextActionsProvider {
    private static readonly ContextActionParent Copy = new("Copy", 10, FASymbol.Copy);

    private readonly Lazy<IContextMenuProvider> _contextMenuProviderFactory;
    private readonly IReferenceBrowserVMFactory _referenceBrowserVMFactory;
    private readonly IFileSystem _fileSystem;
    private readonly IMainWindowProvider _mainWindowProvider;
    private readonly IDockFactory _dockFactory;
    private readonly IDataSourceService _dataSourceService;
    private readonly IDockableDefinition? _assetBrowser;
    private readonly IModelModificationService _modelModificationService;
    private readonly ITaskDialogProvider _taskDialogProvider;
    private readonly IRecordPrefixService _recordPrefixService;
    private readonly IAssetTypeService _assetTypeService;
    private readonly IAssetController _assetController;
    private readonly IRecordController _recordController;
    private readonly IReferenceService _referenceService;
    private readonly IList<ContextAction> _actions;

    public SkyrimAssetContextActionsProvider(
        Lazy<IContextMenuProvider> contextMenuProviderFactory,
        IReferenceBrowserVMFactory referenceBrowserVMFactory,
        IFileSystem fileSystem,
        IMainWindowProvider mainWindowProvider,
        IDockableRegistry dockableRegistry,
        IDockFactory dockFactory,
        IDataSourceService dataSourceService,
        IModelModificationService modelModificationService,
        ITaskDialogProvider taskDialogProvider,
        IRecordPrefixService recordPrefixService,
        IAssetTypeService assetTypeService,
        IAssetController assetController,
        IRecordController recordController,
        IReferenceService referenceService,
        IMenuItemProvider menuItemProvider) {
        _contextMenuProviderFactory = contextMenuProviderFactory;
        _referenceBrowserVMFactory = referenceBrowserVMFactory;
        _fileSystem = fileSystem;
        _mainWindowProvider = mainWindowProvider;
        _dockFactory = dockFactory;
        _dataSourceService = dataSourceService;
        _assetBrowser = dockableRegistry.GetByType(DockableTypes.AssetBrowser);
        _modelModificationService = modelModificationService;
        _taskDialogProvider = taskDialogProvider;
        _recordPrefixService = recordPrefixService;
        _assetTypeService = assetTypeService;
        _assetController = assetController;
        _recordController = recordController;
        _referenceService = referenceService;

        _actions = [
            new ContextAction(
                context => context is
                        { SelectedRecords: [{ ReferencedRecord.Record: IModeledGetter { Model.File.DataRelativePath: var rawFilePath } }], SelectedAssets.Count: 0 }
                 && !rawFilePath.Path.IsNullOrWhiteSpace(),
                50,
                ContextActionGroup.Linking,
                GoToAssetCommand,
                context => {
                    var dataRelativePath = (context.SelectedRecords[0].ReferencedRecord.Record as IModeledGetter)!.Model!.File.DataRelativePath;

                    return menuItemProvider.Custom(
                        GoToAssetCommand,
                        $"Go to {_fileSystem.Path.GetFileName(dataRelativePath.Path)}",
                        context,
                        FASymbol.Go);
                }
            ),
            new ContextAction(
                context => context.SelectedAssets.Count > 0 && context.SelectedAssets.Any(x => x.DataSourceLink.Exists()),
                50,
                ContextActionGroup.Viewing,
                OpenAssetsCommand,
                context => menuItemProvider.File(OpenAssetsCommand, context)),
            new ContextAction(
                context => context.SelectedAssets is [{ DataSourceLink: DataSourceFileLink { ParentDirectory: {} parentDir } }] && parentDir.Exists(),
                40,
                ContextActionGroup.Viewing,
                OpenInFileExplorerCommand,
                context => menuItemProvider.OpenFolder(OpenInFileExplorerCommand, context, "Open in File Explorer")),
            new ContextAction(
                context => context.SelectedAssets is [{ DataSourceLink: var asset }] && asset.Exists(),
                60,
                ContextActionGroup.Modification,
                RenameAssetCommand,
                context => menuItemProvider.Rename(RenameAssetCommand, context)),
            new ContextAction(
                context => context.SelectedAssets.Count > 0,
                59,
                ContextActionGroup.Modification,
                DeleteAssetsCommand,
                context => menuItemProvider.Delete(DeleteAssetsCommand, context)),
            new ContextAction(
                context => context is { SelectedAssets: [{ DataSourceLink: DataSourceDirectoryLink }], SelectedRecords.Count: 0 },
                50,
                ContextActionGroup.Modification,
                AddFolderCommand,
                context => menuItemProvider.Custom(
                    AddFolderCommand,
                    "Add Folder",
                    context,
                    FASymbol.NewFolder,
                    new KeyGesture(Key.N, KeyModifiers.Control | KeyModifiers.Shift))),
            new ContextAction(
                context => context.HasAnyAssetOfType(_assetTypeService.Provider.Model),
                10,
                ContextActionGroup.Modification,
                RemapTexturesCommand,
                context => menuItemProvider.Custom(RemapTexturesCommand, "Remap Textures", context, FASymbol.Rename)),
            new ContextAction(
                context => context is { SelectedAssets.Count: > 0, SelectedRecords.Count: 0 },
                50,
                ContextActionGroup.Copy,
                CopyAssetPathCommand,
                context => menuItemProvider.Copy(
                    CopyAssetPathCommand,
                    context,
                    "Copy Path",
                    false)),
            new ContextAction(
                context => context is { SelectedAssets.Count: > 0, SelectedRecords.Count: 0 },
                40,
                ContextActionGroup.Copy,
                CopyMissingLinksCommand,
                context => menuItemProvider.Custom(
                    CopyMissingLinksCommand,
                    "Missing Links",
                    context,
                    FASymbol.ImportantFilled),
                Parent: Copy),
            new ContextAction(
                context => context.HasAnyAssetOfType(_assetTypeService.Provider.Model),
                10,
                ContextActionGroup.Misc,
                CreateStaticRecordCommand,
                context => menuItemProvider.Custom(CreateStaticRecordCommand, "Create Static Record for Mesh", context, FASymbol.Home)),
        ];
    }

    [ReactiveCommand]
    private async Task GoToAsset(SelectedListContext context) {
        if (context.SelectedRecords[0].ReferencedRecord.Record is not IModeledGetter { Model.File.DataRelativePath: var dataRelativePath }) return;

        if (_assetBrowser is null) return;

        var assetBrowser = await _dockFactory.GetOrOpenDock(_assetBrowser);
        if (assetBrowser.DataContext is not IAssetBrowserVM assetBrowserVM) return;

        await assetBrowserVM.MoveToPathCommand.Execute(dataRelativePath);
    }

    [ReactiveCommand]
    private async Task OpenInFileExplorer(SelectedListContext context) {
        if (context.SelectedAssets is not [{ DataSourceLink: var asset }]) return;

        Process.Start(new ProcessStartInfo {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{asset.FullPath}\"",
            UseShellExecute = true,
        });
    }

    [ReactiveCommand]
    public void OpenAssets(SelectedListContext context) {
        OpenAssets(context.SelectedAssets.Select(x => x.DataSourceLink));
    }

    public void OpenAssets(IEnumerable<IDataSourceLink> dataSourceLinks) {
        foreach (var link in dataSourceLinks) {
            _assetController.Open(link);
        }
    }

    [ReactiveCommand]
    public async Task RenameAsset(SelectedListContext context) {
        if (context is not { SelectedAssets: [{ DataSourceLink: var asset }] }) return;

        await RenameAsset(asset);
    }

    public async Task RenameAsset(IDataSourceLink asset) {
        var extension = asset.Name[asset.NameWithoutExtension.Length..];
        var nameWithoutExtension = asset.NameWithoutExtension;
        var textBox = new TextBox { Text = nameWithoutExtension };
        var content = new StackPanel { Children = { textBox } };

        var referenceBrowserVM = _referenceBrowserVMFactory.GetReferenceBrowserVM(asset);
        if (referenceBrowserVM is not null) {
            var referenceBrowser = new ReferenceBrowser(referenceBrowserVM);
            content.Children.Add(new TextBlock {
                Text = "Do you really want to proceed? These references will be modified to point to the new path.",
            });
            content.Children.Add(referenceBrowser);
        }

        var overwriteCheckBox = new CheckBox {
            [!ContentControl.ContentProperty] = LinqExtensions.Select(textBox.GetObservable(TextBox.TextProperty),
                    newName => $"⚠️ '{newName}{extension}' already exists - Do you really want to overwrite it?")
                .ToBinding(),
            IsChecked = false,
            [!Visual.IsVisibleProperty] = LinqExtensions.Select(textBox.GetObservable(TextBox.TextProperty),
                    newName => {
                        newName = newName?.Trim();

                        // If the name doesn't change we don't care
                        if (newName == asset.NameWithoutExtension) return false;

                        var linkWithNewName = asset.DataSource.FileSystem.Path.Combine(asset.ParentDirectory?.FullPath ?? string.Empty, newName + extension);
                        return asset.DataSource.FileExists(linkWithNewName) || asset.DataSource.DirectoryExists(linkWithNewName);
                    })
                .ToBinding(),
        };
        content.Children.Add(overwriteCheckBox);

        var renameDialog = CreateAssetDialog($"Rename {asset.Name}", content);
        if (await renameDialog.ShowAsync(true) is FATaskDialogStandardResult.OK) {
            if (string.Equals(nameWithoutExtension, textBox.Text, DataRelativePath.PathComparison)) return;

            switch (asset) {
                case DataSourceDirectoryLink directoryLink:
                    _assetController.Rename(directoryLink, textBox.Text, overwriteCheckBox.IsChecked is true);
                    break;
                case DataSourceFileLink fileLink:
                    _assetController.Rename(fileLink, textBox.Text + fileLink.Extension, overwriteCheckBox.IsChecked is true);
                    break;
            }
        }
    }

    public async Task MoveAssets(DataSourceDirectoryLink dstDirectory, params IReadOnlyList<IDataSourceLink> movingAssets) {
        var firstDraggedAsset = movingAssets.FirstOrDefault();
        if (firstDraggedAsset is null) return;

        var srcDirectory = firstDraggedAsset.ParentDirectory;
        if (srcDirectory is null) return;

        var relativeSrcDirectory = srcDirectory.DataRelativePath.Path;
        var relativeDstDirectory = dstDirectory.DataRelativePath.Path;

        // No need to move if the source and destination are the same
        if (string.Equals(relativeSrcDirectory, relativeDstDirectory, DataRelativePath.PathComparison)) return;

        var content = new StackPanel {
            Children = {
                movingAssets.Count > 1
                    ? new TextBlock {
                        Inlines = [
                            new Run("Move "),
                            new Run(movingAssets.Count.ToString()) {
                                Foreground = StandardBrushes.HighlightBrush,
                            },
                            new Run(" Items from "),
                            new Run(relativeSrcDirectory) {
                                Foreground = StandardBrushes.HighlightBrush,
                            },
                            new Run(" to "),
                            new Run(relativeDstDirectory) {
                                Foreground = StandardBrushes.HighlightBrush,
                            },
                        ],
                        FontSize = 14,
                        TextWrapping = TextWrapping.Wrap,
                    }
                    : new TextBlock {
                        Inlines = [
                            new Run("Move "),
                            new Run(firstDraggedAsset.Name) {
                                Foreground = StandardBrushes.HighlightBrush,
                            },
                            new Run(" to "),
                            new Run(relativeDstDirectory) {
                                Foreground = StandardBrushes.HighlightBrush,
                            },
                        ],
                        FontSize = 14,
                        TextWrapping = TextWrapping.Wrap,
                    },
            },
        };

        var referenceBrowserVM = _referenceBrowserVMFactory.GetReferenceBrowserVM(movingAssets);
        if (referenceBrowserVM is not null) {
            var referenceBrowser = new ReferenceBrowser(referenceBrowserVM);
            content.Children.Add(new Separator());
            content.Children.Add(new TextBlock {
                Text = "Do you really want to proceed? These references will be modified to point to the new path.",
                FontWeight = FontWeight.Bold,
            });
            content.Children.Add(referenceBrowser);
        }

        var overwriteCheckBox = CreateOverwriteCheckBox(dstDirectory, movingAssets, relativeDstDirectory, relativeSrcDirectory, content);

        // Show a confirmation dialog
        var moveDialog = CreateAssetDialog(movingAssets, "Confirm", content);
        if (await moveDialog.ShowAsync(true) is FATaskDialogStandardResult.OK) {
            // Move all assets and remap their references
            foreach (var asset in movingAssets) {
                _assetController.Move(asset, dstDirectory, overwriteCheckBox.IsChecked is true);
            }
        }
    }

    private static CheckBox CreateOverwriteCheckBox(
        DataSourceDirectoryLink dstDirectory,
        IReadOnlyList<IDataSourceLink> movingAssets,
        string relativeDstDirectory,
        string relativeSrcDirectory,
        StackPanel content) {
        var assetsThatWillBeReplaced = movingAssets
            .Select(asset => {
                var newPath = dstDirectory.FileSystem.Path.Combine(relativeDstDirectory,
                    dstDirectory.FileSystem.Path.GetRelativePath(relativeSrcDirectory, asset.DataRelativePath.Path));
                return new DataSourceFileLink(dstDirectory.DataSource, newPath);
            })
            .Where(newAsset => newAsset.Exists())
            .ToArray();

        var replace = new CheckBox {
            Content = "⚠️ Do you really want to replace these assets?",
            IsChecked = false,
        };

        if (assetsThatWillBeReplaced.Length > 0) {
            content.Children.Add(new Separator());
            content.Children.Add(replace);
            content.Children.Add(new FAItemsRepeater {
                Layout = new FAStackLayout(),
                ItemsSource = assetsThatWillBeReplaced,
                ItemTemplate = new FuncDataTemplate<IDataSourceLink>((asset, _) => new TextBlock { Text = asset.DataRelativePath.Path }),
            });
        }

        return replace;
    }

    [ReactiveCommand]
    public async Task DeleteAssets(SelectedListContext context) {
        var deleteAssets = context.SelectedAssets.Select(x => x.DataSourceLink).ToArray();
        await DeleteAssets(deleteAssets);
    }

    public async Task DeleteAssets(IReadOnlyList<IDataSourceLink> deleteAssets) {
        Control? content = null;

        var referenceBrowserVM = _referenceBrowserVMFactory.GetReferenceBrowserVM(deleteAssets);
        if (referenceBrowserVM is not null) {
            var referenceBrowser = new ReferenceBrowser(referenceBrowserVM);
            content = new StackPanel {
                Children = {
                    new TextBlock {
                        Text = "Do you really want to proceed? There are still references to these assets.",
                    },
                    referenceBrowser,
                },
            };
        }

        var deleteDialog = deleteAssets.Count == 1
            ? CreateAssetDialog(deleteAssets, $"Delete {deleteAssets[0].Name}", content)
            : CreateAssetDialog(deleteAssets, $"Delete {deleteAssets.Count}", content);

        if (await deleteDialog.ShowAsync(true) is FATaskDialogStandardResult.OK) {
            foreach (var asset in deleteAssets) {
                _assetController.Delete(asset);
            }
        }
    }

    [ReactiveCommand]
    private async Task RemapTextures(SelectedListContext context) {
        var assets = context.SelectedAssets
            .Where(assetContext => assetContext.DataSourceLink is DataSourceDirectoryLink
             || assetContext.ReferencedAsset?.AssetLink.AssetTypeInstance == _assetTypeService.Provider.Model)
            .SelectMany(assetContext => assetContext.DataSourceLink.EnumerateAllFileLinks())
            .ToArray();

        if (assets.Length == 0) return;

        var textures = assets.SelectMany(a => _referenceService.GetAssetLinks(a))
            .Where(x => x.AssetTypeInstance == _assetTypeService.Provider.Texture)
            .Select(x => x.DataRelativePath.Path)
            .Distinct()
            .Order()
            .ToArray();

        var firstTexture = _fileSystem.Path.GetFileName(textures.FirstOrDefault());
        var enableRegex = new CheckBox {
            Content = "Enable Regex",
            [ToolTip.TipProperty] =
                "Enable regular expressions for more complex replacements. Search for a regex pattern like 'tree(\\d+)' to match tree1, tree2, etc. and replace it with the pattern 'rock$1' to rock1, rock2, etc.",
            IsChecked = false,
        };
        var onlyShowChanges = new CheckBox { Content = "Only Show Changes", IsChecked = true };
        var fromTextBox = new TextBox { Text = firstTexture, PlaceholderText = "Enter (part of) a texture file path to replace" };
        var toTextBox = new TextBox { Text = "replacement.dds", PlaceholderText = "Enter a replacement path for what you want to replace" };

        var previewObservable = fromTextBox.GetObservable(TextBox.TextProperty).Select(x => x ?? string.Empty)
            .CombineLatest(
                toTextBox.GetObservable(TextBox.TextProperty).Select(x => x ?? string.Empty),
                enableRegex.GetObservable(ToggleButton.IsCheckedProperty).Select(x => x is true),
                (fromValue, toValue, isRegex) => new { FromValue = fromValue, ToValue = toValue, IsRegex = isRegex })
            .ThrottleMedium()
            .Replay(1)
            .RefCount();

        var replacementCount = new TextBlock { Foreground = StandardBrushes.HighlightBrush };
        var replacement = new Card {
            Header = "Replace Textures",
            Description = "Replace parts of the texture paths. You can use regular expressions for more complex replacements.",
            Icon = FASymbol.Rename,
            Content = new StackPanel {
                Spacing = 5,
                Children = {
                    new StackPanel {
                        Orientation = Orientation.Horizontal,
                        Children = {
                            enableRegex,
                            onlyShowChanges,
                        },
                    },
                    fromTextBox,
                    toTextBox,
                },
            },
        };
        var regexErrorText = new TextBlock {
            Foreground = Brushes.IndianRed,
            IsVisible = false,
            TextWrapping = TextWrapping.Wrap,
        };
        var texturesListBox = new FAItemsRepeater {
            Layout = new FAStackLayout(),
            [!FAItemsRepeater.ItemsSourceProperty] = onlyShowChanges.GetObservable(ToggleButton.IsCheckedProperty)
                .Select(onlyChanges => {
                    return onlyChanges is true
                        ? previewObservable
                            .ObserveOnTaskpool()
                            .Select(values => textures
                                .Where(path => IsMatch(path, values.IsRegex, values.FromValue, values.ToValue))
                                .ToArray())
                        : Signal.Return(textures);
                })
                .SwitchTo()
                .ToBinding(),
            ItemTemplate = new FuncDataTemplate<string>((path, _) => {
                var grid = new Grid {
                    ColumnDefinitions = new ColumnDefinitions("*,*"),
                    DataContext = path, // Set the DataContext to the path itself
                    ContextFlyout = new MenuFlyout(),
                };

                var currentPathObservable = grid.GetObservable(StyledElement.DataContextProperty)
                    .WhereNotNull()
                    .OfType<string>();

                grid.ContextFlyout[!MenuFlyout.ItemsSourceProperty] = currentPathObservable
                    .Select(p => {
                        var dataSourceFileLink = new DataSourceFileLink(assets[0].DataSource, p);
                        var assetLink = _assetTypeService.GetAssetLink(dataSourceFileLink.DataRelativePath);
                        IReferencedAsset? referencedAsset;
                        if (assetLink is not null) {
                            using var _ = _referenceService.GetReferencedAsset(assetLink, out referencedAsset);
                        } else {
                            referencedAsset = null;
                        }

                        var selectedListContext = new SelectedListContext([],
                            [new AssetContext(dataSourceFileLink, referencedAsset)]);

                        return _contextMenuProviderFactory.Value.GetMenuItems(selectedListContext);
                    })
                    .ToBinding();

                var brushBinding = currentPathObservable.CombineLatest(previewObservable,
                        (currentPath, values) => IsMatch(currentPath, values.IsRegex, values.FromValue, values.ToValue)
                            ? StandardBrushes.HighlightBrush
                            : StandardBrushes.TextBrush)
                    .ToBinding();

                var replaceBinding = currentPathObservable.CombineLatest(previewObservable,
                        (currentPath, values) => {
                            try {
                                return values.IsRegex
                                    ? Regex.Replace(currentPath, values.FromValue, values.ToValue)
                                    : values.FromValue.IsNullOrEmpty()
                                        ? currentPath
                                        : currentPath.Replace(values.FromValue, values.ToValue, DataRelativePath.PathComparison);
                            } catch (Exception e) {
                                return e.Message;
                            }
                        })
                    .ToBinding();

                grid.Children.Add(new TextBlock {
                    [!TextBlock.TextProperty] = new Binding(),
                    [!TextBlock.ForegroundProperty] = brushBinding,
                    [Grid.ColumnProperty] = 0,
                });

                grid.Children.Add(new TextBlock {
                    [!TextBlock.TextProperty] = replaceBinding,
                    [!TextBlock.ForegroundProperty] = brushBinding,
                    [Grid.ColumnProperty] = 1,
                });

                return grid;
            }),
        };

        using var previewSubscription = previewObservable
            .ObserveOnTaskpool()
            .Select(values => {
                string[] replacements;
                string? regexError = null;
                if (values.IsRegex) {
                    try {
                        replacements = textures.Select(path => Regex.Replace(path, values.FromValue, values.ToValue)).ToArray();
                    } catch (ArgumentException ex) {
                        replacements = textures;
                        regexError = ex.Message;
                    }
                } else {
                    if (!values.FromValue.IsNullOrEmpty()) {
                        replacements = textures.Select(path => path.Replace(values.FromValue, values.ToValue, DataRelativePath.PathComparison)).ToArray();
                    } else {
                        replacements = textures;
                    }
                }

                var count = replacements
                    .Index()
                    .Count(x => !string.Equals(x.Item, textures[x.Index], DataRelativePath.PathComparison));

                return (count, regexError);
            })
            .ObserveOnGui()
            .SubscribePrimitives(x => {
                replacementCount.Text = $"{x.count} textures will be replaced";
                regexErrorText.Text = x.regexError ?? string.Empty;
                regexErrorText.IsVisible = x.regexError is not null;
            });

        var content = new DockPanel {
            Children = {
                new StackPanel {
                    [DockPanel.DockProperty] = Dock.Top,
                    Children = {
                        replacement,
                        regexErrorText,
                        replacementCount,
                    },
                },
                new ScrollViewer {
                    Height = 440,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                    Content = texturesListBox,
                },
            },
        };

        var target = assets is [{ Name: var name }] ? name : $"{assets.Length} assets";
        var remapDialog = CreateAssetDialog($"Remap textures in {target}", content);
        if (await remapDialog.ShowAsync(true) is FATaskDialogStandardResult.OK) {
            var changedTextures = textures
                .Where(path => IsMatch(path, enableRegex.IsChecked is true, fromTextBox.Text ?? string.Empty, toTextBox.Text ?? string.Empty))
                .ToArray();

            var assetsToUpdate = assets
                .Where(asset => _referenceService.GetAssetLinks(asset)
                    .Any(link => link.AssetTypeInstance == _assetTypeService.Provider.Texture
                     && changedTextures.Contains(link.DataRelativePath.Path, DataRelativePath.PathComparer)))
                .ToArray();

            foreach (var fileLink in assetsToUpdate) {
                _modelModificationService.RemapLinks(
                    fileLink,
                    path => {
                        if (enableRegex.IsChecked is true) {
                            return Regex.Replace(path, fromTextBox.Text ?? string.Empty, toTextBox.Text ?? string.Empty);
                        }

                        return fromTextBox.Text.IsNullOrEmpty()
                            ? path
                            : path.Replace(fromTextBox.Text ?? string.Empty, toTextBox.Text ?? string.Empty, DataRelativePath.PathComparison);
                    });
            }
        }

        static bool IsMatch(string path, bool isRegex, string fromValue, string toValue) {
            try {
                if (isRegex) {
                    return Regex.IsMatch(path, fromValue)
                     && !string.Equals(path, Regex.Replace(path, fromValue, toValue), DataRelativePath.PathComparison);
                }

                return !fromValue.IsNullOrEmpty()
                 && !string.Equals(path, path.Replace(fromValue, toValue, DataRelativePath.PathComparison), DataRelativePath.PathComparison);
            } catch (Exception) {
                // If the regex is invalid, just show all textures without highlights
                return false;
            }
        }
    }

    [ReactiveCommand]
    private async Task AddFolder(SelectedListContext context) {
        if (context.SelectedAssets is not [{ DataSourceLink: DataSourceDirectoryLink dir }]) return;

        await AddFolder(dir);
    }

    public async Task AddFolder(DataSourceDirectoryLink dir) {
        var textBox = new TextBox { Text = string.Empty, PlaceholderText = "New folder" };
        var relativePath = dir.DataRelativePath.Path;
        var folderDialog = CreateAssetDialog($"Add new Folder at {relativePath}", textBox);

        if (await folderDialog.ShowAsync(true) is FATaskDialogStandardResult.OK) {
            var newFolder = dir.FileSystem.Path.Combine(dir.FullPath, textBox.Text);
            dir.FileSystem.Directory.CreateDirectory(newFolder);
        }
    }

    [ReactiveCommand]
    private async Task CopyAssetPath(SelectedListContext context) {
        if (context is not { SelectedAssets: [{ DataSourceLink: {} dataSourceLink }] }) return;

        await CopyAssetPath(dataSourceLink);
    }

    public async Task CopyAssetPath(IDataSourceLink dataSourceLink) {
        var clipboard = _mainWindowProvider.Current is {} mainWindow ? TopLevel.GetTopLevel(mainWindow)?.Clipboard : null;
        if (clipboard is not null) {
            await clipboard.SetTextAsync(dataSourceLink.DataRelativePath.Path);
        }
    }

    [ReactiveCommand]
    private async Task CopyMissingLinks(SelectedListContext context) {
        var missingLinks = context.SelectedAssets
            .SelectMany(assetContext => assetContext.DataSourceLink.EnumerateAllFileLinks())
            .SelectMany(GetMissingLinks)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (missingLinks.Length == 0) return;

        var clipboard = _mainWindowProvider.Current is {} mainWindow ? TopLevel.GetTopLevel(mainWindow)?.Clipboard : null;
        if (clipboard is not null) {
            await clipboard.SetTextAsync(string.Join(Environment.NewLine, missingLinks));
        }
    }

    private IEnumerable<string> GetMissingLinks(DataSourceFileLink fileLink) {
        var assetLink = _assetTypeService.GetAssetLink(fileLink.DataRelativePath);
        if (assetLink?.AssetTypeInstance != _assetTypeService.Provider.Model) return [];

        return _referenceService.GetAssetLinks(fileLink)
            .Select(link => {
                // Return null if the file exists or is an alias, otherwise return the path
                var existingLinkOrAlias = _dataSourceService.FileExistsOrAlias(link.DataRelativePath)?.Path;
                if (existingLinkOrAlias is not null) return null;

                return link;
            })
            .WhereNotNull()
            .Select(link => link.DataRelativePath.Path)
            .Concat(_referenceService.GetMissingRecordLinks(fileLink));
    }

    [ReactiveCommand]
    private async Task CreateStaticRecord(SelectedListContext context) {
        foreach (var asset in context.SelectedAssets.Where(c => c.ReferencedAsset?.AssetLink.AssetTypeInstance == _assetTypeService.Provider.Model)) {
            var staticRecord = _recordController.CreateRecord<Static, IStaticGetter>();
            _recordController.RegisterUpdate(staticRecord,
                () => {
                    staticRecord.Model ??= new Model();
                    staticRecord.Model.File = asset.DataSourceLink.DataRelativePath;
                    staticRecord.EditorID = _recordPrefixService.ApplyPrefix(asset.DataSourceLink.NameWithoutExtension);
                });
        }
    }

    private FATaskDialog CreateAssetDialog(IEnumerable<IDataSourceLink> footerAssets, string header, Control? content = null) {
        var dialog = CreateAssetDialog(header, content);

        var fileLinks = footerAssets.ToArray();
        if (fileLinks.Length > 1) {
            dialog.FooterVisibility = FATaskDialogFooterVisibility.Auto;
            dialog.Footer = new ItemsControl {
                ItemsSource = fileLinks,
                ItemTemplate = new FuncDataTemplate<IDataSourceLink>((asset, _) => new TextBlock { Text = asset.DataRelativePath.Path }),
            };
        }

        return dialog;
    }

    private FATaskDialog CreateAssetDialog(string header, Control? content = null) {
        return _taskDialogProvider.CreateTaskDialog(
            header,
            content,
            assetDialog => {
                assetDialog.Classes.Add("AssetDialog");
                assetDialog.Styles.Add(new Style(x => x.OfType<FATaskDialog>().Class("AssetDialog").Template().OfType<Border>().Name("ContentRoot")) {
                        Setters = {
                            new Setter(Layoutable.MinWidthProperty, 1000.0),
                        },
                    }
                );

                if (!_referenceService.IsLoadingCurrently) return;

                assetDialog.IconSource = new FASymbolIconSource { Symbol = FASymbol.ReportHacked };
                assetDialog.SubHeader += "Warning: This change might break something - Not all references have been loaded yet.";
            });
    }

    public IEnumerable<ContextAction> GetActions() => _actions;
}
