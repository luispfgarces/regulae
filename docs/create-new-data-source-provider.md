In case you need to support other databases, you'll have to implement your own data source provider logic. You should implement `#!csharp IRulesDataSource` interface and use it on rules engine builder.

```csharp
public interface IRulesDataSource
{
    ValueTask CreateConditionAsync(string name, DataTypes dataType);

    ValueTask CreateRulesetAsync(string name);

    ValueTask<IReadOnlyDictionary<string, Condition>> GetConditionsAsync();

    ValueTask<IReadOnlyCollection<Rule>> GetRulesAsync(string ruleset, DateTime dateBegin, DateTime dateEnd);

    ValueTask<IReadOnlyCollection<Rule>> GetRulesByAsync(RulesFilterArgs rulesFilterArgs);

    ValueTask<IReadOnlyDictionary<string, Ruleset>> GetRulesetsAsync();

    ValueTask SaveRulesAsync(RulesBatch batch);
}
```

Adding or moving a rule usually changes the priority of others. `#!csharp SaveRulesAsync` receives all those changes in a single `#!csharp RulesBatch`:

- `RulesToAdd`: the new rules.
- `RulesToUpdate`: the updated rules, identified by name. Only `Active`, `DateEnd` and `Priority` may be different from the stored rule.
- `PriorityChanges`: every priority that changes, by rule name. It includes the ones of rules in `RulesToUpdate`.

Your provider manages its own transaction. Save all the changes or none of them, if your database is able to. If your database enforces unique priorities, apply all the priority changes in a single statement, then the updated rules, and then the new rules.

If a new priority is already used by a rule that is not in the batch, the ruleset was changed in the meantime, e.g. by another instance of your application. Throw a `#!csharp RulesConflictException`, and the rules engine reads the ruleset again and retries.

You'll have to map each condition type defined by you to a data type on your rules data source. The ones available are:

- Integer
- Decimal
- String
- Boolean

For your guidance, check the existing implementations:

- MongoDB: [MongoDbProviderRulesDataSource.cs](https://github.com/luispfgarces/regulae/blob/master/src/Regulae.Providers.MongoDb/MongoDbProviderRulesDataSource.cs)
- SQL Server: [SqlServerProviderRulesDataSource.cs](https://github.com/luispfgarces/regulae/blob/master/src/Regulae.Providers.SqlServer/SqlServerProviderRulesDataSource.cs)
