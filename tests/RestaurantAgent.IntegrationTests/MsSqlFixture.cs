using Testcontainers.MsSql;

namespace RestaurantAgent.IntegrationTests;

public sealed class MsSqlFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public string CreateDatabaseConnectionString()
    {
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = $"t_{Guid.NewGuid():N}",
            TrustServerCertificate = true,
        };
        return builder.ConnectionString;
    }
}

[CollectionDefinition("db")]
public sealed class DbCollection : ICollectionFixture<MsSqlFixture>;
