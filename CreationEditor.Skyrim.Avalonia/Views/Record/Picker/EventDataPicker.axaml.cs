using System.Collections.ObjectModel;
using Avalonia;
using CreationEditor.Avalonia.Views;
using CreationEditor.Skyrim.Definitions;
using Mutagen.Bethesda.Skyrim;
using ReactiveUI.Primitives;
namespace CreationEditor.Skyrim.Avalonia.Views.Record.Picker;

public partial class EventDataPicker : ActivatableUserControl {
    [GeneratedStyledProperty] public partial Enum? EventMember { get; set; }
    [GeneratedStyledProperty] public partial IQuestGetter? Quest { get; set; }
    [GeneratedStyledProperty] public partial ReadOnlyObservableCollection<Enum> EventMembers { get; set; }

    public EventDataPicker() {
        InitializeComponent();
    }

    protected override void WhenActivated() {
        var eventObservable = this.WhenAnyValue(x => x.Quest)
            .Select(quest => {
                if (quest?.Event is null) return null;

                var eventType = quest.Event.Value.TypeInt;
                return SkyrimDefinitions.StoryManagerEvents.FirstOrDefault(@event => @event.Type == eventType);
            });

        // Populate the list of event members with the members of the currently selected event in the context
        EventMembers = eventObservable
            .Select(storyManagerEvent => storyManagerEvent is null ? [] : storyManagerEvent.ReferenceEnums)
            .ToObservableCollection(ActivatedDisposable);

        // Force the event member to be the right type when the list of event members changes
        this.WhenAnyValue(x => x.EventMembers)
            .DistinctUntilChanged()
            .UpdateWhenCollectionChanges(EventMembers)
            .SubscribePrimitives(eventMembers => {
                // Force convert the event member to the right enum type
                if (EventMember is null) {
                    // Use the first value in the list in case the event member is null
                    EventMember = eventMembers.FirstOrDefault();
                } else if (eventMembers.Any()) {
                    EventMember = EventMember.ToEnum(eventMembers[0].GetType());
                } else {
                    EventMember = GetEventDataConditionData.EventMember.None;
                }
            })
            .DisposeWith(ActivatedDisposable);
    }
}
