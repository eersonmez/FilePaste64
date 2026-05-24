using System.Security.Cryptography;
using System.Text;
using System.Globalization;

namespace FilePaste64;

public static class EnvelopeCodec
{
    public const string BeginLine = "-----BEGIN FILEPASTE64 v1-----";
    public const string EndLine = "-----END FILEPASTE64 v1-----";

    private const string EncodingValue = "base64";
    private const int PayloadLineLength = 76;
    private const int PayloadChunkBytes = 57 * 1024;

    public static string Serialize(string fileName, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(bytes);

        var builder = StartEnvelope(fileName, bytes.LongLength, SHA256.HashData(bytes));
        AppendBase64Payload(builder, bytes);
        builder.AppendLine(EndLine);
        return builder.ToString();
    }

    public static string Serialize(string fileName, Stream content)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        if (!content.CanSeek)
        {
            throw new ArgumentException("Content stream must be seekable.", nameof(content));
        }

        var originalPosition = content.Position;
        try
        {
            content.Position = 0;
            var size = content.Length;
            var sha256 = SHA256.HashData(content);

            content.Position = 0;
            var builder = StartEnvelope(fileName, size, sha256);
            AppendBase64Payload(builder, content);
            builder.AppendLine(EndLine);
            return builder.ToString();
        }
        finally
        {
            content.Position = originalPosition;
        }
    }

    private static StringBuilder StartEnvelope(string fileName, long size, byte[] sha256)
    {
        var encodedName = PercentCodec.Encode(fileName);
        var builder = new StringBuilder(EstimateEnvelopeLength(encodedName.Length, size));
        builder.AppendLine(BeginLine);
        builder.Append("name=").AppendLine(encodedName);
        builder.Append("size=").AppendLine(size.ToString(CultureInfo.InvariantCulture));
        builder.Append("sha256=").AppendLine(ToLowerHex(sha256));
        builder.Append("encoding=").AppendLine(EncodingValue);
        builder.AppendLine();
        return builder;
    }

    private static void AppendBase64Payload(StringBuilder builder, byte[] bytes)
    {
        for (var offset = 0; offset < bytes.Length; offset += PayloadChunkBytes)
        {
            var count = Math.Min(PayloadChunkBytes, bytes.Length - offset);
            AppendWrappedBase64(builder, Convert.ToBase64String(bytes, offset, count));
        }
    }

    private static void AppendBase64Payload(StringBuilder builder, Stream content)
    {
        var buffer = new byte[PayloadChunkBytes];
        int bytesRead;
        while ((bytesRead = FillBuffer(content, buffer)) > 0)
        {
            AppendWrappedBase64(builder, Convert.ToBase64String(buffer, 0, bytesRead));
        }
    }

    private static int FillBuffer(Stream content, byte[] buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = content.Read(buffer, total, buffer.Length - total);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    private static void AppendWrappedBase64(StringBuilder builder, string base64)
    {
        for (var i = 0; i < base64.Length; i += PayloadLineLength)
        {
            var length = Math.Min(PayloadLineLength, base64.Length - i);
            builder.Append(base64, i, length);
            builder.AppendLine();
        }
    }

    private static int EstimateEnvelopeLength(int encodedNameLength, long byteCount)
    {
        if (byteCount <= 0)
        {
            return 256 + encodedNameLength;
        }

        var base64Length = byteCount / 3 * 4 + (byteCount % 3 == 0 ? 0 : 4);
        var lineBreaks = (base64Length + PayloadLineLength - 1) / PayloadLineLength;
        var estimate = 256L + encodedNameLength + base64Length + lineBreaks * Environment.NewLine.Length;
        return estimate >= int.MaxValue ? int.MaxValue : (int)estimate;
    }

    public static EnvelopeReadResult TryDeserialize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return EnvelopeReadResult.Invalid("Clipboard text is empty.");
        }

        using var reader = new StringReader(text);
        var firstLine = reader.ReadLine();
        if (!StringComparer.Ordinal.Equals(firstLine, BeginLine))
        {
            return EnvelopeReadResult.Invalid("Clipboard text is not a FilePaste64 v1 envelope.");
        }

        var metadata = new Dictionary<string, string>(StringComparer.Ordinal);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0)
            {
                break;
            }

            if (!IsAscii(line))
            {
                return EnvelopeReadResult.Invalid("Envelope metadata must be ASCII.");
            }

            var separator = line.IndexOf('=', StringComparison.Ordinal);
            if (separator <= 0)
            {
                return EnvelopeReadResult.Invalid("Envelope metadata is malformed.");
            }

            var key = line[..separator];
            var value = line[(separator + 1)..];
            if (key is not ("name" or "size" or "sha256" or "encoding"))
            {
                return EnvelopeReadResult.Invalid("Envelope contains unknown metadata: " + key);
            }

            if (!metadata.TryAdd(key, value))
            {
                return EnvelopeReadResult.Invalid("Envelope contains duplicate metadata: " + key);
            }
        }

        if (line is null)
        {
            return EnvelopeReadResult.Invalid("Envelope metadata is not terminated.");
        }

        if (!metadata.TryGetValue("name", out var encodedName) ||
            !metadata.TryGetValue("size", out var sizeText) ||
            !metadata.TryGetValue("sha256", out var expectedSha256) ||
            !metadata.TryGetValue("encoding", out var encoding))
        {
            return EnvelopeReadResult.Invalid("Envelope is missing required metadata.");
        }

        if (!StringComparer.OrdinalIgnoreCase.Equals(encoding, EncodingValue))
        {
            return EnvelopeReadResult.Invalid("Envelope encoding is not supported: " + encoding);
        }

        if (!long.TryParse(sizeText, NumberStyles.None, CultureInfo.InvariantCulture, out var expectedSize) ||
            expectedSize < 0)
        {
            return EnvelopeReadResult.Invalid("Envelope size is invalid.");
        }

        if (!IsSha256Hex(expectedSha256))
        {
            return EnvelopeReadResult.Invalid("Envelope SHA-256 is invalid.");
        }

        if (!PercentCodec.TryDecode(encodedName, out var name, out var nameError))
        {
            return EnvelopeReadResult.Invalid("Envelope filename is invalid: " + nameError);
        }

        var payloadBuilder = new StringBuilder();
        var foundEnd = false;
        while ((line = reader.ReadLine()) is not null)
        {
            if (StringComparer.Ordinal.Equals(line, EndLine))
            {
                foundEnd = true;
                break;
            }

            payloadBuilder.Append(line);
            payloadBuilder.Append('\n');
        }

        if (!foundEnd)
        {
            return EnvelopeReadResult.Invalid("Envelope end marker is missing.");
        }

        while ((line = reader.ReadLine()) is not null)
        {
            if (!string.IsNullOrWhiteSpace(line))
            {
                return EnvelopeReadResult.Invalid("Envelope contains trailing text after the end marker.");
            }
        }

        byte[] decodedBytes;
        try
        {
            decodedBytes = Convert.FromBase64String(payloadBuilder.ToString());
        }
        catch (FormatException)
        {
            return EnvelopeReadResult.Invalid("Envelope Base64 payload is malformed.");
        }

        if (decodedBytes.LongLength != expectedSize)
        {
            return EnvelopeReadResult.VerificationFailed("Decoded byte count does not match envelope size.");
        }

        var actualSha256 = ToLowerHex(SHA256.HashData(decodedBytes));
        if (!StringComparer.OrdinalIgnoreCase.Equals(actualSha256, expectedSha256))
        {
            return EnvelopeReadResult.VerificationFailed("Decoded SHA-256 does not match envelope hash.");
        }

        return EnvelopeReadResult.Ok(new FileEnvelope(name, expectedSize, expectedSha256.ToLowerInvariant(), decodedBytes));
    }

    private static bool IsAscii(string value)
    {
        foreach (var c in value)
        {
            if (c > 0x7f)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSha256Hex(string value)
    {
        if (value.Length != 64)
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!IsHex(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsHex(char c) =>
        (c >= '0' && c <= '9') ||
        (c >= 'a' && c <= 'f') ||
        (c >= 'A' && c <= 'F');

    private static string ToLowerHex(byte[] bytes)
    {
        const string hex = "0123456789abcdef";
        return string.Create(bytes.Length * 2, bytes, static (chars, state) =>
        {
            for (var i = 0; i < state.Length; i++)
            {
                chars[i * 2] = hex[state[i] >> 4];
                chars[i * 2 + 1] = hex[state[i] & 0x0f];
            }
        });
    }
}

public sealed record FileEnvelope(string Name, long Size, string Sha256Hex, byte[] Bytes);

public sealed class EnvelopeReadResult
{
    private EnvelopeReadResult(bool success, FileEnvelope? envelope, EnvelopeFailureKind failureKind, string error)
    {
        Success = success;
        Envelope = envelope;
        FailureKind = failureKind;
        Error = error;
    }

    public bool Success { get; }

    public FileEnvelope? Envelope { get; }

    public EnvelopeFailureKind FailureKind { get; }

    public string Error { get; }

    public static EnvelopeReadResult Ok(FileEnvelope envelope) =>
        new(true, envelope, EnvelopeFailureKind.None, string.Empty);

    public static EnvelopeReadResult Invalid(string error) =>
        new(false, null, EnvelopeFailureKind.Invalid, error);

    public static EnvelopeReadResult VerificationFailed(string error) =>
        new(false, null, EnvelopeFailureKind.Verification, error);
}

public enum EnvelopeFailureKind
{
    None,
    Invalid,
    Verification
}
