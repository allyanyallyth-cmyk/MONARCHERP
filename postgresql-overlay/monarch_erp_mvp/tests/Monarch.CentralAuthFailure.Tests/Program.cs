using System.Net;
using System.Net.Http;
using Monarch.Core.Abstractions;
using Monarch.Core.Remote;

var tenant = new TenantScope(
    Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"),
    Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb"),
    Guid.Empty);

await VerifyFailure(HttpStatusCode.Unauthorized, typeof(LedgerAuthenticationException),
    "401 requires re-authentication");
await VerifyFailure(HttpStatusCode.Forbidden, typeof(UnauthorizedAccessException),
    "403 is an authorization denial");
await VerifyFailure(HttpStatusCode.BadRequest, typeof(ArgumentException),
    "400 is rejected as invalid request");
await VerifyFailure(HttpStatusCode.InternalServerError, typeof(HttpRequestException),
    "500 is a transport/API failure without raw server detail");

var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
{
    Content = new StringContent("[]")
});
using var http = NewClient(handler);
var invalidToken = new FixedTokenProvider("bad token with spaces");
var store = new HttpGeneralLedgerStore(http, invalidToken);
var tokenRejected = false;
try { await store.GetAccountsAsync(tenant); }
catch (UnauthorizedAccessException) { tokenRejected = true; }
Assert(tokenRejected, "malformed bearer token is rejected locally");
Assert(handler.RequestCount == 0, "malformed bearer token never reaches HTTP transport");

var emptyToken = new FixedTokenProvider(" ");
var emptyStore = new HttpGeneralLedgerStore(http, emptyToken);
var emptyRejected = false;
try { await emptyStore.GetAccountsAsync(tenant); }
catch (UnauthorizedAccessException) { emptyRejected = true; }
Assert(emptyRejected, "empty bearer token is rejected locally");
Assert(handler.RequestCount == 0, "empty bearer token never reaches HTTP transport");

Console.WriteLine("PASS: central authentication/authorization failure checks (12 assertions).");

static async Task VerifyFailure(HttpStatusCode status, Type expected, string description)
{
    var handler = new StubHandler(_ => new HttpResponseMessage(status)
    {
        Content = new StringContent("{\"title\":\"Sensitive internal diagnostic\"}")
    });
    using var http = NewClient(handler);
    var store = new HttpGeneralLedgerStore(http, new FixedTokenProvider("valid-contract-token"));
    Exception? observed = null;
    try
    {
        await store.GetAccountsAsync(new TenantScope(
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa"),
            Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb"),
            Guid.Empty));
    }
    catch (Exception exception) { observed = exception; }

    Assert(observed is not null && observed.GetType() == expected, description);
    Assert(observed is null || !observed.Message.Contains("Sensitive internal diagnostic", StringComparison.Ordinal),
        "server diagnostic body is not exposed to caller");
}

static HttpClient NewClient(HttpMessageHandler handler) => new(handler)
{
    BaseAddress = new Uri("https://api.example.test/api/v1/general-ledger/"),
    Timeout = TimeSpan.FromSeconds(30)
};

static void Assert(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + description);
    Console.WriteLine("PASS: " + description);
}

sealed class FixedTokenProvider(string token) : IAccessTokenProvider
{
    public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(token);
}

sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    : HttpMessageHandler
{
    public int RequestCount { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        RequestCount++;
        return Task.FromResult(responder(request));
    }
}
