# Smart Assist 4 Leads Portal (.NET 8)
Open IDFC.Intelligence.Portal.sln in Visual Studio 2022 (17.8+), with ASP.NET and web development workload and .NET 8 SDK. Restore NuGet packages.

## Configure Entra
1. Switch to MngEnvMCAP817653.onmicrosoft.com in https://entra.microsoft.com . Register a single-tenant app named IDFC-Intelligence-WebApp. Web redirect URI: https://localhost:7180/signin-oidc . Add https://localhost:7180/signout-callback-oidc if required for logout.
2. Copy Application (client) ID into appsettings.json AzureAd:ClientId. Replace TenantId with Directory (tenant) GUID if preferred.
3. Under API permissions, add the Foundry resource delegated user_impersonation permission (Azure AI / Cognitive Services resource as exposed in your tenant). Grant consent as required. The app requests https://ai.azure.com/user_impersonation. If your configured resource requires the static consent scope, set Foundry:Scope to https://ai.azure.com/.default.
4. Create a development client secret. In Visual Studio right-click project > Manage User Secrets, enter {"AzureAd:ClientSecret":"YOUR SECRET VALUE"}. Never commit it. Alternatively run dotnet user-secrets set "AzureAd:ClientSecret" "YOUR SECRET VALUE" from project directory.
5. Ensure rakshar@MngEnvMCAP817653.onmicrosoft.com has Foundry User (formerly Azure AI User) or equivalent permissions on project. No API key is used.
6. Press F5 using the project launch profile. Sign in with the specified account. Enter Hi IDFC-Multi-Agent. Other accounts are denied by the demo username allowlist. For production use immutable tenant/object ID authorization instead.

## Behavior
The application uses the saved agent via POST /openai/v1/responses and the documented agent_reference field. Previous response IDs remain in server session; new chat resets local context but does not delete remote history. Chat display is browser-memory only; reload loses displayed transcript. The app renders response text safely as plain text (including any Markdown), lists returned citations and tool calls, and never simulates tool activity. Downstream tool authentication must be configured separately in Foundry. Interactive downstream consent may require separate handling in Foundry, not implemented here.

## Publish
Right-click project > Publish > Azure > Azure App Service (Windows or Linux), choose a .NET 8 instance. Configure AzureAd__ClientId, AzureAd__TenantId, AzureAd__ClientSecret via App Service settings or Key Vault references; update Entra Web redirect URI to https://YOUR-APP.azurewebsites.net/signin-oidc and signout callback accordingly. Require HTTPS, keep single instance for this demo (in-memory token/session caches); for scale use distributed caches and shared data protection keys. Use synthetic data; review security, logging, retention, conditional access and authorization before production. Long requests may hit hosting proxy timeout; use background polling or streaming for production. No live deployment or cloud test performed. Build locally because generation environment lacks .NET SDK.

References: https://learn.microsoft.com/en-in/azure/foundry/agents/concepts/runtime-components?view=foundry ; https://learn.microsoft.com/en-us/azure/foundry/agents/how-to/configure-agent-endpoint-authorization ; https://learn.microsoft.com/en-us/azure/foundry/agents/how-to/configure-user-delegation
