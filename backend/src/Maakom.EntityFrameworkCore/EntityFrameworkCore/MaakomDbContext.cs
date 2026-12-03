using Maakom.Audit;
using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Common;
using Maakom.Communication;
using Maakom.Crash;
using Maakom.Documents;
using Maakom.Embassies;
using Maakom.Evacuation;
using Maakom.Exceptional;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Integration;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Reference;
using Maakom.Sla;
using Maakom.Travel;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;

namespace Maakom.EntityFrameworkCore;

[ConnectionStringName("Default")]
public class MaakomDbContext : AbpDbContext<MaakomDbContext>
{
    public DbSet<Organization> Organizations { get; set; }
    public DbSet<Jurisdiction> Jurisdictions { get; set; }
    public DbSet<OrganizationMember> OrganizationMembers { get; set; }
    public DbSet<Citizen> Citizens { get; set; }
    public DbSet<Dependent> Dependents { get; set; }
    public DbSet<EmergencyContact> EmergencyContacts { get; set; }
    public DbSet<CitizenDevice> CitizenDevices { get; set; }
    public DbSet<TravelRecord> TravelRecords { get; set; }
    public DbSet<BorderCrossingEvent> BorderCrossingEvents { get; set; }
    public DbSet<InsuranceCompany> InsuranceCompanies { get; set; }
    public DbSet<InsurancePolicy> InsurancePolicies { get; set; }
    public DbSet<CoverageBenefit> CoverageBenefits { get; set; }
    public DbSet<CoverageExclusion> CoverageExclusions { get; set; }
    public DbSet<CitizenCoverage> CitizenCoverages { get; set; }
    public DbSet<EmergencyCase> EmergencyCases { get; set; }
    public DbSet<CaseAssignment> CaseAssignments { get; set; }
    public DbSet<CaseLocation> CaseLocations { get; set; }
    public DbSet<CaseTimelineEvent> CaseTimelineEvents { get; set; }
    public DbSet<StateTransition> StateTransitions { get; set; }
    public DbSet<CaseNote> CaseNotes { get; set; }
    public DbSet<ConsularAssistanceRecord> ConsularAssistanceRecords { get; set; }
    public DbSet<Hospital> Hospitals { get; set; }
    public DbSet<HospitalAdmission> HospitalAdmissions { get; set; }
    public DbSet<GuaranteeOfPayment> GuaranteesOfPayment { get; set; }
    public DbSet<MedicalEvacuation> MedicalEvacuations { get; set; }
    public DbSet<EvacuationSegment> EvacuationSegments { get; set; }
    public DbSet<MedicalClearance> MedicalClearances { get; set; }
    public DbSet<TransportProvider> TransportProviders { get; set; }
    public DbSet<Embassy> Embassies { get; set; }
    public DbSet<Conversation> Conversations { get; set; }
    public DbSet<Message> Messages { get; set; }
    public DbSet<Attachment> Attachments { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<NotificationDelivery> NotificationDeliveries { get; set; }
    public DbSet<NotificationTemplate> NotificationTemplates { get; set; }
    public DbSet<SlaPolicy> SlaPolicies { get; set; }
    public DbSet<SlaInstance> SlaInstances { get; set; }
    public DbSet<Escalation> Escalations { get; set; }
    public DbSet<ExceptionalCoverageRequest> ExceptionalCoverageRequests { get; set; }
    public DbSet<AuditTrailEntry> AuditTrail { get; set; }
    public DbSet<IntegrationEvent> IntegrationEvents { get; set; }
    public DbSet<OutboxMessage> OutboxMessages { get; set; }
    public DbSet<InboxMessage> InboxMessages { get; set; }
    public DbSet<CrashEvent> CrashEvents { get; set; }
    public DbSet<Country> Countries { get; set; }
    public DbSet<ExchangeRate> ExchangeRates { get; set; }
    public DbSet<ContentArticle> ContentArticles { get; set; }

    public MaakomDbContext(DbContextOptions<MaakomDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasPostgresExtension("postgis");

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();

        builder.HasSequence<long>(ReferenceSequences.Case).StartsAt(1001);
        builder.HasSequence<long>(ReferenceSequences.Gop).StartsAt(101);
        builder.HasSequence<long>(ReferenceSequences.Exceptional).StartsAt(11);
        builder.HasSequence<long>(ReferenceSequences.Certificate).StartsAt(100001);

        builder.ConfigureMaakom();
    }
}

public static class MaakomDbContextModelBuilderExtensions
{
    private static string T(string name) => MaakomConsts.DbTablePrefix + name;

    public static void ConfigureMaakom(this ModelBuilder b)
    {
        b.Entity<Organization>(e =>
        {
            e.ToTable(T("Organizations"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.NameAr).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.CountryCode).HasMaxLength(2);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Type);
        });

        b.Entity<Jurisdiction>(e =>
        {
            e.ToTable(T("Jurisdictions"));
            e.ConfigureByConvention();
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.CountryCode }).IsUnique();
            e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<OrganizationMember>(e =>
        {
            e.ToTable(T("OrganizationMembers"));
            e.ConfigureByConvention();
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasIndex(x => x.OrganizationId);
            e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Citizen>(e =>
        {
            e.ToTable(T("Citizens"));
            e.ConfigureByConvention();
            e.Property(x => x.NationalId).HasMaxLength(MaakomConsts.NationalIdLength).IsRequired();
            e.Property(x => x.FullNameEn).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.FullNameAr).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.PhoneNumber).HasMaxLength(MaakomConsts.MaxPhoneLength);
            e.Property(x => x.PreferredLanguage).HasMaxLength(5);
            e.HasIndex(x => x.NationalId).IsUnique();
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("\"UserId\" IS NOT NULL");
            e.ToTable(t => t.HasCheckConstraint("CK_MkCitizens_NationalId", "char_length(\"NationalId\") = 10"));
        });

        b.Entity<Dependent>(e =>
        {
            e.ToTable(T("Dependents"));
            e.ConfigureByConvention();
            e.Property(x => x.FullNameEn).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.FullNameAr).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.HasIndex(x => x.CitizenId);
            e.HasIndex(x => x.LinkedCitizenId);
            e.HasOne<Citizen>().WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EmergencyContact>(e =>
        {
            e.ToTable(T("EmergencyContacts"));
            e.ConfigureByConvention();
            e.Property(x => x.Name).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.PhoneNumber).HasMaxLength(MaakomConsts.MaxPhoneLength).IsRequired();
            e.HasIndex(x => x.CitizenId);
            e.HasOne<Citizen>().WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CitizenDevice>(e =>
        {
            e.ToTable(T("CitizenDevices"));
            e.ConfigureByConvention();
            e.Property(x => x.DeviceId).HasMaxLength(128).IsRequired();
            e.HasIndex(x => new { x.CitizenId, x.DeviceId }).IsUnique();
            e.HasOne<Citizen>().WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TravelRecord>(e =>
        {
            e.ToTable(T("TravelRecords"));
            e.ConfigureByConvention();
            e.Property(x => x.DestinationCountryCode).HasMaxLength(2).IsRequired();
            e.HasIndex(x => new { x.CitizenId, x.Status });
            e.HasOne<Citizen>().WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<BorderCrossingEvent>(e =>
        {
            e.ToTable(T("BorderCrossingEvents"));
            e.ConfigureByConvention();
            e.Property(x => x.ExternalEventId).HasMaxLength(128).IsRequired();
            e.Property(x => x.NationalId).HasMaxLength(MaakomConsts.NationalIdLength).IsRequired();
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.HasIndex(x => x.ExternalEventId).IsUnique();
            e.HasIndex(x => new { x.CitizenId, x.OccurredAt });
        });

        b.Entity<InsuranceCompany>(e =>
        {
            e.ToTable(T("InsuranceCompanies"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(16).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.OrganizationId).IsUnique();
            e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_MkInsuranceCompanies_PoolShare", "\"PoolShare\" >= 0"));
        });

        b.Entity<InsurancePolicy>(e =>
        {
            e.ToTable(T("InsurancePolicies"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.OverallLimit).HasPrecision(18, 2);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasMany(x => x.Benefits).WithOne().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Exclusions).WithOne().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CoverageBenefit>(e =>
        {
            e.ToTable(T("CoverageBenefits"));
            e.ConfigureByConvention();
            e.Property(x => x.LimitAmount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
        });

        b.Entity<CoverageExclusion>(e =>
        {
            e.ToTable(T("CoverageExclusions"));
            e.ConfigureByConvention();
        });

        b.Entity<CitizenCoverage>(e =>
        {
            e.ToTable(T("CitizenCoverages"));
            e.ConfigureByConvention();
            e.Property(x => x.CertificateNumber).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.CertificateNumber).IsUnique();
            e.HasIndex(x => new { x.CitizenId, x.Status });
            e.HasOne<Citizen>().WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<EmergencyCase>(e =>
        {
            e.ToTable(T("EmergencyCases"));
            e.ConfigureByConvention();
            e.Property(x => x.ReferenceNumber).HasMaxLength(32).IsRequired();
            e.Property(x => x.ClientRequestId).HasMaxLength(64);
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.PatientDisplayName).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.Property(x => x.Description).HasMaxLength(MaakomConsts.MaxDescriptionLength);
            e.Property(x => x.AlternativePhone).HasMaxLength(MaakomConsts.MaxPhoneLength);
            e.Property(x => x.ExternalInsurerReference).HasMaxLength(MaakomConsts.MaxReferenceLength);
            e.Property(x => x.ExternalAssistanceReference).HasMaxLength(MaakomConsts.MaxReferenceLength);
            e.HasIndex(x => x.ReferenceNumber).IsUnique();
            // Idempotency: one case per (reporting user, client request id).
            e.HasIndex(x => new { x.ReportedByUserId, x.ClientRequestId }).IsUnique().HasFilter("\"ClientRequestId\" IS NOT NULL");
            e.HasIndex(x => new { x.Status, x.Priority });
            e.HasIndex(x => x.CitizenId);
            e.HasIndex(x => x.InsuranceCompanyId);
            e.HasIndex(x => x.AssistanceProviderId);
            e.HasIndex(x => x.CountryCode);
            e.HasIndex(x => x.ReportedAt);
            e.HasIndex(x => x.AssignedOfficerId);
            e.HasOne<Citizen>().WithMany().HasForeignKey(x => x.CitizenId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<InsuranceCompany>().WithMany().HasForeignKey(x => x.InsuranceCompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Hospital>().WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CaseAssignment>(e =>
        {
            e.ToTable(T("CaseAssignments"));
            e.ConfigureByConvention();
            e.HasIndex(x => new { x.CaseId, x.IsCurrent });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CaseLocation>(e =>
        {
            e.ToTable(T("CaseLocations"));
            e.ConfigureByConvention();
            e.HasIndex(x => x.CaseId);
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CaseTimelineEvent>(e =>
        {
            e.ToTable(T("CaseTimelineEvents"));
            e.ConfigureByConvention();
            e.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.CaseId, x.OccurredAt });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StateTransition>(e =>
        {
            e.ToTable(T("StateTransitions"));
            e.ConfigureByConvention();
            e.Property(x => x.FromState).HasMaxLength(32).IsRequired();
            e.Property(x => x.ToState).HasMaxLength(32).IsRequired();
            e.HasIndex(x => new { x.CaseId, x.OccurredAt });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CaseNote>(e =>
        {
            e.ToTable(T("CaseNotes"));
            e.ConfigureByConvention();
            e.Property(x => x.Text).HasMaxLength(MaakomConsts.MaxDescriptionLength).IsRequired();
            e.HasIndex(x => x.CaseId);
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ConsularAssistanceRecord>(e =>
        {
            e.ToTable(T("ConsularAssistance"));
            e.ConfigureByConvention();
            e.HasIndex(x => x.CaseId);
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Hospital>(e =>
        {
            e.ToTable(T("Hospitals"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.Location).HasColumnType("geography (point, 4326)");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.CountryCode);
            e.HasIndex(x => x.Location).HasMethod("gist");
        });

        b.Entity<HospitalAdmission>(e =>
        {
            e.ToTable(T("HospitalAdmissions"));
            e.ConfigureByConvention();
            e.HasIndex(x => x.CaseId);
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Hospital>().WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GuaranteeOfPayment>(e =>
        {
            e.ToTable(T("GuaranteesOfPayment"));
            e.ConfigureByConvention();
            e.Property(x => x.Reference).HasMaxLength(32).IsRequired();
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.RequestedAmount).HasPrecision(18, 2);
            e.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasIndex(x => x.CaseId);
            e.HasIndex(x => new { x.InsuranceCompanyId, x.Status });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<InsuranceCompany>().WithMany().HasForeignKey(x => x.InsuranceCompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Hospital>().WithMany().HasForeignKey(x => x.HospitalId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_MkGop_Amount", "\"ApprovedAmount\" IS NULL OR \"ApprovedAmount\" > 0"));
        });

        b.Entity<MedicalEvacuation>(e =>
        {
            e.ToTable(T("MedicalEvacuations"));
            e.ConfigureByConvention();
            e.Property(x => x.Reason).HasMaxLength(MaakomConsts.MaxDescriptionLength).IsRequired();
            e.HasIndex(x => x.CaseId);
            e.HasIndex(x => x.Status);
            e.HasMany(x => x.Segments).WithOne().HasForeignKey(x => x.EvacuationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<EvacuationSegment>(e =>
        {
            e.ToTable(T("EvacuationSegments"));
            e.ConfigureByConvention();
            e.Property(x => x.FromCountryCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.ToCountryCode).HasMaxLength(2).IsRequired();
            e.HasIndex(x => new { x.EvacuationId, x.Sequence }).IsUnique();
        });

        b.Entity<MedicalClearance>(e =>
        {
            e.ToTable(T("MedicalClearances"));
            e.ConfigureByConvention();
            e.Property(x => x.ClinicianName).HasMaxLength(MaakomConsts.MaxNameLength).IsRequired();
            e.HasIndex(x => x.EvacuationId);
        });

        b.Entity<TransportProvider>(e =>
        {
            e.ToTable(T("TransportProviders"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(32).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<Embassy>(e =>
        {
            e.ToTable(T("Embassies"));
            e.ConfigureByConvention();
            e.Property(x => x.CountryCode).HasMaxLength(2).IsRequired();
            e.HasIndex(x => x.CountryCode);
            e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Conversation>(e =>
        {
            e.ToTable(T("Conversations"));
            e.ConfigureByConvention();
            e.HasIndex(x => new { x.CaseId, x.Type }).IsUnique();
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Message>(e =>
        {
            e.ToTable(T("Messages"));
            e.ConfigureByConvention();
            e.Property(x => x.Body).HasMaxLength(MaakomConsts.MaxMessageLength);
            e.Property(x => x.ClientMessageId).HasMaxLength(64);
            e.HasIndex(x => new { x.ConversationId, x.SentAt });
            e.HasIndex(x => new { x.SenderUserId, x.ClientMessageId }).IsUnique().HasFilter("\"ClientMessageId\" IS NOT NULL");
            e.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Attachment>(e =>
        {
            e.ToTable(T("Attachments"));
            e.ConfigureByConvention();
            e.Property(x => x.FileName).HasMaxLength(256).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
            e.Property(x => x.StorageKey).HasMaxLength(256).IsRequired();
            e.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.CaseId);
            e.HasIndex(x => x.StorageKey).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_MkAttachments_Size", "\"SizeBytes\" > 0"));
        });

        b.Entity<Notification>(e =>
        {
            e.ToTable(T("Notifications"));
            e.ConfigureByConvention();
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreationTime });
        });

        b.Entity<NotificationDelivery>(e =>
        {
            e.ToTable(T("NotificationDeliveries"));
            e.ConfigureByConvention();
            e.Property(x => x.Recipient).HasMaxLength(512).IsRequired();
            e.Property(x => x.RecipientMasked).HasMaxLength(128).IsRequired();
            e.HasIndex(x => new { x.Status, x.NextAttemptAt });
            e.HasIndex(x => x.CreationTime);
        });

        b.Entity<NotificationTemplate>(e =>
        {
            e.ToTable(T("NotificationTemplates"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<SlaPolicy>(e =>
        {
            e.ToTable(T("SlaPolicies"));
            e.ConfigureByConvention();
            e.Property(x => x.Code).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_MkSlaPolicies_Target", "\"TargetSeconds\" > 0 AND \"WarningPercent\" BETWEEN 1 AND 100"));
        });

        b.Entity<SlaInstance>(e =>
        {
            e.ToTable(T("SlaInstances"));
            e.ConfigureByConvention();
            e.Property(x => x.PolicyCode).HasMaxLength(64).IsRequired();
            e.HasIndex(x => new { x.Status, x.DueAt });
            e.HasIndex(x => new { x.CaseId, x.Action });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Escalation>(e =>
        {
            e.ToTable(T("Escalations"));
            e.ConfigureByConvention();
            e.HasIndex(x => new { x.CaseId, x.Status });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ExceptionalCoverageRequest>(e =>
        {
            e.ToTable(T("ExceptionalCoverageRequests"));
            e.ConfigureByConvention();
            e.Property(x => x.Reference).HasMaxLength(32).IsRequired();
            e.Property(x => x.EstimatedAmount).HasPrecision(18, 2);
            e.Property(x => x.ApprovedAmount).HasPrecision(18, 2);
            e.Property(x => x.Currency).HasMaxLength(3);
            e.HasIndex(x => x.Reference).IsUnique();
            e.HasIndex(x => new { x.CaseId, x.Status });
            e.HasOne<EmergencyCase>().WithMany().HasForeignKey(x => x.CaseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditTrailEntry>(e =>
        {
            e.ToTable(T("AuditTrail"));
            e.ConfigureByConvention();
            e.Property(x => x.Action).HasMaxLength(96).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(96).IsRequired();
            e.HasIndex(x => x.OccurredAt);
            e.HasIndex(x => x.CaseId);
            e.HasIndex(x => x.ActorUserId);
        });

        b.Entity<IntegrationEvent>(e =>
        {
            e.ToTable(T("IntegrationEvents"));
            e.ConfigureByConvention();
            e.Property(x => x.Provider).HasMaxLength(64).IsRequired();
            e.Property(x => x.Operation).HasMaxLength(96).IsRequired();
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => x.CaseId);
        });

        b.Entity<OutboxMessage>(e =>
        {
            e.ToTable(T("OutboxMessages"));
            e.ConfigureByConvention();
            e.Property(x => x.EventType).HasMaxLength(96).IsRequired();
            e.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
            e.HasIndex(x => new { x.ProcessedAt, x.NextAttemptAt });
        });

        b.Entity<InboxMessage>(e =>
        {
            e.ToTable(T("InboxMessages"));
            e.ConfigureByConvention();
            e.Property(x => x.Source).HasMaxLength(64).IsRequired();
            e.Property(x => x.MessageId).HasMaxLength(160).IsRequired();
            e.HasIndex(x => new { x.Source, x.MessageId }).IsUnique();
        });

        b.Entity<CrashEvent>(e =>
        {
            e.ToTable(T("CrashEvents"));
            e.ConfigureByConvention();
            e.HasIndex(x => new { x.CitizenId, x.Status });
            e.HasIndex(x => new { x.Status, x.ConfirmationDeadline });
        });

        b.Entity<Country>(e =>
        {
            e.ToTable(T("Countries"));
            e.ConfigureByConvention();
            e.Property(x => x.Id).HasMaxLength(2);
            e.Property(x => x.DefaultCurrency).HasMaxLength(3);
        });

        b.Entity<ExchangeRate>(e =>
        {
            e.ToTable(T("ExchangeRates"));
            e.ConfigureByConvention();
            e.Property(x => x.FromCurrency).HasMaxLength(3).IsRequired();
            e.Property(x => x.ToCurrency).HasMaxLength(3).IsRequired();
            e.Property(x => x.Rate).HasPrecision(18, 6);
            e.HasIndex(x => new { x.FromCurrency, x.ToCurrency, x.EffectiveDate }).IsUnique();
        });

        b.Entity<ContentArticle>(e =>
        {
            e.ToTable(T("ContentArticles"));
            e.ConfigureByConvention();
        });
    }
}
