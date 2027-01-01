# SQL Server Data Source Provider

The SQL Server data source provider keeps rules in a SQL Server database. It uses plain ADO.NET, with [Microsoft.Data.SqlClient](https://www.nuget.org/packages/Microsoft.Data.SqlClient) as its only dependency besides Regulae.

!!! note

    This provider will be available from version 2.0, in the `Regulae.Providers.SqlServer` package.

## Key Characteristics

- **Persistent Storage**: Rules survive application restarts and can be shared across instances.
- **Transactions**: Adding or moving a rule changes the priority of others. All those changes are saved in a single transaction, and rules are never read in the middle of them.
- **Multiple Instances**: Several application instances can change the same ruleset at the same time, and two rules never get the same priority.
- **Managed Schema**: The provider creates and upgrades its own tables, or leaves that to you.

SQL Server 2019 is the oldest version supported.

## Basic Setup

The database must already exist. The provider creates the tables in it when the rules engine is built:

```csharp
var settings = new SqlServerProviderSettings
{
    ConnectionString = "Server=localhost;Database=rules-db;Integrated Security=true;TrustServerCertificate=true",
};

var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
    .SetSqlServerDataSource(settings)
    .Build();
```

`TrustServerCertificate=true` is for development only. In production, use a server certificate that your application trusts.

| Setting | Default | Description |
| --- | --- | --- |
| `ConnectionString` | | The connection string of the database. Required. |
| `SchemaName` | `regulae` | The database schema that has the tables. Use different schemas to keep separate sets of rules in the same database. |
| `SchemaManagement` | `CreateOrUpgrade` | What to do with the tables when the rules engine is built. See [Database Schema](#database-schema). |

To sign in with Microsoft Entra ID, also add the [Microsoft.Data.SqlClient.Extensions.Azure](https://www.nuget.org/packages/Microsoft.Data.SqlClient.Extensions.Azure) package to your application.

## Database Schema

| Table | Contents |
| --- | --- |
| `Rulesets` | One row per ruleset. |
| `Conditions` | One row per condition, with its data type. |
| `Rules` | One row per rule. Its content and its conditions are saved as JSON. |
| `SchemaVersions` | The versions of the schema that were applied. |

`Rulesets`, `Conditions` and `Rules` have `Created` and `Updated` columns, in UTC. The provider sets them, so rows changed by hand with SQL keep the old `Updated` value.

### Creating and Upgrading the Tables

`SchemaManagement` has two options:

- `CreateOrUpgrade` creates the tables if they don't exist, and upgrades them if they are from an earlier version of the provider. If several application instances start at the same time, only one does it, and the others wait.
- `ValidateOnly` changes nothing. Building the rules engine fails if the tables are missing or outdated, and the error has the names of the scripts to run.

Use `ValidateOnly` if your application is not allowed to change the database schema. It then needs only these permissions:

```sql
GRANT SELECT, INSERT, UPDATE ON SCHEMA::[regulae] TO [my-application];
```

### Running the Scripts by Hand

The scripts are in the `scripts` folder of the NuGet package, and [in the repository](https://github.com/luispfgarces/regulae/tree/master/src/Regulae.Providers.SqlServer/Schema/Scripts). The file name of each one begins with the version it upgrades the schema to. Run the missing ones in order, for example with `sqlcmd`:

```shell
sqlcmd -S localhost -d rules-db -v SchemaName=regulae -i 0001-create-tables.sql
```

With other tools, replace `$(SchemaName)` in the script with the name of the schema.

### Tailoring the Scripts

You can change the scripts to your own needs before running them by hand. For example, names of rulesets and conditions can have up to 200 characters, and names of rules up to 500. To allow longer names of rules, change the size of the column:

```sql
CREATE TABLE [$(SchemaName)].[Rules] (
    ...
    [Name]          nvarchar(800) COLLATE Latin1_General_100_BIN2 NOT NULL,
```

The provider reads these sizes from the database when the rules engine is built. If a name does not fit, the error shows your own limit.

These limits and rules apply to any change:

- **Maximum Name Sizes**: Use up to 850 characters for rulesets and conditions, and up to 848 for rules. Longer names don't fit in an index key of SQL Server.
- **Names**: Keep the names of the tables, columns and constraints. The provider uses them in its queries, and to recognize errors.
- **Collation**: Keep `Latin1_General_100_BIN2` in the name columns. Regulae names are case-sensitive, and other collations can treat different names as the same.
- **Unique Constraints**: Keep all of them. They stop duplicate names, and stop two application instances from giving the same priority to different rules.
- **Versions**: Keep the `INSERT` into `SchemaVersions`, so that the provider knows that the script was run.

If the tables already exist, you can still increase the size of a name column. State the collation and `NOT NULL` again, otherwise SQL Server changes them:

```sql
ALTER TABLE [regulae].[Rules]
    ALTER COLUMN [Name] nvarchar(800) COLLATE Latin1_General_100_BIN2 NOT NULL;
```

Restart your application afterwards, so that the provider reads the new size.

## Content Object Guidelines

Rule content is saved as JSON, using `System.Text.Json`:

- **Use Public Properties**: Only public properties are saved, and they need a setter to be read back.
- **Parameterless Constructor**: Include a public one. Records and classes whose constructor parameters match their properties also work.
- **Nested Objects and Lists**: Both are supported, and so is content that is just a text, number, boolean, date or enum value.
- **Renaming**: Renaming a property or an enum value does not change the rules already saved, whose content still has the old name.

The .NET type is not saved. You give it when reading the content, e.g. with `#!csharp GetContentAs<MyContent>()`. Content read as `object` only has the types that exist in JSON, so dates and `Guid` values are returned as text.

## Usage Notes

- **Dates**: `datetime2` columns don't store a time zone, so dates are saved and returned in UTC. Local dates are converted. As usual in .NET, a date with no `DateTimeKind` is taken as local, so prefer dates in UTC.
- **Nested Conditions**: Groups of conditions can be nested up to 63 levels deep. Adding a deeper rule fails with an error.
- **Changing Rules with SQL**: Prefer changing rules with the rules engine, because the database does not check the JSON of contents and conditions against your conditions.
- **Caching**: If you use the in-memory cache, changes made by other application instances or with SQL are not seen until your application restarts, or changes a rule of the same ruleset itself.
- **Backup**: Implement regular backups for production rule data.

For development/testing, consider the [in-memory provider](in-memory-data-source-provider.md). To create custom providers, see [this guide](create-new-data-source-provider.md).
