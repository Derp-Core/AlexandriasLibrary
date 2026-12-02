using LibraryOfAlexandria.Components;
using MongoDB.Driver;
using LibraryOfAlexandria.Services;


var builder = WebApplication.CreateBuilder(args);

#region Steam and Mongo Services
builder.Services.AddHttpClient<SteamService>();
builder.Services.AddHttpClient<SteamSpyService>();
builder.Services.AddSingleton<IMongoClient>(_ =>
    new MongoClient(builder.Configuration["Mongo:ConnectionString"]));
#endregion

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var mongoConnectionString = builder.Configuration["MongoDb:ConnectionString"];
builder.Services.AddSingleton<IMongoClient>(new MongoClient(mongoConnectionString));

builder.Services.AddScoped<UserService>();
builder.Services.AddSingleton<CompletionService>();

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

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
