using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.Services.Busy;

[IReactiveObject]
public sealed partial class BusyService : IBusyService {
    [Reactive] public partial bool IsBusy { get; set; }
}
