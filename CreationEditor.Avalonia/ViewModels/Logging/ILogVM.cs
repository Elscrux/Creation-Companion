using CreationEditor.Avalonia.Models.Logging;
using DynamicData.Binding;
using ReactiveUI;
using ReactiveUI.Primitives;
using Serilog.Events;
namespace CreationEditor.Avalonia.ViewModels.Logging;

public interface ILogVM {
    IObservableCollection<ILogItem> LogItems { get; }
    Dictionary<LogEventLevel, bool> LevelsVisibility { get; }

    ReactiveCommand<RxVoid, RxVoid> ClearCommand { get; }
    ReactiveCommand<LogEventLevel, RxVoid> ToggleEventCommand { get; }
    ReactiveCommand<RxVoid, RxVoid> ToggleAutoScrollCommand { get; }

    bool AutoScroll { get; set; }
    string SearchText { get; set; }
}
