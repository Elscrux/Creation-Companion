using System.Collections.ObjectModel;
using CreationEditor.Avalonia.Models.Selectables;
using DynamicData;
using DynamicData.Binding;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia;

public static class SelectableExtension {
    extension<T>(ObservableCollection<T> observable) where T : IReactiveSelectable {
        public IObservable<RxVoid> SelectionChanged() {
            return observable
                .ToObservableChangeSet()
                .WhenValueChanged(x => x.IsSelected)
                .Void();
        }
    }

    extension<T>(ReadOnlyObservableCollection<T> observable) where T : IReactiveSelectable {
        public IObservable<RxVoid> SelectionChanged() {
            return observable
                .ToObservableChangeSet()
                .WhenValueChanged(x => x.IsSelected)
                .Void();
        }
    }
}
