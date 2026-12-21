using Tellurian.Trains.Dispatch;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data;
using Tellurian.Trains.Dispatch.Server.Display;
using Tellurian.Trains.Dispatch.Server.Endpoints;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.Dispatch.Server.Setup;

var builder = WebApplication.CreateBuilder(args);

// Command line: import <plan file> [<database file>]
if (args.Length > 0 && args[0].Equals(ScheduleImportCommand.Name, StringComparison.OrdinalIgnoreCase))
{
    return await ScheduleImportCommand.RunAsync(args[1..], builder.Configuration, builder.Environment.ContentRootPath);
}

// Add services
// The API's data is serialized with the same source-generated contracts as the client uses.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, Tellurian.Trains.Dispatch.Shared.DispatchJsonContext.Default));
builder.Services.AddApiDescription();
builder.Services.AddSingleton<DispatchEventService>();
builder.Services.AddClock(builder.Configuration);
builder.Services.AddSingleton<DiagramRenderer>();
builder.Services.Configure<TrainOverviewSettings>(builder.Configuration.GetSection(TrainOverviewSettings.SectionName));
builder.Services.AddSetup();
builder.Services.Configure<DispatchingSettings>(builder.Configuration.GetSection(DispatchingSettings.SectionName));
builder.Services.AddDispatchState();
builder.Services.AddBrokerDataProvider(builder.Configuration);

// Add CORS for local development
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Start dispatching from the configured data; without a timetable, the start page asks for a plan file.
await app.Services.GetRequiredService<PlanSetupService>().StartAsync();

// Configure middleware
app.UseCors();

// The dispatcher GUI (Tellurian.Trains.Dispatch.Client), a Blazor WebAssembly app using this server's API.
// Its files, the framework's included, are static web assets of the referenced project.
app.MapStaticAssets();

// Map endpoints
app.MapStartEndpoints();
app.MapDispatcherEndpoints();
app.MapLineAgreementEndpoints();
app.MapTrainSectionEndpoints();
app.MapTrainOverviewEndpoints();
app.MapEventEndpoints();
app.MapSetupEndpoints();
app.MapTextsEndpoints();
app.MapOpenApi();

// Health check endpoint
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }))
    .WithName("HealthCheck")
    .WithTags("Health");

// Page addresses of the GUI, such as /stations/1, are routed in the browser.
app.MapFallbackToFile("index.html");

await app.RunAsync();
return 0;
