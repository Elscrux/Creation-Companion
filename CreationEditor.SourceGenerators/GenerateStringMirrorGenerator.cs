using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
namespace CreationEditor.SourceGenerators;

[Generator]
public sealed class GenerateStringMirrorGenerator : IIncrementalGenerator {
    public const string AttributeMetadataName = "CreationEditor.Avalonia.Models.Record.Editor.GenerateStringMirrorAttribute";

    private static readonly DiagnosticDescriptor GenerationError = new(
        "CREGEN010",
        "String mirror generation failed",
        "Generation of string mirror for {0} failed: {1}",
        "CreationEditor.SourceGenerators",
        DiagnosticSeverity.Error,
        true);

    private sealed class StringMirrorProperty(string propertyName, string fieldName, string sessionProperty) {
        public string PropertyName { get; } = propertyName;
        public string FieldName { get; } = fieldName;
        public string SessionProperty { get; } = sessionProperty;
    }

    private sealed class StringMirrorTarget(
        string @namespace,
        string className,
        StringMirrorProperty property,
        string? error,
        Location location) {
        public string Namespace { get; } = @namespace;
        public string ClassName { get; } = className;
        public StringMirrorProperty Property { get; } = property;
        public string? Error { get; } = error;
        public Location Location { get; } = location;
    }

    private sealed class StringMirrorType(
        string @namespace,
        string className,
        List<StringMirrorProperty> properties) {
        public string Namespace { get; } = @namespace;
        public string ClassName { get; } = className;
        public List<StringMirrorProperty> Properties { get; } = properties;
    }

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var targets = context.SyntaxProvider.ForAttributeWithMetadataName(
            AttributeMetadataName,
            static (node, _) => node is PropertyDeclarationSyntax,
            static (ctx, _) => CreateTarget(ctx));

        var collected = targets
            .Where(static x => x is not null)
            .Select(static (x, _) => x!)
            .Collect();

        var diagnostics = collected.Select(static (items, _) => items
            .Where(x => x.Error is not null)
            .Select(x => Diagnostic.Create(GenerationError, x.Location, x.Property.PropertyName, x.Error))
            .ToImmutableArray());

        context.RegisterSourceOutput(
            diagnostics,
            static (ctx, items) => {
                foreach (var diagnostic in items) {
                    ctx.ReportDiagnostic(diagnostic);
                }
            });

        var grouped = collected.Select(static (items, _) => items
            .Where(x => x.Error is null)
            .GroupBy(x => (x.Namespace, x.ClassName))
            .Select(g => new StringMirrorType(
                g.Key.Namespace,
                g.Key.ClassName,
                g.Select(x => x.Property).ToList()))
            .ToImmutableArray());

        context.RegisterSourceOutput(
            grouped,
            static (ctx, types) => {
                foreach (var type in types) {
                    var source = Emit(type);
                    ctx.AddSource($"{type.Namespace}.{type.ClassName}.StringMirrors.g.cs", source);
                }
            });
    }

    private static StringMirrorTarget? CreateTarget(GeneratorAttributeSyntaxContext context) {
        if (context.TargetSymbol is not IPropertySymbol property) return null;
        if (context.TargetNode is not PropertyDeclarationSyntax propertyDeclaration) return null;

        var containingType = property.ContainingType;
        if (containingType is null) return null;

        var attribute = context.Attributes
            .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == AttributeMetadataName);
        if (attribute is null) return null;

        var sessionProperty = attribute.ConstructorArguments.Length > 0
         && attribute.ConstructorArguments[0].Value is string sessionPropertyValue
                ? sessionPropertyValue
                : "Session";

        var fieldName = attribute.ConstructorArguments.Length > 1
         && attribute.ConstructorArguments[1].Value is string fieldNameValue
                ? fieldNameValue
                : property.Name;

        var @namespace = containingType.ContainingNamespace.IsGlobalNamespace ? string.Empty : containingType.ContainingNamespace.ToDisplayString();
        var location = propertyDeclaration.GetLocation();
        var mirrorProperty = new StringMirrorProperty(property.Name, fieldName, sessionProperty);

        if (containingType.ContainingType is not null || containingType.TypeParameters.Length > 0) {
            return new StringMirrorTarget(@namespace, containingType.Name, mirrorProperty, "the containing class must be a top level non-generic class", location);
        }

        var isPartial = containingType.DeclaringSyntaxReferences
            .Any(r => r.GetSyntax() is TypeDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.PartialKeyword));
        if (!isPartial) {
            return new StringMirrorTarget(@namespace, containingType.Name, mirrorProperty, "the containing class must be partial", location);
        }

        if (property.IsStatic || property.GetMethod is null || property.SetMethod is null) {
            return new StringMirrorTarget(@namespace, containingType.Name, mirrorProperty, "the property must be an instance property with a getter and setter", location);
        }

        if (!HasProperty(containingType, sessionProperty)) {
            return new StringMirrorTarget(
                @namespace,
                containingType.Name,
                mirrorProperty,
                $"the session property '{sessionProperty}' was not found",
                location);
        }

        return new StringMirrorTarget(@namespace, containingType.Name, mirrorProperty, null, location);
    }

    private static bool HasProperty(INamedTypeSymbol type, string name) {
        for (var current = type; current is not null; current = current.BaseType) {
            if (current.GetMembers(name).OfType<IPropertySymbol>().Any()) return true;
        }

        return false;
    }

    private static string Emit(StringMirrorType type) {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        if (!string.IsNullOrEmpty(type.Namespace)) {
            sb.AppendLine($"namespace {type.Namespace};");
            sb.AppendLine();
        }

        sb.AppendLine($"partial class {type.ClassName} {{");
        sb.AppendLine("    private void InitializeStringMirrors(global::CreationEditor.Avalonia.Services.Strings.IStringLanguageProvider stringLanguageProvider) {");
        foreach (var property in type.Properties) {
            var session = $"this.{property.SessionProperty}";
            var record = $"{session}.EditableRecord";
            sb.AppendLine("        Disposables.Add(");
            sb.AppendLine("            global::CreationEditor.Avalonia.Models.Record.Editor.TranslatedStringMirror.Bind(");
            sb.AppendLine($"                record: {record},");
            sb.AppendLine("                mirrorOwner: this,");
            sb.AppendLine($"                fieldId: \"{property.FieldName}\",");
            sb.AppendLine($"                mirrorPropertyName: \"{property.PropertyName}\",");
            sb.AppendLine("                language: () => stringLanguageProvider.Language,");
            sb.AppendLine($"                getMirror: () => this.{property.PropertyName},");
            sb.AppendLine($"                setMirror: x => this.{property.PropertyName} = x,");
            sb.AppendLine($"                read: language => {record}.Get{property.FieldName}String(language),");
            sb.AppendLine($"                write: (language, x) => {record}.Set{property.FieldName}String(language, x),");
            sb.AppendLine("                languageChanged: stringLanguageProvider.LanguageChanged,");
            sb.AppendLine("                commitRequested: stringLanguageProvider.BeforeLanguageChanged));");
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
