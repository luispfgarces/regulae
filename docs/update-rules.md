This page focus on how to update existent rules using Rules.Framework. Rule update operations are very limited, and that is due to protecting the rules historic data and prevent unnintended effects.

Rules update allows you to:

- Change a rule's priority - Rules Engine will re-organize rules according to chosen value. If a value greater than existent rules is chosen, Rules Engine will fix it to the largest value on rules. If a value lower than existent rules is chosen, Rules Engine will fix it to the lowest value on rules.
- Change a rule's date end (e.g. a rule that used to be applicable with no limit - *ad eternum* - and now must be replaced with another one)

Any other difference to the existent rule, such as its conditions or content, is ignored. To change those, end the existent rule and add a new one.

Assuming you have a existent rule instance and a built Rules Engine, you can update by simply:

```csharp
rule.Priority = 10;
rule.DateEnd = new DateTime(2021, 05, 10);

RuleOperationResult ruleOperationResult = await rulesEngine.UpdateRuleAsync(rule);
```

Be sure to check on the returned `ruleOperationResult` if the operation was a success, as it may contain any errors occurred while updating rule if operation was a failure.


## Re-order all the rules of a ruleset

To change the priorities of several rules at once, give the names of all the rules of the ruleset in the new order:

```csharp
OperationResult operationResult = await rulesEngine.ReorderRulesAsync("Ruleset", ["Rule C", "Rule A", "Rule B"]);
```

The first rule gets priority 1, the second gets priority 2, and so on. Which one wins when several rules match depends on the priority criteria configured on the rules engine.

All the rules of the ruleset must be included, even the inactive ones, and each one only once. Otherwise, or if the ruleset does not exist, the operation fails and no priority is changed.
