namespace CreationEditor.Services.Integrations.Havok;

/// <summary>
/// Integration capability for converting Havok animation files (.hkx) to a target platform
/// format using the Havok Content Tools filter manager. The conversion is driven by a filter
/// configuration template (.hko) configured on the integration, with placeholders for the
/// input and output paths.
/// </summary>
public interface IHavokAnimationConverter : IIntegration {
    /// <summary>
    /// Converts an animation file using the integration's configured filter configuration template.
    /// </summary>
    /// <param name="inputPath">Path to the source .hkx file</param>
    /// <param name="outputPath">Path the converted .hkx file is written to</param>
    /// <param name="config">Runtime configuration for the conversion</param>
    /// <param name="token">Cancellation token</param>
    Task<IntegrationRunResult> ConvertAnimation(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token);
}
