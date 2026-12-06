using Microsoft.AspNetCore.Mvc;
using Tellurian.Trains.Dispatch.Server.Setup;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

// The setup on the start page when no data source is configured: upload the plan file and set the clock to follow.
public static class SetupEndpoints
{
    private const string Path = "/api/v1/setup";

    extension(IEndpointRouteBuilder app)
    {
        public IEndpointRouteBuilder MapSetupEndpoints()
        {
            var group = app.MapGroup(Path).WithTags("Setup");

            group.MapGet("", GetSetup)
                .WithName("GetSetup")
                .WithSummary("Whether a timetable is loaded or can be loaded, and the clock to follow")
                .Produces<SetupData>();

            // A form upload from the start page; no cookies or sign-in are used, so there is nothing to forge.
            group.MapPost("", LoadPlanAsync)
                .WithName("LoadPlan")
                .WithSummary("Upload a Timetable Planner plan file and set the clock (form fields planFile, clockServerUrl, clockName)")
                .DisableAntiforgery()
                .Produces<SetupResultData>()
                .Produces<SetupResultData>(StatusCodes.Status400BadRequest)
                .Produces<SetupResultData>(StatusCodes.Status409Conflict);

            return app;
        }
    }

    private static IResult GetSetup(PlanSetupService setup) => Results.Ok(setup.ToData());

    private static async Task<IResult> LoadPlanAsync(
        IFormFile? planFile,
        [FromForm] string? clockServerUrl,
        [FromForm] string? clockName,
        PlanSetupService setup,
        CancellationToken cancellationToken)
    {
        if (!setup.CanLoadPlan) return Results.Conflict(Failed("A timetable is already loaded."));
        if (planFile is null || planFile.Length == 0) return Results.BadRequest(Failed("Choose the plan file saved by the Timetable Planner."));
        if (!Uri.TryCreate(clockServerUrl, UriKind.Absolute, out var server) || server.Scheme is not ("http" or "https"))
            return Results.BadRequest(Failed("The clock's server address must be a web address, such as https://fastclock.azurewebsites.net."));
        if (string.IsNullOrWhiteSpace(clockName)) return Results.BadRequest(Failed("Give the name of the clock."));

        await using var stream = planFile.OpenReadStream();
        var loaded = await setup.LoadPlanAsync(stream, server.ToString().TrimEnd('/'), clockName.Trim(), cancellationToken);
        return loaded.HasValue
            ? Results.Ok(new SetupResultData { Success = true, Setup = setup.ToData() })
            : Results.BadRequest(Failed(loaded.Error));
    }

    private static SetupResultData Failed(string error) => new() { Success = false, Error = error };

    extension(PlanSetupService setup)
    {
        private SetupData ToData()
        {
            var state = setup.State;
            return new SetupData
            {
                IsPlanLoaded = setup.IsPlanLoaded,
                CanLoadPlan = setup.CanLoadPlan,
                PlanName = state.PlanName,
                ClockServerUrl = state.ClockServerUrl,
                ClockName = state.ClockName,
            };
        }
    }
}
