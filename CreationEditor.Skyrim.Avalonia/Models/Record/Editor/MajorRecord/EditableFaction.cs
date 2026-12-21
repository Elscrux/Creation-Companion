using CreationEditor.Avalonia.Models.Mod.Editor;
using CreationEditor.Avalonia.Models.Record.Editor;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using DynamicData.Binding;
using Mutagen.Bethesda.Skyrim;
using Noggog;
namespace CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;

[GenerateRecordEditor(typeof(Faction))]
public sealed partial class EditableFaction : Faction, IEditableRecord<Faction> {
    public new ObservableCollectionExtended<EditableRelation> Relations { get; set; } = [];
    public new ObservableCollectionExtended<EditableRank> Ranks { get; set; } = [];
    public new ObservableCollectionExtended<EditableCondition> Conditions { get; set; } = [];

    public bool CrimeGoldUseDefaults {
        get => (Flags & FactionFlag.CrimeGoldUseDefaults) != 0;
        set {
            var oldValue = Flags;
            Flags = Flags.SetFlag(FactionFlag.CrimeGoldUseDefaults, value);
            if (value) {
                CrimeValues = new EditableCrimeValues(GetDefaultCrimeValues());
            }

            OnEditablePropertyChanged(nameof(CrimeGoldUseDefaults), oldValue, Flags, v => Flags = v);
        }
    }

    partial void AfterLoaded(IFactionGetter source) {
        Relations = [
            .. source.Relations.Select(r => new EditableRelation {
                Reaction = r.Reaction,
                TargetFormKey = r.Target.FormKey,
            }),
        ];

        Ranks = [.. source.Ranks.Select(r => new EditableRank(r))];
        CrimeValues ??= new EditableCrimeValues(GetDefaultCrimeValues());
        Conditions = source.Conditions is null
            ? []
            : [.. source.Conditions.Select(c => new EditableCondition(c))];
    }

    partial void OnCopyTo(Faction record) {
        record.Relations.ReplaceWith(Relations
            .Where(r => !r.TargetFormKey.IsNull)
            .Select(r => r.ToRelation()));

        record.Ranks.ReplaceWith(Ranks.Select((r, i) => r.ToRank((uint) i)));

        record.CrimeValues = record.Flags.HasFlag(FactionFlag.TrackCrime)
            ? CrimeGoldUseDefaults
                ? GetDefaultCrimeValues()
                : CrimeValues
            : null;

        record.VendorValues = record.Flags.HasFlag(FactionFlag.Vendor) ? VendorValues : null;
        record.VendorLocation = record.Flags.HasFlag(FactionFlag.Vendor) ? VendorLocation : null;
        record.Conditions = Conditions.Select(c => c.ToCondition()).ToExtendedList();
    }

    private CrimeValues GetDefaultCrimeValues() => new() {
        Arrest = CrimeValues?.Arrest ?? false,
        AttackOnSight = CrimeValues?.AttackOnSight ?? false,
        Murder = 1000,
        Assault = 40,
        Pickpocket = 25,
        Trespass = 5,
        StealMult = 0.5f,
        Escape = 100,
        Werewolf = 1000,
    };
}
