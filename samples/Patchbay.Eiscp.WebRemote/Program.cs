using Akka.Actor;
using Patchbay.Eiscp.Connection;
using Patchbay.Eiscp.WebRemote;
using Patchbay.Eiscp.WebRemote.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddSingleton(_ => ActorSystem.Create("patchbay-eiscp"));
builder.Services.AddPatchbayEiscp();
builder.Services.AddSingleton<ReceiverStateService>();
builder.Services.AddHostedService<ReceiverAutoConnectService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
