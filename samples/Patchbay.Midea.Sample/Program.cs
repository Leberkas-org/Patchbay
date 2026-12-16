using Patchbay.Midea.Sample.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.SetMinimumLevel(LogLevel.Debug);
builder.Logging.AddFilter("Akka", LogLevel.Warning);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton<MideaCloudClient>(sp =>
{
    var cloud = new Patchbay.Midea.Cloud.MSmartHomeClient(sp.GetRequiredService<ILoggerFactory>());
    var client = new MideaCloudClient(cloud);
    client.TryRestoreSession();
    return client;
});
builder.Services.AddSingleton<NetHomePlusClient>(sp =>
{
    var cloud = new Patchbay.Midea.Cloud.NetHomePlusClient(sp.GetRequiredService<ILoggerFactory>());
    var client = new Patchbay.Midea.Sample.Services.NetHomePlusClient(cloud);
    client.TryRestoreSession();
    return client;
});
builder.Services.AddSingleton<DeviceService>();

var app = builder.Build();

app.MapStaticAssets();
app.UseAntiforgery();

app.MapRazorComponents<Patchbay.Midea.Sample.Components.App>()
    .AddInteractiveServerRenderMode();

app.Run();
