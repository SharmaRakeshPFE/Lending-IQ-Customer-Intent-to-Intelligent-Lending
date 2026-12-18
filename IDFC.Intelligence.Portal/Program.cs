using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Identity.Web;
using Microsoft.Identity.Client;
using Microsoft.AspNetCore.Antiforgery;
using IDFC.Intelligence.Portal.Services;
var builder = WebApplication.CreateBuilder(args);
var scope = builder.Configuration["Foundry:Scope"]!;
builder.Services.AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApp(builder.Configuration.GetSection("AzureAd"))
    .EnableTokenAcquisitionToCallDownstreamApi(new[]{scope}).AddInMemoryTokenCaches();
builder.Services.AddAuthorization(o => o.AddPolicy("DemoUser", p => p.RequireAuthenticatedUser().RequireAssertion(c => string.Equals(c.User.FindFirst("preferred_username")?.Value ?? c.User.FindFirst(System.Security.Claims.ClaimTypes.Upn)?.Value, builder.Configuration["Foundry:AllowedUser"], StringComparison.OrdinalIgnoreCase))));
builder.Services.AddRazorPages(o => o.Conventions.AuthorizePage("/Index", "DemoUser"));
builder.Services.AddAntiforgery(o => o.HeaderName = "X-CSRF-TOKEN");
builder.Services.AddHttpClient<FoundryService>(c => c.Timeout = TimeSpan.FromMinutes(5));
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(o => { o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.IdleTimeout = TimeSpan.FromMinutes(30); });
var app = builder.Build();
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseHttpsRedirection(); app.UseStaticFiles(); app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseSession();
app.Use(async (ctx,next) => { if(ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path == "/") ctx.Response.Headers.CacheControl="no-store"; await next(); });
app.MapRazorPages();
app.MapPost("/api/chat", async (ChatInput input, HttpContext ctx, IAntiforgery csrf, FoundryService service) => {
    try { await csrf.ValidateRequestAsync(ctx); } catch(AntiforgeryValidationException) { return Results.BadRequest(new {error="Invalid session token. Reload the page."}); }
    if(string.IsNullOrWhiteSpace(input.Message) || input.Message.Length > 12000) return Results.BadRequest(new {error="Enter a message of 1 to 12000 characters."});
    var userKey = ctx.User.FindFirst("http://schemas.microsoft.com/identity/claims/objectidentifier")?.Value ?? ctx.User.FindFirst("oid")?.Value;
    if(string.IsNullOrEmpty(userKey)) return Results.Forbid();
    if(ctx.Session.GetString("owner") != userKey || input.NewChat) {ctx.Session.Clear(); ctx.Session.SetString("owner",userKey);}
    try { var result = await service.AskAsync(input.Message,ctx.Session.GetString("previous"),ctx.RequestAborted); if(result.Id != null) ctx.Session.SetString("previous",result.Id); return Results.Ok(result); }
    catch(MicrosoftIdentityWebChallengeUserException) { return Results.Json(new {error="Sign-in or consent required. Sign out and sign in again; check delegated permissions."},statusCode:401); }
    catch(MsalUiRequiredException) { return Results.Json(new {error="Sign-in or consent required. Sign out and sign in again."},statusCode:401); }
    catch(FoundryException e) { return Results.Json(new {error=e.Message},statusCode:502); }
    catch(OperationCanceledException) { return Results.Json(new {error="Request timed out or was cancelled."},statusCode:504); }
    catch(HttpRequestException) { return Results.Json(new {error="Unable to reach Foundry. Check network connectivity."},statusCode:502); }
}).RequireAuthorization("DemoUser");
app.MapPost("/signout", async (HttpContext ctx, IAntiforgery csrf) => {await csrf.ValidateRequestAsync(ctx); ctx.Session.Clear(); return Results.SignOut(new AuthenticationProperties { RedirectUri="/" },new[]{CookieAuthenticationDefaults.AuthenticationScheme,OpenIdConnectDefaults.AuthenticationScheme});}).RequireAuthorization();
app.Run();
record ChatInput(string Message,bool NewChat);
