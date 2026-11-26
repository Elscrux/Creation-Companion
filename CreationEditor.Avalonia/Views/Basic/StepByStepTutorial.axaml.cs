using Avalonia;
namespace CreationEditor.Avalonia.Views.Basic;

public partial class StepByStepTutorial : IconHeaderedControl {
    [GeneratedStyledProperty] public partial IList<string> Steps { get; set; }
}
