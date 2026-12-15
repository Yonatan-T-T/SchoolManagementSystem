using System.Text;
using SMS.Infrastructure.Services;
using Xunit;

namespace SMS.UnitTests.Services;

public class FileValidationServiceTests
{
    private readonly FileValidationService _service = new();

    [Fact]
    public void ValidateFile_GenuinePdfHeader_Succeeds()
    {
        // %PDF-1.4 header
        byte[] pdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 0x25, 0xC4, 0xE5, 0xF2, 0xE5, 0xFA, 0x0A];
        using var stream = new MemoryStream(pdfBytes);

        var result = _service.ValidateFile(stream, "syllabus.pdf", pdfBytes.Length, 10 * 1024 * 1024);

        Assert.True(result.IsValid);
        Assert.Equal("application/pdf", result.DetectedContentType);
        Assert.Equal("syllabus.pdf", result.SanitizedFileName);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void ValidateFile_SpoofedPdfWithExePayload_FailsValidation()
    {
        // MZ DOS executable header disguised as .pdf
        byte[] mzHeader = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0x00, 0x00];
        using var stream = new MemoryStream(mzHeader);

        var result = _service.ValidateFile(stream, "malicious_script.pdf", mzHeader.Length, 10 * 1024 * 1024);

        Assert.False(result.IsValid);
        Assert.Contains("MIME Validation Failed", result.ErrorMessage);
    }

    [Fact]
    public void ValidateFile_DangerousExtension_RejectedImmediately()
    {
        byte[] dummyBytes = Encoding.UTF8.GetBytes("echo 'attack'");
        using var stream = new MemoryStream(dummyBytes);

        var result = _service.ValidateFile(stream, "script.bat", dummyBytes.Length, 10 * 1024 * 1024);

        Assert.False(result.IsValid);
        Assert.Contains("Security Block", result.ErrorMessage);
    }

    [Fact]
    public void ValidateFile_ExceedsMaxFileSize_Rejected()
    {
        byte[] pdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
        using var stream = new MemoryStream(pdfBytes);

        long maxAllowed = 8; // 8 bytes max
        var result = _service.ValidateFile(stream, "large.pdf", pdfBytes.Length, maxAllowed);

        Assert.False(result.IsValid);
        Assert.Contains("exceeds the maximum limit", result.ErrorMessage);
    }

    [Fact]
    public void ValidateFile_GenuinePngHeader_Succeeds()
    {
        byte[] pngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];
        using var stream = new MemoryStream(pngHeader);

        var result = _service.ValidateFile(stream, "diagram.png", pngHeader.Length, 10 * 1024 * 1024);

        Assert.True(result.IsValid);
        Assert.Equal("image/png", result.DetectedContentType);
    }

    [Fact]
    public void ValidateFile_PathTraversalInFilename_SanitizedSafely()
    {
        byte[] pdfBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
        using var stream = new MemoryStream(pdfBytes);

        var result = _service.ValidateFile(stream, "../../../etc/passwd.pdf", pdfBytes.Length, 10 * 1024 * 1024);

        Assert.True(result.IsValid);
        Assert.DoesNotContain("/", result.SanitizedFileName);
        Assert.DoesNotContain("\\", result.SanitizedFileName);
        Assert.EndsWith(".pdf", result.SanitizedFileName);
    }
}
