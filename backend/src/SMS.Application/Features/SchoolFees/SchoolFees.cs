using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Application.Features.SchoolFees;

// K-12 phase D: monthly school fees.
// - The finance office sets each grade's monthly fee, yearly registration fee and late-fee percentage for a school year.
// - Generating a month's bills charges every pupil who is in a class that month the fee of that class's grade (not the pupil's
//   current grade, which promotion can move ahead early). The registration fee is added to a pupil's first bill of the year.
//   Running it again for the same month bills only pupils who were not billed yet.
// - Late fees are added once to each monthly bill still unpaid after its due date.
// - Cashier payments, deposit slips, online payments, receipts and waivers (for example a sibling discount) work as before.
// Every request here is refused in a university (InstitutionFeature.MonthlyBilling).

// ---------- DTOs ----------

public record GradeFeeDto(
    Guid ProgramId, string GradeName, int GradeOrder, bool IsSet, decimal MonthlyFee, decimal RegistrationFee, decimal LatePenaltyPercentage, int Pupils);
public record BillingMonthDto(DateOnly Month, string Label, int Bills, decimal Billed, decimal Paid, decimal Outstanding, decimal LateFees);
public record SchoolYearOptionDto(Guid Id, string Name, bool IsActive);
public record MonthlyFeesDto(
    Guid YearId, string YearName, DateOnly StartDate, DateOnly EndDate, string Currency, List<GradeFeeDto> Grades, List<BillingMonthDto> Months,
    List<SchoolYearOptionDto> Years);
public record MonthlyBillingResultDto(DateOnly Month, string Label, int Created, int AlreadyBilled, int NotInAClass, List<string> GradesWithoutFee, decimal TotalBilled);
public record MonthBillDto(
    Guid InvoiceId, string InvoiceNumber, Guid StudentId, Guid SemesterId, string StudentIdNumber, string PupilName, string GradeName,
    decimal Amount, decimal Paid, decimal Unpaid, decimal Discounts, decimal LateFees, string Status, DateOnly DueDate, bool IsOverdue);
public record LateFeesResultDto(int Bills, decimal Total);

// ---------- Requests ----------

[RequiresFeature(InstitutionFeature.MonthlyBilling)]
/// <summary>A school year's fees and months; with no year given, the current one (or the latest).</summary>
public record GetMonthlyFeesQuery(Guid? AcademicCalendarYearId = null) : IRequest<MonthlyFeesDto>;

[RequiresFeature(InstitutionFeature.MonthlyBilling)]
public record SetMonthlyFeeCommand(
    Guid ProgramId, Guid AcademicCalendarYearId, decimal MonthlyFee, decimal RegistrationFee, decimal LatePenaltyPercentage) : IRequest<Guid>;

[RequiresFeature(InstitutionFeature.MonthlyBilling)]
public record GenerateMonthlyBillsCommand(Guid AcademicCalendarYearId, DateOnly Month, DateOnly? DueDate, Guid GeneratedByUserId) : IRequest<MonthlyBillingResultDto>;

[RequiresFeature(InstitutionFeature.MonthlyBilling)]
public record GetMonthBillsQuery(Guid AcademicCalendarYearId, DateOnly Month) : IRequest<List<MonthBillDto>>;

[RequiresFeature(InstitutionFeature.MonthlyBilling)]
public record ApplyLateFeesCommand(Guid AppliedByUserId) : IRequest<LateFeesResultDto>;

public class SetMonthlyFeeValidator : AbstractValidator<SetMonthlyFeeCommand>
{
    public SetMonthlyFeeValidator()
    {
        RuleFor(x => x.MonthlyFee).GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000_000).WithMessage("Enter a monthly fee of 0 or more.");
        RuleFor(x => x.RegistrationFee).GreaterThanOrEqualTo(0).LessThanOrEqualTo(10_000_000).WithMessage("Enter a registration fee of 0 or more.");
        RuleFor(x => x.LatePenaltyPercentage).InclusiveBetween(0, 100).WithMessage("The late fee is a percentage between 0 and 100.");
    }
}

public class GenerateMonthlyBillsValidator : AbstractValidator<GenerateMonthlyBillsCommand>
{
    public GenerateMonthlyBillsValidator()
    {
        RuleFor(x => x).Must(x => x.DueDate == null || x.DueDate >= new DateOnly(x.Month.Year, x.Month.Month, 1))
            .WithMessage("The due date cannot be before the month starts.");
    }
}

// ---------- Rules shared with payments and holds ----------

public static class SchoolFeeRules
{
    /// <summary>The bills are due on the 10th of their month unless the finance office picks another day.</summary>
    public const int DefaultDueDay = 10;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public static DateOnly MonthStart(DateOnly d) => new(d.Year, d.Month, 1);
    public static DateOnly MonthEnd(DateOnly d) => MonthStart(d).AddMonths(1).AddDays(-1);
    public static string MonthLabel(DateOnly d) => d.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The months of a school year that are billed: each calendar month with at least half its days inside the year. A year from
    /// 14 September to 2 July bills September to June (10 months); the two days of July are not a month of school.
    /// </summary>
    public static List<DateOnly> MonthsOf(AcademicCalendarYear year)
    {
        var months = new List<DateOnly>();
        for (var m = MonthStart(year.StartDate); m <= year.EndDate; m = m.AddMonths(1))
            if (IsBilledMonth(m, year.StartDate, year.EndDate)) months.Add(m);
        return months;
    }

    public static bool IsBilledMonth(DateOnly month, DateOnly yearStart, DateOnly yearEnd)
    {
        var start = MonthStart(month);
        var end = MonthEnd(month);
        var from = start > yearStart ? start : yearStart;
        var to = end < yearEnd ? end : yearEnd;
        int inside = to.DayNumber - from.DayNumber + 1;
        return inside * 2 >= end.Day;
    }

    /// <summary>
    /// What a family owes that is past due: the unpaid part of bills whose due date has passed. In a school, holds follow this
    /// amount rather than the whole balance, so a bill that is not due yet never puts a pupil on hold.
    /// Sums the tracked invoices, so payments applied earlier in the same request are counted.
    /// </summary>
    public static async Task<Dictionary<Guid, decimal>> OverdueByStudentAsync(ISMSDbContext db, IReadOnlyCollection<Guid>? studentIds, CancellationToken ct)
    {
        var today = Today;
        var query = db.StudentInvoices.Where(i => i.DueDate < today && i.Status != InvoiceStatus.Cancelled);
        if (studentIds != null) query = query.Where(i => studentIds.Contains(i.StudentId));
        var invoices = await query.ToListAsync(ct);
        return invoices.GroupBy(i => i.StudentId).ToDictionary(g => g.Key, g => g.Sum(i => i.UnpaidAmount()));
    }

    /// <summary>
    /// Takes a waiver off the student's open invoices (the given one first, then the oldest due) as a discount line, so the bill's
    /// status and the revenue report's "waived" figure follow the waiver. Whatever is left stays as credit on the account.
    /// </summary>
    public static async Task ApplyWaiverToInvoicesAsync(ISMSDbContext db, Guid studentId, Guid semesterId, Guid? invoiceId, Money waiver, string reason, CancellationToken ct)
    {
        decimal left = waiver.Amount;
        if (left <= 0) return;

        var open = await db.StudentInvoices
            .Include(i => i.LineItems)
            .Where(i => i.StudentId == studentId && i.Status != InvoiceStatus.Cancelled && i.Status != InvoiceStatus.PaidInFull
                        && (i.SemesterId == semesterId || i.Id == invoiceId))
            .ToListAsync(ct);

        foreach (var inv in open.OrderBy(i => i.Id == invoiceId ? 0 : 1).ThenBy(i => i.DueDate))
        {
            decimal room = inv.UnpaidAmount();
            if (room <= 0) continue;
            decimal take = Math.Min(room, left);
            var description = $"Waiver: {reason.Trim()}";
            inv.AddAdjustmentCredit(description.Length > 250 ? description[..250] : description, new Money(take, waiver.Currency));
            left -= take;
            if (left <= 0) break;
        }
    }

    internal static async Task<List<Guid>> GuardianUserIdsAsync(ISMSDbContext db, Guid studentId, CancellationToken ct) =>
        await db.GuardianLinks.AsNoTracking().Where(l => l.StudentId == studentId && l.IsActive).Select(l => l.GuardianUserId).ToListAsync(ct);
}

// ---------- Handlers ----------

public class SchoolFeesHandlers :
    IRequestHandler<GetMonthlyFeesQuery, MonthlyFeesDto>,
    IRequestHandler<SetMonthlyFeeCommand, Guid>,
    IRequestHandler<GenerateMonthlyBillsCommand, MonthlyBillingResultDto>,
    IRequestHandler<GetMonthBillsQuery, List<MonthBillDto>>,
    IRequestHandler<ApplyLateFeesCommand, LateFeesResultDto>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier? _notifier;

    public SchoolFeesHandlers(ISMSDbContext db, INotifier? notifier = null)
    {
        _db = db;
        _notifier = notifier;
    }

    private async Task<AcademicCalendarYear> YearAsync(Guid yearId, CancellationToken ct) =>
        await _db.AcademicCalendarYears.AsNoTracking().Include(y => y.Semesters).FirstOrDefaultAsync(y => y.Id == yearId, ct)
        ?? throw new KeyNotFoundException("School year not found.");

    public async Task<MonthlyFeesDto> Handle(GetMonthlyFeesQuery request, CancellationToken ct)
    {
        var years = await _db.AcademicCalendarYears.AsNoTracking().OrderByDescending(y => y.StartDate)
            .Select(y => new SchoolYearOptionDto(y.Id, y.Name, y.IsActive)).ToListAsync(ct);
        var yearId = request.AcademicCalendarYearId
                     ?? years.FirstOrDefault(y => y.IsActive)?.Id ?? years.FirstOrDefault()?.Id
                     ?? throw new KeyNotFoundException("No school year is set up yet. The registrar sets up the school year first.");
        var year = await YearAsync(yearId, ct);
        var grades = await _db.Programs.AsNoTracking().Where(p => p.Kind == ProgramKind.GradeLevel).OrderBy(p => p.GradeOrder).ToListAsync(ct);
        var fees = await _db.FeeStructures.AsNoTracking().Where(f => f.AcademicCalendarYearId == year.Id).ToListAsync(ct);
        var pupils = await _db.ClassGroupMembers.AsNoTracking()
            .Where(m => m.AcademicCalendarYearId == year.Id && m.LeftOn == null)
            .GroupBy(m => m.ClassGroup.ProgramId).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);

        var gradeRows = grades.Select(g =>
        {
            var f = fees.FirstOrDefault(x => x.ProgramId == g.Id && x.Basis == FeeBasis.Monthly);
            return new GradeFeeDto(g.Id, g.Name, g.GradeOrder ?? 0, f != null, f?.MonthlyFee.Amount ?? 0m, f?.RegistrationFee.Amount ?? 0m,
                f?.LatePenaltyPercentage ?? 5m, pupils.FirstOrDefault(p => p.Key == g.Id)?.Count ?? 0);
        }).ToList();

        var months = SchoolFeeRules.MonthsOf(year);
        var semesterIds = year.Semesters.Select(s => s.Id).ToList();
        var bills = await _db.StudentInvoices.AsNoTracking()
            .Where(i => i.BillingMonth != null && semesterIds.Contains(i.SemesterId) && i.Status != InvoiceStatus.Cancelled)
            .ToListAsync(ct);
        var monthRows = months.Select(m =>
        {
            var b = bills.Where(i => i.BillingMonth == m).ToList();
            return new BillingMonthDto(m, SchoolFeeRules.MonthLabel(m), b.Count, b.Sum(i => i.NetAmountDue.Amount), b.Sum(i => i.AmountPaid.Amount),
                b.Sum(i => i.UnpaidAmount()), b.Sum(i => i.TotalLatePenalties.Amount));
        }).ToList();

        return new MonthlyFeesDto(year.Id, year.Name, year.StartDate, year.EndDate, Money.DefaultCurrency, gradeRows, monthRows, years);
    }

    public async Task<Guid> Handle(SetMonthlyFeeCommand request, CancellationToken ct)
    {
        var grade = await _db.Programs.FirstOrDefaultAsync(p => p.Id == request.ProgramId, ct)
                    ?? throw new KeyNotFoundException("Grade not found.");
        if (!grade.IsGradeLevel) throw new InvalidOperationException("Monthly fees are set for a grade (KG 1 to Grade 12).");
        _ = await YearAsync(request.AcademicCalendarYearId, ct);

        var monthly = new Money(request.MonthlyFee);
        var registration = new Money(request.RegistrationFee);
        var existing = await _db.FeeStructures.FirstOrDefaultAsync(
            f => f.ProgramId == request.ProgramId && f.AcademicCalendarYearId == request.AcademicCalendarYearId, ct);
        if (existing != null)
        {
            // Bills already issued keep the amount they were issued with; the new fee applies from the next bills.
            existing.SetMonthly(monthly, registration, request.LatePenaltyPercentage);
            await _db.SaveChangesAsync(ct);
            return existing.Id;
        }

        var fee = FeeStructure.Monthly(request.ProgramId, request.AcademicCalendarYearId, monthly, registration, request.LatePenaltyPercentage);
        _db.FeeStructures.Add(fee);
        await _db.SaveChangesAsync(ct);
        return fee.Id;
    }

    public async Task<MonthlyBillingResultDto> Handle(GenerateMonthlyBillsCommand request, CancellationToken ct)
    {
        var year = await YearAsync(request.AcademicCalendarYearId, ct);
        var month = SchoolFeeRules.MonthStart(request.Month);
        var monthEnd = SchoolFeeRules.MonthEnd(month);
        var label = SchoolFeeRules.MonthLabel(month);
        if (month > year.EndDate || monthEnd < year.StartDate)
            throw new InvalidOperationException($"{label} is not part of the {year.Name} school year ({year.StartDate:d MMM yyyy} to {year.EndDate:d MMM yyyy}).");
        if (!SchoolFeeRules.IsBilledMonth(month, year.StartDate, year.EndDate))
            throw new InvalidOperationException($"Less than half of {label} is in the {year.Name} school year, so it is not billed as a month.");

        // The semester the bill belongs to: the one that overlaps the month most; for a month in a break, the latest one already started.
        var semesters = year.Semesters.OrderBy(s => s.StartDate).ToList();
        if (semesters.Count == 0) throw new InvalidOperationException($"The {year.Name} school year has no semesters yet.");
        static int Overlap(Semester s, DateOnly a, DateOnly b) =>
            Math.Max(0, (s.EndDate < b ? s.EndDate : b).DayNumber - (s.StartDate > a ? s.StartDate : a).DayNumber + 1);
        var semester = semesters.Where(s => Overlap(s, month, monthEnd) > 0).OrderByDescending(s => Overlap(s, month, monthEnd)).FirstOrDefault()
                       ?? semesters.LastOrDefault(s => s.StartDate <= monthEnd) ?? semesters[0];

        // Each pupil's class that month (the latest one, for a pupil who moved class during the month). A first placement counts from
        // the start of the year (for the register), so a pupil admitted later in the year is billed only from the month of admission.
        var places = await _db.ClassGroupMembers.AsNoTracking()
            .Where(m => m.AcademicCalendarYearId == year.Id && m.JoinedOn <= monthEnd && (m.LeftOn == null || m.LeftOn >= month)
                        && m.Student.AdmissionDate <= monthEnd)
            .Select(m => new { m.StudentId, m.JoinedOn, m.ClassGroup.ProgramId, GradeName = m.ClassGroup.Grade.Name, GradeOrder = m.ClassGroup.Grade.GradeOrder })
            .ToListAsync(ct);
        var placeByPupil = places.GroupBy(p => p.StudentId).ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.JoinedOn).First());
        var pupilIds = placeByPupil.Keys.ToList();

        int notInAClass = await _db.Students.CountAsync(s => s.GraduationDate == null && !pupilIds.Contains(s.Id) && s.Program.Kind == ProgramKind.GradeLevel, ct);

        var fees = await _db.FeeStructures.AsNoTracking()
            .Where(f => f.AcademicCalendarYearId == year.Id && f.Basis == FeeBasis.Monthly).ToDictionaryAsync(f => f.ProgramId, ct);
        var gradesWithoutFee = placeByPupil.Values.Where(p => !fees.ContainsKey(p.ProgramId))
            .GroupBy(p => p.ProgramId).Select(g => g.First()).OrderBy(p => p.GradeOrder).Select(p => p.GradeName).ToList();

        var alreadyBilled = (await _db.StudentInvoices.AsNoTracking()
            .Where(i => i.BillingMonth == month && pupilIds.Contains(i.StudentId)).Select(i => i.StudentId).ToListAsync(ct)).ToHashSet();

        var yearSemesterIds = semesters.Select(s => s.Id).ToList();
        var registrationCharged = (await _db.StudentInvoices.AsNoTracking()
            .Where(i => pupilIds.Contains(i.StudentId) && yearSemesterIds.Contains(i.SemesterId) && i.Status != InvoiceStatus.Cancelled
                        && i.LineItems.Any(li => li.ItemType == InvoiceItemType.RegistrationFee))
            .Select(i => i.StudentId).Distinct().ToListAsync(ct)).ToHashSet();

        var toBill = pupilIds.Where(id => !alreadyBilled.Contains(id) && fees.ContainsKey(placeByPupil[id].ProgramId)).ToList();
        var accounts = await _db.FinancialAccounts.Where(a => toBill.Contains(a.StudentId)).ToDictionaryAsync(a => a.StudentId, ct);
        var idNumbers = await _db.Students.AsNoTracking().Where(s => toBill.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.StudentIdNumber, ct);
        var guardians = (await _db.GuardianLinks.AsNoTracking().Where(l => toBill.Contains(l.StudentId) && l.IsActive)
            .Select(l => new { l.StudentId, l.GuardianUserId }).ToListAsync(ct)).ToLookup(l => l.StudentId, l => l.GuardianUserId);

        var dueDate = request.DueDate ?? month.AddDays(SchoolFeeRules.DefaultDueDay - 1);
        int created = 0;
        decimal total = 0m;
        foreach (var pupilId in toBill)
        {
            var place = placeByPupil[pupilId];
            var fee = fees[place.ProgramId];
            var currency = fee.MonthlyFee.Currency;
            bool addRegistration = !registrationCharged.Contains(pupilId) && fee.RegistrationFee.IsPositive;
            if (!fee.MonthlyFee.IsPositive && !addRegistration) continue; // A free month: nothing to bill.

            if (!accounts.TryGetValue(pupilId, out var account))
            {
                account = new FinancialAccount(pupilId, $"ACC-{idNumbers[pupilId]}", currency);
                _db.FinancialAccounts.Add(account);
                accounts[pupilId] = account;
            }

            var number = $"INV-{month:yyyyMM}-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
            var bill = new StudentInvoice(account.Id, pupilId, semester.Id, number, dueDate, currency);
            bill.ForMonth(month, place.ProgramId);
            if (fee.MonthlyFee.IsPositive)
                bill.AddLineItem($"School fee, {label} ({place.GradeName})", 1, new Money(fee.MonthlyFee.Amount, currency), InvoiceItemType.TuitionCredit);
            if (addRegistration)
                bill.AddLineItem($"Registration fee, {year.Name}", 1, new Money(fee.RegistrationFee.Amount, currency), InvoiceItemType.RegistrationFee);
            bill.Issue();
            _db.StudentInvoices.Add(bill);

            account.ApplyDebit(bill.NetAmountDue);
            _db.FinancialLedgerEntries.Add(new FinancialLedgerEntry(
                account.Id, number, FinancialLedgerEntryType.InvoiceDebit, bill.NetAmountDue.Amount, 0m, account.CurrentBalance.Amount,
                $"School fees for {label}, bill {number}", bill.Id, null, request.GeneratedByUserId));

            foreach (var g in guardians[pupilId])
                _notifier?.Notify(g, $"School fees for {label}",
                    $"A bill of {bill.NetAmountDue.Amount:N2} {currency} for {label} is ready. It is due on {dueDate:d MMMM yyyy}.");

            created++;
            total += bill.NetAmountDue.Amount;
        }

        await _db.SaveChangesAsync(ct);
        return new MonthlyBillingResultDto(month, label, created, alreadyBilled.Count, notInAClass, gradesWithoutFee, total);
    }

    public async Task<List<MonthBillDto>> Handle(GetMonthBillsQuery request, CancellationToken ct)
    {
        var year = await YearAsync(request.AcademicCalendarYearId, ct);
        var month = SchoolFeeRules.MonthStart(request.Month);
        var semesterIds = year.Semesters.Select(s => s.Id).ToList();
        var today = SchoolFeeRules.Today;

        var rows = await _db.StudentInvoices.AsNoTracking()
            .Where(i => i.BillingMonth == month && semesterIds.Contains(i.SemesterId))
            .Select(i => new
            {
                Invoice = i,
                i.Student.StudentIdNumber,
                Name = i.Student.User.FirstName + " " + i.Student.User.LastName,
                GradeName = _db.Programs.Where(p => p.Id == i.BillingProgramId).Select(p => p.Name).FirstOrDefault(),
            })
            .ToListAsync(ct);

        return rows
            .OrderBy(r => r.Invoice.Status == InvoiceStatus.PaidInFull).ThenBy(r => r.GradeName).ThenBy(r => r.Name)
            .Select(r => new MonthBillDto(
                r.Invoice.Id, r.Invoice.InvoiceNumber, r.Invoice.StudentId, r.Invoice.SemesterId, r.StudentIdNumber, r.Name, r.GradeName ?? "",
                r.Invoice.NetAmountDue.Amount, r.Invoice.AmountPaid.Amount, r.Invoice.UnpaidAmount(), r.Invoice.TotalDiscounts.Amount,
                r.Invoice.TotalLatePenalties.Amount, r.Invoice.Status.ToString(), r.Invoice.DueDate,
                r.Invoice.DueDate < today && r.Invoice.UnpaidAmount() > 0 && r.Invoice.Status != InvoiceStatus.Cancelled))
            .ToList();
    }

    public async Task<LateFeesResultDto> Handle(ApplyLateFeesCommand request, CancellationToken ct)
    {
        var today = SchoolFeeRules.Today;
        var overdue = await _db.StudentInvoices
            .Include(i => i.LineItems)
            .Include(i => i.Semester)
            .Where(i => i.BillingMonth != null && i.DueDate < today
                        && (i.Status == InvoiceStatus.Issued || i.Status == InvoiceStatus.PartiallyPaid)
                        && !i.LineItems.Any(li => li.ItemType == InvoiceItemType.LatePenalty))
            .ToListAsync(ct);
        if (overdue.Count == 0) return new LateFeesResultDto(0, 0m);

        var gradeIds = overdue.Select(i => i.BillingProgramId).Distinct().ToList();
        var fees = await _db.FeeStructures.AsNoTracking().Where(f => gradeIds.Contains(f.ProgramId)).ToListAsync(ct);
        var accountIds = overdue.Select(i => i.FinancialAccountId).Distinct().ToList();
        var accounts = await _db.FinancialAccounts.Where(a => accountIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);

        int count = 0;
        decimal total = 0m;
        foreach (var bill in overdue)
        {
            var fee = fees.FirstOrDefault(f => f.ProgramId == bill.BillingProgramId && f.AcademicCalendarYearId == bill.Semester.AcademicCalendarYearId);
            if (fee == null || fee.LatePenaltyPercentage <= 0) continue;
            decimal unpaid = bill.UnpaidAmount();
            var penalty = new Money(unpaid * fee.LatePenaltyPercentage / 100m, bill.NetAmountDue.Currency);
            if (!penalty.IsPositive) continue;

            var month = SchoolFeeRules.MonthLabel(bill.BillingMonth!.Value);
            var description = $"Late fee, {month} ({fee.LatePenaltyPercentage:0.##}% of {unpaid:N2} unpaid after {bill.DueDate:d MMM yyyy})";
            bill.AddLineItem(description, 1, penalty, InvoiceItemType.LatePenalty);

            var account = accounts[bill.FinancialAccountId];
            account.ApplyDebit(penalty);
            _db.FinancialLedgerEntries.Add(new FinancialLedgerEntry(
                account.Id, bill.InvoiceNumber, FinancialLedgerEntryType.AdjustmentDebit, penalty.Amount, 0m, account.CurrentBalance.Amount,
                description, bill.Id, null, request.AppliedByUserId));

            foreach (var g in await SchoolFeeRules.GuardianUserIdsAsync(_db, bill.StudentId, ct))
                _notifier?.Notify(g, $"Late fee added for {month}",
                    $"The bill for {month} was not paid by {bill.DueDate:d MMMM yyyy}, so a late fee of {penalty.Amount:N2} {penalty.Currency} was added.");

            count++;
            total += penalty.Amount;
        }

        await _db.SaveChangesAsync(ct);
        return new LateFeesResultDto(count, total);
    }
}
