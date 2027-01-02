namespace Regulae.WebUI.Changes
{
    /// <summary>
    /// How an attempt to make a change through the Web UI ended.
    /// </summary>
    public enum WebUIChangeOutcomes
    {
        /// <summary>
        /// The change was saved.
        /// </summary>
        Succeeded = 1,

        /// <summary>
        /// The rules engine rejected the change.
        /// </summary>
        Failed = 2,

        /// <summary>
        /// The user is not allowed to make the change, or the Web UI doesn't allow changes.
        /// </summary>
        Denied = 3,

        /// <summary>
        /// An exception was thrown while making the change.
        /// </summary>
        Error = 4,
    }
}
