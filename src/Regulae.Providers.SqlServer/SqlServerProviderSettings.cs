namespace Regulae.Providers.SqlServer
{
    /// <summary>
    /// The SQL Server provider settings.
    /// </summary>
    public sealed class SqlServerProviderSettings
    {
        /// <summary>
        /// Gets or sets the connection string. The database must already exist.
        /// </summary>
        public string? ConnectionString { get; set; }

        /// <summary>
        /// Gets or sets what to do with the database schema when the rules engine is built. By
        /// default, it is created or upgraded.
        /// </summary>
        public SchemaManagement SchemaManagement { get; set; } = SchemaManagement.CreateOrUpgrade;

        /// <summary>
        /// Gets or sets the name of the schema that has the tables. It can only have letters,
        /// digits, underscores and hyphens. The default is "regulae".
        /// </summary>
        public string SchemaName { get; set; } = "regulae";
    }
}
