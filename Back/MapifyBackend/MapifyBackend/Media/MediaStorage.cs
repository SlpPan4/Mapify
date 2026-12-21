namespace MapifyBackend.Media;

public class MediaStorage
{
    private readonly string _root;

    public MediaStorage(MediaOptions options)
    {
        _root = Path.GetFullPath(options.Root);
        Directory.CreateDirectory(_root);
    }

    public string GetAbsolutePath(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || Path.IsPathRooted(storageKey))
            throw new InvalidDataException("Invalid media storage key");

        string path = Path.GetFullPath(Path.Combine(_root, storageKey.Replace('/', Path.DirectorySeparatorChar)));
        string rootPrefix = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!path.StartsWith(rootPrefix, StringComparison.Ordinal))
            throw new InvalidDataException("Media path escapes the configured root");
        return path;
    }

    public async Task WriteNewFileAsync(string storageKey, ReadOnlyMemory<byte> content)
    {
        string path = GetAbsolutePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(content);
    }

    public void WriteNewFile(string storageKey, ReadOnlyMemory<byte> content)
    {
        string path = GetAbsolutePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(content.Span);
    }

    public void DeleteIfExists(string storageKey)
    {
        string path = GetAbsolutePath(storageKey);
        if (File.Exists(path)) File.Delete(path);
    }
}
