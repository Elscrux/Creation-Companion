using System.Collections;
using Avalonia.Controls;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Services.Mutagen.References;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Record.List;

public interface IRecordListVM : IReactiveObject, IMultipleDisposables {
    IEnumerable? Records { get; }
    IReferencedRecord? SelectedRecord { get; set; }

    ReactiveCommand<SelectedListContext, RxVoid> PrimaryCommand { get; }

    IObservableCollection<DataGridColumn> Columns { get; }

    IObservable<bool> IsBusy { get; }

    IContextMenuProvider ContextMenuProvider { get; }

    SelectedListContext GetRecordListContext(IReadOnlyList<IReferencedRecord> referencedRecords);
    IRecordListVM AddSetting<T>(T t);
}
