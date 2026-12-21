using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
namespace CreationEditor.SourceGenerators;

public enum FieldKind {
    Simple,
    FlagsEnum,
    TranslatedString,
    FormLink,
    AssetLink,
    List,
    Complex,
}

public sealed class RecordField(
    IPropertySymbol property,
    FieldKind kind,
    string typeText,
    string? listElementTypeText,
    bool isOverride,
    List<RecordField>? childFields = null,
    bool isInitOnlyList = false) {
    public IPropertySymbol Property { get; } = property;
    public FieldKind Kind { get; } = kind;
    public string TypeText { get; } = typeText;
    public string? ListElementTypeText { get; } = listElementTypeText;
    public bool IsOverride { get; } = isOverride;
    public bool IsInitOnlyList { get; } = isInitOnlyList;

    /// <summary>
    /// Classified properties of a nested complex object type, when this field gets a generated editable child class.
    /// </summary>
    public List<RecordField>? ChildFields { get; } = childFields;
}

public sealed class NestedClassModel(INamedTypeSymbol baseType, List<RecordField> childFields) {
    public INamedTypeSymbol BaseType { get; } = baseType;
    public List<RecordField> ChildFields { get; } = childFields;

    public string ClassName => $"Editable{BaseType.Name}";
}

public sealed class EditableRecordModel(
    INamedTypeSymbol editableClass,
    INamedTypeSymbol recordType,
    string recordGetterTypeText,
    string className,
    List<RecordField> fields,
    IPropertySymbol? editorIdProperty,
    HashSet<string> skippedNames,
    List<RecordField> listsToWire,
    List<NestedClassModel> nestedClasses,
    List<IPropertySymbol> editableProperties) {

    public INamedTypeSymbol EditableClass { get; } = editableClass;
    public INamedTypeSymbol RecordType { get; } = recordType;
    public string RecordGetterTypeText { get; } = recordGetterTypeText;
    public string ClassName { get; } = className;
    public List<RecordField> Fields { get; } = fields;
    public IPropertySymbol? EditorIdProperty { get; } = editorIdProperty;
    public HashSet<string> SkippedNames { get; } = skippedNames;
    public List<RecordField> ListsToWire { get; } = listsToWire;
    public List<NestedClassModel> NestedClasses { get; } = nestedClasses;
    public List<IPropertySymbol> EditableProperties { get; } = editableProperties;

    public string Namespace => EditableClass.ContainingNamespace.ToDisplayString();
}

[Generator]
public sealed class GenerateRecordEditorGenerator : IIncrementalGenerator {
    public const string AttributeMetadataName = "CreationEditor.Avalonia.Models.Record.Editor.GenerateRecordEditorAttribute";
    public const string JournalingPropertyAttributeMetadataName = "CreationEditor.Avalonia.Models.Record.Editor.GenerateJournalingPropertyAttribute";
    public const string OnEditablePropertyChanged = "OnEditablePropertyChanged";

    private static readonly SymbolDisplayFormat TypeFormat = new(
        SymbolDisplayGlobalNamespaceStyle.Included,
        SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    public void Initialize(IncrementalGeneratorInitializationContext context) {
        var targets = context.SyntaxProvider.ForAttributeWithMetadataName(
            AttributeMetadataName,
            static (node, _) => node is ClassDeclarationSyntax,
            static (ctx, _) => ctx.TargetSymbol as INamedTypeSymbol);

        context.RegisterSourceOutput(targets,
            static (ctx, editableClass) => {
                if (editableClass is null) return;

                try {
                    var model = BuildModel(editableClass);
                    var source = Emit(model);
                    ctx.AddSource($"{editableClass.Name}.g.cs", source);
                } catch (Exception ex) {
                    ctx.ReportDiagnostic(Diagnostic.Create(
                        new DiagnosticDescriptor(
                            "CREGEN001",
                            "Record editor generation failed",
                            "Generation of record editor for {0} failed: {1}",
                            "CreationEditor.SourceGenerators",
                            DiagnosticSeverity.Error,
                            true),
                        Location.None,
                        editableClass.Name,
                        ex.Message));
                }
            });

        var journalingPropertyTargets = context.SyntaxProvider.ForAttributeWithMetadataName(
            JournalingPropertyAttributeMetadataName,
            static (node, _) => node is PropertyDeclarationSyntax,
            static (ctx, _) => (ctx.TargetSymbol as IPropertySymbol)?.ContainingType);

        context.RegisterSourceOutput(journalingPropertyTargets.Collect(),
            static (ctx, containingTypes) => {
                var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
                foreach (var containingType in containingTypes) {
                    if (containingType is null) continue;
                    if (!seen.Add(containingType)) continue;

                    // Record editor classes emit their journaling properties with the record editor
                    if (containingType.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == AttributeMetadataName)) continue;

                    try {
                        var source = EmitJournalingProperties(containingType);
                        ctx.AddSource($"{containingType.Name}.JournalingProperties.g.cs", source);
                    } catch (Exception ex) {
                        ctx.ReportDiagnostic(Diagnostic.Create(
                            new DiagnosticDescriptor(
                                "CREGEN002",
                                "Journaling property generation failed",
                                "Generation of journaling properties for {0} failed: {1}",
                                "CreationEditor.SourceGenerators",
                                DiagnosticSeverity.Error,
                                true),
                            Location.None,
                            containingType.Name,
                            ex.Message));
                    }
                }
            });
    }

    private static EditableRecordModel BuildModel(INamedTypeSymbol editableClass) {
        var attribute = editableClass.GetAttributes()
            .First(a => a.AttributeClass?.ToDisplayString() == AttributeMetadataName);

        var recordType = (INamedTypeSymbol) attribute.ConstructorArguments[0].Value!;

        // Names already declared in the editable class (across all partials) are not generated
        var skippedNames = new HashSet<string>(
            editableClass.GetMembers()
                .OfType<IPropertySymbol>()
                .Select(p => p.Name));

        var recordGetterType = recordType.AllInterfaces.FirstOrDefault(i => i.Name == $"I{recordType.Name}Getter")
         ?? throw new InvalidOperationException($"No getter interface found for {recordType.Name}");
        var recordGetterTypeText = recordGetterType.ToDisplayString(TypeFormat);

        var fields = new List<RecordField>();
        foreach (var property in recordType.GetMembers().OfType<IPropertySymbol>()) {
            if (property.SetMethod is null || !property.SetMethod.DeclaredAccessibility.HasFlag(Accessibility.Public)) continue;
            if (property.GetMethod is null || !property.GetMethod.DeclaredAccessibility.HasFlag(Accessibility.Public)) continue;
            if (property.IsIndexer) continue;
            if (skippedNames.Contains(property.Name)) continue;

            var field = Classify(property);
            if (field.Kind == FieldKind.Complex) {
                var childFields = BuildNestedChildFields(property.Type, recordType);
                if (childFields is not null) {
                    field = new RecordField(property, field.Kind, field.TypeText, field.ListElementTypeText, field.IsOverride, childFields);
                }
            }
            fields.Add(field);
        }

        // EditorID lives on the major record base type, but every editor needs it
        IPropertySymbol? editorId = null;
        for (var baseType = recordType.BaseType; baseType is not null; baseType = baseType.BaseType) {
            var candidate = baseType.GetMembers().OfType<IPropertySymbol>()
                .FirstOrDefault(p => p.Name == "EditorID" && p.SetMethod is not null && (p.IsVirtual || p.IsOverride));
            if (candidate is not null && !skippedNames.Contains("EditorID")) {
                editorId = candidate;
                break;
            }
        }

        // Lists to wire for edit events: generated list fields plus observable collections
        // declared in the editable class itself, e.g. custom list wrappers in partials
        var listsToWire = fields.Where(f => f.Kind == FieldKind.List).ToList();
        foreach (var property in editableClass.GetMembers().OfType<IPropertySymbol>()) {
            if (fields.Any(f => f.Property.Name == property.Name)) continue;
            if (!ImplementsInterface(property.Type, "INotifyCollectionChanged")) continue;

            var listInterface = property.Type.AllInterfaces.FirstOrDefault(i =>
                i.Name == "IList" && i.TypeArguments.Length == 1
             && i.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.IList<T>");
            if (listInterface is null) continue;

            listsToWire.Add(new RecordField(
                property,
                FieldKind.List,
                GetTypeText(property.Type),
                GetTypeText(listInterface.TypeArguments[0]),
                false));
        }

        return new EditableRecordModel(
            editableClass,
            recordType,
            recordGetterTypeText,
            editableClass.Name,
            fields,
            editorId,
            skippedNames,
            listsToWire,
            CollectNestedClasses(fields),
            editableClass.GetMembers()
                .OfType<IPropertySymbol>()
                .Where(p => p.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == JournalingPropertyAttributeMetadataName))
                .ToList());
    }

    /// <summary>
    /// Collects one nested class definition per distinct complex type reachable through the fields,
    /// including types nested inside nested classes.
    /// </summary>
    private static List<NestedClassModel> CollectNestedClasses(IEnumerable<RecordField> fields) {
        var nestedClasses = new List<NestedClassModel>();
        var seenBaseTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        Collect(fields);
        return nestedClasses;

        void Collect(IEnumerable<RecordField> fieldList) {
            foreach (var field in fieldList) {
                if (field.ChildFields is null) continue;

                var baseType = (INamedTypeSymbol) field.Property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);
                if (!seenBaseTypes.Add(baseType)) continue;

                nestedClasses.Add(new NestedClassModel(baseType, field.ChildFields));
                Collect(field.ChildFields);
            }
        }
    }

    /// <summary>
    /// Returns the classified properties of a nested complex object type when it qualifies for a generated
    /// editable child class: a concrete class with at least one public settable property, which is not the
    /// record type itself and not a major record. Complex child properties are classified recursively.
    /// </summary>
    private static List<RecordField>? BuildNestedChildFields(ITypeSymbol type, INamedTypeSymbol recordType, HashSet<INamedTypeSymbol>? chain = null) {
        if (type is not INamedTypeSymbol namedType) return null;
        if (namedType.TypeKind != TypeKind.Class) return null;
        if (namedType.IsAbstract || namedType.IsStatic) return null;
        if (SymbolEqualityComparer.Default.Equals(namedType, recordType)) return null;
        if (ImplementsInterface(namedType, "IMajorRecordGetter") || ImplementsInterface(namedType, "IMajorRecord")) return null;

        chain ??= new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        if (!chain.Add(namedType)) return null;

        try {
            var childFields = new List<RecordField>();
            var seenNames = new HashSet<string>();
            for (var current = (INamedTypeSymbol?) namedType; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType) {
                foreach (var property in current.GetMembers().OfType<IPropertySymbol>()) {
                    if (property.SetMethod is null || !property.SetMethod.DeclaredAccessibility.HasFlag(Accessibility.Public)) continue;
                    if (property.GetMethod is null || !property.GetMethod.DeclaredAccessibility.HasFlag(Accessibility.Public)) continue;
                    if (property.IsIndexer) continue;
                    if (!seenNames.Add(property.Name)) continue;

                    var field = Classify(property);
                    if (property.SetMethod.IsInitOnly) {
                        // Init-only list instances are mutable, so they are shadowed with an observable
                        // collection whose contents are synced back into the base list
                        if (field.Kind != FieldKind.List) continue;

                        field = new RecordField(property, field.Kind, field.TypeText, field.ListElementTypeText, false, isInitOnlyList: true);
                    } else if (field.Kind == FieldKind.Complex) {
                        var grandChildFields = BuildNestedChildFields(property.Type, recordType, chain);
                        if (grandChildFields is not null) {
                            field = new RecordField(property, field.Kind, field.TypeText, field.ListElementTypeText, field.IsOverride, grandChildFields);
                        }
                    }
                    childFields.Add(field);
                }
            }
            return childFields.Count == 0 ? null : childFields;
        } finally {
            chain.Remove(namedType);
        }
    }

    private static RecordField Classify(IPropertySymbol property) {
        var type = property.Type;
        var kind = GetKind(type);
        var typeText = GetTypeText(type);
        var isOverride = property.IsVirtual || property.IsOverride;

        string? listElementTypeText = null;
        if (kind == FieldKind.List) {
            var listInterface = type.AllInterfaces.First(i => i.Name == "IList" && i.TypeArguments.Length == 1);
            listElementTypeText = GetTypeText(listInterface.TypeArguments[0]);
        }

        return new RecordField(property, kind, typeText, listElementTypeText, isOverride);
    }

    private static FieldKind GetKind(ITypeSymbol type) {
        if (ImplementsInterface(type, "ITranslatedStringGetter")) return FieldKind.TranslatedString;
        if (ImplementsInterface(type, "IFormLinkNullable", 1) || ImplementsInterface(type, "IFormLink", 1)) return FieldKind.FormLink;
        if (ImplementsInterface(type, "IAssetLink", 1) || ImplementsInterface(type, "IAssetLinkGetter", 1)) return FieldKind.AssetLink;
        if (type.TypeKind == TypeKind.Enum && type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute")) return FieldKind.FlagsEnum;

        if (type.AllInterfaces.Any(i =>
            i.Name == "IList" && i.TypeArguments.Length == 1 && i.OriginalDefinition.ToDisplayString() == "System.Collections.Generic.IList<T>")) {
            return FieldKind.List;
        }
        if (type.IsValueType || type.SpecialType == SpecialType.System_String) return FieldKind.Simple;

        return FieldKind.Complex;
    }

    private static string GetTypeText(ITypeSymbol type) {
        var text = type.ToDisplayString(TypeFormat);
        if (type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated && !text.EndsWith("?")) {
            text += "?";
        }
        return text;
    }

    private static bool ImplementsInterface(ITypeSymbol type, string interfaceName, int arity = 0) {
        if (type is INamedTypeSymbol namedType && namedType.Name == interfaceName && namedType.Arity == arity) return true;

        return type.AllInterfaces.Any(i => i.Name == interfaceName && i.Arity == arity);
    }

    private static string Emit(EditableRecordModel model) {
        var sb = new StringBuilder();
        var recordTypeText = model.RecordType.ToDisplayString(TypeFormat);

        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System.ComponentModel;");
        sb.AppendLine("using CreationEditor.Avalonia.Models.Mod.Editor;");
        sb.AppendLine("using CreationEditor.Avalonia.Models.Record.Editor;");
        sb.AppendLine("using Mutagen.Bethesda.Plugins;");
        sb.AppendLine("using Mutagen.Bethesda.Plugins.Records;");
        sb.AppendLine("using Mutagen.Bethesda.Skyrim.Records;");
        sb.AppendLine("using Mutagen.Bethesda.Strings;");
        var recordNamespace = model.RecordType.ContainingNamespace.ToDisplayString();
        if (!string.IsNullOrEmpty(recordNamespace) && recordNamespace != "global") {
            sb.AppendLine($"using {recordNamespace};");
        }
        sb.AppendLine();
        sb.AppendLine($"namespace {model.Namespace};");
        sb.AppendLine();
        sb.AppendLine($"partial class {model.ClassName} : global::CreationEditor.Services.Strings.INotifyLanguageChanged {{");

        EmitInfrastructure(sb, model);
        EmitConstructor(sb, model);
        EmitCopyTo(sb, model, recordTypeText);
        EmitEditableProperties(sb, model);

        foreach (var field in model.Fields) {
            EmitField(sb, model, field);
        }

        if (model.EditorIdProperty is not null) {
            EmitSimpleOverride(sb, model.EditorIdProperty.Name, GetTypeText(model.EditorIdProperty.Type), true);
        }

        foreach (var nestedClass in model.NestedClasses) {
            EmitNestedClass(sb, nestedClass);
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    /// <summary>
    /// Emits the implementations of the synthetic properties marked with GenerateJournalingProperty.
    /// The hand-written partial only declares them, the implementation journals every change through
    /// OnEditablePropertyChanged.
    /// </summary>
    private static void EmitEditableProperties(StringBuilder sb, EditableRecordModel model) {
        foreach (var property in model.EditableProperties) {
            EmitJournalingProperty(sb, property.Name, GetTypeText(property.Type));
        }
    }

    /// <summary>
    /// Emits a standalone partial class with the implementations of the journaling properties declared
    /// in the given class, for edit sources that are no record editors.
    /// </summary>
    private static string EmitJournalingProperties(INamedTypeSymbol containingType) {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        var namespaceText = containingType.ContainingNamespace.ToDisplayString();
        if (!string.IsNullOrEmpty(namespaceText) && namespaceText != "global") {
            sb.AppendLine($"namespace {namespaceText};");
        }
        sb.AppendLine();
        sb.AppendLine($"public partial class {containingType.Name} {{");
        foreach (var property in containingType.GetMembers().OfType<IPropertySymbol>()
            .Where(p => p.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == JournalingPropertyAttributeMetadataName))) {
            EmitJournalingProperty(sb, property.Name, GetTypeText(property.Type));
        }
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void EmitJournalingProperty(StringBuilder sb, string name, string typeText) {
        var fieldName = ToCamel(name);
        sb.AppendLine($"    private {typeText} _{fieldName} = default!;");
        sb.AppendLine();
        sb.AppendLine($"    public partial {typeText} {name} {{");
        sb.AppendLine($"        get => _{fieldName};");
        sb.AppendLine("        set {");
        sb.AppendLine($"            var oldValue = _{fieldName};");
        sb.AppendLine($"            _{fieldName} = value;");
        sb.AppendLine($"            {OnEditablePropertyChanged}(\"{name}\", oldValue, value, v => {name} = v);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitInfrastructure(StringBuilder sb, EditableRecordModel model) {
        sb.AppendLine("    public event PropertyChangedEventHandler? PropertyChanged;");
        sb.AppendLine("    public event Action<IRecordEdit>? EditRecorded;");
        sb.AppendLine();
        sb.AppendLine("    private bool _isInitializing;");
        sb.AppendLine();
        foreach (var field in AbsentTrackedFields(model)) {
            sb.AppendLine($"    private bool _{ToCamel(field.Property.Name)}AbsentOnSource;");
        }
        sb.AppendLine();
        sb.AppendLine("    public void RaiseFieldChanged(string fieldId) {");
        foreach (var field in model.Fields.Where(f => f.ChildFields is not null)) {
            var prefix = $"{field.Property.Name}.";
            sb.AppendLine($"        if (fieldId.StartsWith(\"{prefix}\", StringComparison.Ordinal)) {{");
            sb.AppendLine($"            {field.Property.Name}.RaiseFieldChanged(fieldId[\"{prefix}\".Length..]);");
            sb.AppendLine("            return;");
            sb.AppendLine("        }");
        }
        foreach (var name in TranslatedWrapperNames(model)) {
            sb.AppendLine($"        if (fieldId.StartsWith(\"{name}:\", StringComparison.Ordinal)) {{");
            sb.AppendLine($"            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(\"{name}Str\"));");
            sb.AppendLine("            return;");
            sb.AppendLine("        }");
        }
        sb.AppendLine("        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(fieldId));");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    public void RaiseLanguageChanged() {");
        foreach (var name in TranslatedWrapperNames(model)) {
            sb.AppendLine($"        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(\"{name}Str\"));");
        }
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    private void {OnEditablePropertyChanged}<T>(string fieldId, T oldValue, T newValue, Action<T> apply) {{");
        sb.AppendLine("        if (object.Equals(oldValue, newValue)) return;");
        sb.AppendLine("        if (!_isInitializing) {");
        sb.AppendLine("            EditRecorded?.Invoke(new FieldRecordEdit<T>(fieldId, oldValue, newValue, apply));");
        sb.AppendLine("        }");
        sb.AppendLine("        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(fieldId));");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    /// <summary>
    /// Wrapper property names of translated string fields whose language aware wrapper is emitted.
    /// </summary>
    private static IEnumerable<string> TranslatedWrapperNames(EditableRecordModel model) {
        return model.Fields
            .Where(f => f.Kind == FieldKind.TranslatedString && !model.SkippedNames.Contains($"{f.Property.Name}Str"))
            .Select(f => f.Property.Name);
    }

    private static void EmitConstructor(StringBuilder sb, EditableRecordModel model) {
        sb.AppendLine($"    public {model.ClassName}({model.RecordGetterTypeText} source) {{");
        sb.AppendLine("        _isInitializing = true;");
        sb.AppendLine("        FormKey = source.FormKey;");
        sb.AppendLine("        this.DeepCopyIn(source);");
        foreach (var field in model.Fields.Where(f => f.Kind == FieldKind.List)) {
            sb.AppendLine(
                $"        {field.Property.Name} = new global::DynamicData.Binding.ObservableCollectionExtended<{field.ListElementTypeText}>(base.{field.Property.Name} ?? new global::Noggog.ExtendedList<{field.ListElementTypeText}>());");
        }
        foreach (var field in AbsentTrackedFields(model)) {
            sb.AppendLine($"        _{ToCamel(field.Property.Name)}AbsentOnSource = base.{field.Property.Name} is null;");
        }
        sb.AppendLine("        AfterLoaded(source);");
        sb.AppendLine("        _isInitializing = false;");
        sb.AppendLine("        WireLists();");
        sb.AppendLine("        global::CreationEditor.Services.Strings.StringLanguage.Register(this);");
        if (model.Fields.Any(f => f.ChildFields is not null)) {
            sb.AppendLine("        WrapNested();");
        }
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    partial void AfterLoaded({model.RecordGetterTypeText} source);");
        sb.AppendLine();
        sb.AppendLine("    private void WireLists() {");
        foreach (var field in model.ListsToWire) {
            sb.AppendLine(
                $"        ListEditWire.Wire({field.Property.Name}, nameof({field.Property.Name}), edit => {{");
            sb.AppendLine("            EditRecorded?.Invoke(edit);");
            sb.AppendLine(
                $"            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof({field.Property.Name})));");
            sb.AppendLine("        });");
            EmitListEditBubbling(sb, field);
        }
        sb.AppendLine("    }");
        sb.AppendLine();
        var nestedFields = model.Fields.Where(f => f.ChildFields is not null).ToList();
        if (nestedFields.Count > 0) {
            sb.AppendLine("    private void WrapNested() {");
            foreach (var field in nestedFields) {
                sb.AppendLine($"        _ = {field.Property.Name};");
            }
            sb.AppendLine("    }");
            sb.AppendLine();
        }
    }

    /// <summary>
    /// Emits the bubbling of item edits of a list whose element type is an edit source, so the record
    /// raises the edits of its sub items as its own.
    /// </summary>
    private static void EmitListEditBubbling(StringBuilder sb, RecordField field) {
        var elementType = field.Property.Type.AllInterfaces
            .FirstOrDefault(i => i.Name == "IList" && i.TypeArguments.Length == 1)
            ?.TypeArguments[0];
        if (elementType is null || !ImplementsInterface(elementType, "IRecordEditSource")) return;

        var name = field.Property.Name;
        var camel = ToCamel(name);
        var elementTypeText = field.ListElementTypeText;
        var editSourceTypeText = "global::CreationEditor.Avalonia.Models.Record.Editor.IRecordEdit";

        sb.AppendLine("        {");
        sb.AppendLine($"            var {camel}EditSources = new System.Collections.Generic.Dictionary<{elementTypeText}, System.IDisposable>();");
        sb.AppendLine($"            System.IDisposable Wire{camel}Item({elementTypeText} item) {{");
        sb.AppendLine($"                System.Action<{editSourceTypeText}> handler = edit => {{");
        sb.AppendLine($"                    var prefix = \"{name}[\" + {name}.IndexOf(item) + \"].\";");
        sb.AppendLine("                    EditRecorded?.Invoke(new global::CreationEditor.Avalonia.Models.Record.Editor.PrefixedRecordEdit(prefix, edit));");
        sb.AppendLine(
            $"                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof({name})));");
        sb.AppendLine("                };");
        sb.AppendLine("                item.EditRecorded += handler;");
        sb.AppendLine("                return new global::ReactiveUI.Primitives.Disposables.ActionDisposable(() => item.EditRecorded -= handler);");
        sb.AppendLine("            }");
        sb.AppendLine($"            foreach (var item in {name}) {{");
        sb.AppendLine($"                {camel}EditSources[item] = Wire{camel}Item(item);");
        sb.AppendLine("            }");
        sb.AppendLine($"            {name}.CollectionChanged += (_, e) => {{");
        sb.AppendLine("                switch (e.Action) {");
        sb.AppendLine("                    case System.Collections.Specialized.NotifyCollectionChangedAction.Add:");
        sb.AppendLine("                        if (e.NewItems is null) break;");
        sb.AppendLine("                        foreach (var item in e.NewItems) {");
        sb.AppendLine($"                            if (item is {elementTypeText} typed) {{");
        sb.AppendLine($"                                {camel}EditSources[typed] = Wire{camel}Item(typed);");
        sb.AppendLine("                            }");
        sb.AppendLine("                        }");
        sb.AppendLine("                        break;");
        sb.AppendLine("                    case System.Collections.Specialized.NotifyCollectionChangedAction.Remove:");
        sb.AppendLine("                    case System.Collections.Specialized.NotifyCollectionChangedAction.Replace:");
        sb.AppendLine("                        if (e.OldItems is not null) {");
        sb.AppendLine("                            foreach (var item in e.OldItems) {");
        sb.AppendLine($"                                if (item is {elementTypeText} typed && {camel}EditSources.Remove(typed, out var removed)) {{");
        sb.AppendLine("                                    removed.Dispose();");
        sb.AppendLine("                                }");
        sb.AppendLine("                            }");
        sb.AppendLine("                        }");
        sb.AppendLine("                        if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove || e.NewItems is null) break;");
        sb.AppendLine("                        foreach (var item in e.NewItems) {");
        sb.AppendLine($"                            if (item is {elementTypeText} typed) {{");
        sb.AppendLine($"                                {camel}EditSources[typed] = Wire{camel}Item(typed);");
        sb.AppendLine("                            }");
        sb.AppendLine("                        }");
        sb.AppendLine("                        break;");
        sb.AppendLine("                    case System.Collections.Specialized.NotifyCollectionChangedAction.Reset:");
        sb.AppendLine($"                        foreach (var subscription in {camel}EditSources.Values) {{");
        sb.AppendLine("                            subscription.Dispose();");
        sb.AppendLine("                        }");
        sb.AppendLine($"                        {camel}EditSources.Clear();");
        sb.AppendLine($"                        foreach (var item in {name}) {{");
        sb.AppendLine($"                            {camel}EditSources[item] = Wire{camel}Item(item);");
        sb.AppendLine("                        }");
        sb.AppendLine("                        break;");
        sb.AppendLine("                }");
        sb.AppendLine("            };");
        sb.AppendLine("        }");
        sb.AppendLine();
    }

    private static void EmitCopyTo(StringBuilder sb, EditableRecordModel model, string recordTypeText) {
        sb.AppendLine($"    public void CopyTo({recordTypeText} record) {{");
        foreach (var field in model.Fields.Where(f => f.Kind == FieldKind.List)) {
            sb.AppendLine($"        var {ToCamel(field.Property.Name)}AbsentOnRecord = record.{field.Property.Name} is null;");
        }
        foreach (var field in model.Fields.Where(f => f.ChildFields is not null && f.TypeText.EndsWith("?"))) {
            sb.AppendLine($"        var {ToCamel(field.Property.Name)}AbsentOnRecord = record.{field.Property.Name} is null;");
        }
        sb.AppendLine("        record.DeepCopyIn(this);");
        foreach (var field in model.Fields.Where(f => f.Kind == FieldKind.List)) {
            var name = field.Property.Name;
            var camel = ToCamel(name);
            sb.AppendLine($"        if ({name}.Count > 0) {{");
            sb.AppendLine($"            record.{name} ??= new global::Noggog.ExtendedList<{field.ListElementTypeText}>();");
            sb.AppendLine($"            record.{name}.Clear();");
            sb.AppendLine($"            foreach (var item in {name}) {{");
            sb.AppendLine($"                record.{name}.Add(item);");
            sb.AppendLine("            }");
            sb.AppendLine($"        }} else if ({camel}AbsentOnRecord) {{");
            sb.AppendLine($"            record.{name} = null;");
            sb.AppendLine("        } else {");
            sb.AppendLine($"            record.{name}?.Clear();");
            sb.AppendLine("        }");
        }
        foreach (var field in model.Fields.Where(f => f.ChildFields is not null && f.TypeText.EndsWith("?"))) {
            var name = field.Property.Name;
            var camel = ToCamel(name);
            sb.AppendLine($"        if ({camel}AbsentOnRecord && !{name}.Modified) {{");
            sb.AppendLine($"            record.{name} = null;");
            sb.AppendLine("        }");
        }
        sb.AppendLine("        OnCopyTo(record);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    partial void OnCopyTo({recordTypeText} record);");
        sb.AppendLine();
        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// Creates a new record as a deep copy of this editable state and applies the custom conversions of OnCopyTo.");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine($"    public {recordTypeText} ToRecord() {{");
        sb.AppendLine("        var record = this.DeepCopy();");
        foreach (var field in model.Fields.Where(f => f.Kind == FieldKind.List)) {
            var name = field.Property.Name;
            var camel = ToCamel(name);
            sb.AppendLine($"        if ({name}.Count == 0 && _{camel}AbsentOnSource) {{");
            sb.AppendLine($"            record.{name} = null;");
            sb.AppendLine("        }");
        }
        foreach (var field in model.Fields.Where(f => f.ChildFields is not null && f.TypeText.EndsWith("?"))) {
            var name = field.Property.Name;
            var camel = ToCamel(name);
            sb.AppendLine($"        if (_{camel}AbsentOnSource && !{name}.Modified) {{");
            sb.AppendLine($"            record.{name} = null;");
            sb.AppendLine("        }");
        }
        sb.AppendLine("        OnCopyTo(record);");
        sb.AppendLine("        return record;");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    /// <summary>
    /// Fields whose absence on the source record is tracked, so copying back does not spill
    /// empty lists or untouched nested subrecords into records that did not carry them.
    /// </summary>
    private static IEnumerable<RecordField> AbsentTrackedFields(EditableRecordModel model) {
        return model.Fields
            .Where(f => f.Kind == FieldKind.List
             || (f.ChildFields is not null && f.TypeText.EndsWith("?")));
    }

    private static void EmitField(StringBuilder sb, EditableRecordModel model, RecordField field) {
        switch (field.Kind) {
            case FieldKind.Simple:
                EmitSimpleOverride(sb, field.Property.Name, field.TypeText, field.IsOverride);
                break;

            case FieldKind.Complex when field.ChildFields is not null:
                EmitNestedWrapper(sb, field);
                break;

            case FieldKind.Complex:
                EmitSimpleOverride(sb, field.Property.Name, field.TypeText, field.IsOverride);
                break;

            case FieldKind.FlagsEnum:
                EmitSimpleOverride(sb, field.Property.Name, field.TypeText, field.IsOverride);
                EmitFlagBools(sb, model.SkippedNames, field);
                break;

            case FieldKind.TranslatedString:
                EmitSimpleOverride(sb, field.Property.Name, field.TypeText, field.IsOverride);
                EmitTranslatedStringWrapper(sb, model.SkippedNames, field);
                break;

            case FieldKind.FormLink:
                EmitSimpleOverride(sb, field.Property.Name, field.TypeText, field.IsOverride);
                EmitFormLinkWrapper(sb, model.SkippedNames, field);
                break;

            case FieldKind.AssetLink:
                EmitAssetLinkWrapper(sb, field);
                break;

            case FieldKind.List:
                EmitListWrapper(sb, field);
                break;

            default:
                throw new InvalidOperationException($"Unsupported field kind {field.Kind} for property {field.Property.Name}");
        }
    }

    private static void EmitSimpleOverride(StringBuilder sb, string name, string typeText, bool isOverride) {
        var modifier = isOverride ? "override" : "new";
        sb.AppendLine($"    public {modifier} {typeText} {name} {{");
        sb.AppendLine($"        get => base.{name};");
        sb.AppendLine("        set {");
        sb.AppendLine($"            var oldValue = base.{name};");
        sb.AppendLine($"            base.{name} = value;");
        sb.AppendLine($"            {OnEditablePropertyChanged}(\"{name}\", oldValue, value, v => base.{name} = v);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitFlagBools(StringBuilder sb, HashSet<string> skippedNames, RecordField field) {
        var enumType = (INamedTypeSymbol) field.Property.Type;
        var enumTypeText = field.TypeText;
        var propertyName = field.Property.Name;

        foreach (var member in enumType.GetMembers().OfType<IFieldSymbol>().Where(m => m.HasConstantValue)) {
            var flagName = member.Name;
            if (skippedNames.Contains(flagName)) continue;

            sb.AppendLine($"    public bool {flagName} {{");
            sb.AppendLine($"        get => (base.{propertyName} & {enumTypeText}.{flagName}) != 0;");
            sb.AppendLine("        set {");
            sb.AppendLine($"            var oldValue = base.{propertyName};");
            sb.AppendLine(
                $"            base.{propertyName} = value ? base.{propertyName} | {enumTypeText}.{flagName} : base.{propertyName} & ~{enumTypeText}.{flagName};");
            sb.AppendLine($"            {OnEditablePropertyChanged}(\"{flagName}\", oldValue, base.{propertyName}, v => base.{propertyName} = v);");
            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine();
        }
    }

    private static void EmitTranslatedStringWrapper(
        StringBuilder sb,
        HashSet<string> skippedNames,
        RecordField field,
        string prefixExpression = "") {
        var name = field.Property.Name;
        var wrapperName = $"{name}Str";
        if (skippedNames.Contains(wrapperName)) return;

        var fieldIdExpression = prefixExpression.Length == 0
            ? $"\"{name}:\" + language"
            : $"{prefixExpression}\"{name}:\" + language";
        var initGuard = prefixExpression.Length == 0 ? "_isInitializing" : "_isLoading";

        // The wrapper reads and writes the string of the current global string language, so editors
        // stay language agnostic. Edits journal with a language suffixed field id, so undo entries
        // stay independent per language and replays always write the language the edit was made in.
        sb.AppendLine($"    public string? Get{name}String(global::Mutagen.Bethesda.Strings.Language language) =>");
        sb.AppendLine($"        base.{name}?.GetLanguageStringOrDefault(language);");
        sb.AppendLine();
        sb.AppendLine($"    public void Set{name}String(global::Mutagen.Bethesda.Strings.Language language, string? value) {{");
        sb.AppendLine($"        var oldValue = base.{name} is not null && base.{name}.TryLookup(language, out var existing) ? existing : null;");
        sb.AppendLine("        if (object.Equals(oldValue, value)) return;");
        sb.AppendLine($"        Apply{name}ForLanguage(language, value);");
        sb.AppendLine($"        if (!{initGuard}) {{");
        sb.AppendLine(
            $"            EditRecorded?.Invoke(new FieldRecordEdit<string?>({fieldIdExpression}, oldValue, value, v => Apply{name}ForLanguage(language, v)));");
        sb.AppendLine("        }");
        sb.AppendLine($"        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(\"{wrapperName}\"));");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    public string? {wrapperName} {{");
        sb.AppendLine("        get => Get" + name + "String(global::CreationEditor.Services.Strings.StringLanguage.Current);");
        sb.AppendLine("        set => Set" + name + "String(global::CreationEditor.Services.Strings.StringLanguage.Current, value);");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    private void Apply{name}ForLanguage(global::Mutagen.Bethesda.Strings.Language language, string? value) {{");
        sb.AppendLine($"        base.{name} ??= new TranslatedString(language);");
        sb.AppendLine($"        base.{name}.Set(language, value);");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitFormLinkWrapper(StringBuilder sb, HashSet<string> skippedNames, RecordField field) {
        var name = field.Property.Name;
        var wrapperName = $"{name}FormKey";
        if (skippedNames.Contains(wrapperName)) return;

        var linkInterface = new[] { field.Property.Type }
            .Concat(field.Property.Type.AllInterfaces)
            .OfType<INamedTypeSymbol>()
            .First(i => (i.Name == "IFormLinkNullable" || i.Name == "IFormLink") && i.TypeArguments.Length == 1);
        var isNullableLink = linkInterface.Name == "IFormLinkNullable";
        var linkTypeText = isNullableLink ? "global::Mutagen.Bethesda.Plugins.FormLinkNullable" : "global::Mutagen.Bethesda.Plugins.FormLink";
        var getterTypeText = GetTypeText(linkInterface.TypeArguments[0]);

        sb.AppendLine($"    public FormKey {wrapperName} {{");
        sb.AppendLine($"        get => base.{name}?.FormKey ?? FormKey.Null;");
        sb.AppendLine("        set {");
        sb.AppendLine($"            var oldValue = base.{name}?.FormKey ?? FormKey.Null;");
        sb.AppendLine($"            Set{wrapperName}(value);");
        sb.AppendLine($"            {OnEditablePropertyChanged}(\"{wrapperName}\", oldValue, value, v => Set{wrapperName}(v));");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine($"    private void Set{wrapperName}(FormKey formKey) {{");
        sb.AppendLine($"        if (base.{name} is null) {{");
        sb.AppendLine($"            base.{name} = new {linkTypeText}<{getterTypeText}>(formKey);");
        sb.AppendLine("        } else {");
        sb.AppendLine($"            base.{name}.FormKey = formKey;");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitNestedWrapper(StringBuilder sb, RecordField field) {
        var name = field.Property.Name;
        var childTypeText = $"Editable{((INamedTypeSymbol) field.Property.Type.WithNullableAnnotation(NullableAnnotation.NotAnnotated)).Name}";
        var fieldName = ToCamel(name);

        sb.AppendLine($"    private {childTypeText}? _{fieldName};");
        sb.AppendLine($"    public new {childTypeText} {name} {{");
        sb.AppendLine("        get {");
        sb.AppendLine($"            if (_{fieldName} is null || !ReferenceEquals(base.{name}, _{fieldName})) {{");
        sb.AppendLine($"                _{fieldName} = new {childTypeText}(base.{name}, {childTypeText}.FieldPrefix);");
        sb.AppendLine($"                _{fieldName}.EditRecorded = edit => EditRecorded?.Invoke(edit);");
        sb.AppendLine($"                base.{name} = _{fieldName};");
        sb.AppendLine("            }");
        sb.AppendLine($"            return _{fieldName};");
        sb.AppendLine("        }");
        sb.AppendLine("        set {");
        sb.AppendLine($"            var oldValue = base.{name};");
        sb.AppendLine($"            value.EditRecorded = edit => EditRecorded?.Invoke(edit);");
        sb.AppendLine($"            base.{name} = value;");
        sb.AppendLine($"            _{fieldName} = value;");
        sb.AppendLine($"            {OnEditablePropertyChanged}(\"{name}\", oldValue, value, v => base.{name} = v);");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitNestedClass(StringBuilder sb, NestedClassModel nestedClass) {
        var childTypeText = nestedClass.ClassName;
        var baseTypeText = GetTypeText(nestedClass.BaseType);

        sb.AppendLine($"    public sealed class {childTypeText} : {baseTypeText}, global::CreationEditor.Services.Strings.INotifyLanguageChanged {{");
        sb.AppendLine($"        public const string FieldPrefix = \"{nestedClass.BaseType.Name}.\";");
        sb.AppendLine();
        sb.AppendLine("        public event PropertyChangedEventHandler? PropertyChanged;");
        sb.AppendLine();
        sb.AppendLine("        public Action<IRecordEdit>? EditRecorded { get; set; }");
        sb.AppendLine();
        sb.AppendLine("        private readonly string _prefix;");
        sb.AppendLine();
        sb.AppendLine("        private bool _isLoading;");
        sb.AppendLine();
        sb.AppendLine("        public bool Modified { get; private set; }");
        sb.AppendLine();
        foreach (var childField in nestedClass.ChildFields.Where(f => !f.IsInitOnlyList)) {
            sb.AppendLine($"        private readonly {GetNullableText(childField.TypeText)} _pristine{childField.Property.Name};");
        }
        sb.AppendLine();
        sb.AppendLine($"        public {childTypeText}({baseTypeText}? source, string prefix) {{");
        sb.AppendLine("            _prefix = prefix;");
        sb.AppendLine("            global::CreationEditor.Services.Strings.StringLanguage.Register(this);");
        foreach (var childField in nestedClass.ChildFields.Where(f => !f.IsInitOnlyList)) {
            sb.AppendLine($"            _pristine{childField.Property.Name} = base.{childField.Property.Name};");
        }
        sb.AppendLine("            _isLoading = true;");
        sb.AppendLine("            try {");
        sb.AppendLine("                if (source is not null) {");
        foreach (var childField in nestedClass.ChildFields.Where(f => !f.IsInitOnlyList)) {
            sb.AppendLine($"                    base.{childField.Property.Name} = source.{childField.Property.Name};");
        }
        foreach (var childField in nestedClass.ChildFields.Where(f => f.IsInitOnlyList)) {
            sb.AppendLine($"                    foreach (var item in source.{childField.Property.Name}) {{");
            sb.AppendLine($"                        {childField.Property.Name}.Add(item);");
            sb.AppendLine("                    }");
        }
        foreach (var childField in nestedClass.ChildFields.Where(f => f.IsInitOnlyList)) {
            sb.AppendLine($"                    Sync{childField.Property.Name}();");
        }
        sb.AppendLine("                }");
        sb.AppendLine("            } finally {");
        sb.AppendLine("                _isLoading = false;");
        sb.AppendLine("            }");
        foreach (var childField in nestedClass.ChildFields.Where(f => f.IsInitOnlyList)) {
            sb.AppendLine(
                $"            ListEditWire.Wire({childField.Property.Name}, _prefix + \"{childField.Property.Name}\", edit => EditRecorded?.Invoke(edit));");
            sb.AppendLine($"            {childField.Property.Name}.CollectionChanged += (_, _) => Sync{childField.Property.Name}();");
        }
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine($"        public {childTypeText}({baseTypeText}? source) : this(source, FieldPrefix) {{ }}");
        sb.AppendLine();
        sb.AppendLine("        public void RaiseFieldChanged(string fieldId) {");
        foreach (var childField in nestedClass.ChildFields.Where(f => f.Kind == FieldKind.TranslatedString)) {
            var childName = childField.Property.Name;
            sb.AppendLine($"            if (fieldId.StartsWith(\"{childName}:\", StringComparison.Ordinal)) {{");
            sb.AppendLine($"                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(\"{childName}Str\"));");
            sb.AppendLine("                return;");
            sb.AppendLine("            }");
        }
        sb.AppendLine("            UpdateModified();");
        sb.AppendLine("            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(fieldId));");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        public void RaiseLanguageChanged() {");
        foreach (var childField in nestedClass.ChildFields.Where(f => f.Kind == FieldKind.TranslatedString)) {
            sb.AppendLine($"            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(\"{childField.Property.Name}Str\"));");
        }
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine($"        private void {OnEditablePropertyChanged}<T>(string fieldId, T oldValue, T newValue, Action<T> apply) {{");
        sb.AppendLine("            if (object.Equals(oldValue, newValue)) return;");
        sb.AppendLine("            EditRecorded?.Invoke(new FieldRecordEdit<T>(_prefix + fieldId, oldValue, newValue, apply));");
        sb.AppendLine("            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(fieldId));");
        sb.AppendLine("            UpdateModified();");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        private void UpdateModified() {");
        var modifiedConditions = nestedClass.ChildFields
            .Where(f => !f.IsInitOnlyList)
            .Select(f => $"!object.Equals(base.{f.Property.Name}, _pristine{f.Property.Name})")
            .Concat(nestedClass.ChildFields.Where(f => f.IsInitOnlyList).Select(f => $"{f.Property.Name}.Count != 0"))
            .ToList();
        sb.AppendLine($"            Modified = {string.Join("\n                || ", modifiedConditions)};");
        sb.AppendLine("        }");
        sb.AppendLine();

        var skippedNames = new HashSet<string>();
        foreach (var childField in nestedClass.ChildFields) {
            switch (childField.Kind) {
                case FieldKind.List when childField.IsInitOnlyList:
                    EmitInitOnlyListShadow(sb, childField);
                    break;

                case FieldKind.Complex when childField.ChildFields is not null:
                    EmitNestedWrapper(sb, childField);
                    break;

                case FieldKind.Simple:
                case FieldKind.Complex:
                case FieldKind.List:
                    EmitSimpleOverride(sb, childField.Property.Name, childField.TypeText, false);
                    break;

                case FieldKind.FlagsEnum:
                    EmitSimpleOverride(sb, childField.Property.Name, childField.TypeText, false);
                    EmitFlagBools(sb, skippedNames, childField);
                    break;

                case FieldKind.TranslatedString:
                    EmitSimpleOverride(sb, childField.Property.Name, childField.TypeText, false);
                    EmitTranslatedStringWrapper(sb, skippedNames, childField, "_prefix + ");
                    break;

                case FieldKind.FormLink:
                    EmitSimpleOverride(sb, childField.Property.Name, childField.TypeText, false);
                    EmitFormLinkWrapper(sb, skippedNames, childField);
                    break;

                case FieldKind.AssetLink:
                    EmitAssetLinkWrapper(sb, childField);
                    break;

                default:
                    throw new InvalidOperationException($"Unsupported field kind {childField.Kind} for property {childField.Property.Name}");
            }
        }

        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitInitOnlyListShadow(StringBuilder sb, RecordField field) {
        var name = field.Property.Name;
        sb.AppendLine(
            $"    public global::DynamicData.Binding.ObservableCollectionExtended<{field.ListElementTypeText}> {name} {{ get; }} = new();");
        sb.AppendLine();
        sb.AppendLine($"    private void Sync{name}() {{");
        sb.AppendLine("            if (!_isLoading) UpdateModified();");
        sb.AppendLine($"            base.{name}.Clear();");
        sb.AppendLine($"        foreach (var item in {name}) {{");
        sb.AppendLine($"                base.{name}.Add(item);");
        sb.AppendLine("            }");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static string ToCamel(string name) => string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);

    private static string GetNullableText(string typeText) => typeText.EndsWith("?") ? typeText : $"{typeText}?";

    private static void EmitAssetLinkWrapper(StringBuilder sb, RecordField field) {
        var name = field.Property.Name;
        var isNullable = field.TypeText.EndsWith("?");
        var wrapperTypeText = isNullable ? "global::Mutagen.Bethesda.Plugins.Assets.IAssetLink?" : "global::Mutagen.Bethesda.Plugins.Assets.IAssetLink";
        var cast = isNullable ? $"({field.TypeText}) value" : $"({field.TypeText}) value!";
        var applyCast = isNullable ? $"({field.TypeText}) v" : $"({field.TypeText}) v!";

        sb.AppendLine($"    public new {wrapperTypeText} {name} {{");
        sb.AppendLine($"        get => base.{name};");
        sb.AppendLine("        set {");
        sb.AppendLine($"            var oldValue = base.{name};");
        sb.AppendLine($"            base.{name} = {cast};");
        sb.AppendLine($"            {OnEditablePropertyChanged}(\"{name}\", oldValue, base.{name}, v => base.{name} = {applyCast});");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    private static void EmitListWrapper(StringBuilder sb, RecordField field) {
        var name = field.Property.Name;
        sb.AppendLine($"    public new global::DynamicData.Binding.ObservableCollectionExtended<{field.ListElementTypeText}> {name} {{ get; }}");
        sb.AppendLine();
    }
}
