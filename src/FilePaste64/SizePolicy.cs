namespace FilePaste64;

public static class SizePolicy
{
    public const long WarningBytes = 10L * 1024L * 1024L;
    public const long MaxBytes = 50L * 1024L * 1024L;

    public static SizeDecisionKind Evaluate(long byteCount, bool allowLarge)
    {
        if (byteCount < 0)
        {
            return SizeDecisionKind.Block;
        }

        if (!allowLarge && byteCount > MaxBytes)
        {
            return SizeDecisionKind.Block;
        }

        if (!allowLarge && byteCount > WarningBytes)
        {
            return SizeDecisionKind.Warn;
        }

        return SizeDecisionKind.Allow;
    }
}

public enum SizeDecisionKind
{
    Allow,
    Warn,
    Block
}
