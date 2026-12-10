using Microsoft.AspNetCore.Server.Kestrel.Core;
using Tracking.DataService;

var builder = WebApplication.CreateBuilder(args);
// Local teaching environment: HTTP/2 without TLS on a separate internal port.
builder.WebHost.ConfigureKestrel(options => options.ConfigureEndpointDefaults(endpoint => endpoint.Protocols = HttpProtocols.Http2));
if (builder.Configuration["urls"] is null) builder.WebHost.UseUrls("http://localhost:5101");
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o => { o.IncludeScopes = true; o.TimestampFormat = "HH:mm:ss "; });
builder.Services.AddSingleton<ShipmentStore>();
builder.Services.AddGrpc();
var app = builder.Build();
_ = app.Services.GetRequiredService<ShipmentStore>();
app.MapGrpcService<TrackingDataService>();
app.Run();
