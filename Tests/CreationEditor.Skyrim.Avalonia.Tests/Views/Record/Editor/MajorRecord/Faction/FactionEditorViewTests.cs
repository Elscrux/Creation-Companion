using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CreationEditor.Avalonia.Services.Actions;
using CreationEditor.Avalonia.Services.Analyzer;
using CreationEditor.Avalonia.Services.Record.Editor;
using CreationEditor.Avalonia.ViewModels.Record.Editor;
using CreationEditor.Services.Analyzer;
using CreationEditor.Services.DataSource;
using CreationEditor.Services.Environment;
using CreationEditor.Services.Mutagen.Record;
using CreationEditor.Services.Mutagen.References;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.MajorRecord;
using CreationEditor.Skyrim.Avalonia.Models.Record.Editor.Subrecord;
using CreationEditor.Skyrim.Avalonia.Services.Record.Editor;
using CreationEditor.Skyrim.Avalonia.ViewModels.Record.Editor.MajorRecord.Faction;
using CreationEditor.Skyrim.Avalonia.Views.Record.Editor.MajorRecord.Faction;
using FluentAvalonia.Styling;
using FluentAvalonia.UI.Controls;
using Mutagen.Bethesda.Analyzers.Reporting.Handlers;
using Mutagen.Bethesda.Assets;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Assets;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives.Signals;
using Xunit;
using RecordModPair = (Mutagen.Bethesda.Plugins.Records.IMajorRecordGetter Record, Mutagen.Bethesda.Plugins.Records.IModGetter Mod);
namespace CreationEditor.Skyrim.Avalonia.Tests.Views.Record.Editor.MajorRecord;

/// <summary>
/// End to end test of the faction editor view: the real view with the real session is used while
/// the record is edited, undone and redone. No journal entry may appear besides the user edits.
/// </summary>
public sealed class FactionEditorViewTests {
    private sealed class StubRecordController : IRecordController {
        public ILinkCacheProvider LinkCacheProvider => null!;
        public JoinedObservable<RecordModPair> RecordChangedDiff => throw new NotSupportedException();
        public IObservable<IMajorRecordGetter> RecordInActiveModChanged => new Signal<IMajorRecordGetter>();
        public IObservable<RecordModPair> RecordChanged => new Signal<RecordModPair>();
        public IObservable<RecordModPair> WinningRecordChanged => new Signal<RecordModPair>();
        public IObservable<IMajorRecordGetter> RecordInActiveModCreated => new Signal<IMajorRecordGetter>();
        public IObservable<RecordModPair> RecordCreated => new Signal<RecordModPair>();
        public IObservable<IMajorRecordGetter> RecordInActiveModDeleted => new Signal<IMajorRecordGetter>();
        public IObservable<RecordModPair> RecordDeleted => new Signal<RecordModPair>();
        public IObservable<RecordModPair> WinningRecordDeleted => new Signal<RecordModPair>();

        public IMajorRecord CreateRecord(Type type) => throw new NotSupportedException();
        public IMajorRecord CreateRecord(Type type, IMod mod) => throw new NotSupportedException();
        public TMajorRecord CreateRecord<TMajorRecord, TMajorRecordGetter>()
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public TMajorRecord CreateRecord<TMajorRecord, TMajorRecordGetter>(IMod mod)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public IMajorRecord CreateRecord(IMajorRecord record) => throw new NotSupportedException();
        public IMajorRecord CreateRecord(IMajorRecord record, IMod mod) => throw new NotSupportedException();
        public IMajorRecord DuplicateRecord(IMajorRecordGetter record) => throw new NotSupportedException();
        public IMajorRecord DuplicateRecord(IMajorRecordGetter record, IMod mod) => throw new NotSupportedException();
        public TMajorRecord DuplicateRecord<TMajorRecord, TMajorRecordGetter>(TMajorRecordGetter record)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public TMajorRecord DuplicateRecord<TMajorRecord, TMajorRecordGetter>(TMajorRecordGetter record, IMod mod)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public void DeleteRecord(IMajorRecordGetter record) => throw new NotSupportedException();
        public void DeleteRecord(IMajorRecordGetter record, IMod mod) => throw new NotSupportedException();
        public void DeleteRecord<TMajorRecord, TMajorRecordGetter>(TMajorRecordGetter record)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter, IMajorRecordQueryable
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public void DeleteRecord<TMajorRecord, TMajorRecordGetter>(TMajorRecordGetter record, IMod mod)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter, IMajorRecordQueryable
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public IMajorRecord GetOrAddOverride(IFormLinkIdentifier record) => throw new NotSupportedException();
        public IMajorRecord GetOrAddOverride(IFormLinkIdentifier record, IMod mod) => throw new NotSupportedException();
        public IMajorRecord GetOrAddOverride(IMajorRecordGetter record) => throw new NotSupportedException();
        public IMajorRecord GetOrAddOverride(IMajorRecordGetter record, IMod mod) => throw new NotSupportedException();
        public TMajorRecord GetOrAddOverride<TMajorRecord, TMajorRecordGetter>(TMajorRecordGetter record)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter, IMajorRecordQueryable
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public TMajorRecord GetOrAddOverride<TMajorRecord, TMajorRecordGetter>(TMajorRecordGetter record, IMod mod)
            where TMajorRecord : class, IMajorRecord, TMajorRecordGetter, IMajorRecordQueryable
            where TMajorRecordGetter : class, IMajorRecordGetter => throw new NotSupportedException();
        public IReadOnlyList<IMajorRecord> InjectRecords(
            IReadOnlyList<IMajorRecordGetter> records,
            IModGetter injectionTarget,
            IMod newRecordMod,
            IMod editMod,
            Func<IFormLinkIdentifier, IEnumerable<IFormLinkIdentifier>> referenceGetter,
            Func<IMajorRecordGetter, string?> editorIdMapper,
            bool forceDelete = false) => throw new NotSupportedException();
        public bool MarkForDeletion(IMajorRecordGetter record, IMod mod, IReferenceService referenceService, bool forceDelete = false) =>
            throw new NotSupportedException();
        public bool MarkForDeletion(IMajorRecordGetter record, IMod mod, Func<IEnumerable<IFormLinkIdentifier>> referenceGetter, bool forceDelete = false) =>
            throw new NotSupportedException();
        public void RemapReferences(IReferencedRecord record, IMajorRecordGetter remappingRecord) => throw new NotSupportedException();
        public void RemapReferences(IMajorRecordGetter record, IEnumerable<IFormLinkIdentifier> references, IMajorRecordGetter remappingRecord) =>
            throw new NotSupportedException();
        public void RegisterUpdate(IMajorRecord record, Action updateAction) => updateAction();
        public void RegisterUpdate(IMajorRecord record, IMod mod, Action updateAction) => updateAction();
    }

    private sealed class StubLinkCacheProvider : ILinkCacheProvider {
        public ILinkCache LinkCache => new[] { (ISkyrimModGetter) _mod }.ToImmutableLinkCache();
        public IObservable<ILinkCache> LinkCacheChanged => new Signal<ILinkCache>();
        private readonly SkyrimMod _mod;
        public StubLinkCacheProvider(SkyrimMod mod) => _mod = mod;
    }

    private sealed class StubAnalyzerRunner : IRecordAnalyzerRunner {
        public async IAsyncEnumerable<AnalyzerResult> AnalyzeRecord(
            IMajorRecordGetter record,
            [EnumeratorCancellation] CancellationToken cancellationToken = default) {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class StubReferenceService : IReferenceService {
        public bool IsLoadingCurrently => false;
        public bool IsLoadingAssetReferencesCurrently => false;
        public bool IsLoadingRecordReferencesCurrently => false;
        public IObservable<bool> IsLoading => new Signal<bool>();
        public IObservable<bool> IsLoadingAssetReferences => new Signal<bool>();
        public IObservable<bool> IsLoadingRecordReferences => new Signal<bool>();
        public IDisposable GetReferencedAsset(IAssetLinkGetter asset, out IReferencedAsset referencedAsset) {
            referencedAsset = null!;
            throw new NotSupportedException();
        }
        public IDisposable GetReferencedRecord<TMajorRecordGetter>(TMajorRecordGetter record, out IReferencedRecord<TMajorRecordGetter> outReferencedRecord)
            where TMajorRecordGetter : IMajorRecordGetter {
            outReferencedRecord = null!;
            throw new NotSupportedException();
        }
        public IEnumerable<IFormLinkIdentifier> GetRecordReferences(IFormLinkIdentifier formLink) => throw new NotSupportedException();
        public IEnumerable<IFormLinkIdentifier> GetRecordReferences(IAssetLinkGetter assetLink) => throw new NotSupportedException();
        public IEnumerable<DataRelativePath> GetAssetReferences(IFormLinkIdentifier formLink) => throw new NotSupportedException();
        public IEnumerable<DataRelativePath> GetAssetReferences(IAssetLinkGetter assetLink) => throw new NotSupportedException();
        public IEnumerable<string> GetMissingRecordLinks(DataSourceFileLink fileFileLink) => throw new NotSupportedException();
        public IEnumerable<IAssetLinkGetter> GetAssetLinks(DataSourceFileLink fileFileLink) => throw new NotSupportedException();
        public IEnumerable<IAssetLinkGetter> GetAssetLinks(IMajorRecordGetter record, IModGetter? mod = null) => throw new NotSupportedException();
        public IEnumerable<IFormLinkIdentifier> GetRecordLinks(DataSourceFileLink fileFileLink) => throw new NotSupportedException();
        public IEnumerable<IFormLinkIdentifier> GetRecordLinks(IMajorRecordGetter record, IModGetter? mod = null) => throw new NotSupportedException();
        public int GetReferenceCount(IAssetLink assetLink) => throw new NotSupportedException();
        public int GetReferenceCount(IFormLinkIdentifier formLink) => throw new NotSupportedException();
    }

    private sealed class StubContextMenuProvider : IContextMenuProvider {
        public IEnumerable<Control> GetMenuItems(SelectedListContext context) => throw new NotSupportedException();
        public void ExecutePrimary(SelectedListContext context) => throw new NotSupportedException();
        public void TryToExecuteHotkey(KeyGesture keyGesture, Func<SelectedListContext> contextFactory) => throw new NotSupportedException();
    }

    [AvaloniaFact]
    public void VendorTab_UndoRedoCycle_KeepsJournalClean() {
        var mod = new SkyrimMod(ModKey.FromName("TestMod", ModType.Plugin), SkyrimRelease.SkyrimSE);
        var faction = new Mutagen.Bethesda.Skyrim.Faction(mod) {
            EditorID = "TestFaction",
            Flags = Mutagen.Bethesda.Skyrim.Faction.FactionFlag.Vendor,
            Conditions = [new ConditionFloat { Data = new GetIsIDConditionData(), ComparisonValue = 1 }],
            VendorValues = new VendorValues { Radius = 0, StartHour = 8, EndHour = 20 },
        };

        var recordController = new StubRecordController();
        var linkCacheProvider = new StubLinkCacheProvider(mod);
        var analyzerPanelFactory = new Func<IRecordEditorSession, RecordAnalyzerPanelVM>(session =>
            new RecordAnalyzerPanelVM(
                session,
                new StubAnalyzerRunner(),
                new AnalyzerResultInfoFactory(),
                linkCacheProvider,
                new FormattedTopicFormatter(),
                new StubReferenceService(),
                new StubContextMenuProvider()));
        var vm = new FactionEditorVM(
            faction,
            (record, toEditable, toRecord) => new RecordEditorSession<EditableFaction, Mutagen.Bethesda.Skyrim.Faction, IFactionGetter>(
                record,
                toEditable,
                toRecord,
                recordController,
                linkCacheProvider),
            new ConditionCopyPasteController(),
            analyzerPanelFactory);

        var view = new FactionEditorView(vm);
        var window = new Window {
            Width = 1000,
            Height = 800,
            Styles = { new FluentAvaloniaTheme() },
        };
        window.Show();

        // The FACommandBar template crashes in headless mode without a full app, it is not relevant here.
        // Attach the view first so its visual tree is rooted, then hide the command bar before the layout pass.
        window.Content = view;
        foreach (var commandBar in view.GetVisualDescendants().OfType<FACommandBar>().ToList()) {
            commandBar.IsVisible = false;
        }

        Dispatcher.UIThread.RunJobs();

        var journal = vm.Core.Journal;
        Assert.False(journal.CanUndo, "a spurious edit was recorded while opening the editor");

        // Open the vendor tab
        var tabControl = view.GetVisualDescendants().OfType<TabControl>().Single();
        var edits = new List<string>();
        vm.Core.EditableRecord.EditRecorded += edit => edits.Add($"{edit.GetType().Name}:{edit.FieldId}");
        tabControl.SelectedIndex = 3;
        Dispatcher.UIThread.RunJobs();
        Assert.True(journal.CanUndo == false, $"spurious edit on vendor tab open: {string.Join(", ", edits)}");

        // User edits: add a condition, change vendor radius, uncheck vendor
        vm.Core.EditableRecord.Conditions.Add(new EditableCondition(new ConditionFloat {
            Data = new GetIsIDConditionData(),
            ComparisonValue = 2,
        }));
        vm.Core.EditableRecord.VendorValues.Radius = 100;
        vm.Core.EditableRecord.Vendor = false;
        Dispatcher.UIThread.RunJobs();

        // Undo and redo the full cycle through the session commands
        vm.Core.UndoCommand.Execute().Subscribe();
        vm.Core.UndoCommand.Execute().Subscribe();
        vm.Core.UndoCommand.Execute().Subscribe();
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.Core.EditableRecord.Vendor);
        Assert.Equal(1, vm.Core.EditableRecord.Conditions.Count);

        vm.Core.RedoCommand.Execute().Subscribe();
        Dispatcher.UIThread.RunJobs();
        Assert.True(journal.CanRedo, "redo stack died after redoing the condition add");

        vm.Core.RedoCommand.Execute().Subscribe();
        Dispatcher.UIThread.RunJobs();
        Assert.True(journal.CanRedo, "redo stack died after redoing the radius edit");

        vm.Core.RedoCommand.Execute().Subscribe();
        Dispatcher.UIThread.RunJobs();
        Assert.False(journal.CanRedo);
        Assert.False(vm.Core.EditableRecord.Vendor);
        Assert.Equal(2, vm.Core.EditableRecord.Conditions.Count);
        Assert.Equal(100, vm.Core.EditableRecord.VendorValues.Radius);

        // A spurious entry on top of the undo stack would block the vendor flag from being reverted
        vm.Core.UndoCommand.Execute().Subscribe();
        Dispatcher.UIThread.RunJobs();
        Assert.True(vm.Core.EditableRecord.Vendor, "a spurious journal entry was recorded");
    }
}
