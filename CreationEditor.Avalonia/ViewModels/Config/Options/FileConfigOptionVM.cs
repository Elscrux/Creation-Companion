using CreationEditor.Avalonia.Services.Avalonia;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Config.Options;

public sealed partial class FileConfigOptionVM(
    FileConfigOption option,
    IFilePickerService filePickerService) : ViewModel, IConfigOptionVM {
    public IConfigOption Option => FileOption;
    public FileConfigOption FileOption { get; } = option;

    [Reactive] public partial bool IsActive { get; set; } = !option.IsOptional || option.IsOptionalInitiallyActive;

    [Reactive] public partial string FilePath { get; set; } = option.DefaultValue;

    [ReactiveCommand]
    private async Task PickFile() {
        var filePath = await filePickerService.PickFileAsync(Option.Name);
        if (filePath is not null) FilePath = filePath;
    }

    public IObservable<object?> ValueChanged => this.WhenAnyValue(x => x.FilePath).Select(x => (object?) x);

    public object? Value {
        get => FilePath;
        set {
            if (value is string s) {
                FilePath = s;
            }
        }
    }

    public IObservable<ConfigOptionValidationError?> ValidationErrorChanged => this.WhenAnyValue(x => x.FilePath)
        .Select(s => FileOption?.Validate?.Invoke(s));
}
