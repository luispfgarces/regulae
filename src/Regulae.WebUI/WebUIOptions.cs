namespace Regulae.WebUI
{
    /// <summary>
    /// Options for the Rules Framework Web UI
    /// </summary>
    public sealed class WebUIOptions
    {
        /// <summary>
        /// Gets or sets a value indicating whether users can make changes on the Web UI, such as
        /// creating rulesets. Users also need permission for each change, but without configured
        /// permissions everyone has all of them. It is <c>false</c> by default.
        /// </summary>
        public bool AllowChanges { get; set; }

        /// <summary>
        /// Gets title to present on the Rules Framework Web UI page title. If not specified, will
        /// present "Rules Framework" as default.
        /// </summary>
        public string DocumentTitle { get; set; } = "Rules Framework";

        /// <summary>
        /// Gets the RQL terminal options.
        /// </summary>
        /// <value>The RQL terminal options.</value>
        public RqlTerminalOptions RqlTerminal { get; } = new RqlTerminalOptions();
    }
}