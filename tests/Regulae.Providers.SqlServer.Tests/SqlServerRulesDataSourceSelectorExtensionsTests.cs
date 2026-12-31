namespace Regulae.Providers.SqlServer.Tests
{
    using System;
    using FluentAssertions;
    using Regulae.Providers.SqlServer;
    using Xunit;

    public class SqlServerRulesDataSourceSelectorExtensionsTests
    {
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void SetSqlServerDataSource_GivenNoConnectionString_ThrowsArgumentException(string? connectionString)
        {
            // Arrange
            var settings = new SqlServerProviderSettings { ConnectionString = connectionString };

            // Act
            var act = () => RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(settings);

            // Assert
            act.Should().Throw<ArgumentException>().WithMessage("Connection string*");
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("a]b")]
        [InlineData("a'b")]
        [InlineData("a b")]
        [InlineData("a\n")]
        public void SetSqlServerDataSource_GivenInvalidSchemaName_ThrowsArgumentException(string? schemaName)
        {
            // Arrange
            var settings = new SqlServerProviderSettings { ConnectionString = "Server=unused", SchemaName = schemaName! };

            // Act
            var act = () => RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(settings);

            // Assert
            act.Should().Throw<ArgumentException>().WithMessage("Schema name*");
        }

        [Fact]
        public void SetSqlServerDataSource_GivenNullSettings_ThrowsArgumentNullException()
        {
            // Act
            var act = () => RulesEngineBuilder.CreateRulesEngine().SetSqlServerDataSource(null!);

            // Assert
            act.Should().Throw<ArgumentNullException>().WithParameterName("sqlServerProviderSettings");
        }
    }
}
