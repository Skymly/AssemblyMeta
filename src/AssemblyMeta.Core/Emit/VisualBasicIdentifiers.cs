using System;
using AssemblyMeta.Core;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AssemblyMeta.Core.Emit;

/// <summary>VB 标识符、类型映射和字面量。不引用 Roslyn。大小写比较用序号规则。</summary>
internal static class VisualBasicIdentifiers
{
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "AddHandler", "AddressOf", "Alias", "And", "AndAlso", "As", "Boolean", "ByRef", "Byte", "ByVal",
        "Call", "Case", "Catch", "CBool", "CByte", "CChar", "CDate", "CDbl", "CDec", "Char", "CInt",
        "Class", "CLng", "CObj", "Const", "Continue", "CSByte", "CShort", "CSng", "CStr", "CType",
        "CUInt", "CULng", "CUShort", "Date", "Decimal", "Declare", "Default", "Delegate", "Dim",
        "DirectCast", "Do", "Double", "Each", "Else", "ElseIf", "End", "EndIf", "Enum", "Erase",
        "Error", "Event", "Exit", "False", "Finally", "For", "Friend", "Function", "Get", "GetType",
        "GetXMLNamespace", "Global", "GoSub", "GoTo", "Handles", "If", "Implements", "Imports", "In",
        "Inherits", "Integer", "Interface", "Is", "IsNot", "Let", "Lib", "Like", "Long", "Loop", "Me",
        "Mod", "Module", "MustInherit", "MustOverride", "MyBase", "MyClass", "NameOf", "Namespace",
        "Narrowing", "New", "Next", "Not", "Nothing", "NotInheritable", "NotOverridable", "Object",
        "Of", "On", "Operator", "Option", "Optional", "Or", "OrElse", "Out", "Overloads",
        "Overridable", "Overrides", "ParamArray", "Partial", "Private", "Property", "Protected",
        "Public", "RaiseEvent", "ReadOnly", "ReDim", "REM", "RemoveHandler", "Resume", "Return",
        "SByte", "Select", "Set", "Shadows", "Shared", "Short", "Single", "Static", "Step", "Stop",
        "String", "Structure", "Sub", "SyncLock", "Then", "Throw", "To", "True", "Try", "TryCast",
        "TypeOf", "UInteger", "ULong", "UShort", "Using", "Variant", "Wend", "When", "While",
        "Widening", "With", "WithEvents", "WriteOnly", "Xor",
    };

    public static string Bare(string identifier)
        => identifier.Length > 0 && identifier[0] == '@' ? identifier.Substring(1) : identifier;

    public static bool IsKeyword(string identifier)
    {
        // VB also recognizes full-width ASCII as keywords. Preserve the spelling in output.
        var bare = Bare(identifier);
        if (Keywords.Contains(bare))
            return true;

        char[]? narrow = null;
        for (var i = 0; i < bare.Length; i++)
        {
            if (bare[i] is >= '\uff01' and <= '\uff5e')
            {
                narrow ??= bare.ToCharArray();
                narrow[i] = (char)(bare[i] - 0xfee0);
            }
        }

        return narrow is not null && Keywords.Contains(new string(narrow));
    }

    public static string Escape(string identifier)
    {
        var bare = Bare(identifier);
        return IsKeyword(bare) ? "[" + bare + "]" : bare;
    }

    public static bool TryEscapeNamespace(string ns, out string escaped)
    {
        escaped = "";
        if (string.IsNullOrWhiteSpace(ns))
        {
            return true;
        }

        var parts = ns.Trim().Split('.');
        if (parts.Length == 0)
        {
            return false;
        }

        var escapedParts = new string[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i].Trim();
            if (!IdentifierSanitizer.IsValidIdentifier(part) || part == "_" || part[0] == '@')
            {
                return false;
            }

            escapedParts[i] = Escape(part);
        }

        escaped = string.Join(".", escapedParts);
        return true;
    }

    /// <summary>只映射能做常量的 C# 别名和对应 System 名。字符串别名也映射，即使它不是 const 合格类型。</summary>
    public static bool TryMapType(string typeName, out string visualBasicType)
    {
        var trimmed = typeName.Trim();
        if (IdentifierSanitizer.IsStringType(trimmed))
        {
            visualBasicType = "String";
            return true;
        }

        switch (trimmed)
        {
            case "bool":
            case "System.Boolean":
                visualBasicType = "Boolean";
                return true;
            case "byte":
            case "System.Byte":
                visualBasicType = "Byte";
                return true;
            case "sbyte":
            case "System.SByte":
                visualBasicType = "SByte";
                return true;
            case "char":
            case "System.Char":
                visualBasicType = "Char";
                return true;
            case "decimal":
            case "System.Decimal":
                visualBasicType = "Decimal";
                return true;
            case "double":
            case "System.Double":
                visualBasicType = "Double";
                return true;
            case "float":
            case "System.Single":
                visualBasicType = "Single";
                return true;
            case "int":
            case "System.Int32":
                visualBasicType = "Integer";
                return true;
            case "long":
            case "System.Int64":
                visualBasicType = "Long";
                return true;
            case "short":
            case "System.Int16":
                visualBasicType = "Short";
                return true;
            case "uint":
            case "System.UInt32":
                visualBasicType = "UInteger";
                return true;
            case "ulong":
            case "System.UInt64":
                visualBasicType = "ULong";
                return true;
            case "ushort":
            case "System.UInt16":
                visualBasicType = "UShort";
                return true;
            default:
                visualBasicType = "";
                return false;
        }
    }

    /// <summary>
    /// 多行值收成 ChrW(10) 拼接，与 C# 11+ raw string 一样把 CR 折成 LF。
    /// ASCII 引号写成 ""。VB 也会将弯引号解析为定界符，改用可在常量中折叠的 ChrW。
    /// </summary>
    public static string FormatString(string? value)
    {
        var content = (value ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        var parts = new List<string>();
        var text = new StringBuilder();
        foreach (var ch in content)
        {
            // ChrW folds in Const expressions even with the embedded VB runtime.
            var token = IsQuoteOrSeparator(ch) || char.IsControl(ch) ? ChrW(ch) : null;
            if (token is null)
            {
                text.Append(ch);
                continue;
            }

            Flush(text, parts);
            parts.Add(token);
        }

        Flush(text, parts);
        return parts.Count == 0 ? "\"\"" : string.Join(" & ", parts);
    }

    public static bool TryFormatValue(string typeName, string? rawValue, out string expression)
    {
        expression = "";
        var type = typeName.Trim();
        var value = (rawValue ?? "").Trim();
        if (IdentifierSanitizer.IsStringType(type))
        {
            expression = FormatString(rawValue);
            return true;
        }

        if (type == "bool" || type == "System.Boolean")
        {
            if (value.Equals("true", StringComparison.OrdinalIgnoreCase))
            {
                expression = "True";
                return true;
            }

            if (value.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                expression = "False";
                return true;
            }

            return false;
        }

        if (type == "char" || type == "System.Char")
        {
            return TryFormatChar(value, out expression);
        }

        return TryMapType(type, out var mappedType) && TryFormatNumber(mappedType, value, out expression);
    }

    private static bool IsQuoteOrSeparator(char ch)
        => ch is '\u201c' or '\u201d' or '\uff02' or '\u2028' or '\u2029';

    private static string ChrW(char ch)
        => "Global.Microsoft.VisualBasic.Strings.ChrW(" + ((int)ch).ToString(CultureInfo.InvariantCulture) + ")";

    private static void Flush(StringBuilder text, List<string> parts)
    {
        if (text.Length == 0)
        {
            return;
        }

        parts.Add("\"" + text.ToString().Replace("\"", "\"\"") + "\"");
        text.Clear();
    }

    private static bool TryFormatChar(string value, out string expression)
    {
        expression = "";
        if (value.Length < 3 || value[0] != '\'' || value[value.Length - 1] != '\'')
        {
            return false;
        }

        var body = value.Substring(1, value.Length - 2);
        if (!TryDecodeCharBody(body, out var ch))
        {
            return false;
        }

        expression = ch switch
        {
            '"' => "\"\"\"\"c",
            _ when IsQuoteOrSeparator(ch) || char.IsControl(ch) => ChrW(ch),
            _ => "\"" + ch + "\"c",
        };
        return true;
    }

    private static bool TryDecodeCharBody(string body, out char ch)
    {
        ch = '\0';
        if (body.Length == 1)
        {
            ch = body[0];
            return body[0] != '\\';
        }

        if (body.Length == 2 && body[0] == '\\')
        {
            switch (body[1])
            {
                case '\\': ch = '\\'; return true;
                case '\'': ch = '\''; return true;
                case '"': ch = '"'; return true;
                case 'n': ch = '\n'; return true;
                case 'r': ch = '\r'; return true;
                case 't': ch = '\t'; return true;
                case '0': ch = '\0'; return true;
                case 'a': ch = '\a'; return true;
                case 'b': ch = '\b'; return true;
                case 'f': ch = '\f'; return true;
                case 'v': ch = '\v'; return true;
                default: return false;
            }
        }

        if (body.Length == 6 && body.StartsWith("\\u", StringComparison.Ordinal)
            && ushort.TryParse(body.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
        {
            ch = (char)code;
            return true;
        }

        return false;
    }

    private static bool TryFormatNumber(string type, string value, out string expression)
    {
        expression = "";
        if (!TrySplitNumber(value, out var body, out var suffix))
        {
            return false;
        }

        if (!SuffixMatches(type, suffix))
        {
            return false;
        }

        var offset = SignLength(body);
        var invariant = CultureInfo.InvariantCulture;
        var number = body.Replace("_", "");
        if (HasHexPrefix(body, offset))
        {
            // A signed VB &H literal can reinterpret its high bit. Check the magnitude
            // first and use the same range checks for decimal and hexadecimal input.
            if (!ulong.TryParse(number.Substring(offset + 2), NumberStyles.AllowHexSpecifier, invariant, out var magnitude))
            {
                return false;
            }

            number = number.Substring(0, offset) + magnitude.ToString(invariant);
        }

        var vbSuffix = VisualBasicSuffix(type);
        if (vbSuffix is "F" or "R" or "D")
        {
            var valid = vbSuffix switch
            {
                "F" => float.TryParse(number, NumberStyles.Float, invariant, out var f) && !float.IsInfinity(f),
                "R" => double.TryParse(number, NumberStyles.Float, invariant, out var d) && !double.IsInfinity(d),
                _ => decimal.TryParse(number, NumberStyles.Float, invariant, out _),
            };
            if (!valid)
            {
                return false;
            }

            expression = number + vbSuffix;
            return true;
        }

        // Decimal represents every signed and unsigned 64-bit integer exactly.
        if (!decimal.TryParse(number, NumberStyles.AllowLeadingSign, invariant, out var integer)
            || !InRange(type, integer))
        {
            return false;
        }

        // VB parses the positive literal before applying unary minus.
        expression = integer switch
        {
            long.MinValue => "Global.System.Int64.MinValue",
            short.MinValue when vbSuffix == "S" => "Global.System.Int16.MinValue",
            _ => integer.ToString(invariant) + vbSuffix,
        };
        return true;
    }

    private static bool InRange(string type, decimal value)
        => type switch
        {
            "Byte" => value is >= byte.MinValue and <= byte.MaxValue,
            "SByte" => value is >= sbyte.MinValue and <= sbyte.MaxValue,
            "Short" => value is >= short.MinValue and <= short.MaxValue,
            "UShort" => value is >= ushort.MinValue and <= ushort.MaxValue,
            "Integer" => value is >= int.MinValue and <= int.MaxValue,
            "UInteger" => value is >= uint.MinValue and <= uint.MaxValue,
            "Long" => value is >= long.MinValue and <= long.MaxValue,
            "ULong" => value is >= ulong.MinValue and <= ulong.MaxValue,
            _ => false,
        };

    private static int SignLength(string value)
        => value.Length > 0 && (value[0] == '+' || value[0] == '-') ? 1 : 0;

    private static bool HasHexPrefix(string value, int offset)
        => value.Length - offset >= 2 && value[offset] == '0' && (value[offset + 1] == 'x' || value[offset + 1] == 'X');

    private static bool TrySplitNumber(string value, out string body, out string suffix)
    {
        body = "";
        suffix = "";
        if (value.Length == 0)
        {
            return false;
        }

        var suffixes = HasHexPrefix(value, SignLength(value))
            ? new[] { "ul", "lu", "u", "l" }
            : new[] { "ul", "lu", "u", "l", "f", "d", "m" };
        var end = value.Length;
        foreach (var candidate in suffixes)
        {
            if (value.Length > candidate.Length
                && value.EndsWith(candidate, StringComparison.OrdinalIgnoreCase)
                && IsNumberBody(value.Substring(0, value.Length - candidate.Length)))
            {
                suffix = candidate.ToLowerInvariant();
                end = value.Length - candidate.Length;
                break;
            }
        }

        body = value.Substring(0, end);
        return IsNumberBody(body);
    }

    private static bool IsNumberBody(string body)
    {
        var index = SignLength(body);
        if (HasHexPrefix(body, index))
        {
            index += 2;
            return ReadDigits(body, ref index, hex: true) && index == body.Length;
        }

        var start = index;
        var whole = ReadDigits(body, ref index);
        if (!whole && index != start)
        {
            return false; // A trailing separator before the decimal point, e.g. 1_.5.
        }

        if (index < body.Length && body[index] == '.')
        {
            index++;
            if (!ReadDigits(body, ref index))
            {
                return false;
            }
        }
        else if (!whole)
        {
            return false;
        }

        if (index < body.Length && body[index] is 'e' or 'E')
        {
            index++;
            if (index < body.Length && body[index] is '+' or '-')
            {
                index++;
            }

            if (!ReadDigits(body, ref index))
            {
                return false;
            }
        }

        return index == body.Length;
    }

    private static bool ReadDigits(string body, ref int index, bool hex = false)
    {
        var start = index;
        while (index < body.Length)
        {
            var ch = body[index];
            if (ch is >= '0' and <= '9' || (hex && ch is (>= 'a' and <= 'f') or (>= 'A' and <= 'F'))
                || (ch == '_' && (hex || index > start)))
            {
                index++;
            }
            else
            {
                break;
            }
        }

        return index > start && body[index - 1] != '_';
    }

    private static bool SuffixMatches(string type, string suffix)
    {
        if (suffix.Length == 0)
        {
            return true;
        }

        return suffix switch
        {
            "u" => type is "UInteger",
            "l" => type is "Long",
            "ul" or "lu" => type is "ULong",
            "f" => type is "Single",
            "d" => type is "Double",
            "m" => type is "Decimal",
            _ => false,
        };
    }

    private static string VisualBasicSuffix(string type)
        => type switch
        {
            "Short" => "S",
            "UShort" => "US",
            "UInteger" => "UI",
            "Long" => "L",
            "ULong" => "UL",
            "Single" => "F",
            "Double" => "R",
            "Decimal" => "D",
            _ => "",
        };
}