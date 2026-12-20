namespace Regulae.Core
{
    internal static class ConditionNodeProperties
    {
        internal static class CompilationProperties
        {
            /// <summary>
            /// The prefix of condition node properties once used to keep compiled conditions.
            /// Compiled conditions are no longer kept in properties, but rules created by older
            /// versions may still carry such properties, so data sources filter them out.
            /// </summary>
            public const string Prefix = "_compilation";
        }
    }
}
