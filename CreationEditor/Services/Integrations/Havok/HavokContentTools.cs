using System.IO.Abstractions;
using System.Text;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using Serilog;
namespace CreationEditor.Services.Integrations.Havok;

public sealed class HavokContentToolsRegistrationConfig : IConfigDefinition {
    public static FileConfigOption ToolPathOption { get; } = new(
        "Havok Content Tools Path",
        "Path to the hctStandAloneFilterManager executable of Havok Content Tools 2010");

    public IReadOnlyList<IConfigOption> Options { get; } = [
        ToolPathOption,
    ];
}

public sealed class HavokContentToolsRuntimeConfig : IConfigDefinition {
    public static FileConfigOption TemplateOption { get; } = new(
        "Filter Config Template",
        "Path to the .hko filter configuration template. Its 'Replace' placeholder is replaced with the input path and 'filename.hkx' with the output path");

    public IReadOnlyList<IConfigOption> Options { get; } = [
        TemplateOption,
    ];
}

/// <summary>
/// Integration for the Havok Content Tools 2010 filter manager, converting .hkx animation
/// files using a filter configuration template (.hko). The template's <c>Replace</c>
/// placeholder is replaced with the input path and <c>filename.hkx</c> with the output path.
/// </summary>
public sealed class HavokContentTools(IFileSystem fileSystem, ILogger logger, ConfigValues registrationConfigValues) : IHavokAnimationConverter {
    private const string InputPlaceholder = "Replace";
    private const string OutputPlaceholder = "filename.hkx";

    public static IntegrationDescriptor StaticDescriptor { get; } = new(
        new Guid("a4d1f2e3-8b7c-4d5e-9f60-1a2b3c4d5e6f"),
        "Havok Content Tools 2010",
        "Converts .hkx animation files using the Havok Content Tools 2010 filter manager and a filter configuration template.",
        "Animation Converter",
        typeof(IHavokAnimationConverter),
        new HavokContentToolsRegistrationConfig(),
        new HavokContentToolsRuntimeConfig(),
        []
    );

    public IntegrationDescriptor Descriptor => StaticDescriptor;

    public async Task<IntegrationRunResult> ConvertAnimation(
        string inputPath,
        string outputPath,
        ConfigValues config,
        CancellationToken token) {
        var toolPath = registrationConfigValues.Get(HavokContentToolsRegistrationConfig.ToolPathOption);
        if (toolPath.IsNullOrEmpty() || !fileSystem.File.Exists(toolPath)) {
            return new IntegrationRunResult(false, $"Havok Content Tools executable not found at: {toolPath}");
        }

        var templatePath = config.Get(HavokContentToolsRuntimeConfig.TemplateOption);
        if (templatePath.IsNullOrWhiteSpace() || !fileSystem.File.Exists(templatePath)) {
            return new IntegrationRunResult(false, $"Filter configuration template not found at: {templatePath}");
        }

        if (!fileSystem.File.Exists(inputPath)) {
            return new IntegrationRunResult(false, $"Input file not found at: {inputPath}");
        }

        // Generate the filter configuration from the template
        var configPath = outputPath + ".hko";
        try {
            var template = await fileSystem.File.ReadAllTextAsync(templatePath, Encoding.UTF8, token);
            var filterConfig = template
                .Replace(InputPlaceholder, inputPath)
                .Replace(OutputPlaceholder, outputPath);
            await fileSystem.File.WriteAllTextAsync(configPath, filterConfig, new UTF8Encoding(false), token);

            var (exitCode, output, error) = await ProcessRunner.RunProcessAsync(
                toolPath,
                $"-s \"{configPath}\" \"{inputPath}\" -t -v -o \"{outputPath}\"",
                token,
                fileSystem.Path.GetDirectoryName(toolPath));

            // -1073741819 is a common exit code for Havok Content Tools when it fails to convert an animation file, but it doesn't always indicate failure.
            // It seems like it just doesn't need to do anything in this case?
            if (exitCode != -1073741819 && (exitCode != 0 || !fileSystem.File.Exists(outputPath))) {
                logger.Here().Error(
                    "Havok Content Tools conversion for {Input} failed with exit code {ExitCode}\nOutput: {Output}\nError: {Error}",
                    inputPath,
                    exitCode,
                    output,
                    error);
                return new IntegrationRunResult(false, $"Havok Content Tools conversion failed with exit code {exitCode}: {output}\n{error}");
            }

            logger.Here().Verbose("Converted animation {Input} to {Output}", inputPath, outputPath);
            return new IntegrationRunResult(true, "Animation converted.");
        } catch (OperationCanceledException e) {
            logger.Here().Warning(e, "Animation conversion was cancelled: {Input}", inputPath);
            return new IntegrationRunResult(false, "Animation conversion was cancelled.");
        } catch (Exception e) {
            logger.Here().Error(e, "Failed to convert animation: {Input}", inputPath);
            return new IntegrationRunResult(false, $"Failed to convert animation: {e.Message}");
        } finally {
            fileSystem.File.Delete(configPath);
        }
    }
}
