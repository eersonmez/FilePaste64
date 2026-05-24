namespace FilePaste64.Tests;

public sealed class FileNameSanitizerTests
{
    [Theory]
    [InlineData("example.txt", "example.txt")]
    [InlineData(@"..\..\secret.txt", "secret.txt")]
    [InlineData(@"C:\temp\payload.bin", "payload.bin")]
    [InlineData("/var/tmp/payload.bin", "payload.bin")]
    [InlineData("bad<name>:file?.txt", "bad_name__file_.txt")]
    [InlineData("name. ", "name")]
    [InlineData(".", "filepaste64.bin")]
    [InlineData("   ", "filepaste64.bin")]
    [InlineData("CON", "_CON")]
    [InlineData("con.txt", "_con.txt")]
    [InlineData("LPT9.log", "_LPT9.log")]
    public void Sanitize_ReturnsSafeWindowsFilename(string input, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(input));
    }

    [Fact]
    public void Sanitize_ReplacesControlCharacters()
    {
        Assert.Equal("bad_name.bin", FileNameSanitizer.Sanitize("bad\u0001name.bin"));
    }
}
