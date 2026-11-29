using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Monarch.Api.Security;

var oidc = new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = "https://identity.example.test/tenant/v2.0/",
    [JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable] = "api://monarch-erp"
};
var services = new ServiceCollection();
services.AddLogging();
var configured = JwtAuthenticationRegistration.AddFromConfiguration(services, Configuration(oidc));
Assert(configured, "complete OIDC configuration enables authentication");
using (var provider = services.BuildServiceProvider())
{
    var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
        .Get(JwtBearerDefaults.AuthenticationScheme);
    Assert(options.Authority == "https://identity.example.test/tenant/v2.0", "OIDC authority is normalized");
    Assert(options.Audience == "api://monarch-erp", "API audience is configured");
    Assert(options.RequireHttpsMetadata, "OIDC metadata requires HTTPS");
    Assert(!options.SaveToken, "API does not persist bearer tokens in authentication properties");
    Assert(!options.IncludeErrorDetails, "JWT error details are not exposed");
    Assert(!options.MapInboundClaims, "claim names are not silently remapped");
    Assert(options.TokenValidationParameters.ValidateIssuer, "issuer validation is enabled");
    Assert(options.TokenValidationParameters.ValidateAudience, "audience validation is enabled");
    Assert(options.TokenValidationParameters.ValidateLifetime, "token lifetime validation is enabled");
    Assert(options.TokenValidationParameters.RequireSignedTokens, "unsigned tokens are rejected");
    Assert(options.TokenValidationParameters.ClockSkew == TimeSpan.FromSeconds(30), "clock skew is bounded to 30 seconds");
}
ExpectInvalid(new Dictionary<string, string?>(), "missing OIDC configuration does not silently enable authentication", expectConfigured: false);
ExpectThrow(new Dictionary<string, string?> { [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = oidc[JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] }, "partial OIDC configuration rejected");
ExpectThrow(new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = "http://identity.example.test/tenant",
    [JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable] = "api://monarch-erp"
}, "non-HTTPS OIDC authority rejected");
ExpectThrow(new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = "https://user:pass@identity.example.test/tenant",
    [JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable] = "api://monarch-erp"
}, "authority user info rejected");
ExpectThrow(new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = "https://identity.example.test/tenant?prompt=none",
    [JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable] = "api://monarch-erp"
}, "authority query rejected");
ExpectThrow(new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = "https://identity.example.test/tenant",
    [JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable] = new string('a', 257)
}, "oversized audience rejected");
ExpectThrow(new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable] = oidc[JwtAuthenticationRegistration.OidcAuthorityEnvironmentVariable],
    [JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable] = oidc[JwtAuthenticationRegistration.OidcAudienceEnvironmentVariable],
    [JwtAuthenticationRegistration.IssuerEnvironmentVariable] = "https://legacy.example.test",
    [JwtAuthenticationRegistration.AudienceEnvironmentVariable] = "legacy-api",
    [JwtAuthenticationRegistration.SigningKeyEnvironmentVariable] = Convert.ToBase64String(new byte[32])
}, "OIDC and legacy JWT modes cannot be combined");

var legacy = new Dictionary<string, string?>
{
    [JwtAuthenticationRegistration.IssuerEnvironmentVariable] = "https://legacy.example.test",
    [JwtAuthenticationRegistration.AudienceEnvironmentVariable] = "legacy-api",
    [JwtAuthenticationRegistration.SigningKeyEnvironmentVariable] = Convert.ToBase64String(Enumerable.Range(1, 32).Select(x => (byte)x).ToArray())
};
var legacyServices = new ServiceCollection();
legacyServices.AddLogging();
Assert(JwtAuthenticationRegistration.AddFromConfiguration(legacyServices, Configuration(legacy)), "complete legacy JWT compatibility mode remains available");
using (var provider = legacyServices.BuildServiceProvider())
{
    var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
    Assert(options.TokenValidationParameters.ValidAlgorithms!.SequenceEqual(new[] { SecurityAlgorithms.HmacSha256 }), "legacy mode pins HS256");
    Assert(options.TokenValidationParameters.RequireExpirationTime, "legacy mode requires token expiry");
}

Console.WriteLine("PASS: API authentication registration security checks (22 assertions).");

static IConfiguration Configuration(IReadOnlyDictionary<string, string?> values) =>
    new ConfigurationBuilder().AddInMemoryCollection(values).Build();

static void ExpectThrow(IReadOnlyDictionary<string, string?> values, string message)
{
    try
    {
        _ = JwtAuthenticationRegistration.AddFromConfiguration(new ServiceCollection(), Configuration(values));
        throw new InvalidOperationException("Expected configuration rejection: " + message);
    }
    catch (InvalidOperationException exception) when (!exception.Message.StartsWith("Expected configuration rejection:", StringComparison.Ordinal))
    {
        Assert(true, message);
    }
}

static void ExpectInvalid(IReadOnlyDictionary<string, string?> values, string message, bool expectConfigured)
{
    var configured = JwtAuthenticationRegistration.AddFromConfiguration(new ServiceCollection(), Configuration(values));
    Assert(configured == expectConfigured, message);
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAIL: " + message);
    Console.WriteLine("PASS: " + message);
}
