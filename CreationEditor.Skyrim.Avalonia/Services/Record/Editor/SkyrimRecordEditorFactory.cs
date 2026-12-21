using System.Diagnostics.CodeAnalysis;
using Autofac;
using Autofac.Core;
using Avalonia.Controls;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewLocators;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using Mutagen.Bethesda.Plugins.Records;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Services.Record.Editor;

/// <summary>
/// Creates record editors by resolving registered <see cref="IRecordEditorVM{TMajorRecord,TMajorRecordGetter}"/>
/// implementations from the container. Registering a new editor VM in a module is enough to make it available.
/// The matching view is built from the view model using the view locator naming convention.
/// </summary>
public sealed class SkyrimRecordEditorFactory : IRecordEditorFactory {
    private readonly IReadOnlyDictionary<Type, Func<IMajorRecord, IRecordEditorVM>> _editors;
    private readonly ReflectionViewLocator _viewLocator = new();

    public SkyrimRecordEditorFactory(ILifetimeScope lifetimeScope) {
        var editors = new Dictionary<Type, Func<IMajorRecord, IRecordEditorVM>>();
        foreach (var registration in lifetimeScope.ComponentRegistry.Registrations) {
            foreach (var service in registration.Services.OfType<IServiceWithType>()) {
                if (!service.ServiceType.IsGenericType || !service.ServiceType.Name.Contains(nameof(IRecordEditorVM<,>))) continue;

                var recordType = service.ServiceType.GetGenericArguments()[0];
                var serviceType = service.ServiceType;
                editors[recordType] = record => {
                    var scope = lifetimeScope.BeginLifetimeScope();
                    var vm = (IRecordEditorVM) scope.Resolve(serviceType, new TypedParameter(record.Registration.ClassType, record));
                    scope.DisposeWith(vm.Session.Disposables);
                    return vm;
                };

            }
        }

        _editors = editors;
    }

    public bool FromType(IMajorRecord record, [MaybeNullWhen(false)] out Control control, [MaybeNullWhen(false)] out IRecordEditorVM recordEditorVm) {
        control = null;

        // Walk the record type hierarchy to find the closest registered editor, e.g. for base record types
        for (var type = record.GetType(); type is not null; type = type.BaseType) {
            if (!_editors.TryGetValue(type, out var factory)) continue;

            recordEditorVm = factory(record);
            control = _viewLocator.TryBuild(recordEditorVm)
             ?? throw new InvalidOperationException(
                    $"No view found for record editor {recordEditorVm.GetType().Name}, the view type must follow the VM to view naming convention");
            control.DataContext = recordEditorVm;
            return true;
        }

        recordEditorVm = null;
        return false;
    }
}
