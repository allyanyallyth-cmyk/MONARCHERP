using Microsoft.IdentityModel.JsonWebTokens;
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

using (var rsa = System.Security.Cryptography.RSA.Create(2048))
{
    const string trustedIssuer = "https://identity.example.test/tenant/v2.0";
    const string enrollmentClient = "monarch-enrollment-client";
    var signingKey = new RsaSecurityKey(rsa) { KeyId = "monarch-test-key" };
    var metadata = new Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration
    {
        Issuer = trustedIssuer
    };
    metadata.SigningKeys.Add(signingKey);
    var configurationManager = new StaticOidcConfigurationManager(metadata);
    var bearerOptions = new JwtBearerOptions { ConfigurationManager = configurationManager };
    var optionsMonitor = new StaticOptionsMonitor<JwtBearerOptions>(bearerOptions);
    var enrollmentConfiguration = Configuration(new Dictionary<string, string?>
    {
        [OidcEnrollmentProofValidator.ClientIdEnvironmentVariable] = enrollmentClient
    });
    var validator = new OidcEnrollmentProofValidator(optionsMonitor, enrollmentConfiguration);
    var now = DateTimeOffset.UtcNow;

    var validToken = CreateEnrollmentIdToken(rsa, signingKey.KeyId!, trustedIssuer,
        enrollmentClient, now, now.AddMinutes(-1), "invitation-nonce");
    var proof = await validator.ValidateAsync(validToken);
    Assert(proof.Issuer == trustedIssuer && proof.Subject == "user-123" &&
        proof.Nonce == "invitation-nonce",
        "OIDC enrollment proof validates signature, issuer, audience, freshness and extracts nonce");

    await ExpectTokenRejected(validator, CreateEnrollmentIdToken(rsa, signingKey.KeyId!,
        trustedIssuer, "different-client", now, now.AddMinutes(-1), "invitation-nonce"),
        "OIDC enrollment proof rejects an ID token issued to another client");

    await ExpectTokenRejected(validator, CreateEnrollmentIdToken(rsa, signingKey.KeyId!,
        "https://attacker.example.test", enrollmentClient, now, now.AddMinutes(-1), "invitation-nonce"),
        "OIDC enrollment proof rejects an untrusted issuer");

    await ExpectTokenRejected(validator, CreateEnrollmentIdToken(rsa, signingKey.KeyId!,
        trustedIssuer, enrollmentClient, now.AddMinutes(-10), now.AddMinutes(-10), "invitation-nonce"),
        "OIDC enrollment proof rejects stale authentication");

    await ExpectTokenRejected(validator, CreateEnrollmentIdToken(rsa, signingKey.KeyId!,
        trustedIssuer, enrollmentClient, now.AddSeconds(60), now.AddSeconds(60), "invitation-nonce"),
        "OIDC enrollment proof rejects future-issued authentication");

    await ExpectTokenRejected(validator, CreateEnrollmentIdToken(rsa, signingKey.KeyId!,
        trustedIssuer, enrollmentClient, now, now.AddMinutes(-1), "invitation-nonce",
        authorizedParty: "another-client"),
        "OIDC enrollment proof rejects mismatched authorized party");
}

Console.WriteLine("PASS: API authentication registration and OIDC enrollment proof checks (28 assertions).");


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


static string CreateEnrollmentIdToken(
    System.Security.Cryptography.RSA rsa, string keyId, string issuer, string audience,
    DateTimeOffset issuedAt, DateTimeOffset authenticatedAt, string nonce,
    string? authorizedParty = null)
{
    var claims = new Dictionary<string, object>
    {
        ["sub"] = "user-123",
        ["nonce"] = nonce,
        ["iat"] = issuedAt.ToUnixTimeSeconds(),
        ["auth_time"] = authenticatedAt.ToUnixTimeSeconds()
    };
    if (authorizedParty is not null) claims["azp"] = authorizedParty;
    var descriptor = new SecurityTokenDescriptor
    {
        Issuer = issuer,
        Audience = audience,
        NotBefore = DateTime.UtcNow.AddSeconds(-5),
        Expires = DateTime.UtcNow.AddMinutes(2),
        Claims = claims,
        SigningCredentials = new SigningCredentials(
            new RsaSecurityKey(rsa) { KeyId = keyId }, SecurityAlgorithms.RsaSha256)
    };
    return new JsonWebTokenHandler().CreateToken(descriptor);
}

static async Task ExpectTokenRejected(
    OidcEnrollmentProofValidator validator, string token, string message)
{
    try
    {
        _ = await validator.ValidateAsync(token);
        throw new InvalidOperationException("Expected OIDC token rejection: " + message);
    }
    catch (SecurityTokenException exception) when (
        !exception.Message.StartsWith("Expected OIDC token rejection:", StringComparison.Ordinal))
    {
        Assert(true, message);
    }
}

sealed class StaticOidcConfigurationManager(
    Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration configuration)
    : Microsoft.IdentityModel.Protocols.IConfigurationManager<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration>
{
    public Task<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration> GetConfigurationAsync(
        CancellationToken cancel) => Task.FromResult(configuration);
    public void RequestRefresh() { }
}

sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue => value;
    public T Get(string? name) => value;
    public IDisposable? OnChange(Action<T, string?> listener) => null;
}
