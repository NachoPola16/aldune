using System.Security.Cryptography;

namespace Aldune.SyncServer;

internal static class JoinPage
{
    public static IResult Show(HttpContext http)
    {
        var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18));
        http.Response.Headers["Content-Security-Policy"] =
            $"default-src 'none'; script-src 'nonce-{nonce}'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        http.Response.Headers["Referrer-Policy"] = "no-referrer";
        http.Response.Headers.CacheControl = "no-store";
        return Results.Content($$"""
            <!doctype html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>Join an Aldune space</title>
            </head>
            <body>
              <main>
                <h1>Join an Aldune space</h1>
                <p><button id="open" type="button" disabled>Open Aldune</button></p>
                <p><a href="https://github.com/NachoPola16/aldune/releases">Download Aldune for Windows or Android</a></p>
              </main>
              <script nonce="{{nonce}}">
                const button = document.getElementById("open");
                if (location.hash.startsWith("#v=1&")) {
                  button.disabled = false;
                  button.addEventListener("click", () => location.assign("aldune://join" + location.hash));
                }
              </script>
            </body>
            </html>
            """, "text/html; charset=utf-8");
    }
}
