using System.Collections.ObjectModel;
using System.IO.Abstractions;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Subjects;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Mutagen.Bethesda.Assets;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Asset.Picker.File;

public sealed class MultiFilePickerVMOptions {
    /// <summary>File system used for all file system actions of the picker.</summary>
    public IFileSystem FileSystem { get; init; } = new FileSystem();

    /// <summary>Provides the files offered for selection - enumeration and filtering are up to the caller.</summary>
    public Func<IEnumerable<MultiFilePickerEntry>>? FileEntriesProvider { get; init; }
}

/// <summary>A file offered in a <see cref="MultiFilePickerVM"/>.</summary>
/// <param name="Path">Unique path identifying the file, as returned by <see cref="MultiFilePickerVM.GetSelectedFilePaths"/></param>
/// <param name="Name">Display name of the file</param>
/// <param name="ParentDirectory">Directory the file is displayed in, relative to the picker root, using '/' or '\' as separators. Null to display the file at the root</param>
public sealed record MultiFilePickerEntry(string Path, string Name, string? ParentDirectory);

/// <summary>
/// Lets the user pick individual files or whole folders for processing.
/// All files are selected by default - the selection is displayed as "(All)" or the selected file count.
/// The visualization is separate, e.g. the tree file picker.
/// </summary>
public sealed partial class MultiFilePickerVM : ViewModel {
    private readonly MultiFilePickerVMOptions _options;
    private readonly IFileSystem _fileSystem;
    private readonly Subject<Unit> _contentsChanged = new();
    private List<MultiFilePickerNodeVM> _roots = [];
    private FileSystemWatcher? _watcher;
    private string? _watchedDirectory;
    private MultiFilePickerNodeVM.SelectionUpdateGuard? _selectionGuard;

    [Reactive] public partial bool IsPopulated { get; set; }
    [Reactive] public partial int SelectedFileCount { get; set; }
    [Reactive] public partial int TotalFileCount { get; set; }
    [Reactive] public partial bool HasNoFiles { get; set; }
    [Reactive] public partial string SelectionText { get; set; } = "All";
    [Reactive] public partial string? RootDirectory { get; set; }

    [Reactive] public partial HierarchicalTreeDataGridSource<MultiFilePickerNodeVM> TreeSource { get; set; }

    /// <summary>True while no files have been enumerated yet or at least one file is selected.</summary>
    public IObservable<bool> HasSelection { get; }

    public MultiFilePickerVM(MultiFilePickerVMOptions? options = null) {
        _options = options ?? new MultiFilePickerVMOptions();
        _fileSystem = _options.FileSystem;
        TreeSource = CreateTreeSource([]);

        HasSelection = this.WhenAnyValue(x => x.IsPopulated,
                x => x.SelectedFileCount,
                (populated, selectedCount) => !populated || selectedCount > 0)
            .Replay(1)
            .RefCount();

        this.WhenAnyValue(x => x.RootDirectory)
            .SubscribePrimitives(_ => Populate())
            .DisposeWith(Disposables);

        // Refresh the file selection when the watched directory reports changes
        _contentsChanged
            .Throttle(TimeSpan.FromMilliseconds(500))
            .ObserveOnGui()
            .SubscribePrimitives(_ => Populate())
            .DisposeWith(Disposables);

        Disposables.Add(Disposable.Create(() => {
            _watcher?.Dispose();
            _watcher = null;
        }));
    }

    [ReactiveCommand]
    public void Refresh() => Populate();

    private void Populate() {
        UpdateWatcher(RootDirectory);

        var entries = _options.FileEntriesProvider?.Invoke()?.ToList() ?? [];

        // Skip the rebuild when the set of files did not change, keeping the current selection intact
        var currentFilePaths = CollectFilePaths();
        var filePaths = entries.Select(entry => entry.Path).ToHashSet(DataRelativePath.PathComparer);
        if (IsPopulated && filePaths.SetEquals(currentFilePaths)) return;

        // Reapply the current selection after the rebuild, so live updates don't reset it
        var previousSelection = IsPopulated ? GetSelectedFilePaths() : null;

        var directoryNodes = new Dictionary<string, MultiFilePickerNodeVM>(StringComparer.OrdinalIgnoreCase);
        var rootChildren = new ObservableCollection<MultiFilePickerNodeVM>();
        var guard = new MultiFilePickerNodeVM.SelectionUpdateGuard();
        _selectionGuard = guard;

        foreach (var entry in entries) {
            ICollection<MultiFilePickerNodeVM> parentCollection = rootChildren;
            MultiFilePickerNodeVM? parent = null;
            var accumulatedSegments = new List<string>();
            foreach (var segment in SplitPath(entry.ParentDirectory)) {
                accumulatedSegments.Add(segment);
                var directoryPath = string.Join('/', accumulatedSegments);
                if (!directoryNodes.TryGetValue(directoryPath, out var directoryNode)) {
                    directoryNode = new MultiFilePickerNodeVM(segment, directoryPath, false, parent, UpdateSelectionCounts, guard);
                    directoryNodes[directoryPath] = directoryNode;
                    parentCollection.Add(directoryNode);
                }
                parent = directoryNode;
                parentCollection = directoryNode.Children;
            }

            parentCollection.Add(new MultiFilePickerNodeVM(entry.Name, entry.Path, true, parent, UpdateSelectionCounts, guard));
        }

        foreach (var node in rootChildren.Concat(directoryNodes.Values.SelectMany(n => n.Children))) {
            SortChildren(node.Children);
        }
        SortChildren(rootChildren);

        _roots = [.. rootChildren];
        TreeSource = CreateTreeSource(rootChildren);

        if (previousSelection is not null) {
            ApplySelection(previousSelection);
        }

        IsPopulated = true;
        UpdateSelectionCounts();
    }

    /// <summary>
    /// Returns the paths of all selected files, or null when every file is selected
    /// (or nothing has been enumerated yet), meaning all files should be processed.
    /// </summary>
    public HashSet<string>? GetSelectedFilePaths() {
        if (!IsPopulated || SelectedFileCount >= TotalFileCount) return null;

        var paths = new HashSet<string>(DataRelativePath.PathComparer);
        foreach (var rootNode in _roots) {
            CollectSelectedFiles(rootNode, paths);
        }
        return paths;

        static void CollectSelectedFiles(MultiFilePickerNodeVM node, HashSet<string> paths) {
            if (node.IsFile) {
                if (node.IsSelected == true) paths.Add(node.Path);
                return;
            }
            foreach (var child in node.Children) {
                CollectSelectedFiles(child, paths);
            }
        }
    }

    private void UpdateWatcher(string? directory) {
        if (string.Equals(directory, _watchedDirectory, StringComparison.OrdinalIgnoreCase)) return;

        _watcher?.Dispose();
        _watcher = null;
        _watchedDirectory = directory;
        if (directory is null || !_fileSystem.Directory.Exists(directory)) return;

        var watcher = new FileSystemWatcher(directory) {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
            InternalBufferSize = 64 * 1024,
        };
        watcher.Created += OnContentsChanged;
        watcher.Deleted += OnContentsChanged;
        watcher.Renamed += OnContentsChanged;
        watcher.Changed += OnContentsChanged;
        watcher.Error += OnWatcherError;
        watcher.EnableRaisingEvents = true;
        _watcher = watcher;
    }

    private void OnContentsChanged(object? sender, FileSystemEventArgs e) => _contentsChanged.OnNext(Unit.Default);

    private void OnWatcherError(object? sender, ErrorEventArgs e) => _contentsChanged.OnNext(Unit.Default);

    private void ApplySelection(HashSet<string> selectedFilePaths) {
        if (_selectionGuard is null) return;

        using var _ = _selectionGuard.Activate();
        foreach (var rootNode in _roots) {
            ApplySelection(rootNode, selectedFilePaths);
        }
        return;

        static void ApplySelection(MultiFilePickerNodeVM node, HashSet<string> selectedFilePaths) {
            if (node.IsFile) {
                node.IsSelected = selectedFilePaths.Contains(node.Path);
                return;
            }

            foreach (var child in node.Children) {
                ApplySelection(child, selectedFilePaths);
            }

            var allSelected = node.Children.All(c => c.IsSelected == true);
            var noneSelected = node.Children.All(c => c.IsSelected == false);
            node.IsSelected = allSelected ? true : noneSelected ? false : null;
        }
    }

    private HashSet<string> CollectFilePaths() {
        var paths = new HashSet<string>(DataRelativePath.PathComparer);
        foreach (var rootNode in _roots) {
            CollectFilePaths(rootNode, paths);
        }
        return paths;

        static void CollectFilePaths(MultiFilePickerNodeVM node, HashSet<string> paths) {
            if (node.IsFile) {
                paths.Add(node.Path);
                return;
            }
            foreach (var child in node.Children) {
                CollectFilePaths(child, paths);
            }
        }
    }

    private void UpdateSelectionCounts() {
        var selectedCount = 0;
        var totalCount = 0;
        foreach (var rootNode in _roots) {
            CountFiles(rootNode, ref selectedCount, ref totalCount);
        }

        SelectedFileCount = selectedCount;
        TotalFileCount = totalCount;
        HasNoFiles = IsPopulated && totalCount == 0;
        SelectionText = !IsPopulated || selectedCount >= totalCount
            ? $"{selectedCount} (All)"
            : selectedCount.ToString();

        static void CountFiles(MultiFilePickerNodeVM node, ref int selectedCount, ref int totalCount) {
            if (node.IsFile) {
                totalCount++;
                if (node.IsSelected == true) selectedCount++;
                return;
            }
            foreach (var child in node.Children) {
                CountFiles(child, ref selectedCount, ref totalCount);
            }
        }
    }

    private static HierarchicalTreeDataGridSource<MultiFilePickerNodeVM> CreateTreeSource(IEnumerable<MultiFilePickerNodeVM> roots) {
        return new HierarchicalTreeDataGridSource<MultiFilePickerNodeVM>(roots) {
            Columns = {
                new HierarchicalExpanderColumn<MultiFilePickerNodeVM>(
                    new TemplateColumn<MultiFilePickerNodeVM>(
                        "File",
                        new FuncDataTemplate<MultiFilePickerNodeVM>((node, _) => CreateNodeCell(node)),
                        width: new GridLength(1, GridUnitType.Star)),
                    x => x.Children),
            },
        };
    }

    private static Control CreateNodeCell(MultiFilePickerNodeVM node) => new StackPanel {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children = {
            new CheckBox {
                VerticalAlignment = VerticalAlignment.Center,
                [!ToggleButton.IsCheckedProperty] = new Binding(nameof(MultiFilePickerNodeVM.IsSelected)) {
                    Mode = BindingMode.TwoWay,
                },
            },
            new TextBlock {
                VerticalAlignment = VerticalAlignment.Center,
                [!TextBlock.TextProperty] = new Binding(nameof(MultiFilePickerNodeVM.Name)),
            },
        },
    };

    private static IEnumerable<string> SplitPath(string? path) => string.IsNullOrWhiteSpace(path)
        ? []
        : path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);

    private static void SortChildren(ObservableCollection<MultiFilePickerNodeVM> children) {
        var sorted = children
            .OrderBy(n => n.IsFile ? 1 : 0)
            .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        children.Clear();
        foreach (var node in sorted) {
            children.Add(node);
        }
    }
}
