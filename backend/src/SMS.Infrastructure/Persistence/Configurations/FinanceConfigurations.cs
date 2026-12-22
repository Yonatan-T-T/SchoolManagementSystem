using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SMS.Domain.Entities.Finance;

namespace SMS.Infrastructure.Persistence.Configurations;

public class FeeStructureConfiguration : IEntityTypeConfiguration<FeeStructure>
{
    public void Configure(EntityTypeBuilder<FeeStructure> builder)
    {
        builder.ToTable("FeeStructures");
        builder.HasKey(fs => fs.Id);

        builder.HasIndex(fs => new { fs.ProgramId, fs.AcademicCalendarYearId }).IsUnique();

        builder.OwnsOne(fs => fs.PerCreditRate, b =>
        {
            b.Property(m => m.Amount).HasColumnName("PerCreditRateAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("PerCreditRateCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(fs => fs.RegistrationFee, b =>
        {
            b.Property(m => m.Amount).HasColumnName("RegistrationFeeAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("RegistrationFeeCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(fs => fs.LabFeeRate, b =>
        {
            b.Property(m => m.Amount).HasColumnName("LabFeeRateAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("LabFeeRateCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(fs => fs.MonthlyFee, b =>
        {
            b.Property(m => m.Amount).HasColumnName("MonthlyFeeAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("MonthlyFeeCurrency").HasMaxLength(3).IsRequired();
        });

        builder.Property(fs => fs.LatePenaltyPercentage).HasPrecision(5, 2);
        builder.Property(fs => fs.Basis).HasConversion<int>();

        builder.HasOne(fs => fs.Program)
            .WithMany()
            .HasForeignKey(fs => fs.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(fs => fs.AcademicCalendarYear)
            .WithMany()
            .HasForeignKey(fs => fs.AcademicCalendarYearId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class FinancialAccountConfiguration : IEntityTypeConfiguration<FinancialAccount>
{
    public void Configure(EntityTypeBuilder<FinancialAccount> builder)
    {
        builder.ToTable("FinancialAccounts");
        builder.HasKey(fa => fa.Id);

        builder.Property(fa => fa.AccountNumber).IsRequired().HasMaxLength(30);
        builder.HasIndex(fa => fa.AccountNumber).IsUnique();
        builder.HasIndex(fa => fa.StudentId).IsUnique();

        builder.OwnsOne(fa => fa.CurrentBalance, b =>
        {
            b.Property(m => m.Amount).HasColumnName("CurrentBalanceAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("CurrentBalanceCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(fa => fa.TotalDebits, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalDebitsAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalDebitsCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(fa => fa.TotalCredits, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalCreditsAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalCreditsCurrency").HasMaxLength(3).IsRequired();
        });

        builder.Property(fa => fa.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(fa => fa.Student)
            .WithOne()
            .HasForeignKey<FinancialAccount>(fa => fa.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class StudentInvoiceConfiguration : IEntityTypeConfiguration<StudentInvoice>
{
    public void Configure(EntityTypeBuilder<StudentInvoice> builder)
    {
        builder.ToTable("StudentInvoices");
        builder.HasKey(si => si.Id);

        builder.Property(si => si.InvoiceNumber).IsRequired().HasMaxLength(30);
        builder.HasIndex(si => si.InvoiceNumber).IsUnique();
        builder.HasIndex(si => si.StudentId);
        builder.HasIndex(si => si.SemesterId);
        builder.HasIndex(si => si.Status);
        // One monthly bill per pupil per month, so generating a month twice never charges twice.
        builder.HasIndex(si => new { si.StudentId, si.BillingMonth }).IsUnique().HasFilter("\"BillingMonth\" IS NOT NULL");

        builder.OwnsOne(si => si.TotalTuition, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalTuitionAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalTuitionCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(si => si.TotalLabFees, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalLabFeesAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalLabFeesCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(si => si.TotalRegistrationFees, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalRegistrationFeesAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalRegistrationFeesCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(si => si.TotalDiscounts, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalDiscountsAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalDiscountsCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(si => si.TotalLatePenalties, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalLatePenaltiesAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalLatePenaltiesCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(si => si.NetAmountDue, b =>
        {
            b.Property(m => m.Amount).HasColumnName("NetAmountDueAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("NetAmountDueCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(si => si.AmountPaid, b =>
        {
            b.Property(m => m.Amount).HasColumnName("AmountPaidAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("AmountPaidCurrency").HasMaxLength(3).IsRequired();
        });

        builder.Property(si => si.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(si => si.FinancialAccount)
            .WithMany(fa => fa.Invoices)
            .HasForeignKey(si => si.FinancialAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(si => si.Student)
            .WithMany()
            .HasForeignKey(si => si.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(si => si.Semester)
            .WithMany()
            .HasForeignKey(si => si.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(si => si.LineItems)
            .WithOne(li => li.StudentInvoice)
            .HasForeignKey(li => li.StudentInvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(si => si.Installments)
            .WithOne(ii => ii.StudentInvoice)
            .HasForeignKey(ii => ii.StudentInvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class InvoiceLineItemConfiguration : IEntityTypeConfiguration<InvoiceLineItem>
{
    public void Configure(EntityTypeBuilder<InvoiceLineItem> builder)
    {
        builder.ToTable("InvoiceLineItems");
        builder.HasKey(li => li.Id);

        builder.Property(li => li.Description).IsRequired().HasMaxLength(256);

        builder.OwnsOne(li => li.UnitPrice, b =>
        {
            b.Property(m => m.Amount).HasColumnName("UnitPriceAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("UnitPriceCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(li => li.TotalAmount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("TotalAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("TotalCurrency").HasMaxLength(3).IsRequired();
        });
    }
}

public class StudentPaymentConfiguration : IEntityTypeConfiguration<StudentPayment>
{
    public void Configure(EntityTypeBuilder<StudentPayment> builder)
    {
        builder.ToTable("StudentPayments");
        builder.HasKey(sp => sp.Id);

        builder.Property(sp => sp.PaymentReference).IsRequired().HasMaxLength(50);
        builder.HasIndex(sp => sp.PaymentReference).IsUnique();

        builder.Property(sp => sp.SerialNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(sp => sp.SerialNumber).IsUnique();

        builder.Property(sp => sp.IdempotencyKey).HasMaxLength(128);
        builder.HasIndex(sp => sp.IdempotencyKey).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");

        builder.HasIndex(sp => sp.StudentId);
        builder.HasIndex(sp => sp.Status);

        builder.OwnsOne(sp => sp.Amount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("PaymentAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("PaymentCurrency").HasMaxLength(3).IsRequired();
        });

        builder.Property(sp => sp.DepositSlipUrl).HasMaxLength(512);
        builder.Property(sp => sp.UploadedReferenceNumber).HasMaxLength(100);
        builder.Property(sp => sp.RejectionReason).HasMaxLength(256);
        builder.Property(sp => sp.ReversalReason).HasMaxLength(256);
        builder.Property(sp => sp.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(sp => sp.FinancialAccount)
            .WithMany(fa => fa.Payments)
            .HasForeignKey(sp => sp.FinancialAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(sp => sp.Student)
            .WithMany()
            .HasForeignKey(sp => sp.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(sp => sp.RecordedByUser)
            .WithMany()
            .HasForeignKey(sp => sp.RecordedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(sp => sp.VerifiedByUser)
            .WithMany()
            .HasForeignKey(sp => sp.VerifiedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class FinancialLedgerEntryConfiguration : IEntityTypeConfiguration<FinancialLedgerEntry>
{
    public void Configure(EntityTypeBuilder<FinancialLedgerEntry> builder)
    {
        builder.ToTable("FinancialLedgerEntries");
        builder.HasKey(le => le.Id);

        builder.Property(le => le.TransactionReference).IsRequired().HasMaxLength(50);
        builder.HasIndex(le => le.TransactionReference);
        builder.HasIndex(le => le.FinancialAccountId);
        builder.HasIndex(le => le.TransactionDateUtc);

        builder.Property(le => le.DebitAmount).HasPrecision(18, 2);
        builder.Property(le => le.CreditAmount).HasPrecision(18, 2);
        builder.Property(le => le.RunningBalance).HasPrecision(18, 2);
        builder.Property(le => le.Description).IsRequired().HasMaxLength(256);

        builder.HasOne(le => le.FinancialAccount)
            .WithMany(fa => fa.LedgerEntries)
            .HasForeignKey(le => le.FinancialAccountId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(le => le.CorrelatedInvoice)
            .WithMany()
            .HasForeignKey(le => le.CorrelatedInvoiceId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(le => le.CorrelatedPayment)
            .WithMany()
            .HasForeignKey(le => le.CorrelatedPaymentId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class FinancialHoldConfiguration : IEntityTypeConfiguration<FinancialHold>
{
    public void Configure(EntityTypeBuilder<FinancialHold> builder)
    {
        builder.ToTable("FinancialHolds");
        builder.HasKey(fh => fh.Id);

        builder.HasIndex(fh => fh.StudentId);
        builder.HasIndex(fh => fh.IsActive);

        builder.Property(fh => fh.Reason).IsRequired().HasMaxLength(256);
        builder.Property(fh => fh.ReleaseNotes).HasMaxLength(256);

        builder.OwnsOne(fh => fh.OutstandingBalance, b =>
        {
            b.Property(m => m.Amount).HasColumnName("OutstandingBalanceAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("OutstandingBalanceCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(fh => fh.ThresholdAmount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("ThresholdAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("ThresholdCurrency").HasMaxLength(3).IsRequired();
        });

        builder.HasOne(fh => fh.Student)
            .WithMany()
            .HasForeignKey(fh => fh.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(fh => fh.ReleasedByUser)
            .WithMany()
            .HasForeignKey(fh => fh.ReleasedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class FeeWaiverRequestConfiguration : IEntityTypeConfiguration<FeeWaiverRequest>
{
    public void Configure(EntityTypeBuilder<FeeWaiverRequest> builder)
    {
        builder.ToTable("FeeWaiverRequests");
        builder.HasKey(fwr => fwr.Id);

        builder.HasIndex(fwr => fwr.StudentId);
        builder.HasIndex(fwr => fwr.Status);

        builder.Property(fwr => fwr.Reason).IsRequired().HasMaxLength(500);
        builder.Property(fwr => fwr.SupportingDocUrl).HasMaxLength(512);
        builder.Property(fwr => fwr.DecisionNotes).HasMaxLength(256);

        builder.OwnsOne(fwr => fwr.RequestedAmount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("RequestedAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("RequestedCurrency").HasMaxLength(3).IsRequired();
        });

        builder.HasOne(fwr => fwr.Student)
            .WithMany()
            .HasForeignKey(fwr => fwr.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(fwr => fwr.Semester)
            .WithMany()
            .HasForeignKey(fwr => fwr.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(fwr => fwr.ApprovedByUser)
            .WithMany()
            .HasForeignKey(fwr => fwr.ApprovedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class InstallmentPlanConfiguration : IEntityTypeConfiguration<InstallmentPlan>
{
    public void Configure(EntityTypeBuilder<InstallmentPlan> builder)
    {
        builder.ToTable("InstallmentPlans");
        builder.HasKey(ip => ip.Id);

        builder.Property(ip => ip.Name).IsRequired().HasMaxLength(100);
        builder.Property(ip => ip.DownPaymentPercentage).HasPrecision(5, 2);

        builder.HasOne(ip => ip.AcademicCalendarYear)
            .WithMany()
            .HasForeignKey(ip => ip.AcademicCalendarYearId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(ip => ip.Rules)
            .WithOne(r => r.InstallmentPlan)
            .HasForeignKey(r => r.InstallmentPlanId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class InstallmentScheduleRuleConfiguration : IEntityTypeConfiguration<InstallmentScheduleRule>
{
    public void Configure(EntityTypeBuilder<InstallmentScheduleRule> builder)
    {
        builder.ToTable("InstallmentScheduleRules");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.PercentageOfTotal).HasPrecision(5, 2);
    }
}

public class InvoiceInstallmentConfiguration : IEntityTypeConfiguration<InvoiceInstallment>
{
    public void Configure(EntityTypeBuilder<InvoiceInstallment> builder)
    {
        builder.ToTable("InvoiceInstallments");
        builder.HasKey(ii => ii.Id);

        builder.HasIndex(ii => ii.StudentInvoiceId);
        builder.HasIndex(ii => ii.DueDate);
        builder.HasIndex(ii => ii.Status);

        builder.OwnsOne(ii => ii.AmountDue, b =>
        {
            b.Property(m => m.Amount).HasColumnName("AmountDue").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("Currency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(ii => ii.AmountPaid, b =>
        {
            b.Property(m => m.Amount).HasColumnName("AmountPaid").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("PaidCurrency").HasMaxLength(3).IsRequired();
        });
    }
}

public class SponsorBillingConfiguration : IEntityTypeConfiguration<SponsorBilling>
{
    public void Configure(EntityTypeBuilder<SponsorBilling> builder)
    {
        builder.ToTable("SponsorBillings");
        builder.HasKey(sb => sb.Id);

        builder.Property(sb => sb.SponsorName).IsRequired().HasMaxLength(150);
        builder.Property(sb => sb.ContactEmail).IsRequired().HasMaxLength(150);
        builder.Property(sb => sb.CoveragePercentage).HasPrecision(5, 2);

        builder.OwnsOne(sb => sb.MaxCoverageAmount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("MaxCoverageAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("MaxCoverageCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(sb => sb.BilledAmount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("BilledAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("BilledCurrency").HasMaxLength(3).IsRequired();
        });

        builder.OwnsOne(sb => sb.PaidAmount, b =>
        {
            b.Property(m => m.Amount).HasColumnName("PaidAmount").HasPrecision(18, 2).IsRequired();
            b.Property(m => m.Currency).HasColumnName("PaidCurrency").HasMaxLength(3).IsRequired();
        });

        builder.HasOne(sb => sb.Student)
            .WithMany()
            .HasForeignKey(sb => sb.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(sb => sb.Semester)
            .WithMany()
            .HasForeignKey(sb => sb.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
