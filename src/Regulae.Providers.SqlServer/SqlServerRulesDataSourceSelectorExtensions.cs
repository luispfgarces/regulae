namespace Regulae.Providers.SqlServer
{
    using System;
    using System.Text.RegularExpressions;
    using Regulae.Builder;
    using Regulae.Providers.SqlServer.Schema;

    /// <summary>
    /// Rules data source selector extensions from SQL Server provider.
    /// </summary>
    public static partial class SqlServerRulesDataSourceSelectorExtensions
    {
        /// <summary>
        /// Sets the rules engine data source from a SQL Server database.
        /// </summary>
        /// <param name="rulesDataSourceSelector">The rules data source selector.</param>
        /// <param name="sqlServerProviderSettings">The SQL Server provider settings.</param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException">
        /// rulesDataSourceSelector or sqlServerProviderSettings
        /// </exception>
        /// <exception cref="ArgumentException">
        /// The connection string is not set, or the schema name is not valid.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// The database schema is missing or outdated, and the settings don't allow to change it.
        /// </exception>
        public static IConfiguredRulesEngineBuilder SetSqlServerDataSource(
            this IRulesDataSourceSelector rulesDataSourceSelector,
            SqlServerProviderSettings sqlServerProviderSettings)
        {
            ArgumentNullException.ThrowIfNull(rulesDataSourceSelector);
            ArgumentNullException.ThrowIfNull(sqlServerProviderSettings);

            if (string.IsNullOrWhiteSpace(sqlServerProviderSettings.ConnectionString))
            {
                throw new ArgumentException("Connection string must be set.", nameof(sqlServerProviderSettings));
            }

            // The name can't be a parameter in SQL statements, so anything unusual is refused.
            if (sqlServerProviderSettings.SchemaName is null || !SchemaNameRegex().IsMatch(sqlServerProviderSettings.SchemaName))
            {
                throw new ArgumentException(
                    "Schema name must have between 1 and 128 letters, digits, underscores or hyphens.", nameof(sqlServerProviderSettings));
            }

            var schemaManager = new SqlServerSchemaManager(sqlServerProviderSettings.ConnectionString, sqlServerProviderSettings.SchemaName);
            var nameLimits = schemaManager.InitializeAsync(sqlServerProviderSettings.SchemaManagement).GetAwaiter().GetResult();

            return rulesDataSourceSelector.SetDataSource(new SqlServerProviderRulesDataSource(
                sqlServerProviderSettings.ConnectionString, sqlServerProviderSettings.SchemaName, nameLimits));
        }

        [GeneratedRegex(@"\A[\p{L}\p{Nd}_-]{1,128}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
        private static partial Regex SchemaNameRegex();
    }
}
