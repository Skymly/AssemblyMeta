using System;
using System.Collections.Generic;
using AssemblyMeta.Core.Emit;

namespace AssemblyMeta.Core;

/// <summary>一个 resx 源文件连同生成期需要的项元数据。Xml 为 null 视为无法读取。</summary>
public sealed record ResxFileInput(
    string Path,
    string? Xml,
    string? Link,
    string? RelativeDir,
    string? Filename,
    string? Extension,
    string? WithCulture,
    string? Culture,
    string? AssemblyMetaStrings);

/// <summary>把 resx 文件直接收成 Strings 源码和诊断。不读文件，不接 MSBuild 或 Roslyn。</summary>
public static class StringsSource
{
    public static EmitResult Emit(string? ns, string? visibility, IReadOnlyList<ResxFileInput> files, int csharpLanguageVersion)
    {
        var prepared = Prepare(ns, visibility, files);
        return Finish(prepared.Diagnostics, new CSharpSourceEmitter().EmitStrings(prepared.Model, csharpLanguageVersion));
    }

    /// <summary>与 <see cref="Emit"/> 读同一组 resx，写成 Visual Basic。不改 C# 发射。</summary>
    public static EmitResult EmitVisualBasic(string? ns, string? visibility, IReadOnlyList<ResxFileInput> files)
    {
        var prepared = Prepare(ns, visibility, files);
        return Finish(prepared.Diagnostics, new VisualBasicSourceEmitter().EmitStrings(prepared.Model));
    }

    // Decide from metadata before asking the host for the text. An outside file
    // without Link still has to reach Prepare so it can issue AM0010.
    public static bool IsExcluded(ResxFileInput file)
        => IsFalse(file.AssemblyMetaStrings) || IsTrue(file.WithCulture)
            || (string.IsNullOrEmpty(file.WithCulture) && TryPath(file, out var path)
                && StringResourceNaming.IsSatellitePath(path));

    private static bool TryPath(ResxFileInput file, out string path)
    {
        if (FileConstantNaming.TryCreate(new FileConstantNaming.Input(
            file.RelativeDir ?? "", file.Filename ?? "", file.Extension ?? "", file.Link ?? "", ""), out var named))
        {
            path = named.Value;
            return true;
        }

        path = "";
        return false;
    }

    private static PreparedStrings Prepare(string? ns, string? visibility, IReadOnlyList<ResxFileInput> files)
    {
        var diagnostics = new List<DiagnosticReport>();
        var inputs = new List<StringNameInput>();
        foreach (var file in files ?? Array.Empty<ResxFileInput>())
        {
            if (IsExcluded(file))
            {
                continue;
            }

            if (!TryPath(file, out var namedPath))
            {
                inputs.Add(new StringNameInput { OutsideWithoutLink = true, Spec = file.Path });
                continue;
            }

            if (file.Xml is null)
            {
                diagnostics.Add(new DiagnosticReport(
                    "AM0011",
                    "Cannot read resx / resx 无法读取",
                    "Cannot read resx " + file.Path + ". / 无法读取 resx " + file.Path + "。",
                    DiagnosticSeverityKind.Error) { File = file.Path });
                continue;
            }

            if (!ResxReader.TryRead(file.Xml, out var entries, out var skipped, out _, out var position))
            {
                var message = string.IsNullOrWhiteSpace(file.Xml)
                    ? $"Cannot parse resx {file.Path}: empty content. Add a <root/> element. / 无法解析 resx {file.Path}：内容为空。请添加 <root/> 根元素。"
                    : $"Cannot parse resx {file.Path}. Fix the XML syntax and check matching tags. / 无法解析 resx {file.Path}。请修复 XML 语法并检查起止标签是否匹配。";
                diagnostics.Add(new DiagnosticReport(
                    "AM0011",
                    "Cannot parse resx / resx 无法解析",
                    message,
                    DiagnosticSeverityKind.Error) { File = file.Path, Position = position });
                continue;
            }

            foreach (var item in skipped)
            {
                diagnostics.Add(new DiagnosticReport(
                    "AM0007",
                    "Skipped non-string entry / 已跳过非字符串项",
                    $"Skipped non-string entry “{item.Name}” in {file.Path}. Check type and mimetype. / 已跳过 {file.Path} 中的非字符串项“{item.Name}”。请检查 type 和 mimetype。",
                    DiagnosticSeverityKind.Warning) { File = file.Path, Position = item.Position });
            }

            foreach (var entry in entries)
            {
                inputs.Add(new StringNameInput
                {
                    LogicalPath = namedPath,
                    Key = entry.Name,
                    Position = entry.Position,
                    Value = entry.Value,
                    Comment = entry.Comment,
                    Spec = file.Path,
                });
            }
        }

        var named = MemberNames.Name(new MemberNameRequest
        {
            Area = MemberNameArea.Strings,
            Strings = inputs,
        });
        diagnostics.AddRange(named.TaskDiagnostics);

        MemberVisibilityParser.TryParse(visibility, out var parsed, out var recognized);
        if (!recognized)
        {
            diagnostics.Add(new DiagnosticReport(
                "AM0012",
                "Unrecognized AssemblyMetaVisibility / AssemblyMetaVisibility 无法识别",
                "Unrecognized AssemblyMetaVisibility “" + visibility + "”; fell back to internal. / 无法识别 AssemblyMetaVisibility“" + visibility + "”，已使用 internal。",
                DiagnosticSeverityKind.Warning));
        }

        var records = new List<ConstantRecord>(named.Members.Count);
        foreach (var member in named.Members)
        {
            records.Add(new ConstantRecord(member.Name, member.Value, member.Type, member.Comment));
        }

        return new PreparedStrings
        {
            Diagnostics = diagnostics,
            Model = new ConstantsModel
            {
                Namespace = ns,
                Visibility = parsed,
                Constants = records,
                NamesAreFinal = true,
                NamingDiagnostics = named.GeneratorDiagnostics,
            },
        };
    }

    private static EmitResult Finish(List<DiagnosticReport> diagnostics, EmitResult emitted)
    {
        diagnostics.AddRange(emitted.Diagnostics);
        return new EmitResult { Source = emitted.Source, Diagnostics = diagnostics };
    }

    private static bool IsTrue(string? value)
        => string.Equals(value?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

    private static bool IsFalse(string? value)
        => string.Equals(value?.Trim(), "false", StringComparison.OrdinalIgnoreCase);

    private sealed class PreparedStrings
    {
        public List<DiagnosticReport> Diagnostics { get; init; } = new();

        public ConstantsModel Model { get; init; } = new();
    }
}