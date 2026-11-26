using Avalonia.Controls;
using CreationEditor.Avalonia.ViewModels.Docking;
using FluentAvalonia.UI.Controls;
using ReactiveUI;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Models.Docking;

public interface IDockedItem : IDockObject, IEquatable<IDockedItem> {
    Guid Id { get; }

    Control Control { get; }

    new DockContainerVM DockParent { get; set; }

    bool IsSelected { get; set; }

    string? Header { get; set; }
    FAIconSource? IconSource { get; set; }

    double? Size { get; set; }

    bool CanClose { get; set; }

    string? DockableType { get; }

    ReactiveCommand<RxVoid, IObservable<IDockedItem>> CloseCommand { get; }

    DisposableCounterLock RemovalLock { get; }

    IObservable<IDockedItem> Closed { get; }
}
