namespace Regulae.WebUI.Authorization
{
    /// <summary>
    /// A claim a user must have for a <see cref="WebUIPermissionGrant"/> to apply.
    /// </summary>
    public sealed class WebUIClaimRequirement
    {
        /// <summary>
        /// Gets or sets the claim type, such as <c>groups</c>.
        /// </summary>
        public string Type { get; set; }

        /// <summary>
        /// Gets or sets the claim value, such as <c>pricing-team</c>.
        /// </summary>
        public string Value { get; set; }
    }
}
