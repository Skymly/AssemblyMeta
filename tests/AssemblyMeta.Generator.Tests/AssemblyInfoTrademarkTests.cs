using System.Collections.Immutable;
using AssemblyMeta.AssemblyInfo;
using AssemblyMeta.Core;
using AssemblyMeta.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.VisualBasic;
using VbGenerator = AssemblyMeta.AssemblyInfo.VisualBasic.AssemblyInfoGenerator;

namespace AssemblyMeta.Generator.Tests;

public sealed class AssemblyInfoTrademarkTests
{
    private const string Legacy = "QU1BSQEAAAALAAAAAAAAAAgAAABpbnRlcm5hbAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==";
    private const string Extended = "QU1BSQIAAAAMAAAAAAAAAAgAAABpbnRlcm5hbAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAYAAABTa3nihKI=";

    private static string Encode(string? include, string? value, string? visibility = null)
    {
        var task = new EncodeAssemblyInfo { IncludeTrademark = include, Trademark = value, Visibility = visibility };
        Assert.True(task.Execute());
        return task.Payload;
    }

    [Fact]
    public void OnlyExplicitOptInExtendsTheLegacyPayload()
    {
        Assert.Equal(Legacy, Encode(null, "ignored"));
        Assert.Equal(Legacy, Encode("false", "changed"));
        Assert.Equal(Legacy, Encode("yes", "ignored"));
        Assert.Equal(Extended, Encode(" True ", "Sky™"));
        Assert.Equal(Encode("true", ""), Encode("true", null));
        Assert.True(PayloadCodec.TryDecodeAssemblyInfo(Encode("true", null), out var empty));
        Assert.Equal("", empty.Trademark);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CompiledTrademarkPreservesTextAndVisibility(bool vb, bool isPublic)
    {
        const string value = "  商标™ \"Sky\" \\ #;\n第二行  ";
        var payload = Encode("true", value, isPublic ? "public" : "internal");
        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Microsoft.VisualBasic.Constants).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "System.Runtime.dll")),
        };
        Compilation input = vb
            ? VisualBasicCompilation.Create("Probe", references: references, options:
                new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optionStrict: OptionStrict.On,
                    globalImports: new[] { GlobalImport.Parse("Microsoft.VisualBasic") }))
            : CSharpCompilation.Create("Probe", references: references, options:
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = vb
            ? VisualBasicGeneratorDriver.Create(ImmutableArray.Create(new VbGenerator().AsSourceGenerator()), parseOptions: VisualBasicParseOptions.Default)
            : CSharpGeneratorDriver.Create(new AssemblyInfoGenerator());
        driver.WithUpdatedAnalyzerConfigOptions(new TestAnalyzerConfigOptionsProvider(
            new Dictionary<string, string> { [AssemblyInfoGenerator.PayloadKey] = payload }))
            .RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
        Assert.Empty(diagnostics);
        using var stream = new MemoryStream();
        var result = output.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        var info = Assert.Single(System.Reflection.Assembly.Load(stream.ToArray()).GetTypes(), type => type.Name == "Info");
        var fields = info.GetFields();
        Assert.Equal(10, fields.Length);
        var mark = Assert.Single(fields, field => field.Name == "Trademark");
        Assert.Equal(isPublic, mark.IsInitOnly);
        Assert.Equal(!isPublic, mark.IsLiteral);
        Assert.Equal(value, mark.GetValue(null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrademarkToggleAndValueChangesInvalidateCachedInfo(bool vb)
    {
        IIncrementalGenerator generator = vb ? new VbGenerator() : new AssemblyInfoGenerator();
        var generators = ImmutableArray.Create(generator.AsSourceGenerator());
        var options = new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true);
        GeneratorDriver driver = vb
            ? VisualBasicGeneratorDriver.Create(generators, default, VisualBasicParseOptions.Default, null, options)
            : CSharpGeneratorDriver.Create(generators, driverOptions: options);
        Compilation compilation = vb ? VisualBasicCompilation.Create("Probe") : CSharpCompilation.Create("Probe");

        string Run(string? payload, IncrementalStepRunReason expected)
        {
            if (payload != null)
            {
                driver = driver.WithUpdatedAnalyzerConfigOptions(new TestAnalyzerConfigOptionsProvider(
                    new Dictionary<string, string> { [AssemblyInfoGenerator.PayloadKey] = payload }));
            }
            driver = driver.RunGenerators(compilation);
            var result = Assert.Single(driver.GetRunResult().Results);
            Assert.Empty(result.Diagnostics);
            var outputs = result.TrackedOutputSteps.Values.SelectMany(steps => steps).SelectMany(step => step.Outputs);
            Assert.Equal(expected, Assert.Single(outputs).Reason);
            return Assert.Single(result.GeneratedSources).SourceText.ToString();
        }

        var original = Run(Legacy, IncrementalStepRunReason.New);
        Assert.DoesNotContain("Trademark", original);
        var enabled = Run(Extended, IncrementalStepRunReason.Modified);
        Assert.Contains("Trademark", enabled);
        Assert.Contains("Sky™", enabled);
        Assert.Equal(enabled, Run(null, IncrementalStepRunReason.Cached));
        var changed = Run(Encode("true", "NewMark"), IncrementalStepRunReason.Modified);
        Assert.Contains("NewMark", changed);
        Assert.DoesNotContain("Sky™", changed);
        Assert.Equal(original, Run(Legacy, IncrementalStepRunReason.Modified));
        Assert.Equal(original, Run(Encode("false", "ignored"), IncrementalStepRunReason.Cached));
    }
}
