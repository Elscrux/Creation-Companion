using Avalonia;
using Avalonia.Controls;
using Avalonia.Xaml.Interactivity;
using ReactiveUI.Primitives;
namespace CreationEditor.Avalonia.Behavior;

public sealed partial class ListBoxAutoScrollToBottom : Behavior<ListBox>, IDisposable {
    [GeneratedStyledProperty] public partial bool ScrollingEnabled { get; set; }

    private IDisposable? _attachedDisposable;

    protected override void OnAttachedToVisualTree() {
        base.OnAttachedToVisualTree();

        _attachedDisposable?.Dispose();
        _attachedDisposable = AssociatedObject?.WhenAnyValueUnsafe(x => x.ItemCount)
            .ThrottleMedium()
            .SubscribePrimitives(_ => {
                if (!ScrollingEnabled) return;

                switch (AssociatedObject.Scroll) {
                    case ScrollViewer scrollViewer:
                        scrollViewer.ScrollToEnd();
                        break;
                }
            });
    }

    protected override void OnDetachedFromVisualTree() {
        base.OnDetachedFromVisualTree();

        _attachedDisposable?.Dispose();
    }

    public void Dispose() => _attachedDisposable?.Dispose();
}
