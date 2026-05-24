namespace FilePaste64;

public enum ExitCode
{
    Success = 0,
    Usage = 1,
    FilePathError = 2,
    ClipboardError = 3,
    InvalidEnvelope = 4,
    VerificationFailed = 5,
    OverwriteCancelled = 6,
    RegistryError = 7
}
