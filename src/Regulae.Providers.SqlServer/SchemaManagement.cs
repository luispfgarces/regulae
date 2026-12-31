namespace Regulae.Providers.SqlServer
{
    /// <summary>
    /// Defines what the SQL Server provider does with the database schema when the rules engine is built.
    /// </summary>
    public enum SchemaManagement
    {
        /// <summary>
        /// Creates the tables if they don't exist, and upgrades them if they are from an earlier version.
        /// </summary>
        CreateOrUpgrade = 0,

        /// <summary>
        /// Changes nothing, and fails if the tables don't exist or are from an earlier version. Use
        /// it when the application can't change the database schema, and the scripts are run by hand.
        /// </summary>
        ValidateOnly = 1,
    }
}
