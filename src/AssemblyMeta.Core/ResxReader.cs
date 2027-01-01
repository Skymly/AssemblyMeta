using System;
using System.Collections.Generic;
using System.Xml.Linq;

namespace AssemblyMeta.Core;

/// <summary>读取 resx 里的字符串项。带 type 或 mimetype 的非字符串项记入 skipped。</summary>
public static class ResxReader
{
    public readonly record struct Entry(string Name, string Value, string Comment)
    {
        internal (int Offset, int Line, int Column)? Position { get; init; }
    }

    public static bool TryRead(string? xml, out IReadOnlyList<Entry> entries, out IReadOnlyList<string> skipped, out string? error)
    {
        var success = TryRead(xml, out entries, out var ignored, out error, out _);
        skipped = ignored.ConvertAll(item => item.Name);
        return success;
    }

    internal readonly record struct SkippedEntry(string Name, (int Offset, int Line, int Column)? Position);

    internal static bool TryRead(string? xml, out IReadOnlyList<Entry> entries, out List<SkippedEntry> skipped,
        out string? error, out (int Offset, int Line, int Column)? position)
    {
        position = null;
        entries = Array.Empty<Entry>();
        skipped = new List<SkippedEntry>();
        error = null;
        if (xml is null || string.IsNullOrWhiteSpace(xml))
        {
            error = "内容为空";
            return false;
        }

        XDocument document;
        try
        {
            document = XDocument.Parse(xml, LoadOptions.PreserveWhitespace | LoadOptions.SetLineInfo);
        }
        catch (System.Xml.XmlException ex)
        {
            error = ex.Message;
            var offset = 0;
            var line = 1;
            position = Locate(xml, ex.LineNumber, ex.LinePosition, ref offset, ref line);
            return false;
        }

        if (document.Root is null)
        {
            error = "缺少根元素";
            return false;
        }

        var found = new List<Entry>();
        var lineStart = 0;
        var currentLine = 1;
        foreach (var data in document.Descendants())
        {
            if (!string.Equals(data.Name.LocalName, "data", StringComparison.Ordinal))
            {
                continue;
            }

            var name = (string?)data.Attribute("name") ?? "";
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var info = (System.Xml.IXmlLineInfo)data;
            var point = Locate(xml, info.LineNumber, info.LinePosition, ref lineStart, ref currentLine);
            if (!IsStringData(data))
            {
                skipped.Add(new SkippedEntry(name.Trim(), point));
                continue;
            }

            var value = ChildValue(data, "value");
            var comment = ChildValue(data, "comment").Trim();
            found.Add(new Entry(name.Trim(), value, comment) { Position = point });
        }

        entries = found;
        return true;
    }

    // XML coordinates are one-based. Walk the original UTF-16 text once, retaining both CRLF characters.
    private static (int Offset, int Line, int Column)? Locate(string xml, int line, int column,
        ref int lineStart, ref int currentLine)
    {
        if (line < currentLine || column < 1)
            return null;

        while (currentLine < line)
        {
            while (lineStart < xml.Length && xml[lineStart] != '\r' && xml[lineStart] != '\n')
                lineStart++;
            if (lineStart == xml.Length)
                return null;
            if (xml[lineStart] == '\r')
                lineStart++;
            if (lineStart < xml.Length && xml[lineStart] == '\n')
                lineStart++;
            currentLine++;
        }
        return (lineStart + column - 1, line - 1, column - 1);
    }

    private static bool IsStringData(XElement data)
    {
        var mime = (string?)data.Attribute("mimetype");
        if (!string.IsNullOrWhiteSpace(mime))
        {
            return false;
        }

        var type = (string?)data.Attribute("type");
        if (string.IsNullOrWhiteSpace(type))
        {
            return true;
        }

        var typeName = type!.Split(',')[0].Trim();
        return typeName.Equals("string", StringComparison.Ordinal)
            || typeName.Equals("System.String", StringComparison.Ordinal)
            || typeName.Equals("global::System.String", StringComparison.Ordinal);
    }

    private static string ChildValue(XElement data, string localName)
    {
        foreach (var child in data.Elements())
        {
            if (string.Equals(child.Name.LocalName, localName, StringComparison.Ordinal))
            {
                return child.Value ?? "";
            }
        }

        return "";
    }
}
