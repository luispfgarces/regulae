namespace Regulae.Cache
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Regulae.Source;

    internal sealed class CacheRulesSourceMiddleware : IRulesSourceMiddleware
    {
        private const string ConditionsAllCacheKey = "Regulae:Conditions:All";
        private const string RulesAllCacheKey = "Regulae:Rules:All";
        private const string RulesetsAllCacheKey = "Regulae:Rulesets:All";
        private readonly ICache cache;
        private long rulesChangesCount;

        public CacheRulesSourceMiddleware(ICache cache)
        {
            this.cache = cache;
        }

        public async ValueTask HandleCreateConditionAsync(CreateConditionArgs args, CreateConditionDelegate next)
        {
            await next(args).ConfigureAwait(false);

            this.cache.Evict(ConditionsAllCacheKey);
        }

        public async ValueTask HandleCreateRulesetAsync(CreateRulesetArgs args, CreateRulesetDelegate next)
        {
            await next(args).ConfigureAwait(false);

            this.cache.Evict(RulesetsAllCacheKey);
        }

        public async ValueTask<IReadOnlyDictionary<string, Condition>> HandleGetConditionsAsync(GetConditionsArgs args, GetConditionsDelegate next)
        {
            if (this.cache.TryGet(ConditionsAllCacheKey, out var cachedConditions))
            {
                return (IReadOnlyDictionary<string, Condition>)cachedConditions;
            }

            var conditions = await next(args).ConfigureAwait(false);
            this.cache.Set(ConditionsAllCacheKey, conditions);
            return conditions;
        }

        public async ValueTask<IReadOnlyCollection<Rule>> HandleGetRulesAsync(GetRulesArgs args, GetRulesDelegate next)
        {
            // Rules are cached for whole days, as caching by the exact dates would add an entry for
            // each different match date. The exact dates are applied afterwards to the cached rules.
            var wholeDaysArgs = new GetRulesArgs
            {
                DateBegin = args.DateBegin.Date,
                DateEnd = args.DateEnd.Date.AddTicks(TimeSpan.TicksPerDay - 1),
                Ruleset = args.Ruleset,
            };

            var rules = await this.GetRulesForWholeDaysAsync(wholeDaysArgs, next).ConfigureAwait(false);

            // Rules are not cloned here: the rules engine returns copies to its callers, so cached
            // instances are never handed out.
            return TryFilterByDates(rules, args, out var filteredRules)
                ? filteredRules
                : await next(args).ConfigureAwait(false);
        }

        public async ValueTask<IReadOnlyDictionary<string, Ruleset>> HandleGetRulesetsAsync(GetRulesetsArgs args, GetRulesetsDelegate next)
        {
            if (this.cache.TryGet(RulesetsAllCacheKey, out var cachedRulesets))
            {
                return (IReadOnlyDictionary<string, Ruleset>)cachedRulesets;
            }

            var rulesets = await next(args).ConfigureAwait(false);
            this.cache.Set(RulesetsAllCacheKey, rulesets);
            return rulesets;
        }

        public ValueTask<IReadOnlyCollection<Rule>> HandleGetRulesFilteredAsync(GetRulesFilteredArgs args, GetRulesFilteredDelegate next)
            => next(args);

        public async ValueTask HandleSaveRulesAsync(SaveRulesArgs args, SaveRulesDelegate next)
        {
            try
            {
                await next(args).ConfigureAwait(false);
            }
            finally
            {
                // Data sources without transactions may have saved part of the changes before
                // failing, so cached rules can't be trusted after a failure.
                this.EvictRules(args.Batch.Ruleset);
            }
        }

        // The kind of the dates is part of the key, as the same day in UTC and in local time may be
        // different periods for the data source.
        private static string GetRulesByRulesetAndDatesCacheKey(GetRulesArgs args)
            => string.Create(
                CultureInfo.InvariantCulture,
                $"{GetRulesByRulesetCachekeyPrefix(args.Ruleset)}_{args.DateBegin:yyyyMMdd}{args.DateBegin.Kind}_{args.DateEnd:yyyyMMdd}{args.DateEnd.Kind}");

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static string GetRulesByRulesetCachekeyPrefix(string ruleset)
            => string.Concat("Regulae:Rules:", ruleset);

        /// <summary>
        /// Filters rules fetched for whole days by the exact dates requested. Only rules starting or
        /// ending close to the requested dates need to be compared.
        /// </summary>
        /// <returns>
        /// <see langword="false"/> when a rule close to the requested dates has a different <see
        /// cref="DateTimeKind"/>. Data sources differ on how they compare those (e.g. some convert
        /// to UTC), so only the data source can give the right answer.
        /// </returns>
        private static bool TryFilterByDates(IReadOnlyCollection<Rule> rules, GetRulesArgs args, out IReadOnlyCollection<Rule> filteredRules)
        {
            // One extra day on each side covers any time zone difference.
            var startsCloseAfter = SaturatingAddDays(args.DateEnd.Date, -1);
            var endsCloseBefore = SaturatingAddDays(args.DateBegin.Date, 2);

            filteredRules = rules;
            List<Rule>? rulesToKeep = null;
            var index = 0;
            foreach (var rule in rules)
            {
                var isInDates = true;

                if (rule.DateBegin > startsCloseAfter)
                {
                    if (rule.DateBegin.Kind != args.DateEnd.Kind)
                    {
                        return false;
                    }

                    isInDates = rule.DateBegin <= args.DateEnd;
                }

                if (rule.DateEnd is { } dateEnd && dateEnd < endsCloseBefore)
                {
                    if (dateEnd.Kind != args.DateBegin.Kind)
                    {
                        return false;
                    }

                    isInDates &= dateEnd > args.DateBegin;
                }

                if (!isInDates && rulesToKeep is null)
                {
                    rulesToKeep = new List<Rule>(rules.Count);
                    rulesToKeep.AddRange(rules.Take(index));
                }
                else if (isInDates)
                {
                    rulesToKeep?.Add(rule);
                }

                index++;
            }

            if (rulesToKeep is not null)
            {
                filteredRules = rulesToKeep;
            }

            return true;
        }

        private static DateTime SaturatingAddDays(DateTime date, int days)
        {
            var ticks = date.Ticks + (days * TimeSpan.TicksPerDay);
            return new DateTime(Math.Clamp(ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), date.Kind);
        }

        private void EvictRules(string ruleset)
        {
            Interlocked.Increment(ref this.rulesChangesCount);
            this.cache.Evict(RulesAllCacheKey);
            this.cache.EvictMany(GetRulesByRulesetCachekeyPrefix(ruleset));
        }

        private async ValueTask<IReadOnlyCollection<Rule>> GetRulesForWholeDaysAsync(GetRulesArgs args, GetRulesDelegate next)
        {
            var cacheKey = GetRulesByRulesetAndDatesCacheKey(args);
            if (this.cache.TryGet(cacheKey, out var cacheValue))
            {
                return (IReadOnlyCollection<Rule>)cacheValue;
            }

            var changesCountBeforeFetch = Interlocked.Read(ref this.rulesChangesCount);
            var rules = await next(args).ConfigureAwait(false);
            this.cache.Set(cacheKey, rules);

            // Rules changed while being fetched, so the fetched rules may be outdated. As cache
            // entries do not expire, keeping them would hide the change until the next one.
            if (Interlocked.Read(ref this.rulesChangesCount) != changesCountBeforeFetch)
            {
                this.cache.Evict(cacheKey);
            }

            return rules;
        }
    }
}