using System.Reflection;
using System.Text;
using AssemblyMeta.Core;
using Microsoft.CodeAnalysis.CSharp;

namespace AssemblyMeta.Generator.Tests;

public partial class VisualBasicEmissionTests
{
    [Theory]
    [InlineData("Hello\nWorld")]
    [InlineData("A\u007fB")]
    [InlineData("\u007f")]
    [InlineData("Hello\u2028World")]
    [InlineData("Hello\u2029World")]
    [InlineData("“")]
    [InlineData("“”")]
    [InlineData("点击“确认”保存")]
    [InlineData("“”\"“””\t中\nEnglish＂")]
    public void Resx_values_are_attribute_constants_even_with_shadowing(string value)
    {
        var xml = $"""
            <root>
              <data name="vbLf"><value>BREAK</value></data>
              <data name="VbTaB"><value>OTHER</value></data>
              <data name="Welcome"><value>{value}</value></data>
            </root>
            """;
        var files = new[] { new ResxFileInput("Strings.resx", xml, null, "", "Strings", ".resx", "false", "", null) };
        var cs = StringsSource.Emit("Sample", "internal", files, 1200);
        var vb = StringsSource.EmitVisualBasic("Sample", "internal", files);
        AssertAttributeValue(cs.Source!, vb.Source!, "Strings.Welcome", value);
    }

    [Fact]
    public void More_control_characters_are_not_captured_by_members()
    {
        const string value = "\0\b\f\v";
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal, new ConstantRecord[]
        {
            new("vbNullChar", "wrong", "string", ""),
            new("vbBack", "wrong", "string", ""),
            new("vbFormFeed", "wrong", "string", ""),
            new("vbVerticalTab", "wrong", "string", ""),
            new("Banner", value, "string", ""),
        }, Array.Empty<DiagnosticReport>());
        AssertAttributeValue(SourceEmission.Emit(payload, SourceKind.Constants, 1200).Source!,
            VisualBasicSourceEmission.Emit(payload, SourceKind.Constants).Source!, "Constants.Banner", value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nested_constants_and_assembly_info_keep_quotes_and_controls(bool info)
    {
        const string value = "“确认”\r\n“”\"\tOK";
        var payload = info
            ? PayloadCodec.EncodeAssemblyInfo(new AssemblyInfoModel { Namespace = "Sample", Title = value })
            : PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal, new ConstantRecord[]
            {
                new("Area.VBLF", "BREAK", "string", ""),
                new("Area.vbTab", "OTHER", "string", ""),
                new("Area.Title", value, "string", ""),
            }, Array.Empty<DiagnosticReport>());
        var kind = info ? SourceKind.AssemblyInfo : SourceKind.Constants;
        AssertAttributeValue(SourceEmission.Emit(payload, kind, 1200).Source!,
            VisualBasicSourceEmission.Emit(payload, kind).Source!, info ? "Info.Title" : "Constants.Area.Title",
            value.Replace("\r\n", "\n"));
    }

    private static void AssertAttributeValue(string cs, string vb, string path, string expected)
    {
        var attribute = $"System.Reflection.AssemblyMetadata(\"key\", Sample.AssemblyMeta.{path})";
        var csAssembly = CompileCSharp($"[assembly: {attribute}]\n" + cs, "CsAttribute");
        var vbAssembly = CompileVisualBasic(vb.Replace("Namespace Global.Sample",
            $"<Assembly: {attribute}>\nNamespace Global.Sample"), "VbAttribute");
        foreach (var assembly in new[] { csAssembly, vbAssembly })
        {
            Assert.Equal(expected, assembly.GetCustomAttribute<AssemblyMetadataAttribute>()!.Value);
            Assert.Equal(expected, ReadConstants(assembly)[path.Split('.').Last()]);
        }
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp10, "\u2028")]
    [InlineData(LanguageVersion.CSharp10, "\u2029")]
    [InlineData(LanguageVersion.CSharp11, "\u2028")]
    [InlineData(LanguageVersion.CSharp12, "\u2029")]
    [InlineData(LanguageVersion.CSharp10, "\r\n\u2028\n\u2029\r")]
    [InlineData(LanguageVersion.CSharp11, "\r\n\u2028\n\u2029\r")]
    [InlineData(LanguageVersion.CSharp12, "\n\u2029\"\"\"\u2028\n")]
    public void CSharp_preserves_unicode_separators(LanguageVersion language, string middle)
    {
        var value = "Hello" + middle + "World";
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal,
            new[] { new ConstantRecord("Value", value, "string", "") }, Array.Empty<DiagnosticReport>());
        var source = SourceEmission.Emit(payload, SourceKind.Constants, (int)language).Source!;
        var assembly = CompileCSharp(source, "CsSeparator", language: language);
        var expected = language >= LanguageVersion.CSharp11 ? value.Replace("\r\n", "\n").Replace('\r', '\n') : value;
        Assert.Equal(expected, ReadConstants(assembly)["Value"]);
    }

    [Theory]
    [InlineData("byte", "256")]
    [InlineData("System.SByte", "-129")]
    [InlineData("short", "0x8000")]
    [InlineData("ushort", "-1")]
    [InlineData("int", "1e+")]
    [InlineData("int", "1.0")]
    [InlineData("int", "0xFFFFFFFF")]
    [InlineData("uint", "4294967296U")]
    [InlineData("long", "-9223372036854775809")]
    [InlineData("ulong", "0x10000000000000000UL")]
    [InlineData("double", "1e-")]
    [InlineData("double", "1e999d")]
    [InlineData("float", "3.5e38f")]
    [InlineData("decimal", "79228162514264337593543950336m")]
    [InlineData("int", "42u")]
    [InlineData("float", "1.5d")]
    [InlineData("int", "1_")]
    [InlineData("int", "0x_")]
    [InlineData("double", "1e_2")]
    [InlineData("double", "1_.5d")]
    public void Invalid_number_reports_only_AM0013_and_omits_the_bad_member(string type, string value)
    {
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal,
            new[] { new ConstantRecord("BadValue", value, type, ""), new ConstantRecord("Good", "0x1F", "int", "") },
            Array.Empty<DiagnosticReport>());
        var result = VisualBasicSourceEmission.Emit(payload, SourceKind.Constants);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("AM0013", diagnostic.Id);
        Assert.Equal(DiagnosticSeverityKind.Error, diagnostic.Severity);
        Assert.DoesNotContain("BadValue", result.Source);
        Assert.Equal(31, ReadConstants(CompileVisualBasic(result.Source!, "GoodNumber"))["Good"]);
    }

    [Fact]
    public void Unicode_separators_in_comments_do_not_end_the_generated_comment()
    {
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal,
            new[] { new ConstantRecord("Example", "ok", "string", "A\u2028B\u2029C") }, Array.Empty<DiagnosticReport>());
        var cs = SourceEmission.Emit(payload, SourceKind.Constants, 1200).Source!;
        var vb = VisualBasicSourceEmission.Emit(payload, SourceKind.Constants).Source!;
        Assert.Equal("ok", ReadConstants(CompileCSharp(cs, "CsComments"))["Example"]);
        Assert.Equal("ok", ReadConstants(CompileVisualBasic(vb, "VbComments"))["Example"]);
    }

    [Fact]
    public void Missing_resource_message_contains_the_quoted_manifest_name()
    {
        var payload = PayloadCodec.EncodeResources("Sample", MemberVisibility.Internal,
            new[] { new ResourceRecord("Content.Note", "Sample.Missing.txt", "") }, Array.Empty<DiagnosticReport>());
        var source = VisualBasicSourceEmission.Emit(payload, SourceKind.Resources).Source!;
        var assembly = CompileVisualBasic(source, "MissingResource", infer: false);
        var note = assembly.GetTypes().Single(t => t.Name == "Note");
        var ex = Assert.Throws<TargetInvocationException>(() => note.GetMethod("GetStream")!.Invoke(null, null));
        Assert.Contains("“Sample.Missing.txt”", Assert.IsType<InvalidOperationException>(ex.InnerException).Message);
    }

    [Fact]
    public void Numeric_boundaries_and_exponents_match_csharp()
    {
        var values = new ConstantRecord[]
        {
            new("Low", "-128", "sbyte", ""),
            new("High", "0xff", "byte", ""),
            new("Min16", "-32768", "short", ""),
            new("Max16", "65535", "ushort", ""),
            new("Min32", "-2147483648", "int", ""),
            new("Max32", "4294967295u", "uint", ""),
            new("Min64", "-9223372036854775808L", "long", ""),
            new("Max64", "0xffff_ffff_ffff_ffffLu", "ulong", ""),
            new("LargeHex", "0xFFFFFFFFL", "System.Int64", ""),
            new("NegativeHex", "-0x8000", "short", ""),
            new("Approx", "1.25e+3f", "float", ""),
            new("Small", "1e-8D", "double", ""),
            new("Exact", "79228162514264337593543950335m", "decimal", ""),
        };
        var payload = PayloadCodec.EncodeConstants("Sample", MemberVisibility.Internal, values, Array.Empty<DiagnosticReport>());
        var cs = SourceEmission.Emit(payload, SourceKind.Constants, 1200);
        var vb = VisualBasicSourceEmission.Emit(payload, SourceKind.Constants);
        Assert.Empty(vb.Diagnostics);
        var expected = ReadConstants(CompileCSharp(cs.Source!, "CsNumbers"));
        var actual = ReadConstants(CompileVisualBasic(vb.Source!, "VbNumbers"));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Strict_resources_support_both_inference_settings(bool infer)
    {
        var payload = PayloadCodec.EncodeResources("Sample", MemberVisibility.Internal,
            new[] { new ResourceRecord("Content.Note", "Sample.Note.txt", "") }, Array.Empty<DiagnosticReport>());
        var bytes = Encoding.UTF8.GetBytes("ok");
        var source = VisualBasicSourceEmission.Emit(payload, SourceKind.Resources).Source!;
        var assembly = CompileVisualBasic(source, "Resources" + infer, "Sample.Note.txt", bytes, infer);
        Assert.Equal("ok", ReadResourceText(assembly));
        var note = assembly.GetTypes().Single(t => t.Name == "Note");
        Assert.Equal(bytes, (byte[])note.GetMethod("GetBytes")!.Invoke(null, null)!);
        using var stream = (Stream)note.GetMethod("GetStream")!.Invoke(null, null)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        Assert.Equal(bytes, copy.ToArray());
    }
}
