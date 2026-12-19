namespace Regulae.Providers.MongoDb
{
    using MongoDB.Bson;

    /// <summary>
    /// The settings for usage of Mongo DB as rules data source.
    /// </summary>
    public sealed class MongoDbProviderSettings
    {
        private const string DefaultConditionsCollectionName = "conditions";
        private const string DefaultRulesCollectionName = "rules";
        private const string DefaultRulesetsCollectionName = "rulesets";

        /// <summary>
        /// Initializes a new instance of the <see cref="MongoDbProviderSettings"/> class.
        /// </summary>
        public MongoDbProviderSettings()
        {
            this.ConditionsCollectionName = DefaultConditionsCollectionName;
            this.GuidRepresentation = GuidRepresentation.CSharpLegacy;
            this.RulesCollectionName = DefaultRulesCollectionName;
            this.RulesetsCollectionName = DefaultRulesetsCollectionName;
        }

        /// <summary>
        /// Gets or sets the name of the conditions collection.
        /// </summary>
        /// <value>The name of the conditions collection.</value>
        public string ConditionsCollectionName { get; set; }

        /// <summary>
        /// Gets or sets the name of the database.
        /// </summary>
        /// <value>The name of the database.</value>
        public string DatabaseName { get; set; }

        /// <summary>
        /// Gets or sets the representation used to store <see cref="System.Guid"/> values on
        /// Regulae documents (ids and <see cref="System.Guid"/> values on rules content).
        /// Defaults to <see cref="GuidRepresentation.CSharpLegacy"/>, the representation used by
        /// previous versions of this provider.
        /// </summary>
        /// <remarks>
        /// This setting only applies to Regulae documents, and does not change the MongoDB driver
        /// Guid serialization for the rest of the application. Since Regulae serialization
        /// mappings are registered once per process, the value used on the first Mongo DB data
        /// source configured is the one applied.
        /// </remarks>
        /// <value>The Guid representation.</value>
        public GuidRepresentation GuidRepresentation { get; set; }

        /// <summary>
        /// Gets or sets the name of the rules collection.
        /// </summary>
        /// <value>The name of the rules collection.</value>
        public string RulesCollectionName { get; set; }

        /// <summary>
        /// Gets or sets the name of the rulesets collection.
        /// </summary>
        /// <value>The name of the rulesets collection.</value>
        public string RulesetsCollectionName { get; set; }
    }
}