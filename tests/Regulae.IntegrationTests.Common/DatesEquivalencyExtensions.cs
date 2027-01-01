namespace Regulae.IntegrationTests.Common
{
    using System;
    using FluentAssertions;
    using FluentAssertions.Equivalency;

    public static class DatesEquivalencyExtensions
    {
        /// <summary>
        /// Compares dates as points in time, because some data sources return local dates in UTC.
        /// </summary>
        public static EquivalencyAssertionOptions<T> ComparingDatesInUtc<T>(this EquivalencyAssertionOptions<T> options) => options
            .Using<DateTime>(c => c.Subject.ToUniversalTime().Should().Be(c.Expectation.ToUniversalTime()))
            .WhenTypeIs<DateTime>();
    }
}
