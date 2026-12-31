namespace Regulae.Providers.SqlServer.IntegrationTests.Features.Providers
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;
    using FluentAssertions;
    using Regulae;
    using Regulae.Providers.SqlServer;
    using Xunit;

    [Collection(SqlServerCollection.Name)]
    public sealed class SqlServerSchemaTests
    {
        private readonly SqlServerFixture fixture;

        public SqlServerSchemaTests(SqlServerFixture fixture)
        {
            this.fixture = fixture;
        }

        [Fact]
        public async Task SetSqlServerDataSource_SchemaAlreadyCreated_KeepsData()
        {
            // Arrange
            var settings = this.fixture.NewSettings();
            await Build(settings).CreateRulesetAsync("Sales");

            // Act
            var rulesets = await Build(settings).GetRulesetsAsync();

            // Assert
            rulesets.Should().ContainSingle().Which.Key.Should().Be("Sales");
        }

        [Fact]
        public async Task SetSqlServerDataSource_ManyAtTheSameTime_CreateSchemaOnce()
        {
            // Arrange
            var settings = this.fixture.NewSettings();

            // Act
            var act = () => Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Build(settings))));

            // Assert
            await act.Should().NotThrowAsync();
        }

        [Fact]
        public void SetSqlServerDataSource_ValidateOnlyWithoutTables_ThrowsInvalidOperationException()
        {
            // Arrange
            var settings = this.fixture.NewSettings(SchemaManagement.ValidateOnly);

            // Act
            var act = () => Build(settings);

            // Assert
            act.Should().Throw<InvalidOperationException>().WithMessage($"*{settings.SchemaName}*version 0*0001-create-tables.sql*");
        }

        [Theory]
        [InlineData(SchemaManagement.ValidateOnly)]
        [InlineData(SchemaManagement.CreateOrUpgrade)]
        public async Task SetSqlServerDataSource_TailoredNameColumn_UsesItsSizeAsLimit(SchemaManagement schemaManagement)
        {
            // Arrange
            var settings = this.fixture.NewSettings();
            _ = Build(settings);
            await this.fixture.ExecuteAsync($@"
                ALTER TABLE [{settings.SchemaName}].[Rulesets] DROP CONSTRAINT UQ_Rulesets_Name;
                ALTER TABLE [{settings.SchemaName}].[Rulesets] ALTER COLUMN Name nvarchar(20) COLLATE Latin1_General_100_BIN2 NOT NULL;
                ALTER TABLE [{settings.SchemaName}].[Rulesets] ADD CONSTRAINT UQ_Rulesets_Name UNIQUE (Name);");
            settings.SchemaManagement = schemaManagement;

            // Act
            var rulesEngine = Build(settings);
            await rulesEngine.CreateRulesetAsync(new string('a', 20));
            var act = () => rulesEngine.CreateRulesetAsync(new string('a', 21));

            // Assert
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*21 characters*only fits 20*");
        }

        private static IRulesEngine Build(SqlServerProviderSettings settings)
            => RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(settings).Build();
    }
}
