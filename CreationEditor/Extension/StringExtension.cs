using System.Diagnostics.CodeAnalysis;
namespace CreationEditor;

public static class StringExtension {
    extension([NotNullWhen(false)] string? str) {
        public bool IsNullOrEmpty() => string.IsNullOrEmpty(str);
        public bool IsNullOrWhiteSpace() => string.IsNullOrWhiteSpace(str);
    }

    extension([NotNullWhen(true)] string? str) {
        public bool IsNotNullOrEmpty() => !string.IsNullOrEmpty(str);
        public bool IsNotNullOrWhiteSpace() => !string.IsNullOrWhiteSpace(str);
    }

    extension(string str) {
        public string TrimStart(string trimString, StringComparison comparison) {
            if (!str.StartsWith(trimString, comparison) || str.Length == trimString.Length) return str;

            return str[trimString.Length..];
        }

        public string TrimEnd(string trimString, StringComparison comparison) {
            if (!str.EndsWith(trimString, comparison) || str.Length == trimString.Length) return str;

            return str[..^trimString.Length];
        }
    }
}
