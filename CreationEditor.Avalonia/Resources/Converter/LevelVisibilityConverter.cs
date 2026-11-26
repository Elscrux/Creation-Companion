using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Serilog.Events;
namespace CreationEditor.Avalonia.Converter;

public sealed partial class LevelVisibilityConverter : AvaloniaObject, IValueConverter {
    [GeneratedStyledProperty] public partial Dictionary<LogEventLevel, bool> LevelsVisibility { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) {
        if (!EnumExtension.TryParse<LogEventLevel>(value, out var level)) return null;

        return LevelsVisibility.TryGetValue(level, out var visibility) && visibility;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new InvalidOperationException();
}
