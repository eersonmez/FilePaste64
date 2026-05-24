namespace FilePaste64.Tests;

public sealed class SizePolicyTests
{
    [Theory]
    [InlineData(0, SizeDecisionKind.Allow)]
    [InlineData(SizePolicy.WarningBytes, SizeDecisionKind.Allow)]
    [InlineData(SizePolicy.WarningBytes + 1, SizeDecisionKind.Warn)]
    [InlineData(SizePolicy.MaxBytes, SizeDecisionKind.Warn)]
    [InlineData(SizePolicy.MaxBytes + 1, SizeDecisionKind.Block)]
    public void Evaluate_AppliesWarnAndBlockThresholds(long size, SizeDecisionKind expected)
    {
        Assert.Equal(expected, SizePolicy.Evaluate(size, allowLarge: false));
    }

    [Fact]
    public void Evaluate_AllowLargeBypassesWarnAndBlockThresholds()
    {
        Assert.Equal(SizeDecisionKind.Allow, SizePolicy.Evaluate(SizePolicy.MaxBytes + 1, allowLarge: true));
    }
}
