using System.Diagnostics;
using ReactiveUI;
using ReactiveUI.Primitives.Concurrency;
using Serilog;
namespace CreationEditor.Avalonia.Services.Exceptions;

public sealed class ObservableExceptionHandler(ILogger logger) : IObserver<Exception> {
    public void OnNext(Exception value) {
        if (Debugger.IsAttached) Debugger.Break();

        logger.Here().Error(value, "Error occured: {Message}", value.ToString());

        RxSchedulers.MainThreadScheduler.Schedule(() => throw value);
    }

    public void OnError(Exception error) {
        if (Debugger.IsAttached) Debugger.Break();

        logger.Here().Error(error, "Error occured: {Message}", error.ToString());

        RxSchedulers.MainThreadScheduler.Schedule(() => throw error);
    }

    public void OnCompleted() {
        if (Debugger.IsAttached) Debugger.Break();

        RxSchedulers.MainThreadScheduler.Schedule(() => throw new NotImplementedException());
    }
}
