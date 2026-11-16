using System.IO.Abstractions;
using CreationEditor.Services.Config;
using CreationEditor.Services.Config.Options;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Integrations.Sources.NexusMods;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Environments.DI;
using Serilog;
namespace CreationEditor.Services.Integrations.Archive;

public sealed class BSArchRegistrationConfig : IConfigDefinition {
    public static FileConfigOption ToolPathOption { get; } = new(
        "BSArch Path",
        "Path to the BSArch executable");

    public IReadOnlyList<IConfigOption> Options { get; } = [
        ToolPathOption,
    ];
}

/// <summary>Compression options supported by BSArch, mapped to the -z flag.</summary>
public enum BSACompressionType {
    None,
    Default,
    ZLIB,
    LZ4,
    LZ4_F,
}

/// <summary>
/// Config definition for a single filter set: one archive is created per set, containing only
/// the files matching its filters.
/// </summary>
public sealed class BSAFilterSetConfig : IConfigDefinition {
    public static TextConfigOption FileFilters { get; } = new(
        "File Filters",
        "Pack files only matching the provided mask(s), separated by comma. Leave empty to pack all files");

    public IReadOnlyList<IConfigOption> Options { get; } = [
        FileFilters,
    ];
}

public sealed class BSArchConfig : IConfigDefinition {
    public static EnumConfigOption Compression { get; } = new(
        "Compression",
        typeof(BSACompressionType),
        "Compression type to use (None disables compression, Default uses the game default)",
        BSACompressionType.Default);

    public static LongConfigOption SplitSize { get; } = new(
        "Split Size (MB)",
        "Split archives by N MB, 0 disables splitting. When not set BSA archives are split by 2 GB, BA2 aren't split. Games before Fallout 4 have hardcoded 2 GB limit!",
        2048,
        0,
        isOptional: true);

    public static ListConfigOption<BSAFilterSetConfig> FilterSets { get; } = new(
        "Filter Sets",
        "Each filter set creates its own archive containing only the files matching its filters. A set without filters packs all files. Leave empty to pack all files into a single archive",
        true);

    public static BoolConfigOption ShareFiles { get; } = new(
        "Share Identical Files",
        "Identical files share the same data in the archive to preserve space",
        true,
        true);

    public static BoolConfigOption Multithreaded { get; } = new(
        "Multithreaded",
        "Use available CPU cores for faster multithreaded processing",
        true,
        true);

    public static TextConfigOption ArchiveFlags { get; } = new(
        "Archive Flags Override",
        "Override archive flags with a hex value (Oblivion, Fallout 3/NV and Skyrim archives only)",
        isOptional: true);

    public static TextConfigOption FileFlags { get; } = new(
        "File Flags Override",
        "Override file flags with a hex value (Oblivion, Fallout 3/NV and Skyrim archives only)",
        isOptional: true);

    public IReadOnlyList<IConfigOption> Options { get; }

    public BSArchConfig() => Options = [
        Compression,
        SplitSize,
        FilterSets,
        ShareFiles,
        Multithreaded,
        ArchiveFlags,
        FileFlags,
    ];
}

/// <summary>
/// Integration for the BSArch tool, to create archives.
/// </summary>
public sealed class BSArch(IFileSystem fileSystem, ILogger logger, IGameReleaseContext gameReleaseContext, ConfigValues registrationConfigValues)
    : IArchiveCreator {
    public static IntegrationDescriptor StaticDescriptor { get; } = new(
        new Guid("8be01463-338c-483d-ad3f-aebbc3ce17c9"),
        "BSArch",
        "A tool for packing and unpacking bsa and ba2 archives.",
        "Archive Creator",
        typeof(IArchiveCreator),
        new BSArchRegistrationConfig(),
        new BSArchConfig(),
        [
            new NexusModsIntegrationSourceDescriptor {
                GameId = "newvegas",
                ModId = 64745,
            },
        ]
    );

    public IntegrationDescriptor Descriptor => StaticDescriptor;

    public async Task<IntegrationRunResult> CreateArchive(
        IDataSource dataSource,
        string targetArchivePath,
        ConfigValues config,
        CancellationToken token) {
        var sourceFolder = dataSource.Path;
        if (!fileSystem.Directory.Exists(sourceFolder)) {
            return new IntegrationRunResult(false, $"Source folder not found: {sourceFolder}");
        }

        var toolPath = registrationConfigValues.Get(BSArchRegistrationConfig.ToolPathOption);
        if (string.IsNullOrEmpty(toolPath) || !fileSystem.File.Exists(toolPath)) {
            return new IntegrationRunResult(false, $"BSArch executable not found at: {toolPath}");
        }

        var compression = config.Get<BSACompressionType>(BSArchConfig.Compression);
        var splitSize = config.TryGetStruct(BSArchConfig.SplitSize);
        var shareFiles = config.TryGetStruct(BSArchConfig.ShareFiles);
        var multithreaded = config.TryGetStruct(BSArchConfig.Multithreaded);
        var archiveFlags = config.TryGet(BSArchConfig.ArchiveFlags);
        var fileFlags = config.TryGet(BSArchConfig.FileFlags);
        var filterSetValues = config.TryGet(BSArchConfig.FilterSets);
        var filterSets = filterSetValues is null
            ? Array.Empty<string?>()
            : filterSetValues
                .Select(set => set.ConfigValues.Get(BSAFilterSetConfig.FileFilters))
                .ToArray();

        string BuildArguments(string targetPath, string? filters) {
            // Build the command line: BSArch.exe pack <source> <archive> [parameters]
            var arguments = $"pack \"{sourceFolder}\" \"{targetPath}\"";

            // Archive format flag.
            arguments += " -" + gameReleaseContext.Release switch {
                GameRelease.Oblivion => "tes4",
                GameRelease.SkyrimLE => "tes5",
                GameRelease.SkyrimSE => "sse",
                GameRelease.SkyrimVR => "sse",
                GameRelease.EnderalLE => "tes5",
                GameRelease.EnderalSE => "sse",
                GameRelease.Fallout4 => "fo4",
                GameRelease.SkyrimSEGog => "sse",
                GameRelease.Starfield => "sf1",
                GameRelease.Fallout4VR => "fo4",
                GameRelease.EnderalSEGog => "sse",
                GameRelease.Fallout3 => "fo3",
                GameRelease.FalloutNV => "fnv",
                _ => throw new InvalidOperationException($"Unsupported game release for BSArch: {gameReleaseContext.Release}"),
            };

            // Compression flag.
            if (compression != BSACompressionType.None) {
                arguments += compression == BSACompressionType.Default
                    ? " -z"
                    : $" -z:{CompressionType(compression)}";
            }

            // Split archives by N GB (0 disables splitting)
            if (splitSize.HasValue) {
                arguments += $" -split:{splitSize.Value}";
            }

            // File filters.
            if (!string.IsNullOrWhiteSpace(filters)) {
                arguments += $" -f:{filters}";
            }

            // Identical file sharing.
            if (shareFiles.HasValue) {
                arguments += shareFiles.Value ? " -share:yes" : " -share:no";
            }

            // Multithreaded processing.
            if (multithreaded.HasValue) {
                arguments += multithreaded.Value ? " -mt:yes" : " -mt:no";
            }

            // Archive and file flag overrides.
            if (!string.IsNullOrWhiteSpace(archiveFlags)) {
                arguments += $" -af:{archiveFlags}";
            }

            if (!string.IsNullOrWhiteSpace(fileFlags)) {
                arguments += $" -ff:{fileFlags}";
            }

            return arguments;
        }

        logger.Here().Information(
            "Creating archive(s): {Source} -> {Target} (compression={Compression}, split={Split}, filterSets={FilterSets}, share={Share}, mt={Mt})",
            sourceFolder,
            targetArchivePath,
            compression,
            splitSize,
            filterSets,
            shareFiles,
            multithreaded);

        try {
            if (filterSets.Length <= 1) {
                var arguments = BuildArguments(targetArchivePath, filterSets.FirstOrDefault());

                var (exitCode, output, error) = await ProcessRunner.RunProcessAsync(toolPath, arguments, token);

                if (exitCode != 0) {
                    logger.Here().Error(
                        "BSArch failed with exit code {ExitCode}\nOutput: {Output}\nError: {Error}",
                        exitCode,
                        output,
                        error);
                    return new IntegrationRunResult(false, $"BSArch failed with exit code {exitCode}: {output}\n{error}");
                }

                logger.Here().Information("Archive created: {Target}", targetArchivePath);
                return new IntegrationRunResult(true, "Archive created.");
            }

            return await PackFilterSets(toolPath, targetArchivePath, filterSets, BuildArguments, token);
        } catch (OperationCanceledException e) {
            logger.Here().Warning(e, "Archive creation was cancelled: {Target}", targetArchivePath);
            return new IntegrationRunResult(false, "Archive creation was cancelled.");
        } catch (Exception e) {
            logger.Here().Error(e, "Failed to create archive: {Target}", targetArchivePath);
            return new IntegrationRunResult(false, $"Failed to create archive: {e.Message}");
        }
    }

    /// <summary>
    /// Packs one archive per filter set.
    /// Each set is packed to a temporary archive so BSArch's own split numbering cannot collide between runs.
    /// Afterwards, all produced archives are renamed to the sequential numbering the target archive
    /// would have produced in a single run (first archive without number, numbering starts at 2).
    ///
    /// Example:
    /// Filter 1 [ "*.dds" ] produces 3 archives
    /// "archive~tmp1.bsa", "archive~tmp1_2.bsa", "archive~tmp1_3.bsa"
    /// Filter 2 [ "*.nif" ] produces 2 archives
    /// "archive~tmp2.bsa", "archive~tmp2_2.bsa"
    /// Final renaming produces:
    /// "archive.bsa", "archive2.bsa", "archive3.bsa", "archive4.bsa", "archive5.bsa"
    /// </summary>
    private async Task<IntegrationRunResult> PackFilterSets(
        string toolPath,
        string targetArchivePath,
        IReadOnlyList<string?> filterSets,
        Func<string, string?, string> buildArguments,
        CancellationToken token) {
        var targetDirectory = fileSystem.Path.GetDirectoryName(targetArchivePath);
        if (string.IsNullOrEmpty(targetDirectory)) {
            return new IntegrationRunResult(false, $"Invalid archive path: {targetArchivePath}");
        }

        var baseName = fileSystem.Path.GetFileNameWithoutExtension(targetArchivePath);
        var extension = fileSystem.Path.GetExtension(targetArchivePath);

        var packedArchives = new List<string>();
        try {
            for (var i = 0; i < filterSets.Count; i++) {
                // The trailing underscore keeps the temp prefixes of different sets unambiguous
                // (e.g. set 1 vs set 12) while BSArch appends split numbers before the extension.
                var tempBaseName = $"{baseName}~tmp{i + 1}_";
                var tempTargetPath = fileSystem.Path.Combine(targetDirectory, tempBaseName + extension);

                var arguments = buildArguments(tempTargetPath, filterSets[i]);
                var (exitCode, output, error) = await ProcessRunner.RunProcessAsync(toolPath, arguments, token);
                if (exitCode != 0) {
                    logger.Here().Error(
                        "BSArch failed for filter set {FilterSet} with exit code {ExitCode}\nOutput: {Output}\nError: {Error}",
                        i + 1,
                        exitCode,
                        output,
                        error);
                    return new IntegrationRunResult(false, $"BSArch failed with exit code {exitCode} for filter set {i + 1}: {output}\n{error}");
                }

                packedArchives.AddRange(CollectSplitArchives(targetDirectory, tempBaseName, extension));
            }

            // Rename to the final sequential numbering: the first archive has no number and
            // numbering starts at 2, matching BSArch's own split naming.
            var finalNames = new List<string>(packedArchives.Count);
            for (var index = 1; index <= packedArchives.Count; index++) {
                var finalFileName = GetArchiveName(baseName, index) + extension;
                var finalPath = fileSystem.Path.Combine(targetDirectory, finalFileName);
                fileSystem.File.Move(packedArchives[index - 1], finalPath, true);
                finalNames.Add(finalFileName);
            }

            logger.Here().Information("Created {Count} archives: {Archives}", finalNames.Count, string.Join(", ", finalNames));
            return new IntegrationRunResult(true, $"Created {finalNames.Count} archives:\n{string.Join("\n", finalNames)}");
        } finally {
            // Remove any temporary archives that were not renamed, e.g. after a failure.
            foreach (var tempFile in fileSystem.Directory.EnumerateFiles(targetDirectory, $"{baseName}~tmp*{extension}")) {
                fileSystem.File.Delete(tempFile);
            }
        }
    }

    /// <summary>Collects the split archives BSArch produced for the given temp base name, ordered by split number.</summary>
    private string[] CollectSplitArchives(string directory, string tempBaseName, string extension) {
        return fileSystem.Directory
            .EnumerateFiles(directory, $"{tempBaseName}*{extension}")
            .Select(path => (
                Path: path,
                Number: TryGetSplitNumber(fileSystem.Path.GetFileNameWithoutExtension(path), tempBaseName)))
            .Where(archive => archive.Number.HasValue)
            .OrderBy(archive => archive.Number)
            .Select(archive => archive.Path)
            .ToArray();
    }

    /// <summary>
    /// Returns the archive name (without extension) for the given 1-based index, following the
    /// BSArch numbering scheme: the first archive has no number, numbering starts at 2.
    /// </summary>
    private static string GetArchiveName(string baseName, int index) {
        if (index < 1) throw new ArgumentOutOfRangeException(nameof(index), index, "Archive index is 1-based.");

        return index == 1 ? baseName : $"{baseName}{index}";
    }

    /// <summary>
    /// Parses the split number from an archive file name produced by BSArch for the given base
    /// name. A missing number is split 1; BSArch never emits a "1" suffix, so such names are
    /// rejected. Returns null when the name does not belong to the base name or is invalid.
    /// </summary>
    private static int? TryGetSplitNumber(string fileNameWithoutExtension, string baseName) {
        if (!fileNameWithoutExtension.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)) return null;

        var suffix = fileNameWithoutExtension[baseName.Length..];
        if (suffix.Length == 0) return 1;
        if (!int.TryParse(suffix, out var number)) return null;

        return number == 1 ? null : number;
    }

    private static string CompressionType(BSACompressionType compression) {
        return compression switch {
            BSACompressionType.ZLIB => "zlib",
            BSACompressionType.LZ4 => "lz4",
            BSACompressionType.LZ4_F => "lz4f",
            _ => throw new ArgumentOutOfRangeException(nameof(compression), compression, null),
        };
    }
}
