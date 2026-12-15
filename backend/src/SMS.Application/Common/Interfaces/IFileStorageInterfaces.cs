namespace SMS.Application.Common.Interfaces;

public record FileValidationResult(
    bool IsValid,
    string? DetectedContentType,
    string? SanitizedFileName,
    string? ErrorMessage);

public interface IFileValidationService
{
    /// <summary>
    /// Validates file header magic bytes against genuine MIME signatures, enforces size limits,
    /// and guards against dangerous extension spoofing or path traversal.
    /// </summary>
    FileValidationResult ValidateFile(
        Stream fileStream,
        string originalFileName,
        long fileSizeBytes,
        long maxSizeBytes,
        string[]? allowedExtensions = null);
}

public interface IFileStorageService
{
    /// <summary>
    /// Saves validated file stream into secure storage and returns relative storage URL.
    /// </summary>
    Task<string> SaveFileAsync(Stream fileStream, string fileName, string subDirectory, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes stored file.
    /// </summary>
    /// <summary>Opens a stored file for reading. Returns null when it does not exist or the path escapes the storage root.</summary>
    Stream? OpenRead(string relativePath);

    Task DeleteFileAsync(string relativePath, CancellationToken cancellationToken = default);
}
