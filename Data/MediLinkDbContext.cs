using MediLink.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MediLink.Data;

public class MediLinkDbContext : IdentityDbContext<ApplicationUser>
{
    public MediLinkDbContext(DbContextOptions<MediLinkDbContext> options) : base(options)
    {
    }

    public DbSet<Hospital> Hospitals => Set<Hospital>();
    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<MedicalRecord> MedicalRecords => Set<MedicalRecord>();
    public DbSet<PatientAllergy> PatientAllergies => Set<PatientAllergy>();
    public DbSet<ChronicCondition> ChronicConditions => Set<ChronicCondition>();
    public DbSet<CurrentMedication> CurrentMedications => Set<CurrentMedication>();
    public DbSet<PreviousSurgery> PreviousSurgeries => Set<PreviousSurgery>();
    public DbSet<Encounter> Encounters => Set<Encounter>();
    public DbSet<TemporaryEmergencyCase> TemporaryEmergencyCases => Set<TemporaryEmergencyCase>();
    public DbSet<BreakGlassAccess> BreakGlassAccesses => Set<BreakGlassAccess>();
    public DbSet<Referral> Referrals => Set<Referral>();
    public DbSet<ReferralSharedSelection> ReferralSharedSelections => Set<ReferralSharedSelection>();
    public DbSet<ReferralStatusHistory> ReferralStatusHistories => Set<ReferralStatusHistory>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Hospital>(entity =>
        {
            entity.HasIndex(h => h.Code).IsUnique();
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.HasOne(u => u.Hospital)
                .WithMany(h => h.Staff)
                .HasForeignKey(u => u.HospitalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Patient>(entity =>
        {
            entity.HasIndex(p => p.PatientIdentifier).IsUnique();
            entity.HasIndex(p => p.EmergencyToken).IsUnique();
            entity.HasIndex(p => p.SyntheticIdentityNumber).IsUnique();
            entity.HasIndex(p => p.LinkedUserId).IsUnique();

            entity.HasOne(p => p.Hospital)
                .WithMany(h => h.Patients)
                .HasForeignKey(p => p.HospitalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(p => p.LinkedUser)
                .WithOne(u => u.LinkedPatient)
                .HasForeignKey<Patient>(p => p.LinkedUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<MedicalRecord>(entity =>
        {
            entity.HasIndex(m => m.PatientId).IsUnique();

            entity.HasOne(m => m.Patient)
                .WithOne(p => p.MedicalRecord)
                .HasForeignKey<MedicalRecord>(m => m.PatientId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PatientAllergy>(entity =>
        {
            entity.Property(a => a.Severity).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(a => a.MedicalRecord)
                .WithMany(m => m.Allergies)
                .HasForeignKey(a => a.MedicalRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ChronicCondition>(entity =>
        {
            entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne(c => c.MedicalRecord)
                .WithMany(m => m.Conditions)
                .HasForeignKey(c => c.MedicalRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CurrentMedication>(entity =>
        {
            entity.HasOne(m => m.MedicalRecord)
                .WithMany(r => r.Medications)
                .HasForeignKey(m => m.MedicalRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PreviousSurgery>(entity =>
        {
            entity.HasOne(s => s.MedicalRecord)
                .WithMany(r => r.Surgeries)
                .HasForeignKey(s => s.MedicalRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Encounter>(entity =>
        {
            entity.HasOne(e => e.Patient)
                .WithMany(p => p.Encounters)
                .HasForeignKey(e => e.PatientId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Hospital)
                .WithMany()
                .HasForeignKey(e => e.HospitalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.DoctorUser)
                .WithMany()
                .HasForeignKey(e => e.DoctorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TemporaryEmergencyCase>(entity =>
        {
            entity.HasIndex(t => t.TempCaseNumber).IsUnique();

            entity.HasOne(t => t.Hospital)
                .WithMany()
                .HasForeignKey(t => t.HospitalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.CreatedByUser)
                .WithMany()
                .HasForeignKey(t => t.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.LinkedPatient)
                .WithMany()
                .HasForeignKey(t => t.LinkedPatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.LinkedByUser)
                .WithMany()
                .HasForeignKey(t => t.LinkedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.DuplicateOfCase)
                .WithMany()
                .HasForeignKey(t => t.DuplicateOfCaseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<BreakGlassAccess>(entity =>
        {
            entity.HasIndex(b => b.AccessNumber).IsUnique();
            entity.HasIndex(b => b.ReviewStatus);
            entity.HasIndex(b => b.GrantedAtUtc);
            entity.Property(b => b.ReviewStatus).HasConversion<string>().HasMaxLength(32);

            entity.HasOne(b => b.Patient)
                .WithMany()
                .HasForeignKey(b => b.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.TemporaryEmergencyCase)
                .WithMany()
                .HasForeignKey(b => b.TemporaryEmergencyCaseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.Hospital)
                .WithMany()
                .HasForeignKey(b => b.HospitalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.RequestedByUser)
                .WithMany()
                .HasForeignKey(b => b.RequestedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(b => b.ReviewedByUser)
                .WithMany()
                .HasForeignKey(b => b.ReviewedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Referral>(entity =>
        {
            entity.HasIndex(r => r.ReferralNumber).IsUnique();

            entity.Property(r => r.Urgency).HasConversion<string>().HasMaxLength(32);
            entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);

            entity.HasOne(r => r.Patient)
                .WithMany(p => p.Referrals)
                .HasForeignKey(r => r.PatientId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.FromHospital)
                .WithMany()
                .HasForeignKey(r => r.FromHospitalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ToHospital)
                .WithMany()
                .HasForeignKey(r => r.ToHospitalId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.ReferringDoctor)
                .WithMany()
                .HasForeignKey(r => r.ReferringDoctorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ReferralSharedSelection>(entity =>
        {
            entity.HasIndex(s => s.ReferralId).IsUnique();

            entity.HasOne(s => s.Referral)
                .WithOne(r => r.SharedSelection)
                .HasForeignKey<ReferralSharedSelection>(s => s.ReferralId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ReferralStatusHistory>(entity =>
        {
            entity.Property(h => h.FromStatus).HasConversion<string?>().HasMaxLength(32);
            entity.Property(h => h.ToStatus).HasConversion<string>().HasMaxLength(32);

            entity.HasOne(h => h.Referral)
                .WithMany(r => r.StatusHistory)
                .HasForeignKey(h => h.ReferralId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(h => h.ActorUser)
                .WithMany()
                .HasForeignKey(h => h.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AuditEvent>(entity =>
        {
            entity.HasIndex(a => a.TimestampUtc);
            entity.HasIndex(a => a.Action);
            entity.HasIndex(a => a.HospitalId);
            entity.Property(a => a.Outcome).HasConversion<string>().HasMaxLength(32);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceAuditImmutability();
        RotateConcurrencyStamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceAuditImmutability();
        RotateConcurrencyStamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void RotateConcurrencyStamps()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State == EntityState.Modified))
        {
            var prop = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "ConcurrencyStamp");
            if (prop is null) continue;

            if (prop.Metadata.ClrType == typeof(Guid) || prop.Metadata.ClrType == typeof(Guid?))
            {
                prop.CurrentValue = Guid.NewGuid();
            }
            else if (prop.Metadata.ClrType == typeof(string))
            {
                prop.CurrentValue = Guid.NewGuid().ToString("D");
            }
        }
    }

    private void EnforceAuditImmutability()
    {
        var mutatedAuditEntries = ChangeTracker.Entries<AuditEvent>()
            .Where(e => e.State == EntityState.Modified || e.State == EntityState.Deleted)
            .ToList();

        if (mutatedAuditEntries.Count > 0)
        {
            throw new InvalidOperationException("Audit log entries are append-only and cannot be modified or deleted.");
        }
    }
}
