using ReactiveUI.Primitives.Signals;
namespace CreationEditor.Services.Notification;

public sealed class NotificationService : INotificationService {
    private readonly Signal<NotificationItem> _notifications = new();
    public IObservable<NotificationItem> Notifications => _notifications;

    public void Notify(Guid id, string message, float? progress = null) {
        _notifications.OnNext(new NotificationItem(id, message, progress));
    }

    public void Stop(Guid id) {
        _notifications.OnNext(new NotificationItem(id));
    }
}
