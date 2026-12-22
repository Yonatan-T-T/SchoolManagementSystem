using System.Text.Json;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Documents;

public record DocumentVerificationDto(
    bool Found, bool Valid, bool Revoked, string? Type, string? HolderName, string? ProgramName,
    DateTime? IssuedAtUtc, Dictionary<string, string>? Facts, string Message);

public record EnrollmentLetterDto(
    string VerificationCode, DateTime IssuedAtUtc, string FullName, string StudentIdNumber, string ProgramName, string DegreeType,
    string Status, string? CurrentSemester, int CreditsInProgress, int CreditsEarned, DateOnly AdmissionDate);

public record IssuedDocumentDto(string Code, string Type, DateTime IssuedAtUtc, bool Revoked, string? RevokedReason);

public record VerifyDocumentQuery(string Code) : IRequest<DocumentVerificationDto>;
public record GetEnrollmentLetterQuery(Guid StudentId) : IRequest<EnrollmentLetterDto>;
public record ListStudentDocumentsQuery(Guid StudentId) : IRequest<List<IssuedDocumentDto>>;
public record RevokeDocumentCommand(string Code, string Reason) : IRequest<Unit>;

public class RevokeDocumentValidator : AbstractValidator<RevokeDocumentCommand>
{
    public RevokeDocumentValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(40);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public static class DocumentIssuer
{
    /// <summary>
    /// Issues (or re-uses) a document for these exact facts. Printing the same transcript twice returns the same code,
    /// so repeated requests do not flood the register; any change in the facts gets a fresh code. Caller saves.
    /// </summary>
    public static async Task<(string Code, DateTime IssuedAtUtc)> IssueAsync(
        ISMSDbContext db, IDocumentSigner signer, DocumentType type, Guid studentId, Guid? issuedBy,
        SortedDictionary<string, string> facts, CancellationToken ct)
    {
        string payload = JsonSerializer.Serialize(facts);
        var existing = await db.IssuedDocuments.FirstOrDefaultAsync(
            d => d.StudentId == studentId && d.Type == type && d.Payload == payload && !d.IsRevoked, ct);
        if (existing != null) return (existing.Code, existing.CreatedAtUtc);

        string prefix = type switch { DocumentType.Transcript => "TR", DocumentType.ReportCard => "RC", _ => "EL" };
        string code = $"{prefix}-{Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(6))}";
        var doc = new IssuedDocument(code, type, studentId, payload, signer.Sign(code + "|" + payload), issuedBy);
        db.IssuedDocuments.Add(doc);
        return (code, doc.CreatedAtUtc);
    }
}

public class DocumentHandlers :
    IRequestHandler<VerifyDocumentQuery, DocumentVerificationDto>,
    IRequestHandler<GetEnrollmentLetterQuery, EnrollmentLetterDto>,
    IRequestHandler<ListStudentDocumentsQuery, List<IssuedDocumentDto>>,
    IRequestHandler<RevokeDocumentCommand, Unit>
{
    private readonly ISMSDbContext _db;
    private readonly IDocumentSigner _signer;
    private readonly ICurrentUserService? _current;

    public DocumentHandlers(ISMSDbContext db, IDocumentSigner signer, ICurrentUserService? current = null)
    {
        _db = db;
        _signer = signer;
        _current = current;
    }

    public async Task<DocumentVerificationDto> Handle(VerifyDocumentQuery r, CancellationToken ct)
    {
        string code = r.Code.Trim().ToUpperInvariant();
        var doc = await _db.IssuedDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Code == code, ct);
        if (doc == null)
            return new DocumentVerificationDto(false, false, false, null, null, null, null, null, "No document with this code was issued by this institution.");

        if (!_signer.Verify(doc.Code + "|" + doc.Payload, doc.Signature))
            return new DocumentVerificationDto(true, false, false, doc.Type.ToString(), null, null, null, null, "The record for this code failed its integrity check. Contact the registrar.");

        var facts = JsonSerializer.Deserialize<Dictionary<string, string>>(doc.Payload) ?? new();
        // Only what a verifier needs to confirm the paper: never the grades themselves.
        // (A report card's subject marks are part of its signed facts, so a changed mark gets a new code, but they are not shown.)
        var shown = facts.Where(kv => kv.Key is not ("studentId" or "studentNumber" or "marks")).ToDictionary(kv => kv.Key, kv => kv.Value);
        string holder = facts.GetValueOrDefault("name", "");
        string program = facts.GetValueOrDefault("program", "");
        return new DocumentVerificationDto(true, !doc.IsRevoked, doc.IsRevoked, doc.Type.ToString(), holder, program, doc.CreatedAtUtc, shown,
            doc.IsRevoked ? "This document has been revoked and is no longer valid." : "This document is authentic.");
    }

    public async Task<EnrollmentLetterDto> Handle(GetEnrollmentLetterQuery r, CancellationToken ct)
    {
        if (_current != null && _current.IsAuthenticated && _current.IsInRole("Student") && _current.StudentId.HasValue && _current.StudentId != r.StudentId)
            throw new SMS.Application.Common.Exceptions.ForbiddenAccessException("You cannot request documents for another student.");

        var s = await _db.Students.AsNoTracking().Include(x => x.User).Include(x => x.Program).Include(x => x.CurrentSemester)
                    .FirstOrDefaultAsync(x => x.Id == r.StudentId, ct)
                ?? throw new KeyNotFoundException("Student not found.");

        var enrolled = await _db.Enrollments.AsNoTracking().Include(e => e.CourseSection).ThenInclude(c => c.Course)
            .Where(e => e.StudentId == s.Id && e.Status == EnrollmentStatus.Enrolled).ToListAsync(ct);
        int inProgress = enrolled.Sum(e => e.CourseSection.Course.Credits);

        string status = s.IsGraduated ? "Graduated"
            : s.AcademicStanding is AcademicStanding.Dismissed ? "Dismissed"
            : s.AcademicStanding is AcademicStanding.Suspended ? "Suspended"
            : inProgress > 0 ? "Enrolled" : "Not currently enrolled";

        var facts = new SortedDictionary<string, string>
        {
            ["studentId"] = s.Id.ToString(),
            ["studentNumber"] = s.StudentIdNumber,
            ["name"] = s.User.FullName,
            ["program"] = s.Program.Name,
            ["status"] = status,
            ["semester"] = s.CurrentSemester?.Name ?? "",
            ["creditsInProgress"] = inProgress.ToString(),
            ["asOf"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
        };
        var (code, issued) = await DocumentIssuer.IssueAsync(_db, _signer, DocumentType.EnrollmentLetter, s.Id, _current?.UserId, facts, ct);
        await _db.SaveChangesAsync(ct);

        return new EnrollmentLetterDto(code, issued, s.User.FullName, s.StudentIdNumber, s.Program.Name, s.Program.DegreeType.ToString(),
            status, s.CurrentSemester?.Name, inProgress, s.TotalCreditsEarned, s.AdmissionDate);
    }

    public async Task<List<IssuedDocumentDto>> Handle(ListStudentDocumentsQuery r, CancellationToken ct) =>
        await _db.IssuedDocuments.AsNoTracking().Where(d => d.StudentId == r.StudentId).OrderByDescending(d => d.CreatedAtUtc).Take(100)
            .Select(d => new IssuedDocumentDto(d.Code, d.Type.ToString(), d.CreatedAtUtc, d.IsRevoked, d.RevokedReason)).ToListAsync(ct);

    public async Task<Unit> Handle(RevokeDocumentCommand r, CancellationToken ct)
    {
        string code = r.Code.Trim().ToUpperInvariant();
        var doc = await _db.IssuedDocuments.FirstOrDefaultAsync(d => d.Code == code, ct) ?? throw new KeyNotFoundException("Document not found.");
        if (doc.IsRevoked) throw new InvalidOperationException("This document is already revoked.");
        doc.Revoke(r.Reason);
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }
}
