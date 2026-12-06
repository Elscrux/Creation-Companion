using System.IO.Abstractions;
using System.IO.Enumeration;
using CreationEditor;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using CreationEditor.Services.Integrations;
using CreationEditor.Services.Integrations.Havok;
using ReleasePipeline.Models;
using ReleasePipeline.Models.Actions;
using Serilog;
namespace ReleasePipeline.Services.Actions;

public sealed class ConvertAnimationsConfig : IConfigDefinition {
    public static IntegrationConfigOption HavokXmlConverterSEOption { get; } = new(
        "SE Havok XML Converter",
        typeof(IHavokXmlConverter),
        "Integration used to convert .hkx files to .xml and back in the Skyrim SE Havok format"
    );

    public static IntegrationConfigOption HavokXmlConverterLEOption { get; } = new(
        "LE Havok XML Converter",
        typeof(IHavokXmlConverter),
        "Integration used to convert .hkx files to .xml and back in the Skyrim LE Havok format"
    );

    public static IntegrationConfigOption AnimationConverterOption { get; } = new(
        "Animation Converter",
        typeof(IHavokAnimationConverter),
        "Integration used to convert the .hkx animation files using a filter configuration template"
    );

    public static IntegrationConfigOption BehaviorPostProcessorOption { get; } = new(
        "Behavior Post-Processor",
        typeof(IHavokBehaviorPostProcessor),
        "Integration used to post-process the converted .hkx files for the PlayStation platform"
    );

    public static TextConfigOption FileFilterOption { get; } = new(
        "File Filter",
        "Wildcard filter (supports * and ?) matched against the file's path and file name, or empty to convert any file",
        "*.hkx"
    );

    public IReadOnlyList<IConfigOption> Options { get; } = [
        HavokXmlConverterSEOption,
        HavokXmlConverterLEOption,
        AnimationConverterOption,
        BehaviorPostProcessorOption,
        FileFilterOption,
    ];
}

/// <summary>
/// Pipeline action that converts .hkx animation files in the working directory to the
/// PlayStation format. Each file is converted with the Havok Content Tools filter manager
/// using a filter configuration template, then post-processed in place with the Havok
/// Behavior Post-Processing tool.
/// </summary>
public sealed class ConvertAnimationsAction(
    IIntegrationRegistry registry,
    IFileSystem fileSystem,
    ILogger logger) : IPipelineAction {
    public Guid Id { get; } = new("d6f3a4c5-0e91-4b7a-8c82-3d4e5f6a7b81");
    public string DisplayName => "Convert Animations";
    public string Description =>
        "Converts .hkx animation files to the PlayStation format using the Havok Content Tools filter manager and post-processes them with the Havok Behavior Post-Processing tool.";
    public bool RequiresInPlaceModification => true;
    public IConfigDefinition ConfigDefinition { get; } = new ConvertAnimationsConfig();
    public ConfigValues ConfigValues { get; set; } = new();

    public async Task<PipelineActionResult> Execute(PipelineContext context, CancellationToken token) {
        var havokXmlConverterSEOption = ConfigValues.Get(ConvertAnimationsConfig.HavokXmlConverterSEOption);
        var havokXmlSEConverter = registry.TryGetIntegration<IHavokXmlConverter>(havokXmlConverterSEOption.IntegrationId);
        if (havokXmlSEConverter is null) {
            return PipelineActionResult.Fail("No Havok XML converter integration is configured for this action.");
        }

        var havokXmlConverterLEOption = ConfigValues.Get(ConvertAnimationsConfig.HavokXmlConverterLEOption);
        var havokXmlLEConverter = registry.TryGetIntegration<IHavokXmlConverter>(havokXmlConverterLEOption.IntegrationId);
        if (havokXmlLEConverter is null) {
            return PipelineActionResult.Fail("No Havok XML converter integration is configured for this action.");
        }

        var converterOption = ConfigValues.Get(ConvertAnimationsConfig.AnimationConverterOption);
        var converter = registry.TryGetIntegration<IHavokAnimationConverter>(converterOption.IntegrationId);
        if (converter is null) {
            return PipelineActionResult.Fail("No animation converter integration is configured for this action.");
        }

        var postProcessorOption = ConfigValues.Get(ConvertAnimationsConfig.BehaviorPostProcessorOption);
        var postProcessor = registry.TryGetIntegration<IHavokBehaviorPostProcessor>(postProcessorOption.IntegrationId);
        if (postProcessor is null) {
            return PipelineActionResult.Fail("No behavior post-processor integration is configured for this action.");
        }

        var fileFilter = ConfigValues.Get(ConvertAnimationsConfig.FileFilterOption);
        var files = fileSystem.Directory
            .EnumerateFiles(context.WorkingDirectory, "*", SearchOption.AllDirectories)
            .Select(file => fileSystem.Path.GetRelativePath(context.WorkingDirectory, file))
            .Where(relativePath => MatchesFileFilter(fileFilter, relativePath)
             || MatchesFileFilter(fileFilter, fileSystem.Path.GetFileName(relativePath)))
            .Select(relativePath => fileSystem.Path.Combine(context.WorkingDirectory, relativePath))
            .ToArray();

        if (files.Length == 0) {
            return PipelineActionResult.Pass("No animation files found to convert.");
        }

        var convertedCount = 0;
        var failedCount = 0;

        await Parallel.ForEachAsync(
            files,
            new ParallelOptions {
                CancellationToken = token,
                MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 1),
            },
            async (file, t) => {
                var isAnimation = file.Contains(fileSystem.Path.DirectorySeparatorChar + "Animations" + fileSystem.Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase);

                // // Animations are converted differently from skeleton, behavior, or character asset files
                if (isAnimation) {
                    // Convert animations to WIN32 hkx directly with the special animations method
                    var result = await ConvertAnimation(converter, converterOption.ConfigValues, file, t);
                    if (!result) {
                        Interlocked.Increment(ref failedCount);
                        logger.Here().Warning("Animation conversion failed for {File}", file);
                    }
                } else {
                    // Handle skeleton, behavior, or character asset files
                    // Generate XML of SE hkx if not available
                    var xmlPath = fileSystem.Path.ChangeExtension(file, ".xml");
                    if (!fileSystem.File.Exists(xmlPath)) {
                        var result = await havokXmlSEConverter.HkxToXml(file, xmlPath, havokXmlConverterSEOption.ConfigValues, t);
                        if (!result.Succeeded) {
                            Interlocked.Increment(ref failedCount);
                            logger.Here().Warning("Animation XML generation failed for {File}: {Message}", file, result.Message);
                            return;
                        }
                    }

                    // Convert xml to LE hkx
                    var hkxResult = await havokXmlLEConverter.XmlToHkx(xmlPath, file, havokXmlConverterLEOption.ConfigValues, t);
                    if (!hkxResult.Succeeded) {
                        Interlocked.Increment(ref failedCount);
                        logger.Here().Warning("Animation conversion failed for {File}: {Message}", file, hkxResult.Message);
                        return;
                    }
                }

                // Post-process the converted file in place for the PlayStation platform
                await postProcessor.PostProcess(file, postProcessorOption.ConfigValues, t);

                if (IsFilePS4(file)) {
                    Interlocked.Increment(ref convertedCount);
                    logger.Here().Verbose("Animation file converted successfully: {File}", file);
                } else {
                    Interlocked.Increment(ref failedCount);
                    logger.Here().Error("Animation file conversion failed (not PS4 format): {File}", file);
                }
            });

        var message = $"Converted {convertedCount} animation file(s), failed {failedCount}.";
        return failedCount > 0
            ? PipelineActionResult.Fail(message)
            : PipelineActionResult.Pass(message);
    }

    private static bool MatchesFileFilter(string? fileFilter, string path) {
        if (fileFilter.IsNullOrWhiteSpace()) return true;

        var filter = "*" + fileFilter.Replace(@"\", @"\\");
        return FileSystemName.MatchesSimpleExpression(filter, path);
    }

    private static bool IsFilePS4(string hkxFilePath) {
        using var streamReader = new StreamReader(hkxFilePath);
        streamReader.BaseStream.Seek(18L, SeekOrigin.Begin);
        return streamReader.BaseStream.ReadByte() == 1;
    }

    private async Task<bool> ConvertAnimation(
        IHavokAnimationConverter converter,
        ConfigValues converterConfigValues,
        string file,
        CancellationToken token) {
        // Convert to a temporary output path first, so the original file is only replaced
        // once the conversion succeeded
        var tempOutput = fileSystem.Path.Combine(
            fileSystem.Path.GetDirectoryName(file)!,
            fileSystem.Path.GetFileNameWithoutExtension(file) + ".converting" + fileSystem.Path.GetExtension(file));

        var convertResult = await converter.ConvertAnimation(file, tempOutput, converterConfigValues, token);
        if (!convertResult.Succeeded) {
            fileSystem.File.Delete(tempOutput);
            return false;
        }

        // If the conversion succeeded but the output file wasn't created, assume the conversion didn't need to do anything and treat it as a success
        if (!fileSystem.File.Exists(tempOutput)) {
            return true;
        }

        try {
            fileSystem.File.Move(tempOutput, file, true);
        } catch (Exception e) {
            logger.Here().Error(e, "Failed to replace {File} with converted file {TempOutput}", file, tempOutput);
            return false;
        } finally {
            fileSystem.File.Delete(tempOutput);
        }

        return true;
    }
}
