using Tellurian.Trains.Dispatch.Texts;

namespace Tellurian.Trains.Dispatch.Server.Display;

public static class HttpRequestExtensions
{
    private const string LanguageCookie = "Tellurian.Trains.Dispatch.Language";

    extension(HttpRequest request)
    {
        // The language chosen on a page, and then those the browser asks for (Accept-Language), most preferred first.
        public IEnumerable<string> BrowserLanguages =>
            request.GetTypedHeaders().AcceptLanguage
                .OrderByDescending(language => language.Quality ?? 1)
                .Select(language => language.Value.ToString())
                .Where(language => language != "*")
                .Prepend(request.Cookies[LanguageCookie])
                .OfType<string>();
    }

    extension(HttpResponse response)
    {
        // Keeps the language chosen on a page for this browser. False when the GUI has no texts in it.
        public bool TryKeepLanguage(string language)
        {
            if (!GuiLanguages.Has(language)) return false;
            response.Cookies.Append(LanguageCookie, language, new CookieOptions
            {
                MaxAge = TimeSpan.FromDays(365),
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
            });
            return true;
        }
    }
}
