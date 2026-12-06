using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Tellurian.Trains.Dispatch.Client;
using Tellurian.Trains.Dispatch.Client.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddDispatchApi(new Uri(builder.HostEnvironment.BaseAddress));

// The texts come from the server, in the station's language or the browser's (Texts).
builder.Services.AddScoped<Texts>();

await builder.Build().RunAsync();
