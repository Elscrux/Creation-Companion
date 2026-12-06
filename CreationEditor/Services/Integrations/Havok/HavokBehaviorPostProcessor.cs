using System.IO.Abstractions;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using Serilog;
namespace CreationEditor.Services.Integrations.Havok;

public sealed class HavokBehaviorPostProcessorRegistrationConfig : IConfigDefinition {
    public static FileConfigOption ToolPathOption { get; } = new(
        "Havok Behavior Post-Processor Path",
        @"Path to the HavokBehaviorPostProcess executable, usually found in the game folder under Tools\HavokBehaviorPostProcess",
        autoDetectPaths: [new AutoDetectPath(AutoDetectBaseDirectory.Game, @"Tools\HavokBehaviorPostProcess\HavokBehaviorPostProcess.exe")]);

    public IReadOnlyList<IConfigOption> Options { get; } = [
        ToolPathOption,
    ];
}

/// <summary>
/// Integration for the Havok Behavior Post-Processing tool, converting .hkx files in place
/// for the PlayStation platform.
/// </summary>
public sealed class HavokBehaviorPostProcessor(IFileSystem fileSystem, ILogger logger, ConfigValues registrationConfigValues) : IHavokBehaviorPostProcessor {
    public static IntegrationDescriptor StaticDescriptor { get; } = new(
        new Guid("b5e2c3f4-9c8d-4e6f-a071-2b3c4d5e6f70"),
        "Havok Behavior Post-Processor",
        "Post-processes .hkx files in place for the PlayStation platform using the Havok Behavior Post-Processing tool.",
        "Behavior Post-Processor",
        typeof(IHavokBehaviorPostProcessor),
        new HavokBehaviorPostProcessorRegistrationConfig(),
        null,
        []
    );

    public IntegrationDescriptor Descriptor => StaticDescriptor;

    public async Task<IntegrationRunResult> PostProcess(
        string filePath,
        ConfigValues config,
        CancellationToken token) {
        var toolPath = registrationConfigValues.Get(HavokBehaviorPostProcessorRegistrationConfig.ToolPathOption);
        if (toolPath.IsNullOrEmpty() || !fileSystem.File.Exists(toolPath)) {
            return new IntegrationRunResult(false, $"Havok Behavior Post-Processor executable not found at: {toolPath}");
        }

        if (!fileSystem.File.Exists(filePath)) {
            return new IntegrationRunResult(false, $"Input file not found at: {filePath}");
        }

        try {
            var (exitCode, output, error) = await ProcessRunner.RunProcessAsync(
                toolPath,
                $"--platformPS4 \"{filePath}\" \"{filePath}\"",
                token,
                fileSystem.Path.GetDirectoryName(toolPath));

            if (exitCode != 0) {
                logger.Here().Error(
                    "Havok Behavior Post-Processing failed with exit code {ExitCode}\nOutput: {Output}\nError: {Error}",
                    exitCode,
                    output,
                    error);
                return new IntegrationRunResult(false, $"Havok Behavior Post-Processing failed with exit code {exitCode}: {output}\n{error}");
            }

            logger.Here().Verbose("Post-processed animation {File} for PlayStation", filePath);
            return new IntegrationRunResult(true, "Animation post-processed.");
        } catch (OperationCanceledException e) {
            logger.Here().Warning(e, "Behavior post-processing was cancelled: {File}", filePath);
            return new IntegrationRunResult(false, "Behavior post-processing was cancelled.");
        } catch (Exception e) {
            logger.Here().Error(e, "Failed to post-process behavior: {File}", filePath);
            return new IntegrationRunResult(false, $"Failed to post-process behavior: {e.Message}");
        }
    }
}
