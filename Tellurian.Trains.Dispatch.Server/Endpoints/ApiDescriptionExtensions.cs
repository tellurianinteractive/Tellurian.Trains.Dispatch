using Microsoft.OpenApi;
using Tellurian.Trains.Dispatch.Shared;

namespace Tellurian.Trains.Dispatch.Server.Endpoints;

// The description of the web service (OpenAPI), made from the endpoints and the comments on the data types, for those who
// write clients and for their tools. It is also in the repository, with a guide: Clients/openapi.json and Clients/README.md.
public static class ApiDescriptionExtensions
{
    public const string Path = "/openapi/v1.json";
    private const string GuideUrl = "https://github.com/tellurianinteractive/Tellurian.Trains.Dispatch/tree/master/Clients";
    private const string EventStream = "text/event-stream";

    private static readonly Type[] EventTypes =
    [
        typeof(DispatchStateChangedEvent),
        typeof(TrainStateChangedEvent),
        typeof(ControlPointPassedEvent),
        typeof(TrackChangedEvent),
        typeof(ClockChangedEvent),
        typeof(DispatcherChangedEvent),
        typeof(LineAgreementChangedEvent),
    ];

    extension(IServiceCollection services)
    {
        public IServiceCollection AddApiDescription() => services.AddOpenApi("v1", options =>
        {
            // Not the latest, which many tools cannot read yet.
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = "Tellurian Train Dispatch",
                    Version = "v1",
                    Description = $"Dispatching trains between the stations of a model railway. Follow the links (href) in the answers, and reload when an event tells that something has changed. The guide for writing a client: {GuideUrl}",
                };
                document.ExternalDocs = new OpenApiExternalDocs { Description = "Guide for writing a client", Url = new Uri(GuideUrl) };
                document.Servers = []; // Each meeting has its own.
                return Task.CompletedTask;
            });
            // Numbers are always given as numbers, though they would also be read from texts.
            options.AddSchemaTransformer((schema, _, _) =>
            {
                if (schema.Type is { } type && (type & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0 && type.HasFlag(JsonSchemaType.String))
                {
                    schema.Type = type & ~JsonSchemaType.String;
                    schema.Pattern = null;
                }
                return Task.CompletedTask;
            });
            // The stream is of text with JSON in it, so what the JSON is has to be told here.
            options.AddOperationTransformer(async (operation, context, cancellationToken) =>
            {
                if (operation.Responses?.GetValueOrDefault("200")?.Content is not { } content || !content.ContainsKey(EventStream)) return;
                var anyEvent = new OpenApiSchema { OneOf = [] };
                foreach (var type in EventTypes)
                {
                    context.Document!.AddComponent(type.Name, await context.GetOrCreateSchemaAsync(type, null, cancellationToken));
                    anyEvent.OneOf.Add(new OpenApiSchemaReference(type.Name, context.Document));
                }
                content[EventStream] = new OpenApiMediaType { Schema = anyEvent };
            });
        });
    }
}
