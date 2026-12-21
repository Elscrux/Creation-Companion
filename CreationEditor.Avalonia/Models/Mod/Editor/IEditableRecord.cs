using System.ComponentModel;
using CreationEditor.Avalonia.Models.Record.Editor;
using Mutagen.Bethesda.Plugins.Records;
namespace CreationEditor.Avalonia.Models.Mod.Editor;

public interface IEditableRecord<TMajorRecord> : IMajorRecord, INotifyPropertyChanged
    where TMajorRecord : class, IMajorRecord {
    /// <summary>
    /// Raised for every reversible change of the record or one of its lists.
    /// </summary>
    event Action<IRecordEdit>? EditRecorded;

    /// <summary>
    /// Raises PropertyChanged for the given field, e.g. after an edit was reverted or redone.
    /// </summary>
    /// <param name="fieldId">Id of the changed field, usually the property name</param>
    void RaiseFieldChanged(string fieldId);

    void CopyTo(TMajorRecord record);
}
