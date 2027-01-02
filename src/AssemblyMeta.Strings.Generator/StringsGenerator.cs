using System;
using System.Text;
using AssemblyMeta.Core;
using AssemblyMeta.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace AssemblyMeta.Strings;

/// <summary>
/// resx 经 AdditionalFiles 直读，由宿主提供最新文本；标量（命名空间、可见性）经 build_property。
/// 卫星过滤与 AssemblyMetaStrings 排除在这里按 build_metadata.AdditionalFiles.* 逐项判定。
/// </summary>
[Generator(LanguageNames.CSharp)]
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
            options is CSharpParseOptions csharp
                ? (int)csharp.LanguageVersion
                : -1);

        context.RegisterSourceOutput(files.Combine(scalars).Combine(language), static (output, input) =>
        {
            var ((resxFiles, scalars), languageVersion) = input;
            if (languageVersion < 0 || (scalars.Item1 is null && scalars.Item2 is null))
            {
                return;
            }

            var result = StringsSource.Emit(scalars.Item1, scalars.Item2, resxFiles, languageVersion);
            foreach (var diagnostic in result.Diagnostics)
            {
                output.ReportDiagnostic(GeneratorHost.Create(diagnostic));
            }

            if (result.Source is not null)
            {
                output.AddSource("AssemblyMeta.Strings.g.cs", SourceText.From(result.Source, Encoding.UTF8));
            }
        });
    }
}
