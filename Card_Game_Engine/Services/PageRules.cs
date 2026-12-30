namespace Card_Game_Engine.Services;

/// <summary>
/// v0.62: what a page of this app may load. Scripts come only from the app itself, never from a text, a picture or another
/// site: whatever somebody writes into a game, it can't run in the browser of the owner and change the Library.
/// The browser keeps to it (Content-Security-Policy). The Angular dev server hands its pages out itself, without it: try a new
/// kind of file, or something from another site, with the finished build too.
/// </summary>
public static class PageRules
{
    public const string Text =
        "default-src 'self'; "
        + "script-src 'self'; "
        // Styles stand in the page itself (each component's own), and three files come from other sites (index.html)
        + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com https://cdn.jsdelivr.net/npm/bootstrap@5.0.2/; "
        + "font-src 'self' https://fonts.gstatic.com; "
        // data: and blob: are pictures, sounds and music of a game, kept in the browser or written in the game
        + "img-src 'self' data: blob:; "
        + "media-src 'self' data: blob:; "
        + "connect-src 'self' data: blob:; "
        + "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";

    /// <summary>On every answer, not only on the page: a picture opened by its own address is a page too.</summary>
    public static void UsePageRules(this IApplicationBuilder app) => app.Use((call, next) =>
    {
        call.Response.Headers.ContentSecurityPolicy = Text;
        call.Response.Headers.XContentTypeOptions = "nosniff"; // (a text is never taken for a script)
        return next();
    });
}
