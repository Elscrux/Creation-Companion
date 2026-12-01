using System.Collections.ObjectModel;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Asset.Picker.File;

/// <summary>
/// Tree node of the <see cref="MultiFilePickerVM"/>, representing either a directory or a file.
/// Selecting a node propagates to all of its descendants and is aggregated in its ancestors.
/// </summary>
[IReactiveObject]
public sealed partial class MultiFilePickerNodeVM {
    public string Name { get; }
    public string Path { get; }
    public bool IsFile { get; }
    public MultiFilePickerNodeVM? Parent { get; }
    public ObservableCollection<MultiFilePickerNodeVM> Children { get; } = [];

    /// <summary>
    /// Tri-state selection:
    /// <list type="bullet">
    /// <item><b>true</b> when this node and all its descendants are selected</item>
    /// <item><b>false</b> when none are selected</item>
    /// <item><b>null</b> when only some are selected</item>
    /// </list>
    /// </summary>
    [Reactive] public partial bool? IsSelected { get; set; } = true;

    public MultiFilePickerNodeVM(
        string name,
        string path,
        bool isFile,
        MultiFilePickerNodeVM? parent,
        Action selectionChanged,
        SelectionUpdateGuard guard) {
        Name = name;
        Path = path;
        IsFile = isFile;
        Parent = parent;
        var guard1 = guard;

        this.WhenAnyValue(x => x.IsSelected)
            .Skip(1)
            .SubscribePrimitives(selected => {
                if (guard1.IsActive || selected is null) return;

                using var _ = guard1.Activate();
                SetSubtree(selected.Value);
                RefreshAncestors();
                selectionChanged();
            });
    }

    private void SetSubtree(bool selected) {
        SetState(selected);
        foreach (var child in Children) {
            child.SetSubtree(selected);
        }
    }

    private void SetState(bool? selected) {
        if (IsSelected == selected) return;

        IsSelected = selected;
    }

    private void RefreshAncestors() {
        if (!IsFile) {
            var allSelected = Children.All(c => c.IsSelected == true);
            var noneSelected = Children.All(c => c.IsSelected == false);
            SetState(allSelected ? true : noneSelected ? false : null);
        }
        Parent?.RefreshAncestors();
    }

    /// <summary>Suppresses the selection propagation of all nodes of one tree while active.</summary>
    public sealed class SelectionUpdateGuard : IDisposable {
        public bool IsActive { get; private set; }

        public IDisposable Activate() {
            IsActive = true;
            return this;
        }

        public void Dispose() => IsActive = false;
    }
}
