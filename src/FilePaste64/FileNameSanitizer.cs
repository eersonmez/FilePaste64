using System.Text;

namespace FilePaste64;

public static class FileNameSanitizer
{
    private const string FallbackName = "filepaste64.bin";

    public static string Sanitize(string advisoryName)
    {
        if (string.IsNullOrWhiteSpace(advisoryName))
        {
            return FallbackName;
        }

        var lastSegment = GetLastPathSegment(advisoryName);
        var builder = new StringBuilder(lastSegment.Length);
        foreach (var c in lastSegment)
        {
            builder.Append(IsInvalidFileNameChar(c) ? '_' : c);
        }

        var sanitized = builder.ToString().Trim().TrimEnd('.');
        if (sanitized.Length == 0 || sanitized == "." || sanitized == "..")
        {
            return FallbackName;
        }

        if (IsReservedDeviceName(sanitized))
        {
            sanitized = "_" + sanitized;
        }

        return sanitized;
    }

    private static string GetLastPathSegment(string value)
    {
        var trimmed = value.Trim();
        var end = trimmed.Length - 1;
        while (end >= 0 && IsPathSeparator(trimmed[end]))
        {
            end--;
        }

        if (end < 0)
        {
            return string.Empty;
        }

        var start = end;
        while (start >= 0 && !IsPathSeparator(trimmed[start]))
        {
            start--;
        }

        return trimmed.Substring(start + 1, end - start);
    }

    private static bool IsPathSeparator(char c) => c is '\\' or '/';

    private static bool IsInvalidFileNameChar(char c) =>
        c < 32 || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';

    private static bool IsReservedDeviceName(string value)
    {
        var dot = value.IndexOf('.', StringComparison.Ordinal);
        var nameWithoutExtension = dot >= 0
            ? value.AsSpan(0, dot)
            : value.AsSpan();

        if (nameWithoutExtension.Equals("CON", StringComparison.OrdinalIgnoreCase) ||
            nameWithoutExtension.Equals("PRN", StringComparison.OrdinalIgnoreCase) ||
            nameWithoutExtension.Equals("AUX", StringComparison.OrdinalIgnoreCase) ||
            nameWithoutExtension.Equals("NUL", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (nameWithoutExtension.Length != 4)
        {
            return false;
        }

        return (nameWithoutExtension.StartsWith("COM", StringComparison.OrdinalIgnoreCase) ||
                nameWithoutExtension.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)) &&
               nameWithoutExtension[3] is >= '1' and <= '9';
    }
}
