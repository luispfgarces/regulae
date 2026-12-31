namespace Regulae.Providers.SqlServer.Schema
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Threading.Tasks;
    using Microsoft.Data.SqlClient;

    /// <summary>
    /// Creates, upgrades or checks the tables the provider needs. Each script upgrades the schema
    /// to the version its name begins with, and adds that version to the SchemaVersions table.
    /// </summary>
    internal sealed class SqlServerSchemaManager
    {
        private const int CommandTimeoutSeconds = 120;
        private const string SchemaNamePlaceholder = "$(SchemaName)";

        private static readonly (int Version, string Name)[] Scripts = Assembly.GetExecutingAssembly()
            .GetManifestResourceNames()
            .Where(n => n.EndsWith(".sql", StringComparison.Ordinal))
            .Select(n => (int.Parse(n.AsSpan(0, 4), provider: null), n))
            .Order()
            .ToArray();

        private readonly string connectionString;
        private readonly string schemaName;

        public SqlServerSchemaManager(string connectionString, string schemaName)
        {
            this.connectionString = connectionString;
            this.schemaName = schemaName;
        }

        public async Task<NameLimits> InitializeAsync(SchemaManagement schemaManagement)
        {
            using var connection = new SqlConnection(this.connectionString);
            await connection.OpenAsync().ConfigureAwait(false);

            var version = await this.GetVersionAsync(connection, transaction: null).ConfigureAwait(false);
            var pendingScripts = Scripts.Where(s => s.Version > version).ToArray();
            if (pendingScripts.Length > 0)
            {
                if (schemaManagement == SchemaManagement.ValidateOnly)
                {
                    throw new InvalidOperationException(
                        $"The database schema '{this.schemaName}' is at version {version}, but version {Scripts[^1].Version} is needed. " +
                        $"Run these scripts, or set {nameof(SchemaManagement)} to {nameof(SchemaManagement.CreateOrUpgrade)}: " +
                        $"{string.Join(", ", pendingScripts.Select(s => s.Name))}.");
                }

                await this.UpgradeAsync(connection).ConfigureAwait(false);
            }

            return await this.GetNameLimitsAsync(connection).ConfigureAwait(false);
        }

        private static async Task<string> ReadScriptAsync(string name)
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        private SqlCommand CreateCommand(SqlConnection connection, SqlTransaction? transaction, string sql)
            => new(sql.Replace(SchemaNamePlaceholder, this.schemaName, StringComparison.Ordinal), connection, transaction)
            {
                CommandTimeout = CommandTimeoutSeconds,
            };

        private async Task<NameLimits> GetNameLimitsAsync(SqlConnection connection)
        {
            // Columns of type nvarchar(max) have a length of -1.
            using var command = this.CreateCommand(connection, transaction: null, """
                SELECT TABLE_NAME, CHARACTER_MAXIMUM_LENGTH
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = N'$(SchemaName)' AND COLUMN_NAME = N'Name' AND TABLE_NAME IN (N'Rulesets', N'Conditions', N'Rules');
                """);
            using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
            var limits = new Dictionary<string, int>(StringComparer.Ordinal);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var length = reader.GetInt32(1);
                limits[reader.GetString(0)] = length < 0 ? int.MaxValue : length;
            }

            return new NameLimits(GetLimit("Rulesets"), GetLimit("Conditions"), GetLimit("Rules"));

            int GetLimit(string table) => limits.TryGetValue(table, out var limit)
                ? limit
                : throw new InvalidOperationException($"The table [{this.schemaName}].[{table}], or its Name column, does not exist.");
        }

        private async Task<int> GetVersionAsync(SqlConnection connection, SqlTransaction? transaction)
        {
            using var command = this.CreateCommand(connection, transaction, """
                IF OBJECT_ID(N'[$(SchemaName)].[SchemaVersions]', N'U') IS NULL
                    SELECT 0;
                ELSE
                    SELECT ISNULL(MAX([Version]), 0) FROM [$(SchemaName)].[SchemaVersions];
                """);
            return (int)(await command.ExecuteScalarAsync().ConfigureAwait(false))!;
        }

        private async Task UpgradeAsync(SqlConnection connection)
        {
            using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted).ConfigureAwait(false);

            // Only one application instance upgrades the schema. Others wait, and find it done.
            using (var lockCommand = this.CreateCommand(connection, transaction, """
                DECLARE @Result int;
                EXEC @Result = sp_getapplock @Resource = N'Regulae:$(SchemaName)', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 60000;
                IF @Result < 0 THROW 50000, N'Another process is still upgrading the Regulae database schema.', 1;
                """))
            {
                _ = await lockCommand.ExecuteNonQueryAsync().ConfigureAwait(false);
            }

            var version = await this.GetVersionAsync(connection, transaction).ConfigureAwait(false);

            // Scripts have their own transaction, for when they are run by hand. Here it is nested in
            // this one, so nothing is saved until this one is committed.
            foreach (var script in Scripts.Where(s => s.Version > version))
            {
                using var command = this.CreateCommand(connection, transaction, await ReadScriptAsync(script.Name).ConfigureAwait(false));
                _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }

            await transaction.CommitAsync().ConfigureAwait(false);
        }
    }
}
