using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using AssemblyMeta.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.VisualBasic;

namespace AssemblyMeta.Generator.Tests;

public partial class VisualBasicEmissionTests
{
    [Fact]
    public void Constants_matching_the_enclosing_class_are_renamed_before_insertion()
    {
        var result = MemberNames.Name(new MemberNameRequest
        {
            Area = MemberNameArea.Constants,
            Constants = new[]
            {
                new ConstantNameInput { Name = "Constants", Value = "root" },
                new ConstantNameInput { Name = "Group.Group", Value = "nested" },
            },
        });
        Assert.Equal(new[] { "Constants_", "Group.Group_" }, result.Members.Select(m => m.Name));
        Assert.Equal(2, result.GeneratorDiagnostics.Count);
        Assert.All(result.GeneratorDiagnostics, report => Assert.Equal("AM0008", report.Id));
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal,
            result.Members.Select(m => new ConstantRecord(m.Name, m.Value, m.Type, m.Comment)).ToArray(),
            result.GeneratorDiagnostics);
        var source = SourceEmission.Emit(payload, SourceKind.Constants, 703).Source!;
        Assert.DoesNotContain("#nullable", source);
        Assert.Contains("#nullable enable", SourceEmission.Emit(payload, SourceKind.Constants, 800).Source!);
        CompileCSharp(source, "RenamedConstants");
        CompileVisualBasic(VisualBasicSourceEmission.Emit(payload, SourceKind.Constants).Source!, "RenamedVisualBasic");
    }

    [Fact]
    public void VB_rejects_lone_underscore_and_preserves_wide_keywords()
    {
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal,
            new ConstantRecord[] { new("_", "bad", "string", ""), new("Ｃｌａｓｓ", "ok", "string", "") },
            Array.Empty<DiagnosticReport>());
        var vb = VisualBasicSourceEmission.Emit(payload, SourceKind.Constants);
        Assert.Equal("AM0002", Assert.Single(vb.Diagnostics).Id);
        Assert.Contains("[Ｃｌａｓｓ]", vb.Source);
        CompileVisualBasic(vb.Source!, "WideKeyword");
    }

    [Fact]
    public void Encoder_rejects_payloads_the_reader_cannot_accept()
    {
        var records = Enumerable.Range(0, 25000).Select(i => new ConstantRecord("K" + i, "v", "string", "")).ToArray();
        string Encode(ConstantRecord[] items) => PayloadCodec.EncodeConstants(null, MemberVisibility.Internal,
            items, Array.Empty<DiagnosticReport>());
        Assert.True(PayloadCodec.TryDecodeConstants(Encode(records[..^1]), out var accepted));
        Assert.Equal(24999, accepted.Constants.Count);
        var error = Assert.Throws<PayloadLimitException>(() => Encode(records));
        Assert.Contains("100003", error.Message);
        Assert.Contains("100000", error.Message);
        var huge = new ConstantRecord("X", new string('中', 5_333_334), "string", "");
        Assert.Contains("16000000", Assert.Throws<PayloadLimitException>(() => Encode(new[] { huge })).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Strings_cache_ignores_unrelated_options_and_sorts_after_conflict_resolution(bool vb)
    {
        var first = new CountingFile("Z.resx");
        var last = new CountingFile("A.resx");
        var excluded = new CountingFile("No.resx");
        var satellite = new CountingFile("Text.en.resx");
        var files = ImmutableArray.Create<AdditionalText>(first, last, excluded, satellite);
        TestAnalyzerConfigOptionsProvider Options(string other, string omit = "false")
        {
            var global = new Dictionary<string, string>
            {
                ["build_property.Other"] = other,
                ["build_property.AssemblyMeta_StringsNamespace"] = Encode("Demo"),
            };
            var metadata = new Dictionary<string, IReadOnlyDictionary<string, string>>();
            foreach (var file in files)
            {
                metadata[file.Path] = new Dictionary<string, string>
                {
                    ["build_metadata.AdditionalFiles.AssemblyMeta_Link"] = Encode("A#B/" + file.Path),
                    ["build_metadata.AdditionalFiles.Link"] = "A",
                    ["build_metadata.AdditionalFiles.AssemblyMetaStrings"] = file == excluded ? omit : "true",
                };
            }
            return new TestAnalyzerConfigOptionsProvider(global, metadata);
        }

        static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        Compilation host = vb ? VisualBasicCompilation.Create("Host") : CSharpCompilation.Create("Host");
        GeneratorDriver Create(ImmutableArray<AdditionalText> inputs) => vb
            ? VisualBasicGeneratorDriver.Create(
                ImmutableArray.Create(new AssemblyMeta.Strings.VisualBasic.StringsGenerator().AsSourceGenerator()),
                inputs, VisualBasicParseOptions.Default, Options("0"))
            : CSharpGeneratorDriver.Create(new[] { new AssemblyMeta.Strings.StringsGenerator().AsSourceGenerator() },
                inputs, CSharpParseOptions.Default, Options("0"));

        static string Hash(GeneratorDriver driver)
        {
            var result = driver.GetRunResult();
            Assert.Empty(result.Diagnostics);
            var source = Assert.Single(result.GeneratedTrees).GetText().ToString();
            Assert.Contains("A_B", source);
            Assert.Contains("Demo", source);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
        }

        var driver = Create(files).RunGenerators(host);
        var expected = Hash(driver);
        Assert.Equal((1, 1, 0, 0), (first.Reads, last.Reads, excluded.Reads, satellite.Reads));
        driver = driver.WithUpdatedAnalyzerConfigOptions(Options("1")).RunGenerators(host);
        Assert.Equal(expected, Hash(driver));
        Assert.Equal((1, 1, 0, 0), (first.Reads, last.Reads, excluded.Reads, satellite.Reads));
        var swapped = files.Reverse().ToImmutableArray();
        Assert.Equal(expected, Hash(Create(swapped).RunGenerators(host)));
        Assert.Equal(expected, Hash(driver.ReplaceAdditionalTexts(swapped).RunGenerators(host)));
        Assert.NotEqual(expected, Hash(driver.WithUpdatedAnalyzerConfigOptions(Options("2", "true")).RunGenerators(host)));
        Assert.Equal((1, 0), (excluded.Reads, satellite.Reads));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Invalid_string_key_has_the_real_data_location(bool vb)
    {
        const string xml = "<root>\r\n  <data name=\"___\"><value>ignored</value></data></root>";
        var input = new[] { new ResxFileInput("Strings.resx", xml, null, "", "Strings", ".resx", "false", "", null) };
        var result = vb ? StringsSource.EmitVisualBasic("Demo", "", input) : StringsSource.Emit("Demo", "", input, 703);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("AM0010", diagnostic.Id);
        Assert.Equal("Strings.resx", diagnostic.File);
        Assert.Equal((xml.IndexOf("data", StringComparison.Ordinal), 1, 3), diagnostic.Position);
    }

    private sealed class CountingFile(string path) : AdditionalText
    {
        public override string Path => path;
        public int Reads { get; private set; }

        public override SourceText GetText(CancellationToken cancellationToken = default)
        {
            Reads++;
            return SourceText.From("<root><data name=\"Key\"><value>value</value></data></root>");
        }
    }
}
