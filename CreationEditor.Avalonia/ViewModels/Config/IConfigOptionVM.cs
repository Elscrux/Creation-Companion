using CreationEditor.Services.Config;
using ReactiveUI;
namespace CreationEditor.Avalonia.ViewModels.Config;

public interface IConfigOptionVM : IReactiveObject {
    IConfigOption Option { get; }
    bool IsActive { get; set; }
    IObservable<object?> ValueChanged { get; }
    object? Value { get; set; }
    IObservable<ConfigOptionValidationError?> ValidationErrorChanged { get; }
}
