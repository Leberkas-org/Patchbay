using Akka.Actor;
using Patchbay.Modbus;
using Patchbay.Modbus.Explorer;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(_ => ActorSystem.Create("modbus-explorer"));
builder.Services.AddSingleton<ExplorerSession>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

api.MapGet("/connection", (ExplorerSession session) => Results.Ok(new
{
    connected = session.IsConnected,
    host = session.Options?.Host,
    port = session.Options?.Port,
    unitId = session.Options?.UnitId,
}));

api.MapPost("/connect", async (ConnectRequest request, ExplorerSession session) =>
{
    if (string.IsNullOrWhiteSpace(request.Host))
        return Results.BadRequest(new { error = "Host is required" });

    try
    {
        await session.ConnectAsync(new ModbusClientOptions
        {
            Host = request.Host.Trim(),
            Port = request.Port ?? 502,
            UnitId = request.UnitId ?? 1,
        });
        return Results.Ok(new { connected = true });
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

api.MapPost("/disconnect", (ExplorerSession session) =>
{
    session.Disconnect();
    return Results.Ok(new { connected = false });
});

api.MapGet("/scan/{start:int}/{end:int}", async (int start, int end, bool? input, ExplorerSession session) =>
{
    if (start < 0 || end > ushort.MaxValue || end < start)
        return Results.BadRequest(new { error = "Invalid range" });
    if (end - start > 500)
        return Results.BadRequest(new { error = "Max 500 addresses per scan" });

    try
    {
        return Results.Ok(await session.ScanAsync((ushort)start, (ushort)end, input == true));
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

api.MapPost("/write/{address:int}", async (int address, WriteRequest request, ExplorerSession session) =>
{
    if (address is < 0 or > ushort.MaxValue)
        return Results.BadRequest(new { error = "Invalid address" });
    if (request.Value is < short.MinValue or > ushort.MaxValue)
        return Results.BadRequest(new { error = "Value must fit in 16 bits" });

    try
    {
        // Negative values are written as their 16-bit two's complement
        await session.WriteAsync((ushort)address, unchecked((ushort)request.Value));
        return Results.Ok(new { success = true });
    }
    catch (Exception ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.Run();

internal sealed record ConnectRequest(string Host, int? Port, byte? UnitId);

internal sealed record WriteRequest(int Value);
