namespace Regulae.WebUI.Changes
{
    using System.Threading.Tasks;

    /// <summary>
    /// Gets told about every attempt to change something through the Web UI, e.g. to keep an audit
    /// trail. Register one or more implementations on the application services.
    /// </summary>
    public interface IWebUIChangeListener
    {
        /// <summary>
        /// Called after each attempt to make a change, whether it worked or not. It can't prevent or
        /// undo the change. The user waits for it, and exceptions it throws are only logged.
        /// </summary>
        /// <param name="context">Describes the change.</param>
        ValueTask OnChangeAsync(WebUIChangeContext context);
    }
}
