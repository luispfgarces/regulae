namespace Regulae.WebUI.Changes
{
    using System;
    using System.Collections.Generic;
    using System.Security.Claims;
    using Regulae.WebUI.Authorization;

    /// <summary>
    /// Describes an attempt to change something through the Web UI.
    /// </summary>
    public sealed class WebUIChangeContext
    {
        internal WebUIChangeContext()
        {
        }

        /// <summary>
        /// Gets the action attempted. Re-ordering rules is a <see cref="WebUIActions.RulesUpdate"/>.
        /// </summary>
        public WebUIActions Action { get; internal init; }

        /// <summary>
        /// Gets the state after the change. When the change was not saved, it is what the user tried to
        /// save. It is <c>null</c> when a ruleset is created, as it only has a name.
        /// </summary>
        public WebUIChangeState After { get; internal init; }

        /// <summary>
        /// Gets the state before the change, or <c>null</c> when something is created.
        /// </summary>
        public WebUIChangeState Before { get; internal init; }

        /// <summary>
        /// Gets the reasons why the change was rejected, when the outcome is <see
        /// cref="WebUIChangeOutcomes.Failed"/> or <see cref="WebUIChangeOutcomes.Denied"/>.
        /// </summary>
        public IReadOnlyList<OperationError> Errors { get; internal init; } = [];

        /// <summary>
        /// Gets the exception thrown, when the outcome is <see cref="WebUIChangeOutcomes.Error"/>.
        /// </summary>
        public Exception Exception { get; internal init; }

        /// <summary>
        /// Gets the rules engine instance name, as registered on the Web UI.
        /// </summary>
        public string Instance { get; internal init; }

        /// <summary>
        /// Gets the UTC date and time of the change.
        /// </summary>
        public DateTime OccurredAt { get; internal init; }

        /// <summary>
        /// Gets how the attempt ended.
        /// </summary>
        public WebUIChangeOutcomes Outcome { get; internal init; }

        /// <summary>
        /// Gets the ruleset name, or <c>null</c> when a condition is created.
        /// </summary>
        public string Ruleset { get; internal init; }

        /// <summary>
        /// Gets the user. Anonymous visitors have an unauthenticated identity.
        /// </summary>
        public ClaimsPrincipal User { get; internal init; }
    }
}
