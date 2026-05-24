using System.Text;

namespace FilePaste64;

public static class PercentCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static string Encode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bytes = StrictUtf8.GetBytes(value);
        var builder = new StringBuilder(bytes.Length);
        foreach (var b in bytes)
        {
            if (IsUnreserved(b))
            {
                builder.Append((char)b);
            }
            else
            {
                builder.Append('%');
                builder.Append(ToHex((b >> 4) & 0x0f));
                builder.Append(ToHex(b & 0x0f));
            }
        }

        return builder.ToString();
    }

    public static bool TryDecode(string value, out string decoded, out string error)
    {
        ArgumentNullException.ThrowIfNull(value);

        var bytes = new byte[value.Length];
        var byteCount = 0;
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (c > 0x7f)
            {
                decoded = string.Empty;
                error = "value contains non-ASCII text";
                return false;
            }

            if (c == '%')
            {
                if (i + 2 >= value.Length || !TryFromHex(value[i + 1], out var high) || !TryFromHex(value[i + 2], out var low))
                {
                    decoded = string.Empty;
                    error = "percent escape is malformed";
                    return false;
                }

                bytes[byteCount++] = (byte)((high << 4) | low);
                i += 2;
            }
            else
            {
                bytes[byteCount++] = (byte)c;
            }
        }

        try
        {
            decoded = StrictUtf8.GetString(bytes, 0, byteCount);
            error = string.Empty;
            return true;
        }
        catch (DecoderFallbackException)
        {
            decoded = string.Empty;
            error = "UTF-8 bytes are invalid";
            return false;
        }
    }

    private static bool IsUnreserved(byte b) =>
        (b >= (byte)'A' && b <= (byte)'Z') ||
        (b >= (byte)'a' && b <= (byte)'z') ||
        (b >= (byte)'0' && b <= (byte)'9') ||
        b is (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~';

    private static char ToHex(int value) =>
        (char)(value < 10 ? '0' + value : 'A' + value - 10);

    private static bool TryFromHex(char c, out int value)
    {
        if (c >= '0' && c <= '9')
        {
            value = c - '0';
            return true;
        }

        if (c >= 'a' && c <= 'f')
        {
            value = c - 'a' + 10;
            return true;
        }

        if (c >= 'A' && c <= 'F')
        {
            value = c - 'A' + 10;
            return true;
        }

        value = 0;
        return false;
    }
}
