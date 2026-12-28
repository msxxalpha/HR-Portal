using HRPortal.Models;
using Microsoft.EntityFrameworkCore;

namespace HRPortal.Data;

public class HRPortalDbContext(DbContextOptions<HRPortalDbContext> options) : DbContext(options)
{
    public DbSet<OutsourcedServiceRequest> OutsourcedServiceRequests => Set<OutsourcedServiceRequest>();
    public DbSet<OutsourcedServiceRequestAttachment> OutsourcedServiceRequestAttachments => Set<OutsourcedServiceRequestAttachment>();
    public DbSet<OutsourcedServiceRequestRevision> OutsourcedServiceRequestRevisions => Set<OutsourcedServiceRequestRevision>();
    public DbSet<Suggestion> Suggestions => Set<Suggestion>();
    public DbSet<SuggestionMember> SuggestionMembers => Set<SuggestionMember>();
    public DbSet<SuggestionAttachment> SuggestionAttachments => Set<SuggestionAttachment>();
    public DbSet<MonthlyPerformancePeriod> MonthlyPerformancePeriods => Set<MonthlyPerformancePeriod>();
    public DbSet<MonthlyPerformanceDomain> MonthlyPerformanceDomains => Set<MonthlyPerformanceDomain>();
    public DbSet<MonthlyPerformanceRank> MonthlyPerformanceRanks => Set<MonthlyPerformanceRank>();
    public DbSet<MonthlyPerformanceQuestion> MonthlyPerformanceQuestions => Set<MonthlyPerformanceQuestion>();
    public DbSet<MonthlyPerformanceRankQuestion> MonthlyPerformanceRankQuestions => Set<MonthlyPerformanceRankQuestion>();
    public DbSet<MonthlyPerformanceEvaluation> MonthlyPerformanceEvaluations => Set<MonthlyPerformanceEvaluation>();
    public DbSet<MonthlyPerformanceScore> MonthlyPerformanceScores => Set<MonthlyPerformanceScore>();
    public DbSet<MonthlyPerformanceRevision> MonthlyPerformanceRevisions => Set<MonthlyPerformanceRevision>();
    public DbSet<MonthlyPerformanceImprovementAction> MonthlyPerformanceImprovementActions => Set<MonthlyPerformanceImprovementAction>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();
    public DbSet<OtpSettings> OtpSettings => Set<OtpSettings>();
    public DbSet<SmsSettings> SmsSettings => Set<SmsSettings>();
    public DbSet<PayrollReportSettings> PayrollReportSettings => Set<PayrollReportSettings>();
    public DbSet<PersonnelOrderReportSettings> PersonnelOrderReportSettings => Set<PersonnelOrderReportSettings>();
    public DbSet<InputQuery> InputQueries => Set<InputQuery>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<OrganizationStructureRevision> OrganizationStructureRevisions => Set<OrganizationStructureRevision>();
    public DbSet<OrganizationNode> OrganizationNodes => Set<OrganizationNode>();
    public DbSet<OrganizationRankDefinition> OrganizationRankDefinitions => Set<OrganizationRankDefinition>();
    public DbSet<OrganizationPositionDefinition> OrganizationPositionDefinitions => Set<OrganizationPositionDefinition>();
    public DbSet<OrganizationChange> OrganizationChanges => Set<OrganizationChange>();
    public DbSet<EmployeePositionAssignmentSnapshot> EmployeePositionAssignmentSnapshots => Set<EmployeePositionAssignmentSnapshot>();
    public DbSet<EmployeePositionAssignmentEvent> EmployeePositionAssignmentEvents => Set<EmployeePositionAssignmentEvent>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<EmployeeRole> EmployeeRoles => Set<EmployeeRole>();
    public DbSet<EmployeePermission> EmployeePermissions => Set<EmployeePermission>();
    public DbSet<RoleOrganizationRank> RoleOrganizationRanks => Set<RoleOrganizationRank>();
    public DbSet<AnnouncementCategory> AnnouncementCategories => Set<AnnouncementCategory>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<SystemFormDefinition> SystemFormDefinitions => Set<SystemFormDefinition>();
    public DbSet<WorkflowDefinition> WorkflowDefinitions => Set<WorkflowDefinition>();
    public DbSet<WorkflowStep> WorkflowSteps => Set<WorkflowStep>();
    public DbSet<WorkflowTransition> WorkflowTransitions => Set<WorkflowTransition>();
    public DbSet<WorkflowInstance> WorkflowInstances => Set<WorkflowInstance>();
    public DbSet<WorkflowTask> WorkflowTasks => Set<WorkflowTask>();
    public DbSet<WorkflowHistory> WorkflowHistory => Set<WorkflowHistory>();
    public DbSet<WorkflowStepField> WorkflowStepFields => Set<WorkflowStepField>();
    public DbSet<WorkflowFieldValue> WorkflowFieldValues => Set<WorkflowFieldValue>();
    public DbSet<EmployeePerformanceEvaluationQuestion> EmployeePerformanceEvaluationQuestions => Set<EmployeePerformanceEvaluationQuestion>();
    public DbSet<EmployeePerformanceEvaluationScore> EmployeePerformanceEvaluationScores => Set<EmployeePerformanceEvaluationScore>();
    public DbSet<ContractRenewalRequest> ContractRenewalRequests => Set<ContractRenewalRequest>();
    public DbSet<ContractRenewalRequestRevision> ContractRenewalRequestRevisions => Set<ContractRenewalRequestRevision>();
    public DbSet<ContractRenewalWorkflowSettings> ContractRenewalWorkflowSettings => Set<ContractRenewalWorkflowSettings>();
    public DbSet<EngineeringDocumentNode> EngineeringDocumentNodes => Set<EngineeringDocumentNode>();
    public DbSet<EngineeringDocumentType> EngineeringDocumentTypes => Set<EngineeringDocumentType>();
    public DbSet<EngineeringDocument> EngineeringDocuments => Set<EngineeringDocument>();
    public DbSet<EngineeringDocumentVersion> EngineeringDocumentVersions => Set<EngineeringDocumentVersion>();
    public DbSet<WarrantyCustomer> ProductWarrantyCustomers => Set<WarrantyCustomer>();
    public DbSet<WarrantyProduct> ProductWarrantyProducts => Set<WarrantyProduct>();
    public DbSet<WarrantyDateCodeMapping> ProductWarrantyDateCodeMappings => Set<WarrantyDateCodeMapping>();
    public DbSet<WarrantyShipment> ProductWarrantyShipments => Set<WarrantyShipment>();
    public DbSet<WarrantyRegistration> ProductWarrantyRegistrations => Set<WarrantyRegistration>();
    public DbSet<WarrantyScanAttempt> ProductWarrantyScanAttempts => Set<WarrantyScanAttempt>();
    public DbSet<WarrantyInquiryLog> ProductWarrantyInquiryLogs => Set<WarrantyInquiryLog>();
    public DbSet<QualityAuditProcess> QualityAuditProcesses => Set<QualityAuditProcess>();
    public DbSet<QualityAuditType> QualityAuditTypes => Set<QualityAuditType>();
    public DbSet<QualityAuditPeriod> QualityAuditPeriods => Set<QualityAuditPeriod>();
    public DbSet<QualityAuditPeriodMember> QualityAuditPeriodMembers => Set<QualityAuditPeriodMember>();
    public DbSet<QualityAuditProcessAssignment> QualityAuditProcessAssignments => Set<QualityAuditProcessAssignment>();
    public DbSet<QualityAuditProcessAuditor> QualityAuditProcessAuditors => Set<QualityAuditProcessAuditor>();
    public DbSet<QualityAuditReference> QualityAuditReferences => Set<QualityAuditReference>();
    public DbSet<QualityAuditClause> QualityAuditClauses => Set<QualityAuditClause>();
    public DbSet<QualityAuditNonconformity> QualityAuditNonconformities => Set<QualityAuditNonconformity>();
    public DbSet<QualityAuditExampleCatalog> QualityAuditExampleCatalogs => Set<QualityAuditExampleCatalog>();
    public DbSet<QualityAuditNonconformityExample> QualityAuditNonconformityExamples => Set<QualityAuditNonconformityExample>();
    public DbSet<QualityAuditAttachment> QualityAuditAttachments => Set<QualityAuditAttachment>();
    public DbSet<QualityAuditTask> QualityAuditTasks => Set<QualityAuditTask>();
    public DbSet<QualityAuditCauseNode> QualityAuditCauseNodes => Set<QualityAuditCauseNode>();
    public DbSet<QualityAuditWhy> QualityAuditWhys => Set<QualityAuditWhy>();
    public DbSet<QualityAuditAction> QualityAuditActions => Set<QualityAuditAction>();
    public DbSet<QualityAuditHistory> QualityAuditHistories => Set<QualityAuditHistory>();
    public DbSet<QualityAuditReviewReason> QualityAuditReviewReasons => Set<QualityAuditReviewReason>();
    public DbSet<QualityAuditReviewRound> QualityAuditReviewRounds => Set<QualityAuditReviewRound>();
    public DbSet<OrganizationalAttitudePeriod> OrganizationalAttitudePeriods => Set<OrganizationalAttitudePeriod>();
    public DbSet<OrganizationalAttitudeSampleSizeRow> OrganizationalAttitudeSampleSizeRows => Set<OrganizationalAttitudeSampleSizeRow>();
    public DbSet<OrganizationalAttitudeQuestion> OrganizationalAttitudeQuestions => Set<OrganizationalAttitudeQuestion>();
    public DbSet<OrganizationalAttitudeResponse> OrganizationalAttitudeResponses => Set<OrganizationalAttitudeResponse>();
    public DbSet<OrganizationalAttitudeAnswer> OrganizationalAttitudeAnswers => Set<OrganizationalAttitudeAnswer>();
    public DbSet<OrganizationalAttitudePeriodExtension> OrganizationalAttitudePeriodExtensions => Set<OrganizationalAttitudePeriodExtension>();


    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<EmployeePositionAssignmentEvent>(e =>
        {
            e.ToTable("EmployeePositionAssignmentEvents"); e.HasKey(x => x.Id);
            e.Property(x=>x.RevisionCodeSnapshot).HasMaxLength(100).IsRequired();
            e.Property(x=>x.RevisionTitleSnapshot).HasMaxLength(250).IsRequired();
            e.Property(x=>x.PersonnelNumberSnapshot).HasMaxLength(50).IsRequired();
            e.Property(x=>x.EmployeeNameSnapshot).HasMaxLength(250).IsRequired();
            e.Property(x=>x.EventType).HasMaxLength(20).IsRequired();
            e.Property(x=>x.FromPositionCode).HasMaxLength(100).IsRequired();
            e.Property(x=>x.FromPositionTitle).HasMaxLength(300).IsRequired();
            e.Property(x=>x.ToPositionCode).HasMaxLength(100).IsRequired();
            e.Property(x=>x.ToPositionTitle).HasMaxLength(300).IsRequired();
            e.Property(x=>x.RankTypeSnapshot).HasMaxLength(100).IsRequired();
            e.Property(x=>x.ActorUserName).HasMaxLength(200).IsRequired();
            e.HasIndex(x=>new {x.RevisionId,x.EmployeeId});
            e.HasIndex(x=>new {x.EmployeeId,x.OccurredAtUtc});
        });
        modelBuilder.Entity<EmployeePositionAssignmentSnapshot>(e =>
        {
            e.ToTable("EmployeePositionAssignmentSnapshots");
            e.HasKey(x => x.Id);
            e.Property(x => x.RevisionCodeSnapshot).HasMaxLength(100).IsRequired();
            e.Property(x => x.RevisionTitleSnapshot).HasMaxLength(250).IsRequired();
            e.Property(x => x.EffectiveDate).HasColumnType("date");
            e.Property(x => x.PersonnelNumberSnapshot).HasMaxLength(50).IsRequired();
            e.Property(x => x.EmployeeNameSnapshot).HasMaxLength(250).IsRequired();
            e.Property(x => x.PositionCode).HasMaxLength(50).IsRequired();
            e.Property(x => x.PositionTitle).HasMaxLength(150).IsRequired();
            e.Property(x => x.RankType).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.SnapshotBatchId, x.EmployeeId, x.PositionCode })
                .IsUnique()
                .HasDatabaseName("UX_EmployeePositionAssignmentSnapshots_Batch_Employee_Position");
            e.HasIndex(x => new { x.EmployeeId, x.EffectiveDate })
                .HasDatabaseName("IX_EmployeePositionAssignmentSnapshots_Employee_EffectiveDate");
        });

        modelBuilder.Entity<OutsourcedServiceRequest>(e =>
        {
            e.ToTable("OutsourcedServiceRequests");
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.RequestNumber).IsUnique();
            e.HasIndex(x => new { x.CreatedAtUtc, x.Priority, x.Status });
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.NeedByDate).HasColumnType("date");
            e.Property(x => x.ServiceDescription).HasMaxLength(3000).IsRequired();
            e.Property(x => x.UnitOfMeasure).HasMaxLength(40).IsRequired();
            e.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.HasIndex(x => new { x.IsDeleted, x.CreatedAtUtc });
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.RequesterEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OutsourcedServiceRequestAttachment>(e =>
        {
            e.ToTable("OutsourcedServiceRequestAttachments");
            e.HasKey(x => x.Id);
            e.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.StoredFileName).HasMaxLength(120).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.RequestId, x.UploadedAtUtc })
                .HasDatabaseName("IX_OutsourcedServiceRequestAttachments_Request_Uploaded");
            e.HasIndex(x => new { x.RequestId, x.StoredFileName })
                .IsUnique()
                .HasDatabaseName("UX_OutsourcedServiceRequestAttachments_Request_File");
            e.HasOne(x => x.Request).WithMany(x => x.Attachments)
                .HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<OutsourcedServiceRequestRevision>(e =>
        {
            e.ToTable("OutsourcedServiceRequestRevisions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(30).IsRequired();
            e.Property(x => x.ActorUserName).HasMaxLength(200);
            e.Property(x => x.BeforeJson).HasColumnType("nvarchar(max)");
            e.Property(x => x.AfterJson).HasColumnType("nvarchar(max)");
            e.HasIndex(x => new { x.RequestId, x.CreatedAtUtc });
            e.HasOne(x => x.Request).WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Suggestion>(e => { e.ToTable("Suggestions"); e.HasKey(x=>x.Id); e.HasIndex(x=>x.SuggestionNumber).IsUnique(); e.HasIndex(x=>new{x.ProposerEmployeeId,x.UpdatedAtUtc}); e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.ProposerEmployeeId).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<SuggestionMember>(e => { e.ToTable("SuggestionMembers"); e.HasKey(x=>x.Id); e.HasIndex(x=>new{x.SuggestionId,x.EmployeeId}).IsUnique(); e.HasOne(x=>x.Suggestion).WithMany(x=>x.Members).HasForeignKey(x=>x.SuggestionId).OnDelete(DeleteBehavior.Cascade); e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Restrict); });
        modelBuilder.Entity<SuggestionAttachment>(e => { e.ToTable("SuggestionAttachments"); e.HasKey(x=>x.Id); e.HasOne(x=>x.Suggestion).WithMany(x=>x.Attachments).HasForeignKey(x=>x.SuggestionId).OnDelete(DeleteBehavior.Cascade); });
        modelBuilder.Entity<MonthlyPerformancePeriod>(e =>
        {
            e.ToTable("MonthlyPerformancePeriods");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.Year, x.Month }).IsUnique()
                .HasDatabaseName("UX_MPPeriods_ActiveYearMonth").HasFilter("[IsDeleted] = 0");
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<MonthlyPerformanceDomain>(e =>
        {
            e.ToTable("MonthlyPerformanceDomains"); e.HasKey(x => x.Id); e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<MonthlyPerformanceRank>(e =>
        {
            e.ToTable("MonthlyPerformanceRanks"); e.HasKey(x => x.Id); e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.Title).IsUnique().HasDatabaseName("UX_EngineeringDocumentTypes_Title");
        });
        modelBuilder.Entity<MonthlyPerformanceQuestion>(e =>
        {
            e.ToTable("MonthlyPerformanceQuestions"); e.HasKey(x => x.Id); e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.Domain).WithMany().HasForeignKey(x => x.DomainId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MonthlyPerformanceRankQuestion>(e =>
        {
            e.ToTable("MonthlyPerformanceRankQuestions"); e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.RankId, x.QuestionId }).IsUnique();
            e.Property(x => x.MaxScore).HasPrecision(12, 2);
            e.Property(x => x.SortOrder).HasDefaultValue(1);
            e.HasOne(x => x.Rank).WithMany().HasForeignKey(x => x.RankId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MonthlyPerformanceEvaluation>(e =>
        {
            e.ToTable("MonthlyPerformanceEvaluations"); e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PeriodId, x.EmployeeId }).IsUnique();
            e.Property(x => x.MaxScore).HasPrecision(12, 2); e.Property(x => x.TotalScore).HasPrecision(12, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Period).WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MonthlyPerformanceScore>(e =>
        {
            e.ToTable("MonthlyPerformanceScores"); e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EvaluationId, x.QuestionId }).IsUnique();
            e.Property(x => x.MaxScore).HasPrecision(12, 2); e.Property(x => x.Score).HasPrecision(12, 2);
            e.HasOne(x => x.Evaluation).WithMany(x => x.Scores).HasForeignKey(x => x.EvaluationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<MonthlyPerformanceRevision>(e =>
        {
            e.ToTable("MonthlyPerformanceRevisions"); e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EvaluationId, x.ChangedAt });
            e.Property(x => x.OldScore).HasPrecision(12, 2); e.Property(x => x.NewScore).HasPrecision(12, 2);
        });
        modelBuilder.Entity<MonthlyPerformanceImprovementAction>(e =>
        {
            e.ToTable("MonthlyPerformanceImprovementActions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.DueDate).HasColumnType("date");
            e.HasIndex(x => new { x.OwnerEmployeeId, x.CreatedAtUtc });
            e.HasIndex(x => new { x.ScoreId, x.Status, x.DueDate });
            e.HasOne(x => x.Score).WithMany()
                .HasForeignKey(x => x.ScoreId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OwnerEmployee).WithMany()
                .HasForeignKey(x => x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Employee>(e =>
        {
            e.HasOne<MonthlyPerformanceRank>().WithMany()
                .HasForeignKey(x => x.PerformanceRankId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Employee>(e =>
        {
            // The production Employees table has enabled SQL Server triggers.
            // EF Core 8's default OUTPUT clause is incompatible with such tables;
            // disable it for this entity so INSERT/UPDATE/DELETE use the trigger-safe SQL path.
            e.ToTable("Employees", table => table.UseSqlOutputClause(false));
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.PersonnelNumber).IsUnique();
            e.Property(x => x.PersonalPasswordHash).HasMaxLength(1000);
            e.Property(x => x.ContractEndDate).HasColumnType("date");
            e.Property(x => x.HireDate).HasColumnType("date");
            e.Property(x => x.BirthDate).HasColumnType("date");
            e.Property(x => x.EducationLevel).HasMaxLength(100);
            e.Property(x => x.BirthCertificateNumber).HasMaxLength(30);
            e.Property(x => x.BirthCertificateIssuePlace).HasMaxLength(150);
            e.Property(x => x.Address).HasMaxLength(1000);
            e.Property(x => x.MilitaryServiceStatus).HasMaxLength(30);
            e.Property(x => x.MaritalStatus).HasMaxLength(20);
            e.Property(x => x.InsuranceNumber).HasMaxLength(50);
            e.Property(x => x.Skill).HasMaxLength(1000);
            e.Property(x => x.JobType).HasMaxLength(100);
            e.HasIndex(x => x.NationalId).IsUnique();
            e.HasIndex(x => x.Identifier)
                .IsUnique()
                .HasFilter("[Identifier] IS NOT NULL AND [Identifier] <> N''");
            e.HasOne(x => x.OrganizationUnit).WithMany().HasForeignKey(x => x.OrganizationUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OrganizationDepartment).WithMany().HasForeignKey(x => x.OrganizationDepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OrganizationSection).WithMany().HasForeignKey(x => x.OrganizationSectionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OrganizationPosition).WithMany().HasForeignKey(x => x.OrganizationPositionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.OrganizationPositionId);
        });
        modelBuilder.Entity<OrganizationStructureRevision>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.RevisionCode).IsUnique();
        });
        modelBuilder.Entity<OrganizationRankDefinition>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Title).IsUnique().HasDatabaseName("UX_OrganizationRankDefinitions_Title");
        });
        modelBuilder.Entity<OrganizationPositionDefinition>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.JobFamily).HasMaxLength(100);
            e.Property(x => x.Grade).HasMaxLength(50);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_OrganizationPositionDefinitions_Code");
            e.HasIndex(x => x.Title).IsUnique().HasDatabaseName("UX_OrganizationPositionDefinitions_Title");
            e.HasIndex(x => new { x.IsActive, x.SortOrder, x.Title }).HasDatabaseName("IX_OrganizationPositionDefinitions_Active_SortOrder_Title");
        });
        modelBuilder.Entity<OrganizationNode>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OrganizationStructureRevisionId, x.Code }).IsUnique();
            e.HasIndex(x => x.OrganizationStructureRevisionId).HasDatabaseName("UX_OrganizationNodes_OneCEOPerRevision").IsUnique().HasFilter("[RankType] = N'مدیرعامل'");
            e.HasOne(x => x.Revision).WithMany(x => x.Nodes).HasForeignKey(x => x.OrganizationStructureRevisionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PositionHolderEmployee).WithMany().HasForeignKey(x => x.PositionHolderEmployeeId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_OrganizationNodes_PositionHolderEmployee");
            e.HasIndex(x => new { x.OrganizationStructureRevisionId, x.PositionHolderEmployeeId })
                .IsUnique().HasFilter("[PositionHolderEmployeeId] IS NOT NULL")
                .HasDatabaseName("UX_OrganizationNodes_Revision_PositionHolder");
        });
        modelBuilder.Entity<OrganizationChange>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasOne(x => x.Revision).WithMany(x => x.Changes).HasForeignKey(x => x.OrganizationStructureRevisionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<OtpChallenge>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PersonnelNumber, x.CreatedAt });
        });
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.UserName).HasMaxLength(200);
            e.Property(x => x.UserType).HasMaxLength(30);
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.IpAddress).HasMaxLength(64);
            e.Property(x => x.HttpMethod).HasMaxLength(10);
            e.Property(x => x.RequestPath).HasMaxLength(500);
            e.Property(x => x.Controller).HasMaxLength(100);
            e.Property(x => x.ActionName).HasMaxLength(100);
            e.Property(x => x.Category).HasMaxLength(50);
            e.Property(x => x.CorrelationId).HasMaxLength(100);
            e.Property(x => x.UserAgent).HasMaxLength(500);
            e.HasIndex(x => x.CreatedAt).HasDatabaseName("IX_AuditLogs_CreatedAt");
            e.HasIndex(x => new { x.EmployeeId, x.CreatedAt }).HasDatabaseName("IX_AuditLogs_Employee_CreatedAt");
            e.HasIndex(x => new { x.UserName, x.CreatedAt }).HasDatabaseName("IX_AuditLogs_UserName_CreatedAt");
            e.HasIndex(x => new { x.Category, x.CreatedAt }).HasDatabaseName("IX_AuditLogs_Category_CreatedAt");
        });
        modelBuilder.Entity<SystemSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<SystemSettings>().Property(x => x.EnableHrDisciplinaryScoreDeduction).HasDefaultValue(true);
        modelBuilder.Entity<OtpSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<SmsSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<PayrollReportSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<PersonnelOrderReportSettings>().HasKey(x => x.Id);
        modelBuilder.Entity<InputQuery>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Title).IsUnique();
        });
        modelBuilder.Entity<AdminUser>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Username).IsUnique();
        });
        modelBuilder.Entity<Role>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.HasIndex(x => x.Code).IsUnique();
            // RolePermission -> Role is configured from RolePermission below.

        });
        modelBuilder.Entity<Permission>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Module).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<RolePermission>(e =>
        {
            e.HasKey(x => x.Id);
            e.Ignore("RoleId1");
            e.Ignore("PermissionId1");
            e.HasIndex(x => new { x.RoleId, x.PermissionId }).IsUnique();
            e.HasOne(x => x.Role)
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Permission)
                .WithMany()
                .HasForeignKey(x => x.PermissionId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AnnouncementCategory>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => x.Title).IsUnique();
        });
        modelBuilder.Entity<Announcement>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.Summary).HasMaxLength(700);
            e.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            e.HasIndex(x => new { x.IsActive, x.StartAtUtc, x.EndAtUtc });
            e.HasOne(x => x.Category)
                .WithMany()
                .HasForeignKey(x => x.CategoryId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WorkflowDefinition>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.FormCode).HasMaxLength(100);
            e.HasIndex(x => new { x.Code, x.Version }).IsUnique();
            e.Property(x => x.IsRuntimeInstance).HasDefaultValue(false);
            e.Property(x => x.SourceDefinitionId);
        });
        modelBuilder.Entity<SystemFormDefinition>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.ImplementationType).HasMaxLength(30).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<WorkflowStep>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.WorkflowDefinitionId, x.SortOrder });
            e.Property(x => x.HierarchyStopRankType).HasMaxLength(30).HasDefaultValue("معاونت");
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.AssignedEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkflowDefinition).WithMany(x => x.Steps).HasForeignKey(x => x.WorkflowDefinitionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.OrganizationNode).WithMany().HasForeignKey(x => x.OrganizationNodeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WorkflowTransition>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkflowStepId, x.Action, x.Id });
            e.HasOne(x => x.WorkflowStep).WithMany(x => x.OutgoingTransitions).HasForeignKey(x => x.WorkflowStepId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ToStep).WithMany().HasForeignKey(x => x.ToStepId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WorkflowInstance>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.EntityType, x.EntityId });
            e.HasOne(x => x.WorkflowDefinition).WithMany().HasForeignKey(x => x.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RequesterEmployee).WithMany().HasForeignKey(x => x.RequesterEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CurrentStep).WithMany().HasForeignKey(x => x.CurrentStepId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WorkflowTask>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.AssignedEmployeeId, x.Status, x.CreatedAt });
            e.HasIndex(x => new { x.AssignedPositionId, x.Status, x.CreatedAt });
            e.HasOne(x => x.WorkflowInstance).WithMany(x => x.Tasks).HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.WorkflowStep).WithMany().HasForeignKey(x => x.WorkflowStepId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedPosition).WithMany().HasForeignKey(x => x.AssignedPositionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedEmployee).WithMany().HasForeignKey(x => x.AssignedEmployeeId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<WorkflowHistory>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.WorkflowInstanceId, x.CreatedAt });
            e.HasOne(x => x.WorkflowInstance).WithMany(x => x.History).HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.WorkflowStep).WithMany().HasForeignKey(x => x.WorkflowStepId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ActorEmployee).WithMany().HasForeignKey(x => x.ActorEmployeeId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.ActorPosition).WithMany().HasForeignKey(x => x.ActorPositionId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<WorkflowStepField>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.FieldType).HasMaxLength(30).IsRequired();
            e.Property(x => x.Options).HasMaxLength(4000);
            e.Property(x => x.HelpText).HasMaxLength(1000);
            e.HasIndex(x => new { x.WorkflowStepId, x.Code }).IsUnique();
            e.HasOne(x => x.WorkflowStep).WithMany(x => x.Fields).HasForeignKey(x => x.WorkflowStepId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<WorkflowFieldValue>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.FieldCode).HasMaxLength(100).IsRequired();
            e.Property(x => x.FieldTitle).HasMaxLength(200).IsRequired();
            e.Property(x => x.FieldType).HasMaxLength(30).IsRequired();
            e.Property(x => x.Value).HasMaxLength(4000);
            e.HasIndex(x => new { x.WorkflowInstanceId, x.WorkflowStepFieldId });
            e.HasOne(x => x.WorkflowInstance).WithMany().HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.WorkflowStep).WithMany().HasForeignKey(x => x.WorkflowStepId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkflowStepField).WithMany().HasForeignKey(x => x.WorkflowStepFieldId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.UpdatedByEmployee).WithMany().HasForeignKey(x => x.UpdatedByEmployeeId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<EmployeePerformanceEvaluationQuestion>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.QuestionText).HasMaxLength(1000).IsRequired();
            e.Property(x => x.MaxScore).HasPrecision(5, 2);
            e.Property(x => x.ScoringGuidance).HasMaxLength(4000).IsRequired();
            e.HasIndex(x => new { x.IsActive, x.SortOrder, x.Id });
        });
        modelBuilder.Entity<EmployeePerformanceEvaluationScore>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Score).HasPrecision(5, 2);
            e.Property(x => x.MaxScoreSnapshot).HasPrecision(5, 2);
            e.Property(x => x.QuestionTextSnapshot).HasMaxLength(1000).IsRequired();
            e.Property(x => x.ScoringGuidanceSnapshot).HasMaxLength(4000).IsRequired();
            e.HasIndex(x => new { x.QuestionId, x.WorkflowInstanceId });
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkflowInstance).WithMany().HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.WorkflowStep).WithMany().HasForeignKey(x => x.WorkflowStepId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.EvaluatorEmployee).WithMany().HasForeignKey(x => x.EvaluatorEmployeeId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ContractRenewalRequestRevision>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(30).IsRequired();
            e.Property(x => x.SnapshotJson).IsRequired();
            e.HasIndex(x => new { x.ContractRenewalRequestId, x.RevisionNumber })
                .IsUnique().HasDatabaseName("UX_ContractRenewalRequestRevisions_Request_Revision");
            e.HasIndex(x => new { x.ContractRenewalRequestId, x.CreatedAt })
                .HasDatabaseName("IX_ContractRenewalRequestRevisions_Request_CreatedAt");
        });
        modelBuilder.Entity<ContractRenewalRequest>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasMaxLength(40).IsRequired();
            e.Property(x => x.EmployeeNameSnapshot).HasMaxLength(200).IsRequired();
            e.Property(x => x.PersonnelNumberSnapshot).HasMaxLength(50).IsRequired();
            e.Property(x => x.OrganizationUnitSnapshot).HasMaxLength(200).IsRequired();
            e.Property(x => x.PositionTitleSnapshot).HasMaxLength(300).IsRequired();
            e.Property(x => x.PreviousContractEndDate).HasColumnType("date");
            e.Property(x => x.NewContractStartDate).HasColumnType("date");
            e.Property(x => x.NewContractEndDate).HasColumnType("date");
            e.Property(x => x.PreviousPeriodScore1).HasPrecision(5, 2);
            e.Property(x => x.PreviousPeriodScore2).HasPrecision(5, 2);
            e.Property(x => x.FinalEvaluationScore).HasPrecision(5, 2);
            e.Property(x => x.SecurityDecision).HasMaxLength(30);
            e.HasIndex(x => new { x.EmployeeId, x.CreatedAt });
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasIndex(x => x.RequestCode).IsUnique();
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedByEmployee).WithMany().HasForeignKey(x => x.CreatedByEmployeeId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.WorkflowInstance).WithMany().HasForeignKey(x => x.WorkflowInstanceId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ContractRenewalWorkflowSettings>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasOne(x => x.RequestApprovalPosition).WithMany().HasForeignKey(x => x.RequestApprovalPositionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SecurityPosition).WithMany().HasForeignKey(x => x.SecurityPositionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.HumanResourcesPosition).WithMany().HasForeignKey(x => x.HumanResourcesPositionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CeoEmployee).WithMany().HasForeignKey(x => x.CeoEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<EmployeeRole>(e =>
        {
            e.HasKey(x => x.Id);
            e.Ignore("RoleId1");
            e.Ignore("EmployeeId1");
            e.HasIndex(x => new { x.EmployeeId, x.RoleId }).IsUnique();
            e.HasOne(x => x.Employee)
                .WithMany()
                .HasForeignKey(x => x.EmployeeId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role)
                .WithMany()
                .HasForeignKey(x => x.RoleId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EngineeringDocumentNode>(e =>
        {
            e.ToTable("EngineeringDocumentNodes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.ParentId, x.SortOrder, x.Title }).HasDatabaseName("IX_EngineeringDocumentNodes_Parent_Sort");
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<EngineeringDocumentType>(e =>
        {
            e.ToTable("EngineeringDocumentTypes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.Title).IsUnique();
        });
        modelBuilder.Entity<EngineeringDocument>(e =>
        {
            e.ToTable("EngineeringDocuments");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.DocumentNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.RevisionLabel).HasMaxLength(50).IsRequired();
            e.Property(x => x.RelatedProductCode).HasMaxLength(100).IsRequired();
            e.Property(x => x.RelatedProductTitle).HasMaxLength(250).IsRequired();
            e.Property(x => x.PublishDate).HasColumnType("date");
            e.Property(x => x.EffectiveDate).HasColumnType("date");
            e.Property(x => x.Keywords).HasMaxLength(500).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.CreatedByName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedByPersonnelNumber).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.NodeId, x.IsActive, x.PublishDate }).HasDatabaseName("IX_EngineeringDocuments_Node_Active");
            e.HasIndex(x => new { x.TypeId, x.PublishDate }).HasDatabaseName("IX_EngineeringDocuments_Type_PublishDate");
            e.HasIndex(x => new { x.IsPublished, x.IsActive, x.UpdatedAtUtc }).HasDatabaseName("IX_EngineeringDocuments_PublishState");
            e.HasOne(x => x.Node).WithMany(x => x.Documents).HasForeignKey(x => x.NodeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Type).WithMany(x => x.Documents).HasForeignKey(x => x.TypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<EngineeringDocumentVersion>(e =>
        {
            e.ToTable("EngineeringDocumentVersions");
            e.HasKey(x => x.Id);
            e.Property(x => x.PdfContent).HasColumnType("varbinary(max)").IsRequired();
            e.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            e.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.Property(x => x.UploadedByName).HasMaxLength(200).IsRequired();
            e.Property(x => x.UploadedByPersonnelNumber).HasMaxLength(50).IsRequired();
            e.Property(x => x.ChangeNote).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.EngineeringDocumentId, x.VersionNumber }).IsUnique().HasDatabaseName("UX_EngineeringDocumentVersions_Document_Version");
            e.HasIndex(x => x.EngineeringDocumentId).IsUnique().HasFilter("[IsCurrent] = 1").HasDatabaseName("UX_EngineeringDocumentVersions_Current");
            e.HasOne(x => x.Document).WithMany(x => x.Versions).HasForeignKey(x => x.EngineeringDocumentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WarrantyCustomer>(e =>
        {
            e.ToTable("ProductWarrantyCustomers");
            e.HasKey(x => x.Id);
            e.Property(x => x.CustomerCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ContactPerson).HasMaxLength(100).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(40).IsRequired();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.Address).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000).IsRequired();
            e.HasIndex(x => x.CustomerCode).IsUnique().HasFilter("[CustomerCode] <> N''").HasDatabaseName("UX_ProductWarrantyCustomers_Code");
            e.HasIndex(x => new { x.Name, x.IsActive }).HasDatabaseName("IX_ProductWarrantyCustomers_Name");
        });
        modelBuilder.Entity<WarrantyProduct>(e =>
        {
            e.ToTable("ProductWarrantyProducts");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(2).IsRequired();
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.HasIndex(x => x.Code).IsUnique().HasDatabaseName("UX_ProductWarrantyProducts_Code");
        });
        modelBuilder.Entity<WarrantyDateCodeMapping>(e =>
        {
            e.ToTable("ProductWarrantyDateCodeMappings");
            e.HasKey(x => x.Id);
            e.Property(x => x.CodeType).HasMaxLength(20).IsRequired();
            e.Property(x => x.EncodedCode).HasMaxLength(10).IsRequired();
            e.Property(x => x.Title).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.CodeType, x.EncodedCode }).IsUnique().HasDatabaseName("UX_ProductWarrantyDateCodeMappings_Type_Code");
        });
        modelBuilder.Entity<WarrantyShipment>(e =>
        {
            e.ToTable("ProductWarrantyShipments");
            e.HasKey(x => x.Id);
            e.Property(x => x.ShipmentNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.ShipmentDate).HasColumnType("date");
            e.Property(x => x.WarehouseVoucherNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.CreatedByName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedByUserName).HasMaxLength(200).IsRequired();
            e.Property(x => x.CreatedByPersonnelNumber).HasMaxLength(50).IsRequired();
            e.Property(x => x.ConfirmedByName).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.ShipmentNumber).IsUnique().HasDatabaseName("UX_ProductWarrantyShipments_Number");
            e.HasIndex(x => new { x.CustomerId, x.ShipmentDate, x.Status }).HasDatabaseName("IX_ProductWarrantyShipments_Customer_Date");
            e.HasIndex(x => new { x.Status, x.CreatedAtUtc }).HasDatabaseName("IX_ProductWarrantyShipments_Status_Created");
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WarrantyRegistration>(e =>
        {
            e.ToTable("ProductWarrantyRegistrations");
            e.HasKey(x => x.Id);
            e.Property(x => x.QrHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.QrProtected).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.ProductCodeSnapshot).HasMaxLength(2).IsRequired();
            e.Property(x => x.ProductTitleSnapshot).HasMaxLength(250).IsRequired();
            e.Property(x => x.PackageDate).HasColumnType("date");
            e.Property(x => x.WarrantyStartDate).HasColumnType("date");
            e.Property(x => x.ScannedByName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ScannedByUserName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ScannedByPersonnelNumber).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.QrHash).IsUnique().HasDatabaseName("UX_ProductWarrantyRegistrations_QrHash");
            e.HasIndex(x => new { x.WarrantyStartDate, x.ProductId }).HasDatabaseName("IX_ProductWarrantyRegistrations_StartDate");
            e.HasIndex(x => new { x.ShipmentId, x.ScannedAtUtc }).HasDatabaseName("IX_ProductWarrantyRegistrations_Shipment");
            e.HasOne(x => x.Shipment).WithMany(x => x.Registrations).HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WarrantyScanAttempt>(e =>
        {
            e.ToTable("ProductWarrantyScanAttempts");
            e.HasKey(x => x.Id);
            e.Property(x => x.QrHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.QrProtected).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.ResultCode).HasMaxLength(20).IsRequired();
            e.Property(x => x.Message).HasMaxLength(500).IsRequired();
            e.Property(x => x.ProductCode).HasMaxLength(2).IsRequired();
            e.Property(x => x.ScannedByName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ScannedByUserName).HasMaxLength(200).IsRequired();
            e.Property(x => x.ScannedByPersonnelNumber).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.ShipmentId, x.ScannedAtUtc }).HasDatabaseName("IX_ProductWarrantyScanAttempts_Shipment_Date");
            e.HasOne(x => x.Shipment).WithMany(x => x.ScanAttempts).HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Registration).WithMany(x => x.ScanAttempts).HasForeignKey(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<WarrantyInquiryLog>(e =>
        {
            e.ToTable("ProductWarrantyInquiryLogs");
            e.HasKey(x => x.Id);
            e.Property(x => x.QrHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.QrProtected).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.ReturnReference).HasMaxLength(200).IsRequired();
            e.Property(x => x.ResultCode).HasMaxLength(20).IsRequired();
            e.Property(x => x.QueryDate).HasColumnType("date");
            e.Property(x => x.Message).HasMaxLength(500).IsRequired();
            e.Property(x => x.QueriedByName).HasMaxLength(200).IsRequired();
            e.Property(x => x.QueriedByUserName).HasMaxLength(200).IsRequired();
            e.Property(x => x.QueriedByPersonnelNumber).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.QueryDate, x.ResultCode }).HasDatabaseName("IX_ProductWarrantyInquiryLogs_Date_Result");
            e.HasIndex(x => x.QrHash).HasDatabaseName("IX_ProductWarrantyInquiryLogs_QrHash");
            e.HasOne(x => x.Registration).WithMany().HasForeignKey(x => x.RegistrationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditProcess>(e =>
        {
            e.ToTable("QualityAuditProcesses");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.ProcessType).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.HasIndex(x => new { x.Level, x.IsActive, x.SortOrder });
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentProcessId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditType>(e =>
        {
            e.ToTable("QualityAuditTypes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<QualityAuditPeriod>(e =>
        {
            e.ToTable("QualityAuditPeriods");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.StartDate).HasColumnType("date");
            e.Property(x => x.EndDate).HasColumnType("date");
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.Property(x => x.CreatedByName).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.Status, x.StartDate, x.EndDate });
            e.HasOne(x => x.AuditType).WithMany().HasForeignKey(x => x.AuditTypeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditPeriodMember>(e =>
        {
            e.ToTable("QualityAuditPeriodMembers");
            e.HasKey(x => x.Id);
            e.Property(x => x.ExternalFirstName).HasMaxLength(100).IsRequired();
            e.Property(x => x.ExternalLastName).HasMaxLength(150).IsRequired();
            e.HasIndex(x => new { x.PeriodId, x.EmployeeId });
            e.HasOne(x => x.Period).WithMany(x => x.Members).HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditProcessAssignment>(e =>
        {
            e.ToTable("QualityAuditProcessAssignments");
            e.HasKey(x => x.Id);
            e.Property(x => x.StartDate).HasColumnType("date");
            e.Property(x => x.EndDate).HasColumnType("date");
            e.HasIndex(x => new { x.PeriodId, x.ProcessId }).IsUnique();
            e.HasOne(x => x.Period).WithMany(x => x.ProcessAssignments).HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Process).WithMany().HasForeignKey(x => x.ProcessId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditProcessAuditor>(e =>
        {
            e.ToTable("QualityAuditProcessAuditors");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ProcessAssignmentId, x.PeriodMemberId }).IsUnique();
            e.HasOne(x => x.ProcessAssignment).WithMany(x => x.Auditors).HasForeignKey(x => x.ProcessAssignmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.PeriodMember).WithMany(x => x.ProcessAssignments).HasForeignKey(x => x.PeriodMemberId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditReference>(e =>
        {
            e.ToTable("QualityAuditReferences");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.IsActive, x.SortOrder });
        });
        modelBuilder.Entity<QualityAuditClause>(e =>
        {
            e.ToTable("QualityAuditClauses");
            e.HasKey(x => x.Id);
            e.Property(x => x.ClauseCode).HasMaxLength(30).IsRequired();
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.HasIndex(x => new { x.ReferenceId, x.ClauseCode }).IsUnique();
            e.HasOne(x => x.Reference).WithMany(x => x.Clauses).HasForeignKey(x => x.ReferenceId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditNonconformity>(e =>
        {
            e.ToTable("QualityAuditNonconformities");
            e.HasKey(x => x.Id);
            e.Property(x => x.NonconformityCode).HasMaxLength(40).IsRequired();
            e.Property(x => x.RequirementSource).HasMaxLength(30).IsRequired();
            e.Property(x => x.ExternalRequirementReference).HasMaxLength(100).IsRequired();
            e.Property(x => x.Severity).HasMaxLength(20).IsRequired();
            e.Property(x => x.Description).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Status).HasMaxLength(40).IsRequired();
            e.HasIndex(x => x.NonconformityCode).IsUnique();
            e.HasIndex(x => new { x.PeriodId, x.Status, x.CreatedAtUtc });
            e.HasIndex(x => new { x.ResponsibleEmployeeId, x.Status });
            e.HasOne(x => x.Period).WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Process).WithMany().HasForeignKey(x => x.ProcessId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OrganizationNode).WithMany().HasForeignKey(x => x.OrganizationNodeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reference).WithMany().HasForeignKey(x => x.ReferenceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Clause).WithMany().HasForeignKey(x => x.ClauseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ResponsibleEmployee).WithMany().HasForeignKey(x => x.ResponsibleEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SubmittedByEmployee).WithMany().HasForeignKey(x => x.SubmittedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DelegatedToEmployee).WithMany().HasForeignKey(x => x.DelegatedToEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditExampleCatalog>(e =>
        {
            e.ToTable("QualityAuditExampleCatalog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.Property(x => x.NormalizedTitle).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.NormalizedTitle).IsUnique().HasDatabaseName("UX_QualityAuditExampleCatalog_NormalizedTitle");
        });
        modelBuilder.Entity<QualityAuditNonconformityExample>(e =>
        {
            e.ToTable("QualityAuditNonconformityExamples");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.NonconformityId, x.ExampleCatalogId }).IsUnique()
                .HasDatabaseName("UX_QualityAuditNonconformityExamples_NC_Example");
            e.HasOne(x => x.Nonconformity).WithMany(x => x.Examples)
                .HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Example).WithMany(x => x.Nonconformities)
                .HasForeignKey(x => x.ExampleCatalogId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditAttachment>(e =>
        {
            e.ToTable("QualityAuditAttachments");
            e.HasKey(x => x.Id);
            e.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
            e.Property(x => x.FileContent).HasColumnType("varbinary(max)").IsRequired();
            e.HasIndex(x => new { x.NonconformityId, x.UploadedAtUtc })
                .HasDatabaseName("IX_QualityAuditAttachments_NC_Uploaded");
            e.HasOne(x => x.Nonconformity).WithMany(x => x.Attachments)
                .HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.UploadedByEmployee).WithMany()
                .HasForeignKey(x => x.UploadedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditTask>(e =>
        {
            e.ToTable("QualityAuditTasks");
            e.HasKey(x => x.Id);
            e.Property(x => x.TaskType).HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.Comment).HasMaxLength(1000);
            e.HasIndex(x => new { x.AssignedEmployeeId, x.Status, x.CreatedAtUtc });
            e.HasOne(x => x.Nonconformity).WithMany(x => x.Tasks).HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedEmployee).WithMany().HasForeignKey(x => x.AssignedEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedByEmployee).WithMany().HasForeignKey(x => x.AssignedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditCauseNode>(e =>
        {
            e.ToTable("QualityAuditCauseNodes");
            e.HasKey(x => x.Id);
            e.Property(x => x.RootKey).HasMaxLength(30).IsRequired();
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.HasIndex(x => new { x.NonconformityId, x.ParentId, x.SortOrder });
            e.HasOne(x => x.Nonconformity).WithMany(x => x.CauseNodes).HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditWhy>(e =>
        {
            e.ToTable("QualityAuditWhys");
            e.HasKey(x => x.Id);
            e.Property(x => x.Explanation).HasMaxLength(2000).IsRequired();
            e.HasIndex(x => new { x.NonconformityId, x.WhyNumber }).IsUnique();
            e.HasOne(x => x.Nonconformity).WithMany(x => x.Whys).HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditAction>(e =>
        {
            e.ToTable("QualityAuditActions");
            e.HasKey(x => x.Id);
            e.Property(x => x.ActionType).HasMaxLength(20).IsRequired();
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.StartDate).HasColumnType("date");
            e.Property(x => x.EndDate).HasColumnType("date");
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.ReviewStatus).HasMaxLength(20).IsRequired();
            e.Property(x => x.ExtendedEndDate).HasColumnType("date");
            e.HasIndex(x => new { x.NonconformityId, x.ActionType, x.StartDate });
            e.HasOne(x => x.Nonconformity).WithMany(x => x.Actions).HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedEmployee).WithMany().HasForeignKey(x => x.AssignedEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ReviewedByEmployee).WithMany().HasForeignKey(x => x.ReviewedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditHistory>(e =>
        {
            e.ToTable("QualityAuditHistories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(50).IsRequired();
            e.Property(x => x.FromStatus).HasMaxLength(100).IsRequired();
            e.Property(x => x.ToStatus).HasMaxLength(100).IsRequired();
            e.Property(x => x.Comment).HasMaxLength(2000);
            e.HasIndex(x => new { x.NonconformityId, x.CreatedAtUtc });
            e.HasOne(x => x.Nonconformity).WithMany().HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ActorEmployee).WithMany().HasForeignKey(x => x.ActorEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QualityAuditReviewReason>(e =>
        {
            e.ToTable("QualityAuditReviewReasons");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.IsActive, x.SortOrder });
        });
        modelBuilder.Entity<QualityAuditReviewRound>(e =>
        {
            e.ToTable("QualityAuditReviewRounds");
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.ReasonTitleSnapshot).HasMaxLength(200).IsRequired();
            e.Property(x => x.SubmissionComment).HasMaxLength(2000);
            e.Property(x => x.ReviewerComment).HasMaxLength(2000);
            e.Property(x => x.SnapshotJson).HasColumnType("nvarchar(max)").IsRequired();
            e.HasIndex(x => new { x.NonconformityId, x.RoundNumber }).IsUnique();
            e.HasIndex(x => new { x.Status, x.SubmittedAtUtc });
            e.HasOne(x => x.Nonconformity).WithMany(x => x.ReviewRounds).HasForeignKey(x => x.NonconformityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SubmittedByEmployee).WithMany().HasForeignKey(x => x.SubmittedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ReviewedByEmployee).WithMany().HasForeignKey(x => x.ReviewedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reason).WithMany(x => x.ReviewRounds).HasForeignKey(x => x.ReasonId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OrganizationalAttitudePeriod>(e =>
        {
            e.ToTable("OrganizationalAttitudePeriods");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.PeriodStartDate).HasColumnType("date");
            e.Property(x => x.PeriodEndDate).HasColumnType("date");
            e.Property(x => x.ResponseStartDate).HasColumnType("date");
            e.Property(x => x.ResponseEndDate).HasColumnType("date");
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.SampleSizeCalculated).HasPrecision(18, 8);
            e.Property(x => x.ClosedReason).HasMaxLength(80);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.IsDeleted, x.IsEnabled, x.ResponseStartDate, x.ResponseEndDate });
        });
        modelBuilder.Entity<OrganizationalAttitudeSampleSizeRow>(e =>
        {
            e.ToTable("OrganizationalAttitudeSampleSizeRows");
            e.HasKey(x => x.Id);
            e.Property(x => x.OrganizationNodeCodeSnapshot).HasMaxLength(100).IsRequired();
            e.Property(x => x.OrganizationNodeTitleSnapshot).HasMaxLength(300).IsRequired();
            e.Property(x => x.P).HasPrecision(18, 10);
            e.Property(x => x.Q).HasPrecision(18, 10);
            e.Property(x => x.D).HasPrecision(18, 10);
            e.Property(x => x.Z).HasPrecision(18, 10);
            e.Property(x => x.Numerator).HasPrecision(18, 10);
            e.Property(x => x.Denominator).HasPrecision(18, 10);
            e.Property(x => x.CalculatedSampleSize).HasPrecision(18, 8);
            e.HasIndex(x => new { x.PeriodId, x.OrganizationNodeId }).IsUnique();
            e.HasOne(x => x.Period).WithMany(x => x.SampleSizeRows)
                .HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<OrganizationalAttitudeQuestion>(e =>
        {
            e.ToTable("OrganizationalAttitudeQuestions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Title).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Type).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(1000);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.Type, x.IsActive, x.SortOrder });
        });
        modelBuilder.Entity<OrganizationalAttitudeResponse>(e =>
        {
            e.ToTable("OrganizationalAttitudeResponses");
            e.HasKey(x => x.Id);
            e.Property(x => x.PersonnelNumberSnapshot).HasMaxLength(50).IsRequired();
            e.Property(x => x.FullNameSnapshot).HasMaxLength(250).IsRequired();
            e.Property(x => x.GenderSnapshot).HasMaxLength(20).IsRequired();
            e.Property(x => x.EducationLevelSnapshot).HasMaxLength(100);
            e.Property(x => x.PositionTitleSnapshot).HasMaxLength(300).IsRequired();
            e.Property(x => x.PositionRankTitleSnapshot).HasMaxLength(100).IsRequired();
            e.Property(x => x.ServiceYearsAtPeriodStart).HasPrecision(9, 2);
            e.Property(x => x.OrganizationUnitSnapshot).HasMaxLength(500).IsRequired();
            e.Property(x => x.SampleGroupTitleSnapshot).HasMaxLength(500).IsRequired();
            e.Property(x => x.IsGenerated).HasDefaultValue(false);
            e.HasIndex(x => new { x.PeriodId, x.IsGenerated });
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.PeriodId, x.EmployeeId }).IsUnique();
            e.HasIndex(x => new { x.PeriodId, x.SubmittedAtUtc });
            e.HasIndex(x => new { x.PeriodId, x.SampleSizeRowId });
            e.HasIndex(x => new { x.PeriodId, x.AgeGroupCode });
            e.HasIndex(x => new { x.PeriodId, x.EducationGroupCode });
            e.HasIndex(x => new { x.PeriodId, x.ServiceYearsGroupCode });
            e.HasIndex(x => new { x.PeriodId, x.PositionGroupCode });
            e.HasIndex(x => new { x.PeriodId, x.GenderGroupCode });
            e.HasOne(x => x.Period).WithMany(x => x.Responses)
                .HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SampleSizeRow).WithMany()
                .HasForeignKey(x => x.SampleSizeRowId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OrganizationalAttitudeAnswer>(e =>
        {
            e.ToTable("OrganizationalAttitudeAnswers");
            e.HasKey(x => x.Id);
            e.Property(x => x.QuestionCodeSnapshot).HasMaxLength(50).IsRequired();
            e.Property(x => x.QuestionTitleSnapshot).HasMaxLength(1000).IsRequired();
            e.Property(x => x.QuestionTypeSnapshot).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.ResponseId, x.QuestionId }).IsUnique();
            e.HasIndex(x => new { x.QuestionId, x.ResponseId });
            e.HasOne(x => x.Response).WithMany(x => x.Answers)
                .HasForeignKey(x => x.ResponseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<OrganizationalAttitudeQuestion>().WithMany()
                .HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<OrganizationalAttitudePeriodExtension>(e =>
        {
            e.ToTable("OrganizationalAttitudePeriodExtensions");
            e.HasKey(x => x.Id);
            e.Property(x => x.PreviousResponseEndDate).HasColumnType("date");
            e.Property(x => x.NewResponseEndDate).HasColumnType("date");
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.PeriodId, x.CreatedAtUtc });
            e.HasOne(x => x.Period).WithMany(x => x.Extensions)
                .HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
        });

    }
}