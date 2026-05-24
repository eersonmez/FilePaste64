using System.Security.Cryptography;
using System.Text;

namespace FilePaste64.Tests;

public sealed class EnvelopeCodecTests
{
    [Fact]
    public void RoundTrip_PreservesBinaryPayloadAndMetadata()
    {
        var bytes = new byte[] { 0, 1, 2, 3, 254, 255 };

        var envelope = EnvelopeCodec.Serialize("example.bin", bytes);
        var result = EnvelopeCodec.TryDeserialize(envelope);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Envelope);
        Assert.Equal("example.bin", result.Envelope.Name);
        Assert.Equal(bytes.Length, result.Envelope.Size);
        Assert.Equal(ToLowerHex(SHA256.HashData(bytes)), result.Envelope.Sha256Hex);
        Assert.Equal(bytes, result.Envelope.Bytes);
    }

    [Fact]
    public void RoundTrip_AllowsEmptyFiles()
    {
        var envelope = EnvelopeCodec.Serialize("empty.dat", []);

        var result = EnvelopeCodec.TryDeserialize(envelope);

        Assert.True(result.Success, result.Error);
        Assert.NotNull(result.Envelope);
        Assert.Empty(result.Envelope.Bytes);
        Assert.Equal(0, result.Envelope.Size);
    }

    [Fact]
    public void RoundTrip_PercentEncodesUnicodeFilenameAsAsciiMetadata()
    {
        const string fileName = "r\u00e9sum\u00e9 \u65e5\u672c.bin";
        var envelope = EnvelopeCodec.Serialize(fileName, [1, 2, 3]);

        Assert.All(envelope, c => Assert.True(c <= 0x7f, "Envelope contains non-ASCII character: " + c));
        var result = EnvelopeCodec.TryDeserialize(envelope);

        Assert.True(result.Success, result.Error);
        Assert.Equal(fileName, result.Envelope!.Name);
    }

    [Fact]
    public void RoundTrip_AllowsLongFilename()
    {
        var name = new string('a', 180) + ".bin";

        var result = EnvelopeCodec.TryDeserialize(EnvelopeCodec.Serialize(name, [42]));

        Assert.True(result.Success, result.Error);
        Assert.Equal(name, result.Envelope!.Name);
    }

    [Fact]
    public void Parser_AllowsLfLineEndingsAndPayloadWhitespace()
    {
        var envelope = EnvelopeCodec.Serialize("sample.bin", Encoding.ASCII.GetBytes("hello"));
        envelope = envelope.Replace("\r\n", "\n", StringComparison.Ordinal);
        envelope = envelope.Replace("aGVsbG8=", " aG\nVs bG8= ", StringComparison.Ordinal);

        var result = EnvelopeCodec.TryDeserialize(envelope);

        Assert.True(result.Success, result.Error);
        Assert.Equal("hello", Encoding.ASCII.GetString(result.Envelope!.Bytes));
    }

    [Theory]
    [InlineData("wrong marker")]
    [InlineData("missing name")]
    [InlineData("duplicate metadata")]
    [InlineData("unknown metadata")]
    [InlineData("unknown encoding")]
    [InlineData("bad size")]
    [InlineData("bad hash")]
    [InlineData("bad base64")]
    [InlineData("bad percent")]
    [InlineData("trailing text")]
    public void Parser_RejectsMalformedEnvelope(string scenario)
    {
        var text = scenario switch
        {
            "wrong marker" => "-----BEGIN OTHER-----\n\n-----END FILEPASTE64 v1-----",
            "missing name" => BuildEnvelope(["size=0", "sha256=" + EmptyHash, "encoding=base64"], string.Empty),
            "duplicate metadata" => BuildEnvelope(["name=a.bin", "name=b.bin", "size=0", "sha256=" + EmptyHash, "encoding=base64"], string.Empty),
            "unknown metadata" => BuildEnvelope(["name=a.bin", "size=0", "sha256=" + EmptyHash, "encoding=base64", "extra=value"], string.Empty),
            "unknown encoding" => BuildEnvelope(["name=a.bin", "size=0", "sha256=" + EmptyHash, "encoding=base64url"], string.Empty),
            "bad size" => BuildEnvelope(["name=a.bin", "size=-1", "sha256=" + EmptyHash, "encoding=base64"], string.Empty),
            "bad hash" => BuildEnvelope(["name=a.bin", "size=0", "sha256=not-a-hash", "encoding=base64"], string.Empty),
            "bad base64" => BuildEnvelope(["name=a.bin", "size=0", "sha256=" + EmptyHash, "encoding=base64"], "!!!!"),
            "bad percent" => BuildEnvelope(["name=%ZZ", "size=0", "sha256=" + EmptyHash, "encoding=base64"], string.Empty),
            "trailing text" => BuildEnvelope(["name=a.bin", "size=0", "sha256=" + EmptyHash, "encoding=base64"], string.Empty) + "extra\n",
            _ => throw new InvalidOperationException()
        };

        var result = EnvelopeCodec.TryDeserialize(text);

        Assert.False(result.Success);
        Assert.Equal(EnvelopeFailureKind.Invalid, result.FailureKind);
    }

    [Fact]
    public void Parser_ReturnsVerificationFailureForSizeMismatch()
    {
        var text = BuildEnvelope(["name=a.bin", "size=999", "sha256=" + EmptyHash, "encoding=base64"], string.Empty);

        var result = EnvelopeCodec.TryDeserialize(text);

        Assert.False(result.Success);
        Assert.Equal(EnvelopeFailureKind.Verification, result.FailureKind);
    }

    [Fact]
    public void Parser_ReturnsVerificationFailureForHashMismatch()
    {
        var text = BuildEnvelope(["name=a.bin", "size=1", "sha256=" + EmptyHash, "encoding=base64"], "AA==");

        var result = EnvelopeCodec.TryDeserialize(text);

        Assert.False(result.Success);
        Assert.Equal(EnvelopeFailureKind.Verification, result.FailureKind);
    }

    private const string EmptyHash = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

    private static string BuildEnvelope(string[] metadata, string payload)
    {
        var builder = new StringBuilder();
        builder.AppendLine(EnvelopeCodec.BeginLine);
        foreach (var line in metadata)
        {
            builder.AppendLine(line);
        }

        builder.AppendLine();
        builder.AppendLine(payload);
        builder.AppendLine(EnvelopeCodec.EndLine);
        return builder.ToString();
    }

    private static string ToLowerHex(byte[] bytes) =>
        Convert.ToHexString(bytes).ToLowerInvariant();
}
