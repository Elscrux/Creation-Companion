using Avalonia.Controls.Selection;
using Avalonia.Xaml.Interactivity;
using ReactiveMarbles.ObservableEvents;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
namespace CreationEditor.Avalonia.Behavior.TreeDataGrid;

public sealed class ScrollToSelection : Behavior<global::Avalonia.Controls.TreeDataGrid> {
    private readonly MultipleDisposable _disposables = new();

    protected override void OnAttached() {
        base.OnAttached();

        if (AssociatedObject is { RowSelection: {} selection }) {
            (selection as ITreeSelectionModel).Events().SelectionChanged
                .Select(_ => selection.SelectedItem)
                .WhereNotNull()
                .ThrottleMedium()
                .SubscribePrimitives(selected => {
                    if (AssociatedObject.RowsPresenter?.Items is not {} rows) return;

                    for (var i = 0; i < rows.Count; i++) {
                        if (!ReferenceEquals(rows[i].Model, selected)) continue;

                        AssociatedObject.RowsPresenter.BringIntoView(i);
                        return;
                    }
                })
                .DisposeWith(_disposables);
        }
    }

    protected override void OnDetaching() {
        base.OnDetaching();

        _disposables.Dispose();
    }
}
