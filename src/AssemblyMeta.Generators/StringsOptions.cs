using System;
using System.Text;
using AssemblyMeta.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AssemblyMeta.Generators;

internal static class StringsOptions
{
    public static IncrementalValuesProvider<ResxFileInput> Files(IncrementalGeneratorInitializationContext context)
        => context.AdditionalTextsProvider
            .Where(static file => file.Path.EndsWith(".resx", StringComparison.OrdinalIgnoreCase))
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Where(static pair => IsEnabled(pair.Right.GlobalOptions))
            .Select(static (pair, _) =>
            {
                var options = pair.Right.GetOptions(pair.Left);
                var input = new ResxFileInput(pair.Left.Path, null,
                    Metadata(options, "Link"), Metadata(options, "RelativeDir"),
                    Metadata(options, "Filename"), Metadata(options, "Extension"),
                    Metadata(options, "WithCulture"), Metadata(options, "Culture"),
                    Metadata(options, "AssemblyMetaStrings"));
                return (File: pair.Left, Input: input);
            })
            .Where(static pair => !StringsSource.IsExcluded(pair.Input))
            .Select(static (pair, cancellation) => pair.Input with { Xml = pair.File.GetText(cancellation)?.ToString() });

    // NuGet can still pass the analyzer to a ProjectReference on the first restore.
    // Only the build/ import of a direct package exposes these keys (even when empty).
    private static bool IsEnabled(AnalyzerConfigOptions options)
        => options.TryGetValue("build_property.AssemblyMeta_StringsNamespace", out _)
            || options.TryGetValue("build_property.AssemblyMetaNamespace", out _)
            || options.TryGetValue("build_property.AssemblyMetaVisibility", out _);

    public static string? Property(AnalyzerConfigOptions options, string name)
        => Read(options, "build_property.AssemblyMeta_Strings" + name, "build_property.AssemblyMeta" + name);

    public static string? Metadata(AnalyzerConfigOptions options, string name)
        => Read(options, "build_metadata.AdditionalFiles.AssemblyMeta_" + name, "build_metadata.AdditionalFiles." + name);

    private static string? Read(AnalyzerConfigOptions options, string encodedKey, string legacyKey)
    {
        if (options.TryGetValue(encodedKey, out var encoded))
        {
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            }
            catch (FormatException)
            {
                // A host may supply legacy metadata without our matching MSBuild targets.
            }
        }

        return options.TryGetValue(legacyKey, out var raw) ? raw : null;
    }
}
