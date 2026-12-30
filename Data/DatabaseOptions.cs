using System.Text.Json;

namespace AutoCheckExpert.Data;

public enum DatabaseProviderType
{
    Sqlite,
    SqlServer
}

public sealed class DatabaseOptions
{
    public DatabaseProviderType Provider { get; init; } = DatabaseProviderType.Sqlite;
    public string SqlitePath { get; init; } = "";
    public string SqlServerConnectionString { get; init; } = "";

    public string ResolvedSqlitePath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SqlitePath))
                return SqlitePath;

            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoCheckExpert");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "autocheck.db");
        }
    }

    public string EffectiveConnectionString => Provider switch
    {
        DatabaseProviderType.SqlServer => SqlServerConnectionString,
        _ => $"Data Source={ResolvedSqlitePath};Foreign Keys=True"
    };

    public string DisplaySummary => Provider switch
    {
        DatabaseProviderType.SqlServer => "EF Core · SQL Server",
        _ => $"EF Core · SQLite ({Path.GetFileName(ResolvedSqlitePath)})"
    };

    public static DatabaseOptions Load(string? customSqlitePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customSqlitePath))
        {
            return new DatabaseOptions
            {
                Provider = DatabaseProviderType.Sqlite,
                SqlitePath = customSqlitePath
            };
        }

        string providerText = "Sqlite";
        string sqlitePath = "";
        string sqlServerConn = "Server=(localdb)\\MSSQLLocalDB;Database=AutoCheckExpertDb;Trusted_Connection=True;TrustServerCertificate=True;";

        var configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (File.Exists(configPath))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
                if (doc.RootElement.TryGetProperty("Database", out var dbSection))
                {
                    if (dbSection.TryGetProperty("Provider", out var p) && !string.IsNullOrWhiteSpace(p.GetString()))
                        providerText = p.GetString()!;
                    if (dbSection.TryGetProperty("SqlitePath", out var sp))
                        sqlitePath = sp.GetString() ?? "";
                    if (dbSection.TryGetProperty("SqlServerConnectionString", out var ss) && !string.IsNullOrWhiteSpace(ss.GetString()))
                        sqlServerConn = ss.GetString()!;
                }
            }
            catch
            {
                // Bozuk yapılandırma dosyası durumunda güvenli varsayılan SQLite ayarlarına düşülür.
            }
        }

        // Ortam değişkenleri ile geçersiz kılma desteği (API anahtarı veya bağlantı dizesi kaynak koda gömülmez)
        var envProvider = Environment.GetEnvironmentVariable("AUTOCHECK_DB_PROVIDER");
        if (!string.IsNullOrWhiteSpace(envProvider))
            providerText = envProvider;

        var envSqlServer = Environment.GetEnvironmentVariable("AUTOCHECK_SQLSERVER_CONN");
        if (!string.IsNullOrWhiteSpace(envSqlServer))
            sqlServerConn = envSqlServer;

        var provider = string.Equals(providerText.Trim(), "SqlServer", StringComparison.OrdinalIgnoreCase)
            ? DatabaseProviderType.SqlServer
            : DatabaseProviderType.Sqlite;

        return new DatabaseOptions
        {
            Provider = provider,
            SqlitePath = sqlitePath,
            SqlServerConnectionString = sqlServerConn
        };
    }
}
