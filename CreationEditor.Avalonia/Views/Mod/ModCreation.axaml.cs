using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CreationEditor.Avalonia.Constants;
using CreationEditor.Avalonia.ViewModels.Mod;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.Mod;

public partial class ModCreation : ReactiveUserControl<ModCreationVM> {

    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool ShowAddButton { get; set; }

    public ModCreation() {
        InitializeComponent();
    }

    public ModCreation(ModCreationVM viewModel) : this() => ViewModel = viewModel;

    private async void AddButton_Click(object sender, RoutedEventArgs e) => await Add();

    private async void TextBox_OnKeyUp(object? sender, KeyEventArgs e) {
        if (e.Key == Key.Enter) {
            await Add();
        }
    }

    private async Task Add() {
        try {
            if (ViewModel is null) return;

            Popup.IsOpen = false;
            Popup.Child = new Border {
                Child = new TextBlock {
                    Text = ViewModel.NewModKey + " added",
                    Margin = new Thickness(10),
                },
                Background = StandardBrushes.BackgroundBrush,
                CornerRadius = new CornerRadius(10),
                Margin = new Thickness(5),
            };
            Popup.IsLightDismissEnabled = false;
            Popup.IsOpen = true;

            // TODO await ViewModel.CreateModCommand.Execute();

            await Task.Delay(TimeSpan.FromSeconds(3));

            Popup.IsOpen = false;
            Popup.Child = null;
        } catch (Exception e) {
            ViewModel?.Logger.Here().Error(e, "Failed to create mod");
        }
    }
}
