using CreationEditor.Avalonia.ViewModels.Mod;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using Mutagen.Bethesda.Plugins;
using ReactiveUI.Primitives;
using ReactiveUI.SourceGenerators;
namespace CreationEditor.Avalonia.ViewModels.Config.Options;

public sealed partial class ModKeyConfigOptionVM : ViewModel, IConfigOptionVM {
    public IConfigOption Option => ModKeyOption;
    public ModKeyConfigOption ModKeyOption { get; }

    public SingleModPickerVM ModPicker { get; }

    [Reactive] public partial bool IsActive { get; set; }

    [Reactive] public partial ModKey ModKey { get; set; }

    public IObservable<object?> ValueChanged => this.WhenAnyValue(x => x.ModKey).Select(x => (object?) x);

    public object? Value {
        get => ModKey;
        set {
            if (value is ModKey modKey) {
                ModKey = modKey;
            }
        }
    }

    public IObservable<ConfigOptionValidationError?> ValidationErrorChanged => this.WhenAnyValue(x => x.ModKey)
        .Select(s => ModKeyOption?.Validate?.Invoke(s));

    public ModKeyConfigOptionVM(
        ModKeyConfigOption option,
        Func<SingleModPickerVMOptions, SingleModPickerVM> modPickerVMFactory) {
        ModKeyOption = option;
        IsActive = !option.IsOptional || option.IsOptionalInitiallyActive;
        ModKey = option.DefaultValue;

        ModPicker = modPickerVMFactory(new SingleModPickerVMOptions {
            DefaultValueFilter = mod => mod.ModKey == ModKey,
        });

        ModPicker.SelectedModChanged
            .SubscribePrimitives(mod => {
                if (mod is not null && mod.ModKey != ModKey) ModKey = mod.ModKey;
            })
            .DisposeWith(Disposables);

        this.WhenAnyValue(x => x.ModKey)
            .SubscribePrimitives(modKey => ModPicker.SelectMod(modKey))
            .DisposeWith(Disposables);
    }
}
