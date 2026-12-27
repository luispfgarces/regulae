# Try Web UI authentication locally with Keycloak

This folder runs a local Keycloak with a `regulae` realm, so you can try the Web UI's OpenID Connect sign-in and permissions with the sample. Keycloak is only the provider this sample uses. The Web UI works with any OpenID Connect provider.

1. From this folder, run `docker compose up -d`. It starts Keycloak on port 8080 with a `regulae` realm.
2. From `samples/Regulae.WebUI.Sample`, run the sample with the `Keycloak` launch profile (`dotnet run --launch-profile Keycloak`) and open `http://localhost:5000/regulae-ui`.
3. Anonymous visitors see only the readme example. Sign in as `bob` / `bob` (role `pricing`, read-only access to the poker example) or `alice` / `alice` (role `rules-admin`, everything).

The grants are in `appsettings.Keycloak.json`. The realm maps realm roles to a top-level `roles` claim. The realm, users and client secret are for local development only.
