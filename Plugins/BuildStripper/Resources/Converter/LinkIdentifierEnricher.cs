using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using BuildStripper.Models;
using Mutagen.Bethesda.Plugins.Cache;
namespace BuildStripper.Resources.Converter;

public sealed partial class LinkIdentifierEnricher : AvaloniaObject, IValueConverter {
    [GeneratedStyledProperty] public partial ILinkCache LinkCache { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) {
        return value switch {
            FormLinkIdentifier formLink => LinkCache.TryResolveIdentifier(formLink.FormLink, out var editorId)
                ? editorId is null
                    ? formLink
                    : editorId + " " + formLink.FormLink
                : formLink.ToString(),
            AssetLinkIdentifier asset => asset.ToString(),
            _ => (object?) null,
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new InvalidOperationException();
}
