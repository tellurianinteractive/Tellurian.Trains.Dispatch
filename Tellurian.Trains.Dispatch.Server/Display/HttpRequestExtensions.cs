using Microsoft.Net.Http.Headers;

namespace Tellurian.Trains.Dispatch.Server.Display;

public static class HttpRequestExtensions
{
    extension(HttpRequest request)
    {
        // The languages the browser asks for (Accept-Language), most preferred first.
        public IEnumerable<string> BrowserLanguages =>
            request.GetTypedHeaders().AcceptLanguage
                .OrderByDescending(language => language.Quality ?? 1)
                .Select(language => language.Value.ToString())
                .Where(language => language != "*");
    }
}
