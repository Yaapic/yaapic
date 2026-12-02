// The "Bookstore API" used by the wiki sample workspace (tools/wiki): 127.0.0.1:5200, HTTP/1.1, in-memory, fixed data, reset at every start.
// Every value is fictional. The "secrets" (demo-token, demo-password, ...) protect nothing. This tool is JIT only, outside Yaapic.sln.
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Logging;

internal static class SampleApi
{
    private const string DemoToken = "demo-token";
    private const string RefreshToken = "demo-refresh-token";
    private const string DigestRealm = "bookstore";
    private const string DigestNonce = "bookstore-fixed-nonce"; // shortcut: constant nonce, no replay protection; fine for a demo

    private sealed record Book(int Id, string Title, int AuthorId, int Year, decimal Price, string[] Tags);

    private static readonly Book[] Books =
    [
        new(1, "The Example Engine", 1, 2011, 19.90m, ["fiction", "science"]),
        new(2, "Notes on Sample Data", 1, 2015, 24.50m, ["non-fiction"]),
        new(3, "A Placeholder Winter", 3, 2019, 12.00m, ["fiction"]),
        new(4, "The Mock Server Diaries", 2, 2020, 29.00m, ["non-fiction", "software"]),
        new(5, "Lorem and Ipsum", 3, 2022, 9.99m, ["poetry"]),
        new(6, "Fixtures of the Past", 2, 2023, 17.25m, ["history", "fiction"]),
    ];

    private static readonly object[] Authors =
    [
        new { id = 1, name = "Ada Example", country = "United Kingdom" },
        new { id = 2, name = "Marc Sample", country = "France" },
        new { id = 3, name = "Lena Placeholder", country = "Germany" },
    ];

    private static readonly int[] StockCycle = [12, 9, 7];
    private static int _stockCalls;

    private static string B64Url(string json) => Convert.ToBase64String(Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    // Unsigned JWT-shaped token with fixed claims (no iat/exp, so it is the same on every run).
    private static readonly string IssuedToken =
        B64Url("{\"alg\":\"none\",\"typ\":\"JWT\"}") + "." + B64Url("{\"sub\":\"demo\",\"scope\":\"books:read\",\"iss\":\"bookstore\"}") + ".";

    /// <summary>Starts the sample API on 127.0.0.1:5200 and returns once it listens.</summary>
    public static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 5200, o => o.Protocols = HttpProtocols.Http1));
        builder.Logging.ClearProviders();
        var app = builder.Build();

        app.MapGet("/api/books", (int? authorId, int? page, int? pageSize) =>
        {
            var size = Math.Clamp(pageSize ?? 20, 1, 100);
            var skip = (Math.Max(page ?? 1, 1) - 1) * size;
            return Books.Where(b => authorId is null || b.AuthorId == authorId).Skip(skip).Take(size).Select(Json);
        });
        app.MapGet("/api/books/{id:int}", (int id) => Books.FirstOrDefault(b => b.Id == id) is { } b
            ? Results.Json(Json(b)) : Results.Json(new { error = $"Book {id} not found" }, statusCode: 404));
        app.MapPost("/api/books", async (HttpRequest req) =>
        {
            var body = await ReadObject(req);
            if (body is null) return Results.Json(new { error = "Body must be a JSON object" }, statusCode: 400);
            body["id"] = 101;
            return Results.Json(body, statusCode: 201, contentType: null).WithLocation("/api/books/101");
        });
        app.MapPut("/api/books/{id:int}", async (int id, HttpRequest req) =>
        {
            var body = await ReadObject(req);
            if (body is null) return Results.Json(new { error = "Body must be a JSON object" }, statusCode: 400);
            body["id"] = id;
            return Results.Json(body);
        });
        app.MapDelete("/api/books/{id:int}", (int id) => Results.NoContent());
        app.MapGet("/api/authors", () => Authors);
        app.MapGet("/api/books.xml", () => Results.Content(BooksXml(), "application/xml"));

        app.MapPost("/api/orders", (HttpRequest req) =>
        {
            var auth = req.Headers.Authorization.ToString();
            return auth == $"Bearer {DemoToken}" || auth == $"Bearer {IssuedToken}"
                ? Results.Json(new { orderId = 5001, status = "created" }, statusCode: 201)
                : Results.Json(new { error = "Missing or invalid token" }, statusCode: 401);
        });

        app.MapPost("/api/uploads", async (HttpRequest req) =>
        {
            if (req.HasFormContentType)
            {
                var form = await req.ReadFormAsync();
                return Results.Json(new
                {
                    fields = form.Select(f => new { name = f.Key, value = f.Value.ToString() }),
                    files = form.Files.Select(f => new { field = f.Name, fileName = f.FileName, size = f.Length }),
                });
            }
            using var ms = new MemoryStream();
            await req.Body.CopyToAsync(ms);
            return Results.Json(new { contentType = req.ContentType, size = ms.Length });
        });

        app.MapGet("/api/slow", async (int? ms) =>
        {
            var wait = Math.Clamp(ms ?? 1500, 0, 10_000);
            await Task.Delay(wait);
            return Results.Json(new { waitedMs = wait });
        });
        app.MapGet("/api/status/{code:int}", (int code) =>
            code is < 200 or 204 or 205 or 304 or > 599 ? Results.StatusCode(Math.Clamp(code, 200, 599)) : Results.Json(new { status = code }, statusCode: code));
        app.MapGet("/api/stock", () => new { bookId = 1, inStock = StockCycle[(Interlocked.Increment(ref _stockCalls) - 1) % StockCycle.Length] });

        app.MapGet("/auth/basic", (HttpRequest req) =>
        {
            var h = req.Headers.Authorization.ToString();
            if (h.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase) && TryDecode(h[6..], out var pair) && pair == "demo:demo-password")
                return Results.Json(new { authenticated = true, user = "demo" });
            return Results.Json(new { error = "Invalid credentials" }, statusCode: 401, contentType: null).WithHeader("WWW-Authenticate", "Basic realm=\"bookstore\"");
        });
        app.MapGet("/auth/apikey", (HttpRequest req) => req.Headers["X-Api-Key"] == "demo-key" || req.Query["api_key"] == "demo-key"
            ? Results.Json(new { authenticated = true }) : Results.Json(new { error = "Missing or invalid API key" }, statusCode: 401));
        app.MapGet("/auth/digest", (HttpRequest req) => CheckDigest(req));
        app.MapGet("/auth/echo", (HttpRequest req) => new
        {
            method = req.Method,
            path = req.Path.Value + req.QueryString,
            headers = req.Headers.ToDictionary(h => h.Key, h => h.Value.ToString()),
        });

        app.MapPost("/oauth/token", async (HttpRequest req) =>
        {
            var form = req.HasFormContentType ? await req.ReadFormAsync() : null;
            string Field(string name) => form?[name].ToString() ?? "";
            var clientId = Field("client_id");
            var clientSecret = Field("client_secret");
            var basic = req.Headers.Authorization.ToString();
            if (basic.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase) && TryDecode(basic[6..], out var pair) && pair.Split(':', 2) is [var id, var secret])
                (clientId, clientSecret) = (id, secret);
            var clientOk = clientId == "bookstore-client" && clientSecret == "demo-secret";
            var ok = Field("grant_type") switch
            {
                "client_credentials" => clientOk,
                "password" => Field("username") == "demo" && Field("password") == "demo-password",
                "refresh_token" => Field("refresh_token") == RefreshToken,
                _ => false,
            };
            return ok
                ? Results.Json(new { access_token = IssuedToken, token_type = "Bearer", expires_in = 3600, refresh_token = RefreshToken, scope = "books:read" })
                : Results.Json(new { error = Field("grant_type") is "client_credentials" or "password" or "refresh_token" ? "invalid_client" : "unsupported_grant_type" }, statusCode: 400);
        });

        await app.StartAsync();
        return app;
    }

    private static object Json(Book b) => new { id = b.Id, title = b.Title, authorId = b.AuthorId, year = b.Year, price = b.Price, tags = b.Tags };

    private static async Task<JsonObject?> ReadObject(HttpRequest req)
    {
        try { return await JsonNode.ParseAsync(req.Body) as JsonObject; }
        catch (JsonException) { return null; }
    }

    private static bool TryDecode(string base64, out string text)
    {
        text = "";
        try { text = Encoding.UTF8.GetString(Convert.FromBase64String(base64)); return true; }
        catch (FormatException) { return false; }
    }

    private static string BooksXml() =>
        "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<books>\n" + string.Concat(Books.Select(b =>
            $"  <book id=\"{b.Id}\">\n    <title>{System.Security.SecurityElement.Escape(b.Title)}</title>\n    <authorId>{b.AuthorId}</authorId>\n    <year>{b.Year}</year>\n    <price>{b.Price.ToString(System.Globalization.CultureInfo.InvariantCulture)}</price>\n  </book>\n")) + "</books>\n";

    private static IResult CheckDigest(HttpRequest req)
    {
        var header = req.Headers.Authorization.ToString();
        if (header.StartsWith("Digest ", StringComparison.OrdinalIgnoreCase) && ParseDigest(header[7..]) is { } p
            && p.GetValueOrDefault("username") == "demo" && p.GetValueOrDefault("realm") == DigestRealm && p.GetValueOrDefault("nonce") == DigestNonce
            && p.GetValueOrDefault("qop") == "auth")
        {
            var sha = string.Equals(p.GetValueOrDefault("algorithm"), "SHA-256", StringComparison.OrdinalIgnoreCase);
            string H(string s) => Convert.ToHexStringLower(sha ? SHA256.HashData(Encoding.UTF8.GetBytes(s)) : MD5.HashData(Encoding.UTF8.GetBytes(s)));
            var ha1 = H($"demo:{DigestRealm}:demo-password");
            var ha2 = H($"{req.Method}:{p.GetValueOrDefault("uri")}");
            var expected = H($"{ha1}:{DigestNonce}:{p.GetValueOrDefault("nc")}:{p.GetValueOrDefault("cnonce")}:auth:{ha2}");
            if (string.Equals(expected, p.GetValueOrDefault("response"), StringComparison.OrdinalIgnoreCase))
                return Results.Json(new { authenticated = true, user = "demo" });
        }
        return new DigestChallenge();
    }

    private static Dictionary<string, string>? ParseDigest(string text)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in SplitOutsideQuotes(text))
        {
            var eq = part.IndexOf('=');
            if (eq < 0) return null;
            map[part[..eq].Trim()] = part[(eq + 1)..].Trim().Trim('"');
        }
        return map;
    }

    private static IEnumerable<string> SplitOutsideQuotes(string text)
    {
        var start = 0;
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '"') quoted = !quoted;
            else if (text[i] == ',' && !quoted) { yield return text[start..i]; start = i + 1; }
        }
        yield return text[start..];
    }

    // Offers SHA-256 first, then MD5 (RFC 7616 section 3.7: strongest first).
    private sealed class DigestChallenge : IResult
    {
        public async Task ExecuteAsync(HttpContext ctx)
        {
            ctx.Response.StatusCode = 401;
            ctx.Response.Headers.Append("WWW-Authenticate", $"Digest realm=\"{DigestRealm}\", qop=\"auth\", nonce=\"{DigestNonce}\", algorithm=SHA-256");
            ctx.Response.Headers.Append("WWW-Authenticate", $"Digest realm=\"{DigestRealm}\", qop=\"auth\", nonce=\"{DigestNonce}\", algorithm=MD5");
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsync("{\"error\":\"Digest authentication required\"}");
        }
    }

    private static IResult WithLocation(this IResult result, string location) => new HeaderResult(result, "Location", location);

    private static IResult WithHeader(this IResult result, string name, string value) => new HeaderResult(result, name, value);

    private sealed class HeaderResult(IResult inner, string name, string value) : IResult
    {
        public Task ExecuteAsync(HttpContext ctx)
        {
            ctx.Response.Headers[name] = value;
            return inner.ExecuteAsync(ctx);
        }
    }
}
