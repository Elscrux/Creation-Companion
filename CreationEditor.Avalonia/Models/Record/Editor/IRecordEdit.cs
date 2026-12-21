namespace CreationEditor.Avalonia.Models.Record.Editor;

/// <summary>
/// An editable object that raises reversible edits, e.g. a subrecord wrapper inside an editable record.
/// Owning records bubble the edits of their edit sources into their own edit stream.
/// </summary>
public interface IRecordEditSource {
    /// <summary>
    /// Raised for every reversible change of the object or one of its lists.
    /// </summary>
    event Action<IRecordEdit>? EditRecorded;
}

/// <summary>
/// A reversible change of an editable record or one of its lists.
/// Raised by editable records so external logic, e.g. an edit journal, can record and replay it.
/// </summary>
public interface IRecordEdit {
    /// <summary>Id of the changed field, usually the property name.</summary>
    string FieldId { get; }

    /// <summary>
    /// Records this edit into the given journal.
    /// </summary>
    void RecordInto(IEditJournal journal) => RecordInto(journal, FieldId);

    /// <summary>
    /// Records this edit into the given journal under the given field id, e.g. prefixed by an owner.
    /// </summary>
    void RecordInto(IEditJournal journal, string fieldId);
}

/// <summary>
/// An edit of a sub item of a record, prefixed with the owning field and item index for unique
/// journal ids. Recording replays the inner edit under the prefixed id.
/// </summary>
/// <param name="Prefix">Prefix for the field id, e.g. <c>Conditions[0].</c></param>
/// <param name="Inner">The edit of the sub item</param>
public sealed record PrefixedRecordEdit(string Prefix, IRecordEdit Inner) : IRecordEdit {
    public string FieldId => Prefix + Inner.FieldId;

    public void RecordInto(IEditJournal journal) => RecordInto(journal, FieldId);

    public void RecordInto(IEditJournal journal, string fieldId) => Inner.RecordInto(journal, fieldId);
}

/// <summary>A field value change that can be reapplied in both directions.</summary>
/// <param name="FieldId">Id of the changed field, usually the property name</param>
/// <param name="OldValue">Value of the field before the change</param>
/// <param name="NewValue">Value of the field after the change</param>
/// <param name="Apply">Callback that sets the field to the given value</param>
public sealed record FieldRecordEdit<T>(string FieldId, T OldValue, T NewValue, Action<T> Apply) : IRecordEdit {
    public void RecordInto(IEditJournal journal) => RecordInto(journal, FieldId);

    public void RecordInto(IEditJournal journal, string fieldId) => journal.Record(fieldId, OldValue, NewValue, Apply);
}

/// <summary>A list operation that can be reapplied in both directions.</summary>
/// <param name="FieldId">Id of the changed list, usually the property name</param>
/// <param name="Undo">Callback that reverts the operation</param>
/// <param name="Redo">Callback that reapplies the operation</param>
public sealed record ListRecordEdit(string FieldId, Action Undo, Action Redo) : IRecordEdit {
    public void RecordInto(IEditJournal journal) => RecordInto(journal, FieldId);

    public void RecordInto(IEditJournal journal, string fieldId) => journal.RecordOperation(fieldId, Undo, Redo);
}

/// <summary>
/// A list was bulk replaced or cleared. The previous contents are not recoverable from the change,
/// so receiving journals truncate their history at this point.
/// </summary>
/// <param name="FieldId">Id of the changed list, usually the property name</param>
public sealed record ListResetRecordEdit(string FieldId) : IRecordEdit {
    public void RecordInto(IEditJournal journal) => RecordInto(journal, FieldId);

    public void RecordInto(IEditJournal journal, string fieldId) => journal.Clear();
}
