using ReactiveUI;
using ReactiveUI.Primitives.Concurrency;
using ReactiveUI.Primitives.Signals;
using Serilog;
namespace CreationEditor.Services.Lifecycle;

public sealed class LifecycleStartup(
    IReadOnlyList<ILifecycleTask> tasks,
    ILogger logger)
    : ILifecycleStartup {

    private static readonly TimeSpan GuiDrainTimeout = TimeSpan.FromSeconds(30);

    public IReadOnlyList<ILifecycleTask> LifecycleTasks { get; } = tasks.DistinctBy(x => x.GetType()).ToArray();

    public void PreStartup() {
        logger.Here().Debug("Run {Count} Lifecycle Task(s) pre startup", LifecycleTasks.Count);

        foreach (var task in LifecycleTasks) {
            task.PreStartup();
        }
    }

    public void PostStartupAsync(Signal<string> done, CancellationToken cancellationToken = default) {
        var logicTasks = LifecycleTasks.Where(task => task.Phase is LifecyclePhase.Logic).ToArray();
        var uiTasks = LifecycleTasks.Where(task => task.Phase is LifecyclePhase.UI).ToArray();

        logger.Here().Debug("Run {Count} logic Lifecycle Task(s) post startup", logicTasks.Length);
        RunPhase(logicTasks, done, cancellationToken);

        // Logic tasks may have posted GUI work that only executes once the UI thread pumps its queue.
        // Wait for the GUI thread to drain before running UI tasks, so they see all registered state.
        WaitForGuiDrain();

        logger.Here().Debug("Run {Count} UI Lifecycle Task(s) post startup", uiTasks.Length);
        RunPhase(uiTasks, done, cancellationToken);
    }

    private static void RunPhase(IReadOnlyList<ILifecycleTask> phaseTasks, Signal<string> done, CancellationToken cancellationToken) {
        Parallel.ForEach(phaseTasks,
            task => {
                task.PostStartupAsync(cancellationToken);
                done.OnNext(task.GetType().Name);
            });
    }

    private void WaitForGuiDrain() {
        using var drained = new ManualResetEventSlim(false);
        RxSchedulers.MainThreadScheduler.Schedule(drained.Set);

        if (!drained.Wait(GuiDrainTimeout)) {
            logger.Here().Warning("GUI thread did not drain within {Timeout} - continuing with UI lifecycle tasks", GuiDrainTimeout);
        }
    }

    public void Exit() {
        logger.Here().Debug("Run {Count} Lifecycle Task(s) on Exit", LifecycleTasks.Count);

        foreach (var task in LifecycleTasks) {
            task.OnExit();
        }
    }
}
