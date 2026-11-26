using CreationEditor.Avalonia.Models.Record.Browser;
using CreationEditor.Avalonia.ViewModels.Record.List;
using CreationEditor.Services.Filter;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.ViewModels.Record.Browser;

public interface IRecordBrowserVM {
    IObservableCollection<RecordTypeGroup> RecordTypeGroups { get; }

    ReactiveCommand<RecordTypeGroup, RxVoid> SelectRecordTypeGroupCommand { get; }
    ReactiveCommand<RecordTypeListing, RxVoid> SelectRecordTypeCommand { get; }
    ReactiveCommand<RecordFilterListing, RxVoid> SelectRecordFilterCommand { get; }

    IRecordListVM? RecordListVM { get; set; }
    IRecordBrowserSettings RecordBrowserSettings { get; }
}
