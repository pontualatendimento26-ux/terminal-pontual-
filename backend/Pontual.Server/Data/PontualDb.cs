using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Pontual.Server.Data;

public sealed class PontualDb(DbContextOptions<PontualDb> options) : DbContext(options)
{
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<AdminSession> Sessions => Set<AdminSession>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<EnrollmentCode> EnrollmentCodes => Set<EnrollmentCode>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Alert> Alerts => Set<Alert>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<HistoryEntry> History => Set<HistoryEntry>();
    public DbSet<ObservedHost> ObservedHosts => Set<ObservedHost>();
    public DbSet<ChromeSite> ChromeSites => Set<ChromeSite>();
    public DbSet<ChromeDeviceSite> ChromeDeviceSites => Set<ChromeDeviceSite>();
    public DbSet<AppDecision> AppDecisions => Set<AppDecision>();
    public DbSet<DeviceApp> DeviceApps => Set<DeviceApp>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<AuditRecord> Audit => Set<AuditRecord>();
    public DbSet<TextSetting> TextSettings => Set<TextSetting>();
    public DbSet<AssistantScript> AssistantScripts => Set<AssistantScript>();
    public DbSet<AssistantProfile> AssistantProfiles => Set<AssistantProfile>();
    public DbSet<SavedText> SavedTexts => Set<SavedText>();
    public DbSet<AssistantMessage> AssistantMessages => Set<AssistantMessage>();
    public DbSet<KnowledgeLink> KnowledgeLinks => Set<KnowledgeLink>();
    public DbSet<KnowledgeSuggestion> KnowledgeSuggestions => Set<KnowledgeSuggestion>();
    public DbSet<AssistantFeedback> AssistantFeedback => Set<AssistantFeedback>();
    public DbSet<AttendantInsight> AttendantInsights => Set<AttendantInsight>();
    public DbSet<AttendantInsightSnapshot> AttendantInsightHistory => Set<AttendantInsightSnapshot>();
    public DbSet<ManualVersion> ManualVersions => Set<ManualVersion>();
    public DbSet<RhApiKey> RhApiKeys => Set<RhApiKey>();
    public DbSet<RhToken> RhTokens => Set<RhToken>();
    public DbSet<CrmOutcome> CrmOutcomes => Set<CrmOutcome>();
    public DbSet<AgreementSale> AgreementSales => Set<AgreementSale>();
    public DbSet<CommunicationExample> CommunicationExamples => Set<CommunicationExample>();
    public DbSet<FunnelType> FunnelTypes => Set<FunnelType>();
    public DbSet<FunnelGreeting> FunnelGreetings => Set<FunnelGreeting>();
    public DbSet<FunnelLead> FunnelLeads => Set<FunnelLead>();
    public DbSet<RhQuestion> RhQuestions => Set<RhQuestion>();
    public DbSet<RhClientPersona> RhPersonas => Set<RhClientPersona>();
    public DbSet<RhPersonaVersion> RhPersonaVersions => Set<RhPersonaVersion>();
    public DbSet<WhatsAppCapture> WhatsAppCaptures => Set<WhatsAppCapture>();
    public DbSet<CoverageReply> CoverageReplies => Set<CoverageReply>();
    public DbSet<ScreenRecording> ScreenRecordings => Set<ScreenRecording>();
    public DbSet<CrmEvent> CrmEvents => Set<CrmEvent>();
    public DbSet<CrmReply> CrmReplies => Set<CrmReply>();
    public DbSet<NexusConsulta> NexusConsultas => Set<NexusConsulta>();
    public DbSet<AssistantUsage> AssistantUsage => Set<AssistantUsage>();
    public DbSet<StickyNote> StickyNotes => Set<StickyNote>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // O SQLite devolve DateTime sem fuso; marcar como UTC faz o JSON sair com "Z".
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Admin>(e =>
        {
            e.HasIndex(a => a.Email).IsUnique();
            e.Property(a => a.Role).HasConversion<string>();
        });

        modelBuilder.Entity<AdminSession>().HasIndex(s => s.TokenHash).IsUnique();

        modelBuilder.Entity<Device>(e =>
        {
            e.HasIndex(d => d.TokenHash).IsUnique();
            e.Ignore(d => d.Label);
            e.Ignore(d => d.AppsInUse);
        });

        modelBuilder.Entity<EnrollmentCode>().HasIndex(c => c.CodeHash).IsUnique();

        modelBuilder.Entity<Item>(e =>
        {
            e.Ignore(i => i.ExtraHosts);
            e.Ignore(i => i.Audience);
            e.Ignore(i => i.Status);
        });

        modelBuilder.Entity<Alert>().HasIndex(a => a.DeviceId);

        modelBuilder.Entity<HistoryEntry>().HasIndex(h => new { h.DeviceId, h.At });

        modelBuilder.Entity<ObservedHost>().HasIndex(o => o.Host).IsUnique();

        modelBuilder.Entity<ChromeSite>().HasIndex(c => c.Host).IsUnique();

        modelBuilder.Entity<ChromeDeviceSite>().HasIndex(c => new { c.DeviceId, c.Host }).IsUnique();

        modelBuilder.Entity<AppDecision>().HasIndex(a => a.Exe).IsUnique();

        modelBuilder.Entity<DeviceApp>().HasIndex(a => new { a.DeviceId, a.Exe }).IsUnique();

        modelBuilder.Entity<Setting>().HasKey(s => s.Key);

        modelBuilder.Entity<TextSetting>().HasKey(s => s.Key);

        modelBuilder.Entity<AssistantProfile>(e =>
        {
            e.HasKey(p => p.DeviceId);
            e.Property(p => p.DeviceId).ValueGeneratedNever();
        });

        modelBuilder.Entity<AssistantMessage>().HasIndex(m => new { m.DeviceId, m.Id });

        modelBuilder.Entity<SavedText>().HasIndex(s => new { s.DeviceId, s.Keyword }).IsUnique();

        modelBuilder.Entity<AssistantUsage>().HasIndex(u => u.At);

        modelBuilder.Entity<StickyNote>().HasIndex(n => n.DeviceId);

        modelBuilder.Entity<ScreenRecording>(e =>
        {
            e.HasIndex(r => new { r.DeviceId, r.StartedAt });
            e.HasIndex(r => r.StartedAt);
        });

        modelBuilder.Entity<KnowledgeLink>().HasIndex(l => new { l.FromId, l.ToId }).IsUnique();

        modelBuilder.Entity<KnowledgeSuggestion>().HasIndex(s => s.Status);

        modelBuilder.Entity<AssistantFeedback>().HasIndex(f => new { f.DeviceId, f.MessageId }).IsUnique();

        modelBuilder.Entity<WhatsAppCapture>().HasIndex(c => new { c.DeviceId, c.Contact }).IsUnique();
        modelBuilder.Entity<CrmEvent>().HasIndex(e => new { e.ConversationId, e.Id });
        modelBuilder.Entity<NexusConsulta>(e =>
        {
            e.HasIndex(c => new { c.Cpf, c.Setor, c.CreatedAt });
            e.HasIndex(c => c.CreatedAt);
        });

        modelBuilder.Entity<CrmReply>(e =>
        {
            e.HasIndex(r => r.ConversationId);
            e.HasIndex(r => new { r.Status, r.CreatedAt });
        });

        modelBuilder.Entity<CoverageReply>(e =>
        {
            e.HasIndex(r => new { r.DeviceId, r.Status });
            e.HasIndex(r => new { r.DeviceId, r.Contact });
        });

        modelBuilder.Entity<RhApiKey>(e => e.HasIndex(k => k.KeyHash).IsUnique());
        modelBuilder.Entity<RhPersonaVersion>(e =>
        {
            e.HasKey(v => v.Number);
            e.Property(v => v.Number).ValueGeneratedNever();
        });
        modelBuilder.Entity<RhToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.IssuedAt);
        });

        modelBuilder.Entity<CrmOutcome>(e =>
        {
            e.HasKey(o => o.ConversationId);
            e.HasIndex(o => o.LastAt);
        });

        modelBuilder.Entity<FunnelGreeting>(e => e.HasIndex(g => new { g.TypeId, g.Attendant }).IsUnique());
        modelBuilder.Entity<FunnelLead>(e =>
        {
            e.HasIndex(l => l.ConversationId);
            e.HasIndex(l => l.Phone);
            e.HasIndex(l => l.MessageAt);
        });

        modelBuilder.Entity<CommunicationExample>(e =>
        {
            e.HasIndex(x => x.ReplyFromEventId).IsUnique();
            e.HasIndex(x => x.ConversationId);
        });

        modelBuilder.Entity<AgreementSale>(e =>
        {
            e.HasKey(o => o.ConversationId);
            e.HasIndex(o => o.WonAt);
        });

        modelBuilder.Entity<AttendantInsightSnapshot>(e =>
        {
            e.ToTable("AttendantInsightHistory");
            e.HasIndex(s => new { s.DeviceId, s.At });
        });

        modelBuilder.Entity<AttendantInsight>(e =>
        {
            e.HasKey(i => i.DeviceId);
            e.Property(i => i.DeviceId).ValueGeneratedNever();
        });

        modelBuilder.Entity<AuditRecord>(e =>
        {
            e.HasKey(a => a.Sequence);
            e.Property(a => a.Sequence).ValueGeneratedNever();
            e.Property(a => a.ActorType).HasConversion<string>();
            e.Ignore(a => a.OccurredAt);
        });
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
