using System.Security.Claims;
using System.Text.Json;
using LibraryOfAlexandria.Components;
using LibraryOfAlexandria.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

#region Steam services
builder.Services.AddHttpClient<SteamService>();
builder.Services.AddHttpClient<SteamSpyService>();
builder.Services.AddHttpClient<SteamStoreService>();
builder.Services.AddSingleton<CompletionService>();
builder.Services.AddSingleton<ArchipelagoService>();
builder.Services.AddSingleton<CustomTagService>();
#endregion

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

#region Mongo and users (teammate's setup)
// Configuration keys are not case sensitive, so "MongoDb" and "MongoDB" are the same setting.
var mongoConnectionString = builder.Configuration["MongoDb:ConnectionString"];
builder.Services.AddSingleton<IMongoClient>(new MongoClient(mongoConnectionString));

builder.Services.AddScoped<UserService>();
#endregion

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

#region Steam login endpoints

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
<<<<<<< HEAD
app.MapGet("/steam/callback", async (HttpContext ctx, IHttpClientFactory factory, SteamService steamService) =>
=======
app.MapGet("/steam/callback", async (HttpContext ctx, IHttpClientFactory factory, IConfiguration config) =>
>>>>>>> 13e708b59bf014e2b517bcb9f952978d4981e576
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

    // Look up the Steam display name for the page header. If it fails, the ID is shown instead.
    var name = steamId;
    try
    {
        var key = config["Steam:ApiKey"];
        var json = await http.GetStringAsync(
            $"https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v2/?key={key}&steamids={steamId}");
        var players = JsonDocument.Parse(json).RootElement
            .GetProperty("response").GetProperty("players");
        if (players.GetArrayLength() > 0)
            name = players[0].GetProperty("personaname").GetString() ?? steamId;
    }
    catch { /* keep the ID as the name */ }

    var identity = new ClaimsIdentity(
<<<<<<< HEAD
        new[] {
            new Claim(ClaimTypes.NameIdentifier, steamId),
            new Claim(ClaimTypes.Name, steamUser ?? $"SteamUser_{steamId}")
=======
        new[]
        {
            new Claim(ClaimTypes.NameIdentifier, steamId),
            new Claim(ClaimTypes.Name, name)
>>>>>>> 13e708b59bf014e2b517bcb9f952978d4981e576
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