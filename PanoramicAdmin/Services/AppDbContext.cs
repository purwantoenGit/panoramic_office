using Microsoft.EntityFrameworkCore;
using PanoramicAdmin.Models;

namespace PanoramicAdmin.Services;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectSite> ProjectSites => Set<ProjectSite>();
    public DbSet<MasterStream> MasterStreams => Set<MasterStream>();
    public DbSet<MasterCategoryProject> MasterCategoryProjects => Set<MasterCategoryProject>();
    public DbSet<MasterSite> MasterSites => Set<MasterSite>();
    public DbSet<MasterPic> MasterPics => Set<MasterPic>();
    public DbSet<MasterRole> MasterRoles => Set<MasterRole>();
    public DbSet<MasterIssue> MasterIssues => Set<MasterIssue>();
    public DbSet<MasterBot> MasterBots => Set<MasterBot>();
    public DbSet<StrategicAction> StrategicActions => Set<StrategicAction>();
    public DbSet<ProjectIssue> ProjectIssues => Set<ProjectIssue>();
    public DbSet<ProjectIssueActionPlan> ProjectIssueActionPlans => Set<ProjectIssueActionPlan>();
    public DbSet<ProjectIssueActionPlanPic> ProjectIssueActionPlanPics => Set<ProjectIssueActionPlanPic>();
    public DbSet<ProjectIssueActionPlanFollowUpToken> ProjectIssueActionPlanFollowUpTokens =>
        Set<ProjectIssueActionPlanFollowUpToken>();
    public DbSet<RfidTagManualUnit> RfidTagManualUnits => Set<RfidTagManualUnit>();
    public DbSet<SopEvaluation> SopEvaluations => Set<SopEvaluation>();
    public DbSet<SopEvaluationDocument> SopEvaluationDocuments => Set<SopEvaluationDocument>();
    public DbSet<SopEvaluationChildDocument> SopEvaluationChildDocuments => Set<SopEvaluationChildDocument>();
    public DbSet<SmartRefuelingImplementation> SmartRefuelingImplementations => Set<SmartRefuelingImplementation>();
    public DbSet<SmartRefuelingEquipmentActual> SmartRefuelingEquipmentActuals => Set<SmartRefuelingEquipmentActual>();
    public DbSet<SmartRefuelingCurveProgress> SmartRefuelingCurveProgresses => Set<SmartRefuelingCurveProgress>();
    public DbSet<ScrumSprint> ScrumSprints => Set<ScrumSprint>();
    public DbSet<ScrumTask> ScrumTasks => Set<ScrumTask>();
    public DbSet<ScrumBlocker> ScrumBlockers => Set<ScrumBlocker>();
    public DbSet<ScrumProductBacklogItem> ScrumProductBacklogItems => Set<ScrumProductBacklogItem>();
    public DbSet<ScrumProductBacklogItemImage> ScrumProductBacklogItemImages =>
        Set<ScrumProductBacklogItemImage>();
    public DbSet<DivisionKpiIndicator> DivisionKpiIndicators => Set<DivisionKpiIndicator>();
    public DbSet<FeatureAvailabilityRecord> FeatureAvailabilityRecords => Set<FeatureAvailabilityRecord>();
    public DbSet<HardwareAvailabilityRecord> HardwareAvailabilityRecords => Set<HardwareAvailabilityRecord>();
    public DbSet<AgendaItem> Agenda => Set<AgendaItem>();
    public DbSet<MeetingRoom> MeetingRooms => Set<MeetingRoom>();
    public DbSet<Organizer> Organizers => Set<Organizer>();
    public DbSet<Division> Divisions => Set<Division>();
    public DbSet<Audience> Audiences => Set<Audience>();
    public DbSet<BigBangPlan> BigBangPlans => Set<BigBangPlan>();
    public DbSet<BigBangExisting> BigBangExistings => Set<BigBangExisting>();
    public DbSet<BigBangSplit> BigBangSplits => Set<BigBangSplit>();
    public DbSet<PlanToSite> PlanToSites => Set<PlanToSite>();
    public DbSet<AgendaSeries> AgendaSeries => Set<AgendaSeries>();
    public DbSet<AgendaException> AgendaExceptions => Set<AgendaException>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AgendaItem>(entity =>
        {
            entity.ToTable("pano_agenda", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Date).HasColumnType("date");
            entity.Property(item => item.Start).HasColumnType("time(0)");
            entity.Property(item => item.End).HasColumnType("time(0)");
            entity.Property(item => item.Organizer).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(250).IsRequired();
            entity.Property(item => item.Audience).HasMaxLength(500).IsRequired();
            entity.Property(item => item.Location).HasMaxLength(250).IsRequired();
            entity.HasIndex(item => new { item.Date, item.Start }).HasDatabaseName("IX_pano_agenda_Date_Start");
            entity.Ignore(item => item.SeriesId);
            entity.Ignore(item => item.OriginalDate);
            entity.Ignore(item => item.Rule);
        });

        modelBuilder.Entity<MeetingRoom>(entity =>
        {
            entity.ToTable("pano_master_meeting_room", "dbo");
            entity.HasKey(room => room.Id);
            entity.Property(room => room.Name).HasMaxLength(150).IsRequired();
            entity.Property(room => room.Location).HasMaxLength(150).IsRequired();
            entity.HasIndex(room => new { room.Name, room.Location })
                .IsUnique().HasDatabaseName("UX_pano_master_meeting_room_Name_Location");
        });

        modelBuilder.Entity<Organizer>(entity =>
        {
            entity.ToTable("pano_master_organizer", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Origin).HasMaxLength(150).IsRequired();
            entity.HasIndex(item => new { item.Name, item.Origin })
                .IsUnique().HasDatabaseName("UX_pano_master_organizer_Name_Origin");
        });

        modelBuilder.Entity<Division>(entity =>
        {
            entity.ToTable("pano_master_division", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(100).IsRequired();
            entity.Property(item => item.IsActive).HasDefaultValue(true);
            entity.HasIndex(item => item.Name).IsUnique().HasDatabaseName("UX_pano_master_division_Name");
        });

        modelBuilder.Entity<Audience>(entity =>
        {
            entity.ToTable("pano_master_audience", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Name).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Origin).HasMaxLength(150).IsRequired();
            entity.HasIndex(item => new { item.Name, item.Origin })
                .IsUnique().HasDatabaseName("UX_pano_master_audience_Name_Origin");
        });

        modelBuilder.Entity<PlanToSite>(entity =>
        {
            entity.ToTable("pano_plan_to_site", "dbo");
            entity.Property(item => item.SiteName).HasMaxLength(100).IsRequired();
            entity.Property(item => item.StartDate).HasColumnType("date");
            entity.Property(item => item.EndDate).HasColumnType("date");
            entity.Property(item => item.Note).HasMaxLength(300);
            entity.HasIndex(item => item.StartDate).HasDatabaseName("IX_pano_plan_to_site_StartDate");
            entity.HasOne(item => item.Pic).WithMany().HasForeignKey(item => item.PicId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Project).WithMany().HasForeignKey(item => item.ProjectId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AgendaSeries>(entity =>
        {
            entity.ToTable("pano_agenda_series", "dbo");
            entity.HasKey(series => series.Id);
            entity.Ignore(series => series.Rule);
            entity.Property(series => series.StartDate).HasColumnType("date");
            entity.Property(series => series.Start).HasColumnType("time(0)");
            entity.Property(series => series.End).HasColumnType("time(0)");
            entity.Property(series => series.EndDate).HasColumnType("date");
            entity.Property(series => series.Organizer).HasMaxLength(100).IsRequired();
            entity.Property(series => series.Name).HasMaxLength(250).IsRequired();
            entity.Property(series => series.Audience).HasMaxLength(500).IsRequired();
            entity.Property(series => series.Location).HasMaxLength(250).IsRequired();
            entity.Property(series => series.Frequency).HasConversion<string>().HasMaxLength(20);
            entity.Property(series => series.EndType).HasConversion<string>().HasMaxLength(20);
            entity.Property(series => series.Weekday).HasConversion<int?>();
        });

        modelBuilder.Entity<AgendaException>(entity =>
        {
            entity.ToTable("pano_agenda_exception", "dbo");
            entity.HasKey(exception => exception.Id);
            entity.Property(exception => exception.OriginalDate).HasColumnType("date");
            entity.Property(exception => exception.NewDate).HasColumnType("date");
            entity.Property(exception => exception.Start).HasColumnType("time(0)");
            entity.Property(exception => exception.End).HasColumnType("time(0)");
            entity.Property(exception => exception.Organizer).HasMaxLength(100);
            entity.Property(exception => exception.Name).HasMaxLength(250);
            entity.Property(exception => exception.Audience).HasMaxLength(500);
            entity.Property(exception => exception.Location).HasMaxLength(250);
            entity.HasIndex(exception => new { exception.SeriesId, exception.OriginalDate })
                .IsUnique().HasDatabaseName("UX_pano_agenda_exception_Series_Date");
        });

        modelBuilder.Entity<MasterCategoryProject>(entity =>
        {
            entity.ToTable("pano_master_category_project", "dbo");
            entity.Property(category => category.CategoryProject)
                .HasColumnName("CategoryProject")
                .HasMaxLength(50)
                .IsRequired();
        });

        modelBuilder.Entity<MasterStream>(entity =>
        {
            entity.ToTable("pano_master_stream", "dbo");
            entity.Property(stream => stream.NamaStream)
                .HasColumnName("NamaStream")
                .HasMaxLength(100)
                .IsRequired();
        });

        modelBuilder.Entity<DivisionKpiIndicator>(entity =>
        {
            entity.ToTable("pano_kpi_divisi", "dbo");
            entity.Property(indicator => indicator.Perspective)
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(indicator => indicator.Indicator)
                .HasMaxLength(250)
                .IsRequired();
            entity.Property(indicator => indicator.Unit)
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(indicator => indicator.Weight)
                .HasColumnType("decimal(5,2)");
            entity.Property(indicator => indicator.SemesterTarget)
                .HasMaxLength(1000)
                .IsRequired();
            entity.Property(indicator => indicator.YearTarget)
                .HasMaxLength(1000)
                .IsRequired();
            entity.Property(indicator => indicator.Formula)
                .HasMaxLength(30)
                .IsRequired();
            entity.HasIndex(indicator => new
                {
                    indicator.Year,
                    indicator.Perspective,
                    indicator.Indicator
                })
                .IsUnique()
                .HasDatabaseName("UX_pano_kpi_divisi_Year_Perspective_Indicator");
        });

        modelBuilder.Entity<FeatureAvailabilityRecord>(entity =>
        {
            entity.HasNoKey();
            entity.ToTable("kpi_feature_availability", "dbo");
            entity.Property(record => record.Site).HasColumnName("site");
            entity.Property(record => record.Item).HasColumnName("item");
            entity.Property(record => record.Project).HasColumnName("project");
            entity.Property(record => record.Period).HasColumnName("periode");
            entity.Property(record => record.WeekInYear).HasColumnName("week_in_year");
            entity.Property(record => record.WeekInMonth).HasColumnName("week_in_month");
            entity.Property(record => record.Month).HasColumnName("month");
            entity.Property(record => record.TypeMonth).HasColumnName("type_month");
            entity.Property(record => record.Unit).HasColumnName("satuan");
            entity.Property(record => record.Target).HasColumnName("target");
            entity.Property(record => record.Actual).HasColumnName("actual");
            entity.Property(record => record.Hig).HasColumnName("hig");
            entity.Property(record => record.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<HardwareAvailabilityRecord>(entity =>
        {
            entity.HasNoKey();
            entity.ToTable("kpi_hardware_availability", "dbo");
            entity.Property(record => record.Site).HasColumnName("site");
            entity.Property(record => record.Item).HasColumnName("item");
            entity.Property(record => record.Project).HasColumnName("project");
            entity.Property(record => record.Period).HasColumnName("periode");
            entity.Property(record => record.WeekInYear).HasColumnName("week_in_year");
            entity.Property(record => record.WeekInMonth).HasColumnName("week_in_month");
            entity.Property(record => record.Month).HasColumnName("month");
            entity.Property(record => record.TypeMonth).HasColumnName("type_month");
            entity.Property(record => record.Unit).HasColumnName("satuan");
            entity.Property(record => record.Target).HasColumnName("target");
            entity.Property(record => record.Actual).HasColumnName("actual");
            entity.Property(record => record.Hig).HasColumnName("hig");
            entity.Property(record => record.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<MasterSite>(entity =>
        {
            entity.ToTable("pano_master_sites", "dbo", table =>
                table.HasCheckConstraint(
                    "CK_pano_master_sites_Status",
                    "[Status] COLLATE Latin1_General_100_BIN2 IN (N'Active', N'Non Active')"));
            entity.Property(site => site.Sites)
                .HasColumnName("Sites")
                .HasMaxLength(150)
                .IsRequired();
            entity.Property(site => site.Status)
                .HasColumnName("Status")
                .HasMaxLength(20)
                .IsRequired();
        });

        modelBuilder.Entity<MasterPic>(entity =>
        {
            entity.ToTable("pano_master_pic", "dbo");
            entity.Property(pic => pic.Nama)
                .HasColumnName("Nama")
                .HasMaxLength(150)
                .IsRequired();
            entity.Property(pic => pic.Role)
                .HasColumnName("Role")
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(pic => pic.PhoneNumber)
                .HasColumnName("PhoneNumber")
                .HasMaxLength(16);
            entity.Property(pic => pic.WhatsAppId)
                .HasColumnName("WhatsAppId")
                .HasMaxLength(100);
            entity.Property(pic => pic.Email)
                .HasColumnName("Email")
                .HasMaxLength(254);
            entity.Property(pic => pic.Division)
                .HasColumnName("Division")
                .HasMaxLength(100);
            entity.Property(pic => pic.Nickname)
                .HasColumnName("Nickname")
                .HasMaxLength(100);
            entity.Ignore(pic => pic.DisplayName);
            entity.HasIndex(pic => pic.PhoneNumber)
                .IsUnique()
                .HasFilter("[PhoneNumber] IS NOT NULL")
                .HasDatabaseName("UX_pano_master_pic_PhoneNumber");
            entity.HasIndex(pic => pic.WhatsAppId)
                .IsUnique()
                .HasFilter("[WhatsAppId] IS NOT NULL")
                .HasDatabaseName("UX_pano_master_pic_WhatsAppId");
        });

        modelBuilder.Entity<ProjectIssueActionPlanFollowUpToken>(entity =>
        {
            entity.ToTable("pano_project_issue_action_plan_followup_token", "dbo");
            entity.Property(token => token.TokenHash)
                .HasColumnName("TokenHash")
                .HasMaxLength(64)
                .IsFixedLength()
                .IsRequired();
            entity.Property(token => token.CreatedAtUtc)
                .HasColumnName("CreatedAtUtc")
                .HasColumnType("datetime2");
            entity.Property(token => token.ExpiresAtUtc)
                .HasColumnName("ExpiresAtUtc")
                .HasColumnType("datetime2");
            entity.Property(token => token.UsedAtUtc)
                .HasColumnName("UsedAtUtc")
                .HasColumnType("datetime2");
            entity.HasIndex(token => token.TokenHash)
                .IsUnique()
                .HasDatabaseName("UX_pano_project_issue_action_plan_followup_token_TokenHash");
            entity.HasOne(token => token.ActionPlan)
                .WithMany()
                .HasForeignKey(token => token.ActionPlanId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(token => token.Pic)
                .WithMany()
                .HasForeignKey(token => token.PicId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MasterRole>(entity =>
        {
            entity.ToTable("pano_master_roles", "dbo");
            entity.Property(role => role.Roles)
                .HasColumnName("Roles")
                .HasMaxLength(100)
                .IsRequired();
            entity.HasIndex(role => role.Roles)
                .IsUnique()
                .HasDatabaseName("UX_pano_master_roles_Roles");
        });

        modelBuilder.Entity<MasterIssue>(entity =>
        {
            entity.ToTable("pano_master_issue", "dbo");
            entity.Property(issue => issue.Issue)
                .HasColumnName("Issue")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(issue => issue.Active)
                .HasColumnName("Active")
                .IsRequired();
        });

        modelBuilder.Entity<MasterBot>(entity =>
        {
            entity.ToTable("pano_master_bot", "dbo");
            entity.Property(bot => bot.BotKey)
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(bot => bot.TriggerWords)
                .HasMaxLength(500)
                .IsRequired();
            entity.Property(bot => bot.FilterValue)
                .HasMaxLength(100)
                .IsRequired();
        });

        modelBuilder.Entity<Project>(entity =>
        {
            entity.ToTable("pano_MasterProject", "dbo");
            entity.Property(p => p.Name).HasMaxLength(200);
            entity.Property(p => p.Stream).HasMaxLength(100);
            entity.Property(p => p.CategoryProject)
                .HasColumnName("Status")
                .HasMaxLength(50);
            entity.Property(p => p.LogoIcon)
                .HasMaxLength(50)
                .HasDefaultValue(ProjectLogoCatalog.DefaultKey)
                .IsRequired();
        });

        modelBuilder.Entity<BigBangPlan>(entity =>
        {
            entity.ToTable("pano_big_bang_plan", "dbo");
            // Kolom Quarter bertipe tinyint di SQL Server (byte), properti di kode int.
            entity.Property(plan => plan.Quarter).HasConversion<byte>();
            entity.Property(plan => plan.SiteName).HasMaxLength(100).IsRequired();
            entity.Property(plan => plan.FinishedDate).HasColumnType("date");
            entity.Property(plan => plan.Status).HasMaxLength(20).IsRequired().HasDefaultValue(PlanStatus.Plan);
            entity.Property(plan => plan.Note).HasMaxLength(200);
            entity.Property(plan => plan.Part).HasConversion<byte>();
            entity.HasIndex(plan => new { plan.ProjectId, plan.Year, plan.Part, plan.SiteName }).IsUnique();
            entity.HasOne(plan => plan.Project)
                .WithMany()
                .HasForeignKey(plan => plan.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BigBangExisting>(entity =>
        {
            entity.ToTable("pano_big_bang_existing", "dbo");
            entity.Property(item => item.SiteName).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Status).HasMaxLength(20).IsRequired();
            entity.Property(item => item.Part).HasConversion<byte>();
            entity.HasIndex(item => new { item.ProjectId, item.Part, item.SiteName }).IsUnique();
            entity.HasOne(item => item.Project)
                .WithMany()
                .HasForeignKey(item => item.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BigBangSplit>(entity =>
        {
            entity.ToTable("pano_big_bang_split", "dbo");
            entity.HasKey(item => item.ProjectId);
            entity.Property(item => item.ProjectId).ValueGeneratedNever();
            entity.Property(item => item.Name1).HasMaxLength(50).IsRequired();
            entity.Property(item => item.Name2).HasMaxLength(50).IsRequired();
            entity.HasOne(item => item.Project)
                .WithMany()
                .HasForeignKey(item => item.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProjectSite>(entity =>
        {
            entity.ToTable("pano_MasterProjectSite", "dbo");
            entity.Property(s => s.Name).HasMaxLength(100);
            entity.HasOne(s => s.Project)
                .WithMany(p => p.Sites)
                .HasForeignKey(s => s.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StrategicAction>(entity =>
        {
            entity.ToTable("pano_strategic_action", "dbo");
            entity.Property(action => action.NamaStrategicAction)
                .HasColumnName("NamaStrategicAction")
                .HasMaxLength(200)
                .IsRequired();
        });

        modelBuilder.Entity<ProjectIssue>(entity =>
        {
            entity.ToTable("pano_project_issue", "dbo");
            entity.Property(issue => issue.StatusProject)
                .HasColumnName("StatusProject")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(issue => issue.Tanggal)
                .HasColumnName("Tanggal")
                .HasColumnType("date")
                .IsRequired();
            entity.Property(issue => issue.DueDate)
                .HasColumnName("DueDate")
                .HasColumnType("date");
            entity.HasOne(issue => issue.Project)
                .WithMany()
                .HasForeignKey(issue => issue.ProjectId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(issue => issue.StrategicAction)
                .WithMany()
                .HasForeignKey(issue => issue.StrategicActionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProjectIssueActionPlan>(entity =>
        {
            entity.ToTable("pano_project_issue_action_plan", "dbo");
            entity.Property(plan => plan.ActionPlan)
                .HasColumnName("ActionPlan")
                .HasColumnType("nvarchar(max)")
                .IsRequired();
            entity.Property(plan => plan.Status)
                .HasColumnName("Status")
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(plan => plan.Feedback)
                .HasColumnName("Feedback")
                .HasColumnType("nvarchar(max)");
            entity.HasOne(plan => plan.ProjectIssue)
                .WithMany(issue => issue.ActionPlans)
                .HasForeignKey(plan => plan.ProjectIssueId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(plan => plan.IssuerPic)
                .WithMany()
                .HasForeignKey(plan => plan.IssuerPicId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(plan => plan.Pic)
                .WithMany()
                .HasForeignKey(plan => plan.PicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProjectIssueActionPlanPic>(entity =>
        {
            entity.ToTable("pano_project_issue_action_plan_pic", "dbo");
            entity.HasKey(assignment => new
            {
                assignment.ProjectIssueActionPlanId,
                assignment.PicId
            });
            entity.HasOne(assignment => assignment.ActionPlan)
                .WithMany(plan => plan.PicAssignments)
                .HasForeignKey(assignment => assignment.ProjectIssueActionPlanId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(assignment => assignment.Pic)
                .WithMany()
                .HasForeignKey(assignment => assignment.PicId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RfidTagManualUnit>(entity =>
        {
            entity.ToTable("pano_add_unit_rfid_tag", "dbo", table =>
                table.HasCheckConstraint(
                    "CK_pano_add_unit_rfid_tag_AdditionalUnitCount",
                    "[AdditionalUnitCount] >= 0"));
            entity.Property(record => record.District)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(record => record.EquipClass)
                .HasMaxLength(10)
                .IsRequired();
            entity.Property(record => record.Egi)
                .HasMaxLength(100)
                .IsRequired();
            entity.HasIndex(record => new
                {
                    record.District,
                    record.EquipClass,
                    record.Egi
                })
                .IsUnique()
                .HasDatabaseName("UX_pano_add_unit_rfid_tag_Cell");
        });

        modelBuilder.Entity<SopEvaluation>(entity =>
        {
            entity.ToTable("pano_sop_evaluasi", "dbo", table =>
                table.HasCheckConstraint(
                    "CK_pano_sop_evaluasi_Level",
                    "[Level] IS NULL OR [Level] BETWEEN 0 AND 4"));
            entity.Property(evaluation => evaluation.ApplicationName)
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(evaluation => evaluation.SopCategory)
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(evaluation => evaluation.Level)
                .HasColumnType("tinyint");
            entity.Property(evaluation => evaluation.DocumentTitle).HasMaxLength(250);
            entity.Property(evaluation => evaluation.DocumentNumber).HasMaxLength(100);
            entity.Property(evaluation => evaluation.Revision).HasMaxLength(50);
            entity.Property(evaluation => evaluation.OwnerName).HasMaxLength(150);
            entity.Property(evaluation => evaluation.EvidenceUrl).HasMaxLength(1000);
            entity.Property(evaluation => evaluation.EvaluationDate).HasColumnType("date");
            entity.Property(evaluation => evaluation.FollowUpDueDate).HasColumnType("date");
            entity.Property(evaluation => evaluation.UpdatedAt)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSUTCDATETIME()");
            entity.HasIndex(evaluation => new
                {
                    evaluation.ApplicationName,
                    evaluation.SopCategory
                })
                .IsUnique()
                .HasDatabaseName("UX_pano_sop_evaluasi_Application_Category");
        });

        modelBuilder.Entity<SmartRefuelingImplementation>(entity =>
        {
            entity.ToTable("pano_smart_refueling_implementation", "dbo");
            entity.Property(item => item.Site).HasMaxLength(150).IsRequired();
            entity.Property(item => item.Activity).HasMaxLength(250).IsRequired();
            entity.Property(item => item.Status2026Q1).HasMaxLength(20);
            entity.Property(item => item.Status2026Q2).HasMaxLength(20);
            entity.Property(item => item.Status2026Q3).HasMaxLength(20);
            entity.Property(item => item.Status2026Q4).HasMaxLength(20);
            entity.Property(item => item.Status2027Q1).HasMaxLength(20);
            entity.Property(item => item.Status2027Q2).HasMaxLength(20);
            entity.Property(item => item.Status2027Q3).HasMaxLength(20);
            entity.Property(item => item.Status2027Q4).HasMaxLength(20);
            entity.HasIndex(item => new { item.Site, item.Activity })
                .HasDatabaseName("IX_pano_smart_refueling_implementation_Site_Activity");
        });

        modelBuilder.Entity<SmartRefuelingEquipmentActual>(entity =>
        {
            entity.ToTable("pano_smart_refueling_equipment_actual", "dbo");
            entity.Property(item => item.Site).HasMaxLength(150).IsRequired();
            entity.Property(item => item.KetPitStop).HasMaxLength(500);
            entity.Property(item => item.KetFuelTruck).HasMaxLength(500);
            entity.Property(item => item.KetTagAntiMetal).HasMaxLength(500);
            entity.Property(item => item.KetTagSticker).HasMaxLength(500);
            entity.Property(item => item.KetTagSegel).HasMaxLength(500);
            entity.HasIndex(item => item.Site)
                .IsUnique()
                .HasDatabaseName("UX_pano_smart_refueling_equipment_actual_Site");
        });

        modelBuilder.Entity<SmartRefuelingCurveProgress>(entity =>
        {
            entity.ToTable("pano_smart_refueling_curve_progress", "dbo");
            entity.Property(item => item.Site).HasMaxLength(150).IsRequired();
            entity.Property(item => item.ItemKey).HasMaxLength(20).IsRequired();
            entity.Property(item => item.UpdatedOn).HasColumnType("date");
            entity.HasIndex(item => new { item.Site, item.ItemKey })
                .IsUnique()
                .HasDatabaseName("UX_pano_smart_refueling_curve_progress_Site_ItemKey");
        });

        modelBuilder.Entity<ScrumSprint>(entity =>
        {
            entity.ToTable("pano_scrum_sprint", "dbo", table =>
                table.HasCheckConstraint(
                    "CK_pano_scrum_sprint_Initiative",
                    "[Initiative] IN (N'SMARE', N'OMP', N'OPA', N'MH02', N'OBSMS', N'MIR', N'CAS', N'TRANSMAN', N'IFLASH', N'H2D', N'RDOZER', N'DTWIN', N'CCTV', N'COMPVIS')"));
            entity.Property(sprint => sprint.Name).HasMaxLength(100).IsRequired();
            entity.Property(sprint => sprint.Initiative)
                .HasMaxLength(20)
                .HasDefaultValue(ScrumInitiative.SmartRefueling)
                .IsRequired();
            entity.Property(sprint => sprint.Focus).HasMaxLength(250).IsRequired();
            entity.Property(sprint => sprint.StartDate).HasColumnType("date").IsRequired();
            entity.Property(sprint => sprint.EndDate).HasColumnType("date").IsRequired();
            entity.Property(sprint => sprint.Status).HasMaxLength(20).IsRequired();
            entity.HasOne(sprint => sprint.ProductBacklogItem)
                .WithMany(item => item.Sprints)
                .HasForeignKey(sprint => sprint.ProductBacklogItemId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(sprint => sprint.Status)
                .HasDatabaseName("IX_pano_scrum_sprint_Status");
            entity.HasIndex(sprint => sprint.ProductBacklogItemId)
                .HasDatabaseName("IX_pano_scrum_sprint_ProductBacklogItem");
        });

        modelBuilder.Entity<ScrumTask>(entity =>
        {
            entity.ToTable("pano_scrum_task", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_pano_scrum_task_Category",
                    "[Category] IS NULL OR [Category] IN (N'Backend', N'Change Management', N'Dashboard', N'Dokumentasi', N'Frontend', N'Hardware', N'QA', N'UR')");
                table.HasCheckConstraint(
                    "CK_pano_scrum_task_EstimatedHour",
                    "[EstimatedHour] IS NULL OR [EstimatedHour] >= 0");
            });
            entity.Property(task => task.Title).HasMaxLength(250).IsRequired();
            entity.Property(task => task.Owner).HasMaxLength(150);
            entity.Property(task => task.Category).HasMaxLength(30);
            entity.Property(task => task.Priority).HasMaxLength(20).IsRequired();
            entity.Property(task => task.Status).HasMaxLength(30).IsRequired();
            entity.Property(task => task.EstimatedHour).HasPrecision(8, 2);
            entity.Property(task => task.Notes).HasColumnType("nvarchar(max)");
            entity.HasOne(task => task.Sprint)
                .WithMany(sprint => sprint.Tasks)
                .HasForeignKey(task => task.SprintId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(task => new { task.SprintId, task.Status })
                .HasDatabaseName("IX_pano_scrum_task_Sprint_Status");
        });

        modelBuilder.Entity<ScrumBlocker>(entity =>
        {
            entity.ToTable("pano_scrum_blocker", "dbo");
            entity.Property(blocker => blocker.Title).HasMaxLength(250).IsRequired();
            entity.Property(blocker => blocker.Detail).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(blocker => blocker.Owner).HasMaxLength(150);
            entity.Property(blocker => blocker.NextStep).HasColumnType("nvarchar(max)").IsRequired();
            entity.HasOne(blocker => blocker.Sprint)
                .WithMany(sprint => sprint.Blockers)
                .HasForeignKey(blocker => blocker.SprintId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(blocker => new { blocker.SprintId, blocker.IsResolved })
                .HasDatabaseName("IX_pano_scrum_blocker_Sprint_Resolved");
        });

        modelBuilder.Entity<ScrumProductBacklogItem>(entity =>
        {
            entity.ToTable("pano_scrum_product_backlog_item", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_pano_scrum_product_backlog_item_TargetSprint",
                    "[TargetSprint] IS NULL OR [TargetSprint] >= 1");
                table.HasCheckConstraint(
                    "CK_pano_scrum_product_backlog_item_Initiative",
                    "[Initiative] IN (N'SMARE', N'OMP', N'OPA', N'MH02', N'OBSMS', N'MIR', N'CAS', N'TRANSMAN', N'IFLASH', N'H2D', N'RDOZER', N'DTWIN', N'CCTV', N'COMPVIS')");
            });
            entity.Property(item => item.Module).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Initiative)
                .HasMaxLength(20)
                .HasDefaultValue(ScrumInitiative.SmartRefueling)
                .IsRequired();
            entity.HasIndex(item => new { item.Initiative, item.InitiativeNumber })
                .IsUnique()
                .HasDatabaseName("UX_pano_scrum_product_backlog_item_Initiative_Number");
            entity.Property(item => item.Summary).HasMaxLength(250).IsRequired();
            entity.Property(item => item.AcceptanceCriteria).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(item => item.Priority).HasMaxLength(20).IsRequired();
            entity.Property(item => item.Status).HasMaxLength(30).IsRequired();
            entity.Property(item => item.DefinitionOfDone).HasColumnType("nvarchar(max)").IsRequired();
            entity.Property(item => item.CreatedAt)
                .HasColumnType("datetime2(0)")
                .HasDefaultValueSql("SYSDATETIME()");
            entity.HasMany(item => item.Images)
                .WithOne(image => image.ProductBacklogItem)
                .HasForeignKey(image => image.ProductBacklogItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ScrumProductBacklogItemImage>(entity =>
        {
            entity.ToTable("pano_scrum_product_backlog_item_image", "dbo");
            entity.Property(image => image.FileName).HasMaxLength(100).IsRequired();
            entity.Property(image => image.ContentType).HasMaxLength(50).IsRequired();
            entity.HasIndex(image => image.ProductBacklogItemId)
                .HasDatabaseName("IX_pano_scrum_product_backlog_item_image_PBI");
        });

        modelBuilder.Entity<SopEvaluationDocument>(entity =>
        {
            entity.ToTable("pano_sop_evaluasi_dokumen", "dbo");
            entity.Property(document => document.Title)
                .HasMaxLength(250)
                .IsRequired();
            entity.Property(document => document.DocumentNumber).HasMaxLength(100);
            entity.Property(document => document.Revision).HasMaxLength(50);
            entity.Property(document => document.EvidenceUrl).HasMaxLength(1000);
            entity.HasOne(document => document.Evaluation)
                .WithMany(evaluation => evaluation.Documents)
                .HasForeignKey(document => document.SopEvaluationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(document => document.SopEvaluationId)
                .HasDatabaseName("IX_pano_sop_evaluasi_dokumen_EvaluationId");
        });

        modelBuilder.Entity<SopEvaluationChildDocument>(entity =>
        {
            entity.ToTable("pano_sop_evaluasi_dokumen_anak", "dbo", table =>
                table.HasCheckConstraint(
                    "CK_pano_sop_evaluasi_dokumen_anak_Type",
                    "[DocumentType] IN (N'INK', N'STD')"));
            entity.Property(document => document.DocumentType)
                .HasMaxLength(3)
                .IsRequired();
            entity.Property(document => document.Title)
                .HasMaxLength(250)
                .IsRequired();
            entity.Property(document => document.DocumentNumber).HasMaxLength(100);
            entity.Property(document => document.Revision).HasMaxLength(50);
            entity.Property(document => document.EvidenceUrl).HasMaxLength(1000);
            entity.HasOne(document => document.ParentDocument)
                .WithMany(parent => parent.Children)
                .HasForeignKey(document => document.SopEvaluationDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(document => document.SopEvaluationDocumentId)
                .HasDatabaseName("IX_pano_sop_evaluasi_dokumen_anak_ParentDocumentId");
        });
    }
}
