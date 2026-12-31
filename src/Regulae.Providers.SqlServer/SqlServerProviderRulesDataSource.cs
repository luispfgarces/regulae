namespace Regulae.Providers.SqlServer
{
    using System;
    using System.Collections.Generic;
    using System.Data;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Microsoft.Data.SqlClient;
    using Regulae.Providers.SqlServer.Schema;
    using Regulae.Providers.SqlServer.Serialization;
    using Regulae.Serialization;
    using Rule = Regulae.Rule; // System.Data has a Rule too.

    internal sealed class SqlServerProviderRulesDataSource : IRulesDataSource
    {
        private const int DuplicateKeyInConstraint = 2627;
        private const int DuplicateKeyInIndex = 2601;
        private const int NameParameterSize = 4000;

        private readonly string connectionString;
        private readonly JsonContentSerializer contentSerializer = new();
        private readonly NameLimits nameLimits;
        private readonly string schemaName;

        public SqlServerProviderRulesDataSource(string connectionString, string schemaName, NameLimits nameLimits)
        {
            this.connectionString = connectionString;
            this.schemaName = schemaName;
            this.nameLimits = nameLimits;
        }

        public async ValueTask CreateConditionAsync(string name, DataTypes dataType)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            this.nameLimits.EnsureConditionFits(name);

            using var connection = await this.OpenConnectionAsync().ConfigureAwait(false);
            using var command = new SqlCommand(
                $"INSERT INTO [{this.schemaName}].[Conditions] ([Name], [DataType], [Created], [Updated]) VALUES (@Name, @DataType, @Now, @Now);", connection);
            AddName(command, "@Name", name);
            command.Parameters.Add("@DataType", SqlDbType.VarChar, 20).Value = dataType.ToString();
            AddDate(command, "@Now", DateTime.UtcNow);

            try
            {
                _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            catch (SqlException exception) when (IsDuplicateKey(exception))
            {
                throw new InvalidOperationException($"The condition '{name}' already exists.", exception);
            }
        }

        public async ValueTask CreateRulesetAsync(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            this.nameLimits.EnsureRulesetFits(name);

            using var connection = await this.OpenConnectionAsync().ConfigureAwait(false);
            using var command = new SqlCommand(
                $"INSERT INTO [{this.schemaName}].[Rulesets] ([Name], [Created], [Updated]) VALUES (@Name, @Now, @Now);", connection);
            AddName(command, "@Name", name);
            AddDate(command, "@Now", DateTime.UtcNow);

            try
            {
                _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            catch (SqlException exception) when (IsDuplicateKey(exception))
            {
                throw new InvalidOperationException($"The ruleset '{name}' already exists.", exception);
            }
        }

        public async ValueTask<IReadOnlyDictionary<string, Condition>> GetConditionsAsync()
        {
            using var connection = await this.OpenConnectionAsync().ConfigureAwait(false);
            using var command = new SqlCommand($"SELECT [Name], [Created], [DataType] FROM [{this.schemaName}].[Conditions];", connection);
            using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            var conditions = new Dictionary<string, Condition>(StringComparer.Ordinal);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var name = reader.GetString(0);
                conditions.Add(name, new Condition(name, GetDate(reader, 1), Enum.Parse<DataTypes>(reader.GetString(2))));
            }

            return conditions;
        }

        public ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(string ruleset, DateTime dateBegin, DateTime dateEnd)
            => this.GetRulesAsync(
                "s.[Name] = @Ruleset AND r.[DateBegin] <= @DateEnd AND (r.[DateEnd] IS NULL OR r.[DateEnd] > @DateBegin)",
                command =>
                {
                    AddName(command, "@Ruleset", ruleset);
                    AddDate(command, "@DateBegin", dateBegin);
                    AddDate(command, "@DateEnd", dateEnd);
                });

        public ValueTask<IReadOnlyCollection<Rule>> GetRulesByAsync(RulesFilterArgs rulesFilterArgs)
        {
            ArgumentNullException.ThrowIfNull(rulesFilterArgs);

            var filters = new List<string>(3);
            if (rulesFilterArgs.Ruleset is not null)
            {
                filters.Add("s.[Name] = @Ruleset");
            }

            if (!string.IsNullOrWhiteSpace(rulesFilterArgs.Name))
            {
                filters.Add("r.[Name] = @Name");
            }

            if (rulesFilterArgs.Priority.HasValue)
            {
                filters.Add("r.[Priority] = @Priority");
            }

            return this.GetRulesAsync(
                filters.Count == 0 ? "1 = 1" : string.Join(" AND ", filters),
                command =>
                {
                    // Parameters that are not in the statement are ignored.
                    AddName(command, "@Ruleset", rulesFilterArgs.Ruleset);
                    AddName(command, "@Name", rulesFilterArgs.Name);
                    command.Parameters.Add("@Priority", SqlDbType.Int).Value = (object?)rulesFilterArgs.Priority ?? DBNull.Value;
                });
        }

        public async ValueTask<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync()
        {
            using var connection = await this.OpenConnectionAsync().ConfigureAwait(false);
            using var command = new SqlCommand($"SELECT [Name], [Created] FROM [{this.schemaName}].[Rulesets];", connection);
            using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            var rulesets = new Dictionary<string, Ruleset>(StringComparer.Ordinal);
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                var name = reader.GetString(0);
                rulesets.Add(name, new Ruleset(name, GetDate(reader, 1)));
            }

            return rulesets;
        }

        public async ValueTask SaveRulesAsync(RulesBatch batch)
        {
            ArgumentNullException.ThrowIfNull(batch);

            foreach (var rule in batch.RulesToAdd)
            {
                this.nameLimits.EnsureRuleFits(rule.Name);
            }

            using var connection = await this.OpenConnectionAsync().ConfigureAwait(false);

            // Disposing the transaction before it is committed undoes all the changes.
            using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted).ConfigureAwait(false);
            try
            {
                var rulesetId = await this.LockRulesetAsync(transaction, batch.Ruleset).ConfigureAwait(false);

                var now = DateTime.UtcNow;

                if (batch.PriorityChanges.Count > 0)
                {
                    await this.ChangePrioritiesAsync(transaction, rulesetId, batch, now).ConfigureAwait(false);
                }

                foreach (var rule in batch.RulesToUpdate)
                {
                    await this.UpdateRuleAsync(transaction, rulesetId, rule, now).ConfigureAwait(false);
                }

                foreach (var rule in batch.RulesToAdd)
                {
                    await this.AddRuleAsync(transaction, rulesetId, rule, now).ConfigureAwait(false);
                }

                await transaction.CommitAsync().ConfigureAwait(false);
            }
            catch (SqlException exception) when (IsDuplicateKey(exception) && exception.Message.Contains("UQ_Rules_Priority", StringComparison.Ordinal))
            {
                throw new RulesConflictException($"The priorities of ruleset '{batch.Ruleset}' were changed in the meantime.", exception);
            }
        }

        private static void AddDate(SqlCommand command, string parameterName, DateTime? value)
            => command.Parameters.Add(parameterName, SqlDbType.DateTime2).Value = (object?)value?.ToUniversalTime() ?? DBNull.Value;

        // A fixed size lets SQL Server reuse the same query plan for names of any length.
        private static void AddName(SqlCommand command, string parameterName, string? value)
            => command.Parameters.Add(parameterName, SqlDbType.NVarChar, NameParameterSize).Value = (object?)value ?? DBNull.Value;

        private static void AddText(SqlCommand command, string parameterName, string? value)
            => command.Parameters.Add(parameterName, SqlDbType.NVarChar, -1).Value = (object?)value ?? DBNull.Value;

        private static DateTime GetDate(SqlDataReader reader, int column)
            => DateTime.SpecifyKind(reader.GetDateTime(column), DateTimeKind.Utc);

        private static bool IsDuplicateKey(SqlException exception)
            => exception.Number is DuplicateKeyInConstraint or DuplicateKeyInIndex;

        private async Task AddRuleAsync(SqlTransaction transaction, int rulesetId, Rule rule, DateTime now)
        {
            using var command = CreateCommand(transaction, $"""
                INSERT INTO [{this.schemaName}].[Rules]
                    ([RulesetId], [Name], [DateBegin], [DateEnd], [Priority], [Active], [Content], [RootCondition], [Created], [Updated])
                VALUES (@RulesetId, @Name, @DateBegin, @DateEnd, @Priority, @Active, @Content, @RootCondition, @Now, @Now);
                """);
            command.Parameters.Add("@RulesetId", SqlDbType.Int).Value = rulesetId;
            AddDate(command, "@Now", now);
            AddName(command, "@Name", rule.Name);
            AddDate(command, "@DateBegin", rule.DateBegin);
            AddDate(command, "@DateEnd", rule.DateEnd);
            command.Parameters.Add("@Priority", SqlDbType.Int).Value = rule.Priority;
            command.Parameters.Add("@Active", SqlDbType.Bit).Value = rule.Active;
            AddText(command, "@Content", (string)this.contentSerializer.Serialize(rule.ContentContainer.GetContentAs<object>()));
            AddText(command, "@RootCondition", rule.RootCondition is null ? null : ConditionNodeJsonSerializer.Serialize(rule.RootCondition));

            try
            {
                _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
            catch (SqlException exception) when (IsDuplicateKey(exception) && exception.Message.Contains("UQ_Rules_Name", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The rule '{rule.Name}' already exists in ruleset '{rule.Ruleset}'.", exception);
            }
        }

        private async Task ChangePrioritiesAsync(SqlTransaction transaction, int rulesetId, RulesBatch batch, DateTime now)
        {
            // Uniqueness is checked at the end of the statement, so rules can swap priorities.
            using var command = CreateCommand(transaction, $"""
                UPDATE r
                SET r.[Priority] = c.[Priority], r.[Updated] = @Now
                FROM [{this.schemaName}].[Rules] r
                INNER JOIN OPENJSON(@PriorityChanges) WITH ([Name] nvarchar(4000) '$.Key', [Priority] int '$.Value') c
                    ON r.[Name] = c.[Name] COLLATE Latin1_General_100_BIN2
                WHERE r.[RulesetId] = @RulesetId;
                """);
            command.Parameters.Add("@RulesetId", SqlDbType.Int).Value = rulesetId;
            AddDate(command, "@Now", now);
            AddText(command, "@PriorityChanges", JsonSerializer.Serialize(batch.PriorityChanges.ToArray(), JsonValues.SerializerOptions));

            if (await command.ExecuteNonQueryAsync().ConfigureAwait(false) != batch.PriorityChanges.Count)
            {
                throw new InvalidOperationException(
                    $"Some of these rules do not exist in ruleset '{batch.Ruleset}', no update can be done: {string.Join(", ", batch.PriorityChanges.Keys)}.");
            }
        }

        private static SqlCommand CreateCommand(SqlTransaction transaction, string sql) => new(sql, transaction.Connection, transaction);

        private async ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(string filter, Action<SqlCommand> addParameters)
        {
            using var connection = await this.OpenConnectionAsync().ConfigureAwait(false);

            // The ruleset is locked first and until all its rules are read. As changes lock it too,
            // rules are never read in the middle of a change of priorities.
            using var command = new SqlCommand(
                $"""
                SELECT s.[Name], r.[Name], r.[DateBegin], r.[DateEnd], r.[Priority], r.[Active], r.[Content], r.[RootCondition]
                FROM [{this.schemaName}].[Rulesets] s WITH (HOLDLOCK)
                INNER JOIN [{this.schemaName}].[Rules] r ON r.[RulesetId] = s.[Id]
                WHERE {filter}
                OPTION (FORCE ORDER);
                """,
                connection);
            addParameters(command);

            using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
            var rules = new List<Rule>();
            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                rules.Add(this.ReadRule(reader));
            }

            rules.Sort((x, y) => x.Priority.CompareTo(y.Priority));
            return rules;
        }

        private async Task<int> LockRulesetAsync(SqlTransaction transaction, string ruleset)
        {
            using var command = CreateCommand(
                transaction, $"SELECT [Id] FROM [{this.schemaName}].[Rulesets] WITH (XLOCK, HOLDLOCK) WHERE [Name] = @Name;");
            AddName(command, "@Name", ruleset);

            return await command.ExecuteScalarAsync().ConfigureAwait(false) as int?
                ?? throw new InvalidOperationException($"A ruleset with name '{ruleset}' does not exist.");
        }

        private async Task<SqlConnection> OpenConnectionAsync()
        {
            var connection = new SqlConnection(this.connectionString);
            try
            {
                await connection.OpenAsync().ConfigureAwait(false);
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        private Rule ReadRule(SqlDataReader reader)
        {
            var ruleset = reader.GetString(0);
            return new Rule(
                reader.GetString(1),
                ruleset,
                GetDate(reader, 2),
                reader.IsDBNull(3) ? null : GetDate(reader, 3),
                new SerializedContentContainer(ruleset, reader.GetString(6), this.contentSerializer))
            {
                Active = reader.GetBoolean(5),
                Priority = reader.GetInt32(4),
                RootCondition = reader.IsDBNull(7) ? null : ConditionNodeJsonSerializer.Deserialize(reader.GetString(7)),
            };
        }

        private async Task UpdateRuleAsync(SqlTransaction transaction, int rulesetId, Rule rule, DateTime now)
        {
            // The new priority, if any, is one of the priority changes.
            using var command = CreateCommand(
                transaction,
                $"UPDATE [{this.schemaName}].[Rules] SET [DateEnd] = @DateEnd, [Active] = @Active, [Updated] = @Now " +
                "WHERE [RulesetId] = @RulesetId AND [Name] = @Name;");
            command.Parameters.Add("@RulesetId", SqlDbType.Int).Value = rulesetId;
            AddDate(command, "@Now", now);
            AddName(command, "@Name", rule.Name);
            AddDate(command, "@DateEnd", rule.DateEnd);
            command.Parameters.Add("@Active", SqlDbType.Bit).Value = rule.Active;

            if (await command.ExecuteNonQueryAsync().ConfigureAwait(false) == 0)
            {
                throw new InvalidOperationException($"Rule with name '{rule.Name}' does not exist, no update can be done.");
            }
        }
    }
}
