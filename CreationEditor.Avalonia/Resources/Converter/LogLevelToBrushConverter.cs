using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Serilog.Events;
namespace CreationEditor.Avalonia.Converter;

public sealed partial class LogLevelToBrushConverter : AvaloniaObject, IValueConverter {
    [GeneratedStyledProperty] public partial IBrush? VerboseBrush { get; set; }
    [GeneratedStyledProperty] public partial IBrush? DebugBrush { get; set; }
    [GeneratedStyledProperty] public partial IBrush? MessageBrush { get; set; }
    [GeneratedStyledProperty] public partial IBrush? WarningBrush { get; set; }
    [GeneratedStyledProperty] public partial IBrush? ErrorBrush { get; set; }
    [GeneratedStyledProperty] public partial IBrush? FatalBrush { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) {
        if (!EnumExtension.TryParse<LogEventLevel>(value, out var level)) return null;

        return level switch {
            LogEventLevel.Verbose => VerboseBrush,
            LogEventLevel.Debug => DebugBrush,
            LogEventLevel.Information => MessageBrush,
            LogEventLevel.Warning => WarningBrush,
            LogEventLevel.Error => ErrorBrush,
            LogEventLevel.Fatal => FatalBrush,
            _ => null,
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new InvalidOperationException();
}
