using System;
using System.Text;
using AssemblyMeta.Core;
using AssemblyMeta.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.VisualBasic;
using Microsoft.CodeAnalysis.Text;

namespace AssemblyMeta.Strings.VisualBasic;

/// <summary>与 C# Strings 生成器读同一组 AdditionalFiles，写成 .g.vb。不引用 C# 生成器项目。</summary>
[Generator(LanguageNames.VisualBasic)]
public sealed class StringsGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var files = StringsOptions.Files(context).Collect();

        var scalars = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) =>
            new ValueTuple<string?, string?>(
                StringsOptions.Property(provider.GlobalOptions, "Namespace"),
                StringsOptions.Property(provider.GlobalOptions, "Visibility")));

        var language = context.ParseOptionsProvider.Select(static (options, _) =>
            options is VisualBasicParseOptions ? 1 : -1);

        context.RegisterSourceOutput(files.Combine(scalars).Combine(language), static (output, input) =>
        {
            var ((resxFiles, scalar), languageVersion) = input;
            if (languageVersion < 0 || (scalar.Item1 is null && scalar.Item2 is null))
            {
                return;
            }

            var result = StringsSource.EmitVisualBasic(scalar.Item1, scalar.Item2, resxFiles);
            foreach (var diagnostic in result.Diagnostics)
            {
                output.ReportDiagnostic(VisualBasicGeneratorHost.Create(diagnostic));
            }

            if (result.Source is not null)
            {
                output.AddSource("AssemblyMeta.Strings.g.vb", SourceText.From(result.Source, Encoding.UTF8));
            }
        });
    }
}
