namespace Regulae.WebUI.Editing
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>
    /// The data and behavior of the create ruleset modal.
    /// </summary>
    internal sealed class CreateRulesetForm
    {
        public IReadOnlyList<string> Errors { get; private set; } = [];

        public string Name { get; set; }

        public async Task<bool> SaveAsync(IRulesEngine rulesEngine)
        {
            this.Name = this.Name?.Trim();
            if (string.IsNullOrEmpty(this.Name))
            {
                this.Errors = ["Enter a name for the ruleset."];
                return false;
            }

            try
            {
                var result = await rulesEngine.CreateRulesetAsync(this.Name);
                this.Errors = result.Errors.Select(e => e.Message).ToArray();
                return result.IsSuccess;
            }
            catch (Exception exception)
            {
                // The rules engine wrapper has already logged it.
                this.Errors = [$"The ruleset could not be created: {exception.Message}"];
                return false;
            }
        }
    }
}
