namespace CreationEditor.Avalonia.Models.Record.Editor;

/// <summary>
/// Marks a partial editable record class for source generation.
/// The generator emits notifying property overrides, flag properties, form link properties,
/// list wrappers, and a complete CopyTo for the given Mutagen record type.
/// </summary>
/// <param name="recordType">Mutagen record type the editable class is based on</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class GenerateRecordEditorAttribute(Type recordType) : Attribute {
    public Type RecordType { get; } = recordType;
}

/// <summary>
/// Marks a partial property of an editable class for source generation of its implementation.
/// The hand-written partial only declares the property, the generator implements it as a field backed
/// property that records every change through the class's OnEditablePropertyChanged method.
/// Use inside editable records and edit sources, e.g. for flattened views of a polymorphic subrecord.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class GenerateJournalingPropertyAttribute : Attribute;
