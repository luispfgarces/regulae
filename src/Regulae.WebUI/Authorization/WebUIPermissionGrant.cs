namespace Regulae.WebUI.Authorization
{
    using System.Collections.Generic;

    /// <summary>
    /// Grants a set of actions on some instances and rulesets to the users it applies to. A grant
    /// applies to exactly one kind of subject: a role, a user, a claim, every signed-in user, or
    /// anonymous visitors. A user's permissions are the union of every grant that applies to them.
    /// </summary>
    public sealed class WebUIPermissionGrant
    {
        /// <summary>
        /// Gets or sets the action names, such as <c>Rules.Match</c>, <c>Rules.ReadOnly</c> or <c>*</c>.
        /// </summary>
        public IList<string> Actions { get; set; } = new List<string>();

        /// <summary>
        /// Gets or sets a value indicating whether the grant applies to anonymous visitors.
        /// </summary>
        public bool Anonymous { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the grant applies to every signed-in user.
        /// </summary>
        public bool Authenticated { get; set; }

        /// <summary>
        /// Gets or sets the claim a user must have for the grant to apply.
        /// </summary>
        public WebUIClaimRequirement Claim { get; set; }

        /// <summary>
        /// Gets or sets the instance names the grant covers. Names accept <c>*</c> wildcards; use
        /// <c>*</c> alone for every instance.
        /// </summary>
        public IList<string> Instances { get; set; } = new List<string>();

        /// <summary>
        /// Gets or sets the role a user must have for the grant to apply.
        /// </summary>
        public string Role { get; set; }

        /// <summary>
        /// Gets or sets the ruleset names the grant covers for ruleset scoped actions. Names accept
        /// <c>*</c> wildcards; use <c>*</c> alone for every ruleset. Instance scoped actions ignore it.
        /// </summary>
        public IList<string> Rulesets { get; set; } = new List<string>();

        /// <summary>
        /// Gets or sets the user name the grant applies to (compared ignoring case).
        /// </summary>
        public string User { get; set; }
    }
}
