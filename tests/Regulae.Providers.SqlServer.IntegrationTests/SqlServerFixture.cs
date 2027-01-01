namespace Regulae.Providers.SqlServer.IntegrationTests
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using DotNet.Testcontainers.Containers;
    using Microsoft.Data.SqlClient;
    using Regulae.Providers.SqlServer.Schema;
    using Testcontainers.MsSql;
    using Xunit;

    /// <summary>
    /// Starts one SQL Server container for all the tests. Set the SQL_SERVER_IMAGE environment
    /// variable to test with another version. Tests don't share data, because each one uses its
    /// own database schema.
    /// </summary>
    public sealed class SqlServerFixture : IAsyncLifetime
    {
        private const int MaxStarts = 3;

        private MsSqlContainer? container;

        public string ConnectionString { get; private set; } = string.Empty;

        /// <summary>
        /// Creates a data source with its own database schema, which has no data.
        /// </summary>
        public async Task<IRulesDataSource> CreateDataSourceAsync()
        {
            var settings = this.NewSettings();
            var nameLimits = await new SqlServerSchemaManager(settings.ConnectionString!, settings.SchemaName)
                .InitializeAsync(SchemaManagement.CreateOrUpgrade);
            return new SqlServerProviderRulesDataSource(settings.ConnectionString!, settings.SchemaName, nameLimits);
        }

        public async Task DisposeAsync()
        {
            if (this.container is not null)
            {
                await this.container.DisposeAsync();
            }
        }

        public async Task ExecuteAsync(string sql)
        {
            await using var connection = new SqlConnection(this.ConnectionString);
            await connection.OpenAsync();
            await using var command = new SqlCommand(sql, connection);
            _ = await command.ExecuteNonQueryAsync();
        }

        /// <summary>
        /// Reads the names and the Created and Updated columns of all the rows of a table.
        /// </summary>
        public async Task<Dictionary<string, (DateTime Created, DateTime Updated)>> GetTimestampsAsync(string schemaName, string table)
        {
            await using var connection = new SqlConnection(this.ConnectionString);
            await connection.OpenAsync();
            await using var command = new SqlCommand($"SELECT [Name], [Created], [Updated] FROM [{schemaName}].[{table}];", connection);
            await using var reader = await command.ExecuteReaderAsync();
            var timestamps = new Dictionary<string, (DateTime Created, DateTime Updated)>(StringComparer.Ordinal);
            while (await reader.ReadAsync())
            {
                timestamps.Add(reader.GetString(0), (reader.GetDateTime(1), reader.GetDateTime(2)));
            }

            return timestamps;
        }

        public async Task InitializeAsync()
        {
            var image = Environment.GetEnvironmentVariable("SQL_SERVER_IMAGE") ?? "mcr.microsoft.com/mssql/server:2025-latest";

            // SQL Server 2025 sometimes crashes while its container starts, before any test runs.
            for (var start = 1; this.container is null; start++)
            {
                var newContainer = new MsSqlBuilder(image).Build();
                try
                {
                    await newContainer.StartAsync();
                    this.container = newContainer;
                }
                catch (ContainerNotRunningException) when (start < MaxStarts)
                {
                    await newContainer.DisposeAsync();
                }
            }

            this.ConnectionString = this.container.GetConnectionString();
        }

        public SqlServerProviderSettings NewSettings(SchemaManagement schemaManagement = SchemaManagement.CreateOrUpgrade) => new()
        {
            ConnectionString = this.ConnectionString,
            SchemaName = $"test_{Guid.NewGuid():N}",
            SchemaManagement = schemaManagement,
        };
    }

    [CollectionDefinition(Name)]
    public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
    {
        public const string Name = "SQL Server";
    }
}
