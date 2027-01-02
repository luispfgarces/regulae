
# Web UI Configuration and Usage

The Regulae Web UI provides a user interface to inspect and manage your rules.

## Configuration

To use the Web UI, you need to configure it in your `Program.cs` file.

### 1. Add the Web UI services

In your `ConfigureServices` method (or in your `Program.cs` for .NET 6+), add the Regulae Web UI services:

```csharp
builder.Services.AddControllersWithViews()
    .AddRegulaeWebUI(registrar =>
    {
        registrar.AddInstance("My Ruleset", (_, _) => myRulesEngine)
            .AddInstance("Another Ruleset", async (_, _) =>
            {
                // build and return another rules engine instance
            });
    });
```

The `AddRegulaeWebUI` method allows you to register the rules engine instances that will be available in the Web UI. You can add multiple instances with different names.

!!! note ".NET 10 hosts without Razor components"
    The Web UI's pages come from the `Regulae.WebUI` library. If your application has no `.razor` files of its own, .NET 10 doesn't serve the Blazor script (`_framework/blazor.web.js`), and the Web UI's buttons do nothing. Add this to your project file:

    ```xml
    <PropertyGroup>
      <RequiresAspNetWebAssets>true</RequiresAspNetWebAssets>
    </PropertyGroup>
    ```

### 2. Use the Web UI middleware

In your `Configure` method (or in your `Program.cs`), add routing and anti-forgery capabilities (dependencies of the Web UI):

```csharp
app.UseRouting();
app.UseAntiforgery();
```

And then add the Regulae Web UI middleware:

```csharp
app.UseRegulaeWebUI(opt =>
{
    opt.DocumentTitle = "My Rules";
});
```

The `UseRegulaeWebUI` method allows you to configure the Web UI options, such as the document title. Be aware that the "use" methods ordering is important to make sure the Web UI works.

### 3. Allow changes (optional)

The Web UI is read-only by default. To let users make changes, such as updating rules, set `AllowChanges`:

```csharp
app.UseRegulaeWebUI(opt =>
{
    opt.AllowChanges = true;
});
```

!!! warning "Anyone can make changes unless you configure permissions"
    `AllowChanges` only turns the feature on. Without [permissions](#permissions), everyone who can reach the Web UI can then make every change. With permissions, users can make only the changes that a grant allows.

## Authentication and authorization

By default the Web UI is anonymous and everyone who can reach `/regulae-ui` can use all of it. Both features below are optional and independent: you can restrict what users can do without asking them to sign in, sign users in without restricting anything, or combine both.

### Authentication modes

Call `AddRegulaeWebUIAuthentication` after `AddRegulaeWebUI` to choose a mode:

| Mode | Behavior |
| --- | --- |
| `None` (default) | No sign-in. Every visitor is anonymous. |
| `OpenIdConnect` | Signs users in with any OpenID Connect provider. The Web UI uses its own cookie and OIDC schemes (`Regulae.WebUI.Cookies` and `Regulae.WebUI.Oidc`), so it doesn't interfere with your application's own authentication. |
| `Host` | Reuses the authentication your application already has. The Web UI challenges the schemes you list, or the default scheme when you list none. |

```csharp
builder.Services.AddControllersWithViews()
    .AddRegulaeWebUI(registrar => registrar.AddInstance("Pricing", (_, _) => pricingRulesEngine))
    .AddRegulaeWebUIAuthentication(options => options.UseOpenIdConnect(oidc =>
    {
        oidc.Authority = "https://login.example.com/realms/rules";
        oidc.ClientId = "regulae-ui";
        oidc.ClientSecret = builder.Configuration["RegulaeUi:ClientSecret"];
    }));
```

To use your application's sign-in instead, call `options.UseHostAuthentication("Cookies")` with the schemes users sign in with.

When a mode other than `None` is set:

- Users must sign in before using the Web UI. Set `AllowAnonymous = true` to let visitors in without signing in. They get only the permissions granted to anonymous users, and a **Sign in** link lets them sign in for more.
- The Web UI pages and the Blazor connection both require the `Regulae.WebUI` authorization policy.
- In `OpenIdConnect` mode, the layout shows the user's name and a **Sign out** button. Signing out also ends the session at the provider.
- If the provider can't be reached, users see a "sign-in is temporarily unavailable" page (`/regulae-ui/sign-in-unavailable.html`) instead of an error, and the Web UI logs one error. Anonymous access keeps working, and signing out still clears the Web UI's session.

`OpenIdConnect` options:

| Option | Default | Notes |
| --- | --- | --- |
| `Authority` | (required) | The issuer URL of your provider. |
| `ClientId` | (required) | |
| `ClientSecret` | | Required for confidential clients. Keep it out of source control. |
| `CallbackPath` | `/regulae-ui/signin-oidc` | Register `https://<your host>/regulae-ui/signin-oidc` as a redirect URI at the provider. |
| `SignedOutCallbackPath` | `/regulae-ui/signout-callback-oidc` | Register your host as a post-logout redirect URI. |
| `Scopes` | `openid`, `profile`, `email` | |
| `NameClaimType` | `name` | The claim shown as the user's name and matched by user grants. |
| `RoleClaimType` | `roles` | The claim matched by role grants. |
| `GetClaimsFromUserInfoEndpoint` | `true` | |
| `RequireHttpsMetadata` | `true` | Only turn this off for local development. |
| `Configure` | | A callback that gets the underlying `OpenIdConnectOptions` for anything else. |

The Web UI uses the authorization code flow with PKCE and keeps the claim names your provider sends. Users stay signed in for `SessionLifetime` (8 hours by default), and the session is extended while they use the Web UI.

!!! tip "Role claims"
    Grants match roles from the claim named by `RoleClaimType`. If your provider sends roles in a different or nested claim, configure it to also send them in a top-level claim, and set `RoleClaimType` to that claim's name.

### Permissions

Call `AddRegulaeWebUIAuthorization` to restrict what users can do. Without it, everyone can do everything. With it, users can do only what a grant allows. A grant says **who** (exactly one subject), **where** (instances, and rulesets for ruleset actions) and **what** (actions). A user gets the combined actions of every grant that applies to them.

| Subject | Applies to |
| --- | --- |
| `Anonymous` | Visitors who haven't signed in (only useful with `AllowAnonymous` or mode `None`). |
| `Authenticated` | Every signed-in user. |
| `Role` | Signed-in users with that role. |
| `User` | The signed-in user with that name (case insensitive). |
| `Claim` | Signed-in users with a claim of that type and value. |

`Instances` and `Rulesets` are names that may contain `*` wildcards, for example `"*"` or `"Pricing*"`.

Actions:

| Action | Scope | Allows |
| --- | --- | --- |
| `Instance.View` | Instance | Seeing the instance in the instance list, opening it and reading its conditions. |
| `Instance.ViewOptions` | Instance | Seeing the rules engine options of an instance. |
| `Rql.Use` | Instance | Using the RQL terminal. RQL statements are still checked against the ruleset actions below. |
| `Rulesets.List` | Ruleset | Seeing the ruleset in lists and RQL suggestions. |
| `Rules.Read` | Ruleset | Seeing a ruleset's rules on the search page. |
| `Rules.Search` | Ruleset | Searching rules by conditions, including RQL `SEARCH`. |
| `Rules.Match` | Ruleset | Matching rules, including RQL `MATCH`. |
| `Rules.Export` | Ruleset | Exporting rules. Exporting whole rulesets from the rulesets page also needs `Rules.Read`. See [Export rules](web-ui-export-rules.md). |
| `Rules.ReadOnly` | Both | Shortcut for `Instance.View`, `Rulesets.List`, `Rules.Read`, `Rules.Search`, `Rules.Match` and `Rql.Use`. |
| `Rulesets.Create` | Instance | Creating rulesets. Needs `AllowChanges`. |
| `Conditions.Create` | Instance | Creating condition names, while creating a rule. Needs `Rules.Create` on a ruleset and `AllowChanges`. |
| `Rules.Create` | Ruleset | Creating rules. Needs `Rulesets.List` and `AllowChanges`. With `Rules.Read` too, the user can place the rule before another one, and JSON content is saved with the same class as the other rules. |
| `Rules.Update` | Ruleset | Changing the priority and date end of rules, and re-ordering all the rules of a ruleset. Needs `Rules.Read` and `AllowChanges`. |
| `Rules.Activate` | Ruleset | Activating and deactivating rules. Needs `Rules.Read` and `AllowChanges`. |
| `*` | Both | Every action. Actions that change something still need `AllowChanges`. |

`Instance.Admin` and `Rules.Import` are reserved for features the Web UI doesn't have yet. You can already grant them.

To stop users from creating rulesets while they can make other changes, don't grant them `Rulesets.Create` or `*`. Do this when your application uses a generic rules engine with an enum for the rulesets: it can't read a ruleset whose name is not in the enum. The same applies to `Conditions.Create` and the enum for the conditions.

Ruleset actions need an instance action to be reachable: a user who can't see an instance (`Instance.View`) can't reach its rulesets. Hidden rulesets behave as if they didn't exist, and RQL reports them as "not found or you don't have permission to see it".

Grants can be set in code, using the `WebUIActions` flags (in the `Regulae.WebUI.Authorization` namespace):

```csharp
.AddRegulaeWebUIAuthorization(options => options
    .Grant(g => g.ToRole("rules-admin").OnInstances("*").OnRulesets("*").AllowAll())
    .Grant(g => g.ToRole("pricing").OnInstances("Pricing").OnRulesets("Discount*").Allow(WebUIActions.ReadOnly | WebUIActions.RulesExport))
    .Grant(g => g.ToAnonymousUsers().OnInstances("Pricing").OnRulesets("*").Allow(WebUIActions.InstanceView | WebUIActions.RulesetsList | WebUIActions.RulesRead)));
```

Or read from configuration, together with authentication:

```csharp
builder.Services.AddControllersWithViews()
    .AddRegulaeWebUI(registrar => ...)
    .AddRegulaeWebUIAuthentication(builder.Configuration.GetSection("Regulae:WebUI:Authentication"))
    .AddRegulaeWebUIAuthorization(builder.Configuration.GetSection("Regulae:WebUI:Authorization"));
```

```json
{
  "Regulae": {
    "WebUI": {
      "Authentication": {
        "Mode": "OpenIdConnect",
        "AllowAnonymous": true,
        "OpenIdConnect": {
          "Authority": "https://login.example.com/realms/rules",
          "ClientId": "regulae-ui"
        }
      },
      "Authorization": {
        "Grants": [
          { "Role": "rules-admin", "Instances": [ "*" ], "Rulesets": [ "*" ], "Actions": [ "*" ] },
          { "Role": "pricing", "Instances": [ "Pricing" ], "Rulesets": [ "Discount*" ], "Actions": [ "Rules.ReadOnly", "Rules.Export" ] },
          { "Claim": { "Type": "department", "Value": "finance" }, "Instances": [ "Billing" ], "Rulesets": [ "*" ], "Actions": [ "Rules.Read" ] },
          { "Anonymous": true, "Instances": [ "Pricing" ], "Rulesets": [ "*" ], "Actions": [ "Instance.View", "Rulesets.List", "Rules.Read" ] }
        ]
      }
    }
  }
}
```

Grants are checked when the application starts, and it fails with a list of every invalid grant (unknown actions, a missing subject, ruleset actions without rulesets, and so on).

A user's permissions are worked out when they open the Web UI and stay the same until they reload the page. For rules that don't fit grants, register your own `IWebUIPermissionProvider` after `AddRegulaeWebUI`.

### Audit changes

To keep a record of the changes made through the Web UI, implement `IWebUIChangeListener` (in the `Regulae.WebUI.Changes` namespace) and register it. You can register several.

```csharp
public class AuditListener : IWebUIChangeListener
{
    private readonly IAuditStore auditStore;

    public AuditListener(IAuditStore auditStore)
    {
        this.auditStore = auditStore;
    }

    public async ValueTask OnChangeAsync(WebUIChangeContext context)
    {
        await this.auditStore.SaveAsync(
            context.OccurredAt, context.User.Identity?.Name, context.Action.ToString(), context.Instance, context.Ruleset, context.Outcome.ToString());
    }
}
```

```csharp
builder.Services.AddScoped<IWebUIChangeListener, AuditListener>();
```

It is called after every attempt to make a change, whether it worked or not:

| `WebUIChangeContext` | Content |
| --- | --- |
| `User` | The signed-in user, or an anonymous one. |
| `Instance`, `Ruleset` | Where the change was made. There is no ruleset when a condition is created. |
| `Action` | The `WebUIActions` value, such as `RulesetsCreate`. |
| `Before`, `After` | The `Rule`, the `RuleNames` in order, or the `Condition`, before and after the change. If the change was not saved, `After` is what the user tried to save. Both are empty when a ruleset is created. |
| `Outcome` | `Succeeded`, `Failed` (rejected by the rules engine), `Denied` (not allowed) or `Error` (an exception). |
| `Errors`, `Exception` | Why it didn't succeed. |
| `OccurredAt` | UTC date and time. |

Listeners can't prevent or undo a change, and the user waits for them. If one throws an exception, the Web UI logs it, calls the other listeners and shows the user the real result. Changes made by your application's own code are not reported.

The Web UI also writes every attempt to the application's log, with or without listeners.

### Middleware order

With authentication on, add `UseAuthentication` and `UseAuthorization` between `UseRouting` and `UseAntiforgery`, before `UseRegulaeWebUI`:

```csharp
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.UseRegulaeWebUI();
```

## Usage

Once you have configured the Web UI, you can access it by navigating to `/regulae-ui` in your browser.

The Web UI allows you to:

- View all registered rules engine instances.
- Inspect the rules of each ruleset.
- Match rules using a form.
- Create rules, with their conditions and content, when [changes are allowed](#3-allow-changes-optional).
- Update the priority, date end and status of rules, when [changes are allowed](#3-allow-changes-optional).
- Re-order the rules of a ruleset, by dragging them or typing their positions, when [changes are allowed](#3-allow-changes-optional).
- Create rulesets, when [changes are allowed](#3-allow-changes-optional).
- Use the RQL (Regulae Query Language) terminal to interact with the rules engine.

When you create a rule, its dates are in UTC and its content can be text, a number, true or false, or JSON. JSON content is saved with the class that the other rules of the ruleset use. If the Web UI doesn't know the class, it saves an `ExpandoObject`. Dates inside JSON are then saved as text.

!!! note
    With the MongoDB provider, rule names must be unique across all the rulesets, JSON content that is a list can't be saved, and JSON content with nested objects or lists can't be read as a class yet.

When permissions are configured, users only see the instances, rulesets and features they are allowed to use.
