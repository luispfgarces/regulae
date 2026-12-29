namespace Regulae.Providers.MongoDb
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MongoDB.Bson;
    using MongoDB.Driver;
    using MongoDB.Driver.Core.Clusters;
    using MongoDB.Driver.Core.Servers;
    using Regulae;
    using Regulae.Providers.MongoDb.DataModel;

    internal sealed class MongoDbProviderRulesDataSource : IRulesDataSource
    {
        private readonly IMongoClient mongoClient;
        private readonly IMongoDatabase mongoDatabase;
        private readonly MongoDbProviderSettings mongoDbProviderSettings;
        private readonly IRuleFactory ruleFactory;

        public MongoDbProviderRulesDataSource(
            IMongoClient mongoClient,
            MongoDbProviderSettings mongoDbProviderSettings,
            IRuleFactory ruleFactory)
        {
            if (mongoClient is null)
            {
                throw new ArgumentNullException(nameof(mongoClient));
            }

            this.mongoDbProviderSettings = mongoDbProviderSettings ?? throw new ArgumentNullException(nameof(mongoDbProviderSettings));
            this.ruleFactory = ruleFactory ?? throw new ArgumentNullException(nameof(ruleFactory));
            this.mongoClient = mongoClient;
            this.mongoDatabase = mongoClient.GetDatabase(this.mongoDbProviderSettings.DatabaseName);
        }

        public async ValueTask CreateConditionAsync(string name, DataTypes dataType)
        {
            var conditionsCollection = this.mongoDatabase.GetCollection<ConditionDataModel>(this.mongoDbProviderSettings.ConditionsCollectionName);

            var conditionDataModel = new ConditionDataModel
            {
                Creation = DateTime.UtcNow,
                DataType = dataType.ToString(),
                Id = Guid.NewGuid(),
                Name = name,
            };

            await conditionsCollection.InsertOneAsync(conditionDataModel).ConfigureAwait(false);
        }

        public async ValueTask CreateRulesetAsync(string ruleset)
        {
            var rulesetsCollection = this.mongoDatabase.GetCollection<RulesetDataModel>(this.mongoDbProviderSettings.RulesetsCollectionName);

            var rulesetDataModel = new RulesetDataModel
            {
                Creation = DateTime.UtcNow,
                Id = Guid.NewGuid(),
                Name = ruleset,
            };

            await rulesetsCollection.InsertOneAsync(rulesetDataModel).ConfigureAwait(false);
        }

        public async ValueTask<IReadOnlyDictionary<string, Condition>> GetConditionsAsync()
        {
            var conditionsCollection = this.mongoDatabase.GetCollection<ConditionDataModel>(this.mongoDbProviderSettings.ConditionsCollectionName);

            var findAllFilterDefinition = FilterDefinition<ConditionDataModel>.Empty;

            var resultsCursor = await conditionsCollection.FindAsync(findAllFilterDefinition).ConfigureAwait(false);
            var conditions = new Dictionary<string, Condition>(StringComparer.Ordinal);
            while (await resultsCursor.MoveNextAsync().ConfigureAwait(false))
            {
                foreach (var conditionDataModel in resultsCursor.Current)
                {
                    conditions.Add(conditionDataModel.Name, new Condition(conditionDataModel.Name, conditionDataModel.Creation, Enum.Parse<DataTypes>(conditionDataModel.DataType)));
                }
            }

            return conditions;
        }

        public async ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(string ruleset, DateTime dateBegin, DateTime dateEnd)
        {
            var getRulesByRulesetAndDatesInterval =
                BuildFilterByRulesetAndDatesInterval(ruleset, dateBegin, dateEnd);

            return await this.GetRulesAsync(getRulesByRulesetAndDatesInterval).ConfigureAwait(false);
        }

        public ValueTask<IReadOnlyCollection<Rule>> GetRulesByAsync(RulesFilterArgs rulesFilterArgs)
        {
            if (rulesFilterArgs is null)
            {
                throw new ArgumentNullException(nameof(rulesFilterArgs));
            }

            var filterDefinition =
                BuildFilterFromRulesFilterArgs(rulesFilterArgs);

            return this.GetRulesAsync(filterDefinition);
        }

        public async ValueTask<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync()
        {
            var rulesetsCollection = this.mongoDatabase.GetCollection<RulesetDataModel>(this.mongoDbProviderSettings.RulesetsCollectionName);

            var findAllFilterDefinition = FilterDefinition<RulesetDataModel>.Empty;

            var resultsCursor = await rulesetsCollection.FindAsync(findAllFilterDefinition).ConfigureAwait(false);
            var rulesets = new Dictionary<string, Ruleset>(StringComparer.Ordinal);
            while (await resultsCursor.MoveNextAsync().ConfigureAwait(false))
            {
                foreach (var rulesetDataModel in resultsCursor.Current)
                {
                    rulesets.Add(rulesetDataModel.Name, new Ruleset(rulesetDataModel.Name, rulesetDataModel.Creation));
                }
            }

            return rulesets;
        }

        public async ValueTask SaveRulesAsync(RulesBatch batch)
        {
            ArgumentNullException.ThrowIfNull(batch);

            var writes = this.CreateWrites(batch);
            if (writes.Count == 0)
            {
                return;
            }

            var rulesCollection = this.mongoDatabase.GetCollection<RuleDataModel>(this.mongoDbProviderSettings.RulesCollectionName);

            var newPrioritiesInUseFilter = BuildNewPrioritiesInUseFilter(batch);

            // A single write is always atomic, so it only needs a transaction to check priorities.
            if ((writes.Count == 1 && newPrioritiesInUseFilter is null) || !SupportsTransactions(this.mongoClient.Cluster.Description))
            {
                if (newPrioritiesInUseFilter is not null)
                {
                    ThrowIfInUse(batch.Ruleset, await rulesCollection.Find(newPrioritiesInUseFilter).AnyAsync().ConfigureAwait(false));
                }

                _ = await rulesCollection.BulkWriteAsync(writes).ConfigureAwait(false);
                return;
            }

            // Transactions must read from the primary, whatever the client settings are.
            var transactionOptions = new TransactionOptions(readPreference: ReadPreference.Primary);
            using var session = await this.mongoClient.StartSessionAsync().ConfigureAwait(false);
            _ = await session.WithTransactionAsync(
                async (s, cancellationToken) =>
                {
                    if (newPrioritiesInUseFilter is not null)
                    {
                        await this.LockRulesetAsync(s, batch.Ruleset, cancellationToken).ConfigureAwait(false);
                        ThrowIfInUse(batch.Ruleset, await rulesCollection.Find(s, newPrioritiesInUseFilter).AnyAsync(cancellationToken).ConfigureAwait(false));
                    }

                    return await rulesCollection.BulkWriteAsync(s, writes, cancellationToken: cancellationToken).ConfigureAwait(false);
                },
                transactionOptions).ConfigureAwait(false);
        }

        /// <summary>
        /// Builds a filter for rules that already have one of the new priorities and keep it, which
        /// means the ruleset was changed after the batch was prepared.
        /// </summary>
        private static FilterDefinition<RuleDataModel>? BuildNewPrioritiesInUseFilter(RulesBatch batch)
        {
            var newPriorities = batch.PriorityChanges.Values.Concat(batch.RulesToAdd.Select(r => r.Priority)).ToArray();

            return newPriorities.Length == 0
                ? null
                : Builders<RuleDataModel>.Filter.And(
                    Builders<RuleDataModel>.Filter.Eq(x => x.Ruleset, batch.Ruleset),
                    Builders<RuleDataModel>.Filter.In(x => x.Priority, newPriorities),
                    Builders<RuleDataModel>.Filter.Nin(x => x.Name, batch.PriorityChanges.Keys));
        }

        private static void ThrowIfInUse(string ruleset, bool newPrioritiesInUse)
        {
            if (newPrioritiesInUse)
            {
                throw new RulesConflictException($"The priorities of ruleset '{ruleset}' were changed in the meantime.");
            }
        }

        /// <summary>
        /// Makes transactions that change priorities of the same ruleset conflict, so that MongoDB
        /// runs them one after the other. It uses its own collection, because earlier versions of
        /// this package can't read rulesets with an additional field.
        /// </summary>
        private async Task LockRulesetAsync(IClientSessionHandle session, string ruleset, CancellationToken cancellationToken)
        {
            var locksCollection = this.mongoDatabase.GetCollection<BsonDocument>($"{this.mongoDbProviderSettings.RulesCollectionName}_locks");

            _ = await locksCollection.UpdateOneAsync(
                session,
                Builders<BsonDocument>.Filter.Eq("_id", ruleset),
                Builders<BsonDocument>.Update.Inc("Changes", 1L),
                new UpdateOptions { IsUpsert = true },
                cancellationToken).ConfigureAwait(false);
        }

        private static FilterDefinition<RuleDataModel> BuildFilterByRulesetAndDatesInterval(string ruleset, DateTime dateBegin, DateTime dateEnd)
        {
            var rulesetFilter = Builders<RuleDataModel>.Filter.Eq(x => x.Ruleset, ruleset);

            var datesFilter = Builders<RuleDataModel>.Filter.And(
                Builders<RuleDataModel>.Filter.Lte(rule => rule.DateBegin, dateEnd),
                Builders<RuleDataModel>.Filter.Or(
                    Builders<RuleDataModel>.Filter.Gt(rule => rule.DateEnd, dateBegin),
                    Builders<RuleDataModel>.Filter.Eq(rule => rule.DateEnd, null))
                );

            return Builders<RuleDataModel>.Filter.And(rulesetFilter, datesFilter);
        }

        private static FilterDefinition<RuleDataModel> BuildFilterFromRulesFilterArgs(RulesFilterArgs rulesFilterArgs)
        {
            var filtersToApply = new List<FilterDefinition<RuleDataModel>>(3);

            if (!Equals(rulesFilterArgs.Ruleset, default(string)))
            {
                filtersToApply.Add(Builders<RuleDataModel>.Filter.Eq(x => x.Ruleset, rulesFilterArgs.Ruleset));
            }

            if (!string.IsNullOrWhiteSpace(rulesFilterArgs.Name))
            {
                filtersToApply.Add(Builders<RuleDataModel>.Filter.Eq(x => x.Name, rulesFilterArgs.Name));
            }

            if (rulesFilterArgs.Priority.HasValue)
            {
                filtersToApply.Add(Builders<RuleDataModel>.Filter.Eq(x => x.Priority, rulesFilterArgs.Priority.GetValueOrDefault()));
            }

            return filtersToApply.Any() ? Builders<RuleDataModel>.Filter.And(filtersToApply) : Builders<RuleDataModel>.Filter.Empty;
        }

        private static FilterDefinition<RuleDataModel> BuildFilterByRulesetAndName(string ruleset, string name)
            => Builders<RuleDataModel>.Filter.And(
                Builders<RuleDataModel>.Filter.Eq(x => x.Ruleset, ruleset),
                Builders<RuleDataModel>.Filter.Eq(x => x.Name, name));

        private static UpdateDefinition<RuleDataModel> BuildRuleUpdate(RuleDataModel ruleDataModel)
        {
            FieldDefinition<RuleDataModel, object> contentField = "Content";

            return Builders<RuleDataModel>.Update.Combine(
                Builders<RuleDataModel>.Update.Set(contentField, (object)ruleDataModel.Content),
                Builders<RuleDataModel>.Update.Set(r => r.DateBegin, ruleDataModel.DateBegin),
                Builders<RuleDataModel>.Update.Set(r => r.DateEnd, ruleDataModel.DateEnd),
                Builders<RuleDataModel>.Update.Set(r => r.Priority, ruleDataModel.Priority),
                Builders<RuleDataModel>.Update.Set(r => r.Active, ruleDataModel.Active),
                Builders<RuleDataModel>.Update.Set(r => r.RootCondition, ruleDataModel.RootCondition));
        }

        // With a direct connection to a member of a replica set, only the server tells it is part of one.
        private static bool SupportsTransactions(ClusterDescription clusterDescription)
            => clusterDescription.Type is ClusterType.ReplicaSet or ClusterType.Sharded or ClusterType.LoadBalanced
                || clusterDescription.Servers.Any(s => s.Type == ServerType.ReplicaSetPrimary);

        private List<WriteModel<RuleDataModel>> CreateWrites(RulesBatch batch)
        {
            var writes = new List<WriteModel<RuleDataModel>>(batch.PriorityChanges.Count + batch.RulesToUpdate.Count + batch.RulesToAdd.Count);
            var updatedRulesNames = batch.RulesToUpdate.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);

            // Without a transaction, a failed write does not undo the ones before it. New rules go
            // first, because a rule name already in use is the most likely failure.
            foreach (var rule in batch.RulesToAdd)
            {
                writes.Add(new InsertOneModel<RuleDataModel>(this.ruleFactory.CreateRule(rule)));
            }

            foreach (var (name, priority) in batch.PriorityChanges)
            {
                // Updated rules are saved with their new priority below.
                if (!updatedRulesNames.Contains(name))
                {
                    writes.Add(new UpdateOneModel<RuleDataModel>(
                        BuildFilterByRulesetAndName(batch.Ruleset, name),
                        Builders<RuleDataModel>.Update.Set(r => r.Priority, priority)));
                }
            }

            foreach (var rule in batch.RulesToUpdate)
            {
                writes.Add(new UpdateOneModel<RuleDataModel>(
                    BuildFilterByRulesetAndName(batch.Ruleset, rule.Name),
                    BuildRuleUpdate(this.ruleFactory.CreateRule(rule))));
            }

            return writes;
        }

        private async ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(FilterDefinition<RuleDataModel> getRulesByRulesetAndDatesInterval)
        {
            var rulesCollection = this.mongoDatabase.GetCollection<RuleDataModel>(this.mongoDbProviderSettings.RulesCollectionName);

            var filterOptions = new FindOptions<RuleDataModel>
            {
                Sort = Builders<RuleDataModel>.Sort.Ascending(x => x.Priority),
            };
            var fetchedRulesCursor = await rulesCollection.FindAsync(getRulesByRulesetAndDatesInterval, filterOptions).ConfigureAwait(false);

            var fetchedRules = await fetchedRulesCursor.ToListAsync().ConfigureAwait(false);

            // We won't use LINQ from this point onwards to avoid projected queries to database at a
            // later point. This approach assures the definitive realization of the query results
            // and does not produce side effects later on.
            var result = new Rule[fetchedRules.Count];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = this.ruleFactory.CreateRule(fetchedRules[i]);
            }

            return result;
        }
    }
}