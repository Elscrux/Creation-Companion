namespace CreationEditor.Services.Lifecycle;

public enum LifecyclePhase {
    /// <summary>
    /// Core logic tasks that must complete before UI tasks run, e.g. plugin loading.
    /// </summary>
    Logic,

    /// <summary>
    /// UI tasks that consume the results of logic tasks, e.g. restoring the dock layout
    /// with dockables registered by plugins.
    /// </summary>
    UI,
}
