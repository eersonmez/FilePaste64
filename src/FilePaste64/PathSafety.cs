namespace FilePaste64;

public static class PathSafety
{
    public static bool IsPathInsideDirectory(string path, string directory)
    {
        var normalizedPath = Path.GetFullPath(path);
        var normalizedDirectory = EnsureTrailingSeparator(Path.GetFullPath(directory));
        return normalizedPath.StartsWith(normalizedDirectory, StringComparison.OrdinalIgnoreCase);
    }

    private static string EnsureTrailingSeparator(string directory)
    {
        if (directory.EndsWith(Path.DirectorySeparatorChar) || directory.EndsWith(Path.AltDirectorySeparatorChar))
        {
            return directory;
        }

        return directory + Path.DirectorySeparatorChar;
    }
}
