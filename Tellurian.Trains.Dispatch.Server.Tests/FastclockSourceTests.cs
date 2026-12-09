using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using System.IO.Pipelines;
using System.Net;
using System.Text;
using Tellurian.Trains.Dispatch.Brokers;
using Tellurian.Trains.Dispatch.Data.Timetable;
using Tellurian.Trains.Dispatch.Server.Services;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using Tellurian.Trains.MeetingApp.Contracts.Models;
using Tellurian.Trains.Models.Timetables.Json;
using FastclockState = Tellurian.Trains.MeetingApp.Contracts.Events.ClockState;

namespace Tellurian.Trains.Dispatch.Server.Tests;

// The server following a Fastclock's event stream, here one made up by the test in place of the clock's server.
[TestClass]
public sealed class FastclockSourceTests
{
    private const string ClockServer = "http://clock.test";
    private const string ClockName = "Demo";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task TheClocksTimeAndState_ArePushedToDispatching()
    {
        using var clockServer = new EventStreamHandler();
        await using var server = new FastclockServer(clockServer);
        var clock = server.Services.GetRequiredService<IClock>();
        var expected = new ClockReading(ClockTime.InSession(2, new TimeSpan(7, 43, 0)), Dispatch.ClockState.Running);
        var reached = WhenReading(clock, expected);

        await clockServer.SendAsync(
            new ClockConnectedEvent(ClockName, "4.1.1", "127.0.0.1", 15),
            new ClockStateEvent(FastclockState.Running),
            new ClockTimeEvent(TimeKind.Game, new GameTime(2, Weekday.NoDay, "07:43")));

        Assert.AreEqual(expected, await reached.WaitAsync(WaitLimit, TestContext.CancellationToken));
        Assert.AreEqual($"{ClockServer}/api/clocks/{ClockName}/events", clockServer.RequestUri?.GetLeftPart(UriPartial.Path));
    }

    [TestMethod]
    public async Task ALostConnection_MakesTheTimeUnknownAndTheClockNotRunning()
    {
        using var clockServer = new EventStreamHandler();
        await using var server = new FastclockServer(clockServer);
        var clock = server.Services.GetRequiredService<IClock>();
        var running = WhenReading(clock, new ClockReading(ClockTime.OnWeekday(DayOfWeek.Monday, new TimeSpan(6, 0, 0)), Dispatch.ClockState.Running));
        await clockServer.SendAsync(
            new ClockConnectedEvent(ClockName, "4.1.1", "127.0.0.1", 15),
            new ClockStateEvent(FastclockState.Running),
            new ClockTimeEvent(TimeKind.Game, new GameTime(0, Weekday.Monday, "06:00")));
        await running.WaitAsync(WaitLimit, TestContext.CancellationToken);
        var lost = WhenReading(clock, new ClockReading(null, Dispatch.ClockState.Running));

        await clockServer.EndAsync();

        var reading = await lost.WaitAsync(WaitLimit, TestContext.CancellationToken);
        Assert.IsFalse(reading.IsRunning);
    }

    private static Task<ClockReading> WhenReading(IClock clock, ClockReading expected)
    {
        var reached = new TaskCompletionSource<ClockReading>(TaskCreationOptions.RunContinuationsAsynchronously);
        clock.ReadingChanged += reading =>
        {
            if (reading == expected) reached.TrySetResult(reading);
        };
        if (clock.Reading == expected) reached.TrySetResult(expected);
        return reached.Task;
    }

    // Answers the request for the clock's events with a stream kept open, to which the test writes events.
    private sealed class EventStreamHandler : HttpMessageHandler
    {
        private readonly Pipe _stream = new();

        public Uri? RequestUri { get; private set; }

        public async Task SendAsync(params ClockEvent[] clockEvents)
        {
            var text = string.Concat(clockEvents.Select(e => $"event: {ClockEventNames.Of(e)}\ndata: {ClockEventJson.Serialize(e)}\n\n"));
            await _stream.Writer.WriteAsync(Encoding.UTF8.GetBytes(text));
        }

        public async Task EndAsync() => await _stream.Writer.CompleteAsync();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            var content = new StreamContent(_stream.Reader.AsStream());
            content.Headers.ContentType = new("text/event-stream");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _stream.Writer.Complete();
            base.Dispose(disposing);
        }
    }

    private sealed class FastclockServer(EventStreamHandler clockServer) : IsolatedServer
    {
        private const string PlanFilePath = "TestData/Varnamo-Moduldagar.json";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("DataProvider:Source", "None");
            builder.UseSetting("Clock:Source", "Fastclock");
            builder.UseSetting("Clock:ServerUrl", ClockServer);
            builder.UseSetting("Clock:Name", ClockName);
            builder.ConfigureTestServices(services =>
            {
                var plan = PlanFile.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, PlanFilePath)));
                services.AddSingleton<IBrokerDataProvider>(new TimetableBrokerDataProvider(plan));
                services.AddHttpClient(ClockServiceExtensions.FastclockHttpClientName).ConfigurePrimaryHttpMessageHandler(() => clockServer);
            });
        }
    }
}
