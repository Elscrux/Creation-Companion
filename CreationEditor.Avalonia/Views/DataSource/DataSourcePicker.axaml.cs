using Avalonia.Input;
using CreationEditor.Avalonia.ViewModels.DataSource;
using FluentAvalonia.UI.Controls;
using ReactiveUI.Avalonia;
namespace CreationEditor.Avalonia.Views.DataSource;

public partial class DataSourcePicker : ReactiveUserControl<IDataSourcePickerVM> {
    public DataSourcePicker() {
        InitializeComponent();
    }

    public DataSourcePicker(IDataSourcePickerVM vm) : this() => DataContext = vm;

    private void InputElement_OnPointerWheelChanged(object? sender, PointerWheelEventArgs e) {
        if (sender is not FAComboBox dataSourcesComboBox) return;
        if (dataSourcesComboBox is { IsFocused: false, IsKeyboardFocusWithin: false }) return;

        // Handle scroll gesture to navigate through data sources 
        var selectedIndex = dataSourcesComboBox.SelectedIndex;
        if (selectedIndex < 0) return;

        var direction = e.Delta.Y > 0 ? -1 : 1;
        var newIndex = selectedIndex + direction;
        if (newIndex < 0) newIndex = 0;
        if (newIndex >= dataSourcesComboBox.ItemCount) newIndex = dataSourcesComboBox.ItemCount - 1;

        dataSourcesComboBox.SelectedIndex = newIndex;
    }
}
