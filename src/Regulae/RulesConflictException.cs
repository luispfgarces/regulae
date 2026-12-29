namespace Regulae
{
    using System;

    /// <summary>
    /// Thrown by a data source when changes can't be saved because the ruleset was changed in the
    /// meantime, e.g. by another application instance. The rules engine reads the ruleset again and
    /// retries.
    /// </summary>
    public sealed class RulesConflictException : Exception
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="RulesConflictException"/> class.
        /// </summary>
        public RulesConflictException()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RulesConflictException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        public RulesConflictException(string message)
            : base(message)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="RulesConflictException"/> class.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <param name="innerException">The inner exception.</param>
        public RulesConflictException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
