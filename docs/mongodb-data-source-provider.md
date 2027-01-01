# MongoDB Data Source Provider

The MongoDB data source provider enables persistent storage of rules in a MongoDB database. It leverages the MongoDB C# driver's BSON deserialization capabilities for flexible content handling.

## Key Characteristics

- **Persistent Storage**: Rules survive application restarts and can be shared across instances.
- **Flexible Content**: Supports complex objects via BSON serialization.
- **Scalable**: Suitable for production environments with high rule volumes.
- **Transactions**: Adding or moving a rule changes several documents, which are saved in a single transaction on replica sets and sharded clusters. Standalone servers do not support transactions, so a failure there can leave only part of the changes saved, and two application instances changing the same ruleset at the same time can give two rules the same priority. Use a replica set if several application instances change rules.

## Basic Setup

For simple use cases:

```csharp
var mongoClient = new MongoClient("mongodb://localhost:27017");
var settings = new MongoDbProviderSettings
{
    DatabaseName = "rules-db",
    RulesCollectionName = "rules"
};

var rulesEngine = RulesEngineBuilder.CreateRulesEngine()
    .SetMongoDbDataSource(mongoClient, settings)
    .Build();
```

### Guid Representation

MongoDB C# driver 3.x no longer defines a default representation for `Guid` values. The provider sets it only for Regulae documents (ruleset and condition ids, and `Guid` values inside rule content), through the `GuidRepresentation` setting, without changing the driver's Guid settings for the rest of your application.

```csharp
var settings = new MongoDbProviderSettings
{
    DatabaseName = "rules-db",
    GuidRepresentation = GuidRepresentation.CSharpLegacy, // default
};
```

- Defaults to `GuidRepresentation.CSharpLegacy`, the representation used by previous provider versions, so existing data keeps working.
- `GuidRepresentation.Unspecified` is not allowed.
- Serialization mappings are registered once per process, so the representation of the first configured MongoDB data source applies to all of them.

### Dependency Injection

For DI-enabled applications, register the MongoDB client and the rules engine as singletons:

```csharp
services.AddSingleton<IMongoClient>(new MongoClient("mongodb://localhost:27017"));
services.AddSingleton<IRulesEngine>(serviceProvider => RulesEngineBuilder.CreateRulesEngine()
    .SetMongoDbDataSource(serviceProvider.GetRequiredService<IMongoClient>(), settings)
    .Build());
```

## Content Object Guidelines

When defining rule content for MongoDB storage:

- **Use Simple Properties**: Define get/set properties without behavior.
- **Parameterless Constructor**: Include a default constructor (can be protected/private).
- **Avoid Logic**: Keep content objects as pure data structures (anemic objects).

This ensures reliable serialization/deserialization and prevents loading issues.

## Usage Notes

- **Connection Management**: Handle MongoDB connection pooling and authentication appropriately.
- **Indexing**: Consider indexing on ruleset, dates, and frequently queried conditions for performance.
- **Migration**: Rules stored in MongoDB persist across deployments; plan for schema evolution (rule content).
- **Backup**: Implement regular backups for production rule data.

For development/testing, consider the [in-memory provider](in-memory-data-source-provider.md). To create custom providers, see [this guide](create-new-data-source-provider.md).
