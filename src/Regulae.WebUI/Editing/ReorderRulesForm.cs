namespace Regulae.WebUI.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae.WebUI.Authorization;
    using Regulae.WebUI.Services;

    /// <summary>
    /// The data and behavior of the re-order rules modal.
    /// </summary>
    internal sealed class ReorderRulesForm
    {
        private readonly AuthorizedRulesEngineInstance instance;
        private readonly string[] originalNames;
        private readonly string ruleset;

        private ReorderRulesForm(AuthorizedRulesEngineInstance instance, string ruleset, IEnumerable<Rule> rules)
        {
            this.instance = instance;
            this.ruleset = ruleset;
            this.Items = rules.Select(r => new Item(r.Name, r.Active, r.Priority)).ToList();
            this.originalNames = this.Items.Select(i => i.Name).ToArray();
        }

        public IReadOnlyList<string> Errors { get; private set; } = [];

        public bool HasChanges => this.Items.Where((item, index) => item.OriginalPriority != index + 1).Any();

        /// <summary>
        /// Gets the rules, in the order chosen by the user.
        /// </summary>
        public List<Item> Items { get; }

        /// <summary>
        /// Gets a value indicating whether the rules were changed by someone else, so this order can't be saved.
        /// </summary>
        public bool MustReload { get; private set; }

        public static ValueTask<bool> CanOpenAsync(AuthorizedRulesEngineInstance instance, string ruleset)
            => instance.IsAllowedAsync(WebUIActions.RulesRead | WebUIActions.RulesUpdate, ruleset);

        /// <returns>the form, or <c>null</c> when the user can't re-order the rules of the ruleset.</returns>
        public static async Task<ReorderRulesForm> LoadAsync(AuthorizedRulesEngineInstance instance, string ruleset)
            => await CanOpenAsync(instance, ruleset)
                ? new ReorderRulesForm(instance, ruleset, await ReadRulesAsync(instance, ruleset))
                : null;

        /// <summary>
        /// Moves a rule to the given position, which starts at 1.
        /// </summary>
        public void MoveTo(Item item, int position)
        {
            if (this.Items.Remove(item))
            {
                this.Items.Insert(Math.Clamp(position - 1, 0, this.Items.Count), item);
            }
        }

        public async Task<bool> SaveAsync()
        {
            if (!this.HasChanges)
            {
                this.Errors = ["There are no changes to save."];
                return false;
            }

            try
            {
                // The rules engine finds added rules, but would overwrite an order saved by someone else.
                var rules = await ReadRulesAsync(this.instance, this.ruleset);
                if (!rules.Select(r => r.Name).SequenceEqual(this.originalNames, StringComparer.Ordinal))
                {
                    this.AskToReload();
                    return false;
                }

                var result = await this.instance.RulesEngine.ReorderRulesAsync(this.ruleset, this.Items.Select(i => i.Name).ToArray());
                if (result.Errors.Any(e => string.Equals(e.Code, Constants.ErrorCodes.R0029, StringComparison.Ordinal)))
                {
                    this.AskToReload();
                    return false;
                }

                this.Errors = result.Errors.Select(e => e.Message).ToArray();
                return result.IsSuccess;
            }
            catch (Exception exception)
            {
                // The rules engine wrapper has already logged it.
                this.Errors = [$"The rules could not be re-ordered: {exception.Message}"];
                return false;
            }
        }

        private static async Task<IReadOnlyList<Rule>> ReadRulesAsync(AuthorizedRulesEngineInstance instance, string ruleset)
        {
            var rules = await instance.RulesEngine.SearchAsync(new SearchArgs<string, string>(ruleset, DateTime.MinValue, DateTime.MaxValue));
            return rules.OrderBy(r => r.Priority).ToArray();
        }

        private void AskToReload()
        {
            this.MustReload = true;
            this.Errors = ["Someone else changed the rules of this ruleset after you opened this window. Reload them to continue. Your new order will be lost."];
        }

        internal sealed record Item(string Name, bool Active, int OriginalPriority);
    }
}
