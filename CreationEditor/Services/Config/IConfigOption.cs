namespace CreationEditor.Services.Config;

public interface IConfigOption {
    string Name { get; }
    string? Description { get; }
    bool IsOptional { get; }

    /// <summary>
    /// Whether an optional option is enabled (active) by default.
    /// Ignored for non-optional options, which are always active.
    /// </summary>
    bool IsOptionalInitiallyActive { get; }
    object DefaultObjectValue { get; }
    Type ValueType { get; }
}

public interface IConfigOption<T> : IConfigOption {
    T DefaultValue { get; }
    Func<T, ConfigOptionValidationError?>? Validate { get; }
}
