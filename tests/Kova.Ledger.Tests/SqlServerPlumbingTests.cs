using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Kova.Ledger.Tests;

public class SqlServerPlumbingTests : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04").Build();

    public Task InitializeAsync() => _sqlServer.StartAsync();

    public Task DisposeAsync() => _sqlServer.DisposeAsync().AsTask();

    [Fact]
    public async Task SqlServer_answers_a_query()
    {
        await using SqlConnection? connection = new(_sqlServer.GetConnectionString());
        await connection.OpenAsync();

        await using SqlCommand? command = new("SELECT 1", connection);
        object? result = await command.ExecuteScalarAsync();

        Assert.Equal(1, result);
    }
}
