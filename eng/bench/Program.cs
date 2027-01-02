using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using AssemblyMeta.AssemblyInfo;
using AssemblyMeta.Constants;
using AssemblyMeta.Core;
using AssemblyMeta.Git;
using AssemblyMeta.Metadata;
using AssemblyMeta.Project;
using AssemblyMeta.Resources;
using AssemblyMeta.Strings;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

using System.Globalization;
using System.Text.Json;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static Microsoft.CodeAnalysis.IncrementalStepRunReason;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var smoke = args switch
{
    [] => false,
    ["--smoke"] => true,
    _ => throw new ArgumentException("Expected [--smoke]"),
};
const int seed = 130;
var size = smoke ? 64 : 5000;
var warmup = smoke ? 2 : 10;
var iterations = smoke ? 3 : 51;
var parse = new CSharpParseOptions(LanguageVersion.CSharp12);
var compilation = CSharpCompilation.Create("AssemblyMeta.Bench.Input",
    [CSharpSyntaxTree.ParseText("namespace Host; internal static class Marker {}", parse)],
    [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
    new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

var cases = new Fixture[]
{
    Payload("AssemblyInfo", "Skymly", new AssemblyInfoGenerator(), AssemblyInfoGenerator.PayloadKey, PayloadCodec.EncodeAssemblyInfo(new AssemblyInfoModel
    {
        Configuration = "Release",
        Company = "Skymly",
        Title = "AssemblyMeta",
        Description = "bench",
        Product = "AssemblyMeta",
        Copyright = "2026",
        Version = "1.0.0.0",
        InformationalVersion = "1.0.0",
        FileVersion = "1.0.0.0",
    })),
    Payload("Constants", "TimeoutSeconds = 30", new ConstantsGenerator(), ConstantsGenerator.PayloadKey, PayloadCodec.EncodeConstants(null, MemberVisibility.Internal, new[]
    {
        new ConstantRecord("Http.TimeoutSeconds", "30", "int", ""),
    }, Array.Empty<DiagnosticReport>())),
    Payload("Project", ".NETCoreApp", new ProjectGenerator(), ProjectGenerator.PayloadKey, PayloadCodec.EncodeProject(null, MemberVisibility.Internal, new[]
    {
        new ConstantRecord("AssemblyName", "Bench", "string", ""),
        new ConstantRecord("TargetFrameworkIdentifier", ".NETCoreApp", "string", ""),
    })),
    Payload("Metadata", "https://github.com/Skymly/AssemblyMeta", new MetadataGenerator(), MetadataGenerator.PayloadKey, PayloadCodec.EncodeMetadata(null, MemberVisibility.Internal, new[]
    {
        new ConstantRecord("RepositoryUrl", "https://github.com/Skymly/AssemblyMeta", "string", ""),
    })),
    Payload("Git", "0123456789abcdef", new GitGenerator(), GitGenerator.PayloadKey, PayloadCodec.EncodeGit(new GitModel
    {
        Commit = "0123456789abcdef",
        Sha = "012345678",
        Root = "fixtures/repository/",
        Url = "https://github.com/Skymly/AssemblyMeta",
        Branch = "goal/v1",
    })),
    Payload("Resources", "Bench.Content.Docs.License.md", new ResourcesGenerator(), ResourcesGenerator.PayloadKey, PayloadCodec.EncodeResources(null, MemberVisibility.Internal, new[]
    {
        new ResourceRecord("Content.Docs.License", "Bench.Content.Docs.License.md", ""),
    }, Array.Empty<DiagnosticReport>())),
    Strings("First.Strings", 1),
    Constants("Unchanged.Constants", 32),
    Constants("SingleEdit.Constants", 32),
    Constants("Large.Constants", size),
    Strings("Large.Resx", size),
};
var results = cases.Select(Measure).ToArray();
Console.WriteLine(JsonSerializer.Serialize(new { smoke, seed, size, warmup, iterations,
    runtime = Environment.Version.ToString(), processors = Environment.ProcessorCount,
    affinity = OperatingSystem.IsWindows() || OperatingSystem.IsLinux()
        ? Process.GetCurrentProcess().ProcessorAffinity.ToString("x") : "n/a",
    roslyn = typeof(GeneratorDriver).Assembly.GetName().Version!.ToString(), results },
    new JsonSerializerOptions { WriteIndented = true }));

Fixture Payload(string name, string marker, IIncrementalGenerator generator, string key, string payload)
    => new("First." + name, generator, Options(key, payload), payload.Length, New,
        source => Require(source.ToString().Contains(marker, StringComparison.Ordinal), name + ": missing " + marker));

static BenchOptionsProvider Options(string key, string payload) => new(new Dictionary<string, string> { [key] = payload });

Fixture Constants(string name, int count)
{
    var reason = name switch
    {
        "Unchanged.Constants" => Cached,
        "SingleEdit.Constants" => Modified,
        _ => New,
    };
    var values = Values(count);
    var edited = values.ToArray();
    edited[count / 2] += "X";
    static string Encode(string[] input) => PayloadCodec.EncodeConstants(null, MemberVisibility.Internal,
        input.Select((value, i) => new ConstantRecord($"Key{i}", value, "string", "")).ToArray(), []);
    var payload = Encode(values);
    return new(name, new ConstantsGenerator(), Options(ConstantsGenerator.PayloadKey, payload), payload.Length,
        reason, source => CheckFields(source, values),
        Alternate: reason == Modified ? Options(ConstantsGenerator.PayloadKey, Encode(edited)) : null,
        CheckAlternate: source => CheckFields(source, edited));
}

static string[] Values(int count)
{
    var random = new Random(seed);
    return Enumerable.Range(0, count).Select(_ => $"Value{random.Next():X8}").ToArray();
}

Fixture Strings(string name, int count)
{
    var values = Values(count);
    var xml = "<root>" + string.Concat(values.Select((value, i) =>
        $"<data name=\"Key{i}\" xml:space=\"preserve\"><value>{value}</value></data>")) + "</root>";
    // A direct Strings package import exposes the namespace even when it is empty.
    var globalOptions = new Dictionary<string, string> { ["build_property.AssemblyMeta_StringsNamespace"] = "" };
    var options = new BenchOptionsProvider(globalOptions, new Dictionary<string, string>
    {
        ["build_metadata.AdditionalFiles.Filename"] = "Strings",
        ["build_metadata.AdditionalFiles.Extension"] = ".resx",
    });
    return new(name, new StringsGenerator(), options, xml.Length, New, source => CheckFields(source, values),
        [new BenchAdditionalText("/repo/Strings.resx", xml)]);
}

static void CheckFields(SourceText source, string[] values)
{
    var tree = CSharpSyntaxTree.ParseText(source);
    Require(!tree.GetDiagnostics().Any(), "Invalid generated syntax");
    var fields = tree.GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>()
        .Where(field => field.Modifiers.Any(SyntaxKind.ConstKeyword))
        .SelectMany(field => field.Declaration.Variables)
        .ToDictionary(v => v.Identifier.ValueText, v => v.Initializer!.Value.GetFirstToken().ValueText);
    Require(fields.Count == values.Length, $"Expected {values.Length} constants, got {fields.Count}");
    for (var i = 0; i < values.Length; i++)
        Require(fields[$"Key{i}"] == values[i], $"Wrong value for Key{i}");
}

object Measure(Fixture item)
{
    GeneratorDriver Create() => CSharpGeneratorDriver.Create([item.Generator.AsSourceGenerator()],
        additionalTexts: item.Files.IsDefault ? [] : item.Files, parseOptions: parse, optionsProvider: item.Options,
        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    GeneratorDriver driver = Create().RunGenerators(compilation);
    var baseline = Validate(driver, New);
    item.Check(baseline);
    SourceText? alternate = null;
    if (item.Reason == Modified)
    {
        var changed = driver.WithUpdatedAnalyzerConfigOptions(item.Alternate!).RunGenerators(compilation);
        alternate = Validate(changed, Modified);
        item.CheckAlternate!(alternate);
        Require(!alternate.ContentEquals(baseline), "Edit produced identical output");
    }

    var times = new double[iterations];
    var bytes = new long[iterations];
    for (var i = 0; i < warmup + iterations; i++)
    {
        // Retain the returned immutable driver across warmup and samples. Toggle just one value.
        var edit = item.Reason == Modified && i % 2 == 0;
        if (item.Reason == New)
            driver = Create();
        else if (item.Reason == Modified)
            driver = driver.WithUpdatedAnalyzerConfigOptions(edit ? item.Alternate! : item.Options);

        var before = GC.GetTotalAllocatedBytes(precise: true);
        var start = Stopwatch.GetTimestamp();
        driver = driver.RunGenerators(compilation);
        var elapsed = Stopwatch.GetTimestamp() - start;
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;

        var actual = Validate(driver, item.Reason);
        Require(actual.ContentEquals(edit ? alternate! : baseline), item.Name + ": unexpected output");
        if (i >= warmup)
        {
            times[i - warmup] = elapsed * 1_000_000d / Stopwatch.Frequency;
            bytes[i - warmup] = allocated;
        }
    }
    return new { item.Name, item.InputChars, sourceChars = baseline.Length, reason = item.Reason.ToString(),
        medianUs = times.Order().ElementAt(iterations / 2), medianBytes = bytes.Order().ElementAt(iterations / 2),
        samplesUs = times, samplesBytes = bytes };
}

static SourceText Validate(GeneratorDriver driver, IncrementalStepRunReason expected)
{
    var result = driver.GetRunResult().Results.Single();
    if (result.Exception != null || !result.Diagnostics.IsEmpty)
        throw new InvalidOperationException(string.Join("; ", result.Diagnostics), result.Exception);
    var reason = result.TrackedOutputSteps.Values.SelectMany(steps => steps)
        .SelectMany(step => step.Outputs).Single().Reason;
    Require(reason == expected, $"Expected {expected} output, got {reason}");
    return result.GeneratedSources.Single().SourceText;
}

static void Require(bool valid, string message)
{
    if (!valid) throw new InvalidOperationException(message);
}

file sealed record Fixture(string Name, IIncrementalGenerator Generator, BenchOptionsProvider Options,
    int InputChars, IncrementalStepRunReason Reason, Action<SourceText> Check,
    ImmutableArray<AdditionalText> Files = default, BenchOptionsProvider? Alternate = null,
    Action<SourceText>? CheckAlternate = null);

file sealed class BenchAdditionalText : AdditionalText
{
    private readonly SourceText _text;

    public BenchAdditionalText(string path, string text)
    {
        Path = path;
        _text = SourceText.From(text);
    }

    public override string Path { get; }

    public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
}

file sealed class BenchOptions : AnalyzerConfigOptions
{
    private readonly IReadOnlyDictionary<string, string> _values;

    public BenchOptions(IReadOnlyDictionary<string, string> values)
    {
        _values = values;
    }

    public override bool TryGetValue(string key, out string value)
        => _values.TryGetValue(key, out value!);
}

file sealed class BenchOptionsProvider : AnalyzerConfigOptionsProvider
{
    private readonly AnalyzerConfigOptions _fileOptions;

    public BenchOptionsProvider(IReadOnlyDictionary<string, string> global, IReadOnlyDictionary<string, string>? file = null)
    {
        GlobalOptions = new BenchOptions(global);
        _fileOptions = file is null ? GlobalOptions : new BenchOptions(file);
    }

    public override AnalyzerConfigOptions GlobalOptions { get; }

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _fileOptions;
}