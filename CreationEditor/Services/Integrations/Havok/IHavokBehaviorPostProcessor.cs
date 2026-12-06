namespace CreationEditor.Services.Integrations.Havok;

/// <summary>
/// Integration capability for post-processing Havok behavior/animation files with the
/// Havok Behavior Post-Processing tool, converting them in place for a target platform.
/// </summary>
public interface IHavokBehaviorPostProcessor : IIntegration {
    /// <summary>
    /// Post-processes a .hkx file in place for the PlayStation platform.
    /// </summary>
    /// <param name="filePath">Path to the .hkx file, modified in place</param>
    /// <param name="config">Runtime configuration for the post-processing</param>
    /// <param name="token">Cancellation token</param>
    Task<IntegrationRunResult> PostProcess(
        string filePath,
        ConfigValues config,
        CancellationToken token);
}
