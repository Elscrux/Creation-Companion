namespace CreationEditor.Avalonia.Models.Record.Editor;

/// <summary>
/// Marks a transient string property of a record editor view model that mirrors a translated string
/// field of the editable record. The generator emits the wiring that keeps the mirror in sync with
/// the record and the global string language, commits pending mirror edits before a language switch,
/// and writes mirror edits back through the record's journaling language-aware setter.
/// The view model calls the generated InitializeStringMirrors method in its constructor.
/// </summary>
/// <param name="sessionProperty">Name of the view model property exposing the record editor session</param>
/// <param name="fieldName">Name of the editable record field, defaults to the annotated property name</param>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class GenerateStringMirrorAttribute(string sessionProperty = "Session", string? fieldName = null) : Attribute {
    public string SessionProperty { get; } = sessionProperty;
    public string? FieldName { get; } = fieldName;
}
