using Kova.Ledger.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace Kova.Ledger.Tests.Common;

public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04").Build();

    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();

        await using KovaDbContext context = CreateContext();
        await context.Database.MigrateAsync();
        await KeepCustomerIdsApartFromAccountIdsAsync(context);
    }

    private static async Task KeepCustomerIdsApartFromAccountIdsAsync(KovaDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('Customers', RESEED, 1000000)");
    }

    public Task DisposeAsync() => _sqlServer.DisposeAsync().AsTask();

    public KovaDbContext CreateContext()
    {
        SqlConnectionStringBuilder connectionString = new(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "KovaLedgerTests",
            MaxPoolSize = 200,
        };

        DbContextOptions<KovaDbContext> options = new DbContextOptionsBuilder<KovaDbContext>()
            .UseSqlServer(connectionString.ConnectionString)
            .Options;

        return new KovaDbContext(options);
    }

    public async Task<TResult[]> RunAtOnceAsync<TInput, TResult>(List<TInput> inputs, Func<KovaDbContext, TInput, Task<TResult>> action)
    {
        List<KovaDbContext> contexts = [];
        try
        {
            for (int number = 0; number < inputs.Count; number++)
            {
                KovaDbContext context = CreateContext();
                contexts.Add(context);
                await context.Database.OpenConnectionAsync();
            }

            return await Task.WhenAll(inputs.Select((input, number) => action(contexts[number], input)));
        }
        finally
        {
            foreach (KovaDbContext context in contexts)
            {
                await context.DisposeAsync();
            }
        }
    }
}
