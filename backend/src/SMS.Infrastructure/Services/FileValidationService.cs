using System.Text.RegularExpressions;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Services;

public partial class FileValidationService : IFileValidationService
{
    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".ps1", ".sh", ".dll", ".so", ".vbs", ".js", ".msi",
        ".jar", ".com", ".scr", ".pif", ".application", ".gadget", ".hta", ".cpl",
        ".msc", ".jsp", ".asp", ".aspx", ".php", ".py", ".rb", ".cgi"
    };

    private static readonly byte[] PdfMagic = [0x25, 0x50, 0x44, 0x46]; // %PDF
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegMagic1 = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] ZipMagic = [0x50, 0x4B, 0x03, 0x04]; // ZIP, DOCX, PPTX, XLSX

    public FileValidationResult ValidateFile(
        Stream fileStream,
        string originalFileName,
        long fileSizeBytes,
        long maxSizeBytes,
        string[]? allowedExtensions = null)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            return new FileValidationResult(false, null, null, "File name cannot be empty.");
        }

        if (fileSizeBytes <= 0)
        {
            return new FileValidationResult(false, null, null, "Uploaded file is empty (0 bytes).");
        }

        if (fileSizeBytes > maxSizeBytes)
        {
            decimal maxMb = Math.Round((decimal)maxSizeBytes / (1024 * 1024), 2);
            return new FileValidationResult(false, null, null, $"File size exceeds the maximum limit of {maxMb} MB.");
        }

        string rawExtension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(rawExtension))
        {
            return new FileValidationResult(false, null, null, "File must have a valid extension.");
        }

        if (BlockedExtensions.Contains(rawExtension))
        {
            return new FileValidationResult(false, null, null, $"Security Block: Files with extension '{rawExtension}' are strictly prohibited.");
        }

        if (allowedExtensions != null && allowedExtensions.Length > 0)
        {
            var allowedSet = new HashSet<string>(allowedExtensions.Select(e => e.StartsWith('.') ? e.ToLowerInvariant() : "." + e.ToLowerInvariant()), StringComparer.OrdinalIgnoreCase);
            if (!allowedSet.Contains(rawExtension))
            {
                return new FileValidationResult(false, null, null, $"Invalid file format. Allowed formats: {string.Join(", ", allowedSet)}.");
            }
        }

        // Sanitize file name: remove path traversal characters
        string sanitizedBaseName = Path.GetFileNameWithoutExtension(originalFileName);
        sanitizedBaseName = FileNameSanitizerRegex().Replace(sanitizedBaseName, "_");
        if (sanitizedBaseName.Length > 60)
        {
            sanitizedBaseName = sanitizedBaseName[..60];
        }
        string sanitizedFileName = $"{sanitizedBaseName}{rawExtension}";

        // MAGIC BYTE VERIFICATION
        if (!fileStream.CanRead)
        {
            return new FileValidationResult(false, null, null, "Cannot read file stream.");
        }

        long originalPosition = fileStream.CanSeek ? fileStream.Position : 0;
        if (fileStream.CanSeek)
        {
            fileStream.Seek(0, SeekOrigin.Begin);
        }

        byte[] headerBytes = new byte[16];
        int bytesRead = fileStream.Read(headerBytes, 0, headerBytes.Length);

        if (fileStream.CanSeek)
        {
            fileStream.Seek(originalPosition, SeekOrigin.Begin);
        }

        if (bytesRead < 4)
        {
            return new FileValidationResult(false, null, null, "File header is too short for verification.");
        }

        string detectedContentType;

        switch (rawExtension)
        {
            case ".pdf":
                if (!MatchesHeader(headerBytes, PdfMagic))
                {
                    return new FileValidationResult(false, null, null, "MIME Validation Failed: File header does not match genuine PDF magic bytes (%PDF-).");
                }
                detectedContentType = "application/pdf";
                break;

            case ".png":
                if (!MatchesHeader(headerBytes, PngMagic))
                {
                    return new FileValidationResult(false, null, null, "MIME Validation Failed: File header does not match genuine PNG magic bytes.");
                }
                detectedContentType = "image/png";
                break;

            case ".jpg":
            case ".jpeg":
                if (!MatchesHeader(headerBytes, JpegMagic1))
                {
                    return new FileValidationResult(false, null, null, "MIME Validation Failed: File header does not match genuine JPEG magic bytes.");
                }
                detectedContentType = "image/jpeg";
                break;

            case ".docx":
            case ".pptx":
            case ".xlsx":
            case ".zip":
                if (!MatchesHeader(headerBytes, ZipMagic))
                {
                    return new FileValidationResult(false, null, null, $"MIME Validation Failed: File header does not match genuine OpenXML/ZIP archive magic bytes.");
                }
                detectedContentType = rawExtension switch
                {
                    ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                    ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                    ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    _ => "application/zip"
                };
                break;

            case ".txt":
            case ".csv":
                // For plain text / csv, ensure no binary null bytes in the first 16 bytes
                for (int i = 0; i < bytesRead; i++)
                {
                    if (headerBytes[i] == 0x00)
                    {
                        return new FileValidationResult(false, null, null, "MIME Validation Failed: Binary null bytes detected in text file.");
                    }
                }
                detectedContentType = rawExtension == ".csv" ? "text/csv" : "text/plain";
                break;

            default:
                detectedContentType = "application/octet-stream";
                break;
        }

        return new FileValidationResult(true, detectedContentType, sanitizedFileName, null);
    }

    private static bool MatchesHeader(byte[] header, byte[] magic)
    {
        if (header.Length < magic.Length) return false;
        for (int i = 0; i < magic.Length; i++)
        {
            if (header[i] != magic[i]) return false;
        }
        return true;
    }

    [GeneratedRegex(@"[^a-zA-Z0-9_\-\.]")]
    private static partial Regex FileNameSanitizerRegex();
}
