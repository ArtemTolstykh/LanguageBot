using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LanguageBot0._0.Data;

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();

        // Передаем строку подключения локальной базы для консольных утилит EF Core
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=languagebot_db;Username=bot_user;Password=bot_password123");

        return new AppDbContext(optionsBuilder.Options);
    }
}