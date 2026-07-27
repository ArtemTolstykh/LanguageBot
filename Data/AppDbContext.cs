using LanguageBot0._0.Entities;
using LanguageBot0._0.Models;
using Microsoft.EntityFrameworkCore;

namespace LanguageBot0._0.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<UserSettings> UserSettings => Set<UserSettings>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<ConversationSummary> ConversationSummaries => Set<ConversationSummary>();
    public DbSet<UserFact> UserFacts => Set<UserFact>();
    public DbSet<TokenUsageLog> TokenUsageLogs => Set<TokenUsageLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Явно указываем первичный ключ для 1:1 сущностей
        modelBuilder.Entity<UserSettings>()
            .HasKey(s => s.UserId);

        modelBuilder.Entity<ConversationSummary>()
            .HasKey(cs => cs.UserId);

        // 1:1 Связь User -> UserSettings
        modelBuilder.Entity<User>()
            .HasOne(u => u.Settings)
            .WithOne(s => s.User)
            .HasForeignKey<UserSettings>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // 1:1 Связь User -> ConversationSummary
        modelBuilder.Entity<User>()
            .HasOne(u => u.Summary)
            .WithOne(s => s.User)
            .HasForeignKey<ConversationSummary>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ИНДЕКСЫ ДЛЯ ОПТИМИЗАЦИИ СКОРОСТИ

        // Быстрая выборка последних N сообщений пользователя
        modelBuilder.Entity<ChatMessage>()
            .HasIndex(m => new { m.UserId, m.CreatedAt });

        // Быстрая выборка активных фактов
        modelBuilder.Entity<UserFact>()
            .HasIndex(f => new { f.UserId, f.IsActive });

        // Индекс для аналитики и Grafana по времени
        modelBuilder.Entity<TokenUsageLog>()
            .HasIndex(l => l.CreatedAt);
    }
}