using LibraryOfAlexandria.Components;
using LibraryOfAlexandria.Services;
using MongoDB.Driver;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

#region Steam and Mongo Services
builder.Services.AddHttpClient<SteamStoreService>();
builder.Services.AddHttpClient<SteamService>();
builder.Services.AddHttpClient<SteamSpyService>();
builder.Services.AddSingleton<IMongoClient>(_ =>
    new MongoClient(builder.Configuration["MongoDB:ConnectionString"]));
#endregion

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

#region Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "LibraryAuthentication";
        options.LoginPath = "/login";
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
#endregion

builder.Services.AddScoped<UserService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

#region Login endpoints

// Sends the user to Steam's login page
app.MapGet("/steam/login", (HttpContext ctx) =>
{
    var host = $"{ctx.Request.Scheme}://{ctx.Request.Host}";
    var query = new Dictionary<string, string>
    {
        ["openid.ns"] = "http://specs.openid.net/auth/2.0",
        ["openid.mode"] = "checkid_setup",
        ["openid.return_to"] = $"{host}/steam/callback",
        ["openid.realm"] = host,
        ["openid.identity"] = "http://specs.openid.net/auth/2.0/identifier_select",
        ["openid.claimed_id"] = "http://specs.openid.net/auth/2.0/identifier_select"
    };
    var qs = string.Join("&", query.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));
    return Results.Redirect($"https://steamcommunity.com/openid/login?{qs}");
});

// Steam sends the user back here; we ask Steam to confirm the login is real
app.MapGet("/steam/callback", async (HttpContext ctx, IHttpClientFactory factory, SteamService steamService) =>
{
    var form = ctx.Request.Query
        .Where(q => q.Key.StartsWith("openid."))
        .ToDictionary(q => q.Key, q => q.Value.ToString());
    form["openid.mode"] = "check_authentication";

    var http = factory.CreateClient();
    var resp = await http.PostAsync("https://steamcommunity.com/openid/login",
        new FormUrlEncodedContent(form));
    var body = await resp.Content.ReadAsStringAsync();
    if (!body.Contains("is_valid:true")) return Results.Unauthorized();

    // claimed_id looks like https://steamcommunity.com/openid/id/76561198...
    var steamId = ctx.Request.Query["openid.claimed_id"].ToString().Split('/').Last();
    var steamUser = await steamService.GetPlayerNameAsync(steamId);

    var identity = new ClaimsIdentity(
        new[] {
            new Claim(ClaimTypes.NameIdentifier, steamId),
            new Claim(ClaimTypes.Name, steamUser ?? $"SteamUser_{steamId}")
        },
        CookieAuthenticationDefaults.AuthenticationScheme);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity));

    return Results.Redirect("/library");
});

app.MapGet("/steam/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync();
    return Results.Redirect("/");
});

#endregion

app.Run();