namespace CreationEditor.Services.Config.Options;

public sealed class FolderConfigOption(
    string name,
    string? description = null,
    string? defaultValue = null,
    bool isOptional = false,
    bool isOptionalInitiallyActive = false,
    Func<string, ConfigOptionValidationError?>? validate = null,
    IReadOnlyList<AutoDetectPath>? autoDetectPaths = null) : IConfigOption<string> {
    public string Name { get; } = name;
    public string? Description { get; } = description;
    public bool IsOptional { get; } = isOptional;
    public bool IsOptionalInitiallyActive { get; } = isOptionalInitiallyActive;
    public string DefaultValue { get; } = defaultValue ?? string.Empty;
    public object DefaultObjectValue => DefaultValue;
    public Type ValueType => typeof(string);
    public Func<string, ConfigOptionValidationError?>? Validate { get; } = validate;

    /// <summary>
    /// Path candidates used to auto-detect the value when it is not set to something else
    /// already, each rooted in a base directory (game, data or application).
    /// </summary>
    public IReadOnlyList<AutoDetectPath>? AutoDetectPaths { get; } = autoDetectPaths;
}
