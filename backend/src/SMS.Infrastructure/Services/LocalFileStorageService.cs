using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Services;

public class LocalFileStorageService : IFileStorageService
{
    private readonly string _baseStoragePath;

    public LocalFileStorageService(string? baseStoragePath = null)
    {
        _baseStoragePath = baseStoragePath ?? Path.Combine(Directory.GetCurrentDirectory(), "Storage", "Uploads");
        if (!Directory.Exists(_baseStoragePath))
        {
            Directory.CreateDirectory(_baseStoragePath);
        }
    }

    public async Task<string> SaveFileAsync(Stream fileStream, string fileName, string subDirectory, CancellationToken cancellationToken = default)
    {
        // Prevent path traversal
        string cleanSubDir = subDirectory.Replace("..", "").TrimStart('/', '\\');
        string targetDir = Path.Combine(_baseStoragePath, cleanSubDir);

        if (!Directory.Exists(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        string safeStoredName = $"{Guid.NewGuid():N}_{fileName}";
        string fullPath = Path.Combine(targetDir, safeStoredName);

        if (fileStream.CanSeek)
        {
            fileStream.Seek(0, SeekOrigin.Begin);
        }

        using (var output = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, true))
        {
            await fileStream.CopyToAsync(output, cancellationToken);
        }

        return $"/storage/uploads/{cleanSubDir}/{safeStoredName}".Replace('\\', '/');
    }

    public Stream? OpenRead(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;
        string clean = relativePath.Replace("/storage/uploads/", "").TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
        string root = Path.GetFullPath(_baseStoragePath) + Path.DirectorySeparatorChar;
        string full = Path.GetFullPath(Path.Combine(_baseStoragePath, clean));
        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full)) return null;
        return new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    public Task DeleteFileAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return Task.CompletedTask;

        string cleanRelative = relativePath.Replace("/storage/uploads/", "").Replace('/', Path.DirectorySeparatorChar);
        string fullPath = Path.Combine(_baseStoragePath, cleanRelative);

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
