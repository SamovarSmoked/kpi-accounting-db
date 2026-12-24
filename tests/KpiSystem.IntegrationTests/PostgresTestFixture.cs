using Npgsql;
using Testcontainers.PostgreSql;

namespace KpiSystem.IntegrationTests;

[CollectionDefinition("Postgres")]
public sealed class PostgresCollection : ICollectionFixture<PostgresTestFixture>
{
}

public sealed class PostgresTestFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("kpi_system_test")
        .WithUsername("kpi_test")
        .WithPassword("kpi_test_pw")
        .Build();

    private string _seedSql = string.Empty;

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var databaseDirectory = FindDbDirectory();
        var initSql = await File.ReadAllTextAsync(Path.Combine(databaseDirectory, "01_init.sql"));
        _seedSql = await File.ReadAllTextAsync(Path.Combine(databaseDirectory, "02_seed.sql"));

        await ExecuteSqlAsync(initSql);
        await ExecuteSqlAsync(_seedSql);
    }

    public async Task ResetToSeedAsync()
    {
        const string truncateSql = """
            TRUNCATE TABLE rework_queue, shop_downtime_logs, employee_shift_attendance, auxiliary_work_logs, auxiliary_task_catalog, sales_ledger, scan_events, pallets, product_routes, operations, workstation_types, employees, shifts, products
            RESTART IDENTITY CASCADE;
            """;

        await ExecuteSqlAsync(truncateSql);
        await ExecuteSqlAsync(_seedSql);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    private async Task ExecuteSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static string FindDbDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "db");
            if (Directory.Exists(candidate) && File.Exists(Path.Combine(candidate, "01_init.sql")))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate 'db' directory containing 01_init.sql.");
    }
}
