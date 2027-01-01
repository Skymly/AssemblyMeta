using System.Collections;
using System.Collections.Immutable;
using System.Text;
using AssemblyMeta.Resources;
using AssemblyMeta.Strings;
using AssemblyMeta.Tasks;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.VisualBasic;

namespace AssemblyMeta.Generator.Tests;

public class DiagnosticExperienceTests
{
    private const string ResxPath = "Strings.resx";

    private static (ImmutableArray<Diagnostic> Diagnostics, string? Source) Generate(bool vb, string? xml)
    {
        var options = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            [ResxPath] = new Dictionary<string, string>
            {
                ["build_metadata.AdditionalFiles.Filename"] = "Strings",
                ["build_metadata.AdditionalFiles.Extension"] = ".resx",
            },
        };
        if (!vb)
            return GeneratorTestHost.Run(new StringsGenerator(), new[] { (ResxPath, xml) }, fileOptions: options);

        var driver = VisualBasicGeneratorDriver.Create(
            ImmutableArray.Create(new AssemblyMeta.Strings.VisualBasic.StringsGenerator().AsSourceGenerator()),
            ImmutableArray.Create<AdditionalText>(new InMemoryAdditionalText(ResxPath, xml)),
            VisualBasicParseOptions.Default,
            new TestAnalyzerConfigOptionsProvider(new Dictionary<string, string> { ["build_property.AssemblyMetaNamespace"] = "" }, options));
        var result = driver.RunGenerators(VisualBasicCompilation.Create("Host")).GetRunResult();
        return (result.Diagnostics, result.Results.Single().GeneratedSources.Single().SourceText.ToString());
    }

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\n")]
    [InlineData(true, "\r\n")]
    public void AM0007_locates_each_skipped_item_and_disappears_for_text(bool vb, string newline)
    {
        var xml = string.Join(newline, "<root>", "  <!-- 😀 -->",
            "  <data name=\"Count\" type=\"System.Int32\"><value>3</value></data>",
            "  <data name=\"Icon\" mimetype=\"binary\"><value>4</value></data>", "</root>");
        var warnings = Generate(vb, xml).Diagnostics;
        Assert.Equal(2, warnings.Length);
        foreach (var (key, line) in new[] { ("Count", 2), ("Icon", 3) })
        {
            var warning = Assert.Single(warnings, d => d.GetMessage().Contains(key));
            Assert.Equal("AM0007", warning.Id);
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            var span = warning.Location.GetLineSpan();
            Assert.Equal(ResxPath, span.Path);
            Assert.Equal(new LinePosition(line, 3), span.StartLinePosition);
            Assert.Equal(xml.IndexOf("data name=\"" + key, StringComparison.Ordinal), warning.Location.SourceSpan.Start);
        }
        var repaired = Generate(vb, xml.Replace(" type=\"System.Int32\"", "").Replace(" mimetype=\"binary\"", ""));
        Assert.Empty(repaired.Diagnostics);
        Assert.Contains("Count", repaired.Source);
        Assert.Contains("Icon", repaired.Source);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(false, "")]
    [InlineData(true, "  ")]
    public void AM0011_has_file_context_without_a_fictitious_position(bool vb, string? xml)
    {
        var diagnostic = Assert.Single(Generate(vb, xml).Diagnostics);
        Assert.Equal("AM0011", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(Location.None, diagnostic.Location);
        var parts = diagnostic.GetMessage().Split(" / ");
        Assert.Equal(2, parts.Length);
        Assert.All(parts, message => Assert.Contains(ResxPath, message));
        if (xml is not null)
        {
            Assert.Contains("empty", parts[0]);
            Assert.DoesNotContain("内容为空", parts[0]);
            Assert.Contains("内容为空", parts[1]);
        }
        Assert.Empty(Generate(vb, "<root/>").Diagnostics);
    }

    [Theory]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\n")]
    public void AM0011_points_to_mismatched_tag_and_disappears_after_repair(bool vb, string newline)
    {

        var broken = "<root>" + newline + "  <data name=\"Hello\"><value>hi</value>" + newline + "  </bad></root>";
        var diagnostic = Assert.Single(Generate(vb, broken).Diagnostics);
        Assert.Equal("AM0011", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        var span = diagnostic.Location.GetLineSpan();
        Assert.Equal(ResxPath, span.Path);
        Assert.Equal(new LinePosition(2, 4), span.StartLinePosition);
        Assert.Equal(broken.IndexOf("bad", StringComparison.Ordinal), diagnostic.Location.SourceSpan.Start);
        Assert.Contains("Fix", diagnostic.GetMessage());
        Assert.Contains("修复", diagnostic.GetMessage());

        var repaired = Generate(vb, broken.Replace("</bad>", "</data>"));
        Assert.Empty(repaired.Diagnostics);
        if (vb)
            Assert.Contains("Const Hello As String = \"hi\"", repaired.Source);
        else
            Assert.Equal("hi", GeneratorTestHost.ExecuteConstant(repaired.Source!, "AssemblyMeta+Strings", "Hello"));
    }

    [Fact]
    public void AM0009_names_item_and_metadata_then_repaired_payload_reads_resource()
    {
        var engine = new RecordingEngine();
        var item = new TaskItem("Note.txt");
        var task = new EncodeResources { BuildEngine = engine, Items = [item] };
        Assert.True(task.Execute());
        var warning = Assert.Single(engine.Warnings);
        Assert.Equal("AM0009", warning.Code);
        Assert.Equal(item.ItemSpec, warning.File);
        Assert.Equal(0, warning.LineNumber);
        Assert.Equal(0, warning.ColumnNumber);
        Assert.Contains("EmbeddedResource", warning.Message);
        Assert.Contains("ManifestResourceName", warning.Message);
        Assert.Contains("LogicalName", warning.Message);
        Assert.Contains("请设置", warning.Message);
        Assert.DoesNotContain("class Note", GeneratorTestHost.Run(new ResourcesGenerator(), ResourcesGenerator.PayloadKey, task.Payload).Source);

        item.SetMetadata("LogicalName", "Demo.Note.txt");
        engine.Warnings.Clear();
        Assert.True(task.Execute());
        Assert.Empty(engine.Warnings);
        var (diagnostics, source) = GeneratorTestHost.Run(new ResourcesGenerator(), ResourcesGenerator.PayloadKey, task.Payload);
        Assert.Empty(diagnostics);
        Assert.Equal("ok", GeneratorTestHost.ExecuteMember(source!, "AssemblyMeta+Resources+Note", "Text", false,
            ("Demo.Note.txt", Encoding.UTF8.GetBytes("ok"))));
    }

    private sealed class RecordingEngine : IBuildEngine
    {
        public List<BuildWarningEventArgs> Warnings { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => "Demo.csproj";
        public void LogWarningEvent(BuildWarningEventArgs e) => Warnings.Add(e);
        public void LogErrorEvent(BuildErrorEventArgs e) => throw new InvalidOperationException(e.Message);
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(string projectFileName, string[] targetNames, IDictionary globalProperties,
            IDictionary targetOutputs) => throw new NotSupportedException();
    }
}
