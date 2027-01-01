# Export rules

The Web UI can export rules to a JSON file, to keep a copy of them or to compare them with another instance. Importing the file isn't supported yet.

## Export rulesets

To export a full instance, or only some of its rulesets:

1. Open the **Rulesets** page and select **Export JSON**.
2. Choose the rulesets. All the ones you can export are selected at first. Inactive rules are exported too, unless you select **Exclude inactive rules**.
3. Select **Next** to preview the file, and then **Download**. The preview of a large file shows only its beginning, but the download always has everything.

A ruleset can only be exported by users with both the `Rules.Read` and `Rules.Export` actions on it. See [permissions](web-ui-how-to-configure.md#permissions) for how to grant them.

Rulesets are read one at a time. If rules are changed while the file is being created, it may have only part of those changes.

## Export search results

On the **Search rules** page, select **Actions** and then **Export JSON** to export the rules shown, including the results of an RQL search.

## File format

Both pages create files with the same format:

```json
{
  "FormatVersion": 2,
  "ExportedAt": "2027-01-01T10:00:00Z",
  "Scope": "Rulesets",
  "ExcludesInactiveRules": false,
  "Instance": {
    "Name": "Pricing",
    "PriorityCriteria": "PrioritizeSmallestNumber"
  },
  "Conditions": [
    { "Name": "IsVip", "DataType": "Boolean" }
  ],
  "Rulesets": [
    {
      "Name": "Discounts",
      "Creation": "2026-12-01T09:00:00Z",
      "Rules": [
        {
          "Active": true,
          "Content": { "Percentage": 10 },
          "DateBegin": "2027-01-01T00:00:00Z",
          "Name": "Discount for VIP customers",
          "Priority": 1,
          "RootCondition": {
            "Condition": "IsVip",
            "DataType": "Boolean",
            "Operand": true,
            "Operator": "Equal",
            "LogicalOperator": "Eval"
          }
        }
      ]
    }
  ]
}
```

| Property | Description |
| --- | --- |
| `FormatVersion` | The version of this format. |
| `ExportedAt` | When the file was created, in UTC. |
| `Scope` | `Rulesets` when the file was exported from the rulesets page, or `Search` when it has the results of a search, which may be only some of the rules of each ruleset. |
| `ExcludesInactiveRules` | Whether inactive rules were left out. Not present when `Scope` is `Search`. |
| `Instance` | The name of the instance and the priority criteria that its rules follow. |
| `Conditions` | The conditions used by the exported rules. When all the rulesets are exported, also the ones that no rule uses. |
| `Rulesets` | The rulesets and their rules, ordered by priority number. |

Properties without a value, such as the `DateEnd` of a rule that never ends or the `RootCondition` of a rule without conditions, are left out. A condition node that combines others has `ChildConditionNodes` and the `LogicalOperator` `And` or `Or`.

The content of a rule is written as JSON, without its .NET type. If a content can't be written as JSON, the file isn't created and the Web UI shows which rules have the problem.

Before version 2.0, the file was a list of rules with a `Ruleset` property on each one, and it had no `FormatVersion`.
