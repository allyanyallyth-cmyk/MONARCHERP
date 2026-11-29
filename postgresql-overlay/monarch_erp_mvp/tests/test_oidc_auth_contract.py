from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
AUTH = (ROOT / "src/Monarch.Api/Security/JwtAuthenticationRegistration.cs").read_text(encoding="utf-8")
DOCS = (ROOT / "docs-postgresql-central-database.md").read_text(encoding="utf-8")


def test_oidc_mode_uses_discovery_and_https_metadata():
    assert 'public const string OidcAuthorityEnvironmentVariable = "MONARCH_OIDC_AUTHORITY"' in AUTH
    assert 'public const string OidcAudienceEnvironmentVariable = "MONARCH_OIDC_AUDIENCE"' in AUTH
    assert "options.Authority = authority!.TrimEnd('/')" in AUTH
    assert "options.Audience = oidcAudience" in AUTH
    assert "options.RequireHttpsMetadata = true" in AUTH
    assert "ValidateIssuerSigningKey = true" in AUTH
    assert "ValidateIssuer = true" in AUTH
    assert "ValidateAudience = true" in AUTH
    assert "ValidateLifetime = true" in AUTH


def test_oidc_configuration_fails_closed_for_partial_or_unsafe_authorities():
    assert "oidcConfiguredCount != 2" in AUTH
    assert "authorityUri.Scheme != Uri.UriSchemeHttps" in AUTH
    assert "!string.IsNullOrEmpty(authorityUri.UserInfo)" in AUTH
    assert "!string.IsNullOrEmpty(authorityUri.Query)" in AUTH
    assert "!string.IsNullOrEmpty(authorityUri.Fragment)" in AUTH


def test_oidc_and_legacy_symmetric_jwt_modes_are_mutually_exclusive():
    assert "oidcConfiguredCount != 0 && jwtConfiguredCount != 0" in AUTH
    assert "Configure either OIDC authority/audience or legacy JWT issuer/audience/key, not both." in AUTH
    assert "ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 }" in AUTH


def test_deployment_guide_marks_oidc_as_preferred_and_documents_token_boundaries():
    assert "OIDC discovery is the preferred production mode" in DOCS
    assert "Do not accept ID tokens as API access tokens" in DOCS
    assert "The API does not store provider passwords or implement a custom token issuer." in DOCS
    assert "automated user provisioning" in DOCS
    assert "X-Monarch-Company-Id" in DOCS
    assert "X-Monarch-Branch-Id" in DOCS


ENROLLMENT = (ROOT / "src/Monarch.Api/Endpoints/IdentityEnrollmentEndpoints.cs").read_text(encoding="utf-8")


def test_identity_enrollment_routes_enforce_authorization_and_rate_limits():
    assert 'group.MapPost("/invitations"' in ENROLLMENT
    assert 'group.MapGet("/pending"' in ENROLLMENT
    assert 'group.MapPost("/{enrollmentId:guid}/approve"' in ENROLLMENT
    assert '}).RequireAuthorization().RequireRateLimiting("identity-enrollment");' in ENROLLMENT
    assert 'group.MapPost("/redeem"' in ENROLLMENT
    assert '}).AllowAnonymous().RequireRateLimiting("identity-enrollment");' in ENROLLMENT


def test_identity_enrollment_requires_https_and_exact_tenant_header_values():
    assert "if (!RequireHttps(http))" in ENROLLMENT
    assert "http.Request.IsHttps || http.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment()" in ENROLLMENT
    assert "companies.Count == 1 && branches.Count == 1" in ENROLLMENT
    assert 'Guid.TryParseExact(companies[0], "D", out company)' in ENROLLMENT
    assert 'Guid.TryParseExact(branches[0], "D", out branch)' in ENROLLMENT
    assert "company != Guid.Empty" in ENROLLMENT
    assert "branch != Guid.Empty" in ENROLLMENT


def test_identity_enrollment_never_returns_internal_argument_exception_messages():
    assert "catch (ArgumentException exception)" not in ENROLLMENT
    assert "exception.Message" not in ENROLLMENT
    assert "The identity enrollment request contains invalid values." in ENROLLMENT
    assert "The identity enrollment approval request contains invalid values." in ENROLLMENT


def test_identity_enrollment_redemption_validates_oidc_proof_before_redeeming_secret():
    proof_validation = ENROLLMENT.index("validator.ValidateAsync(request.IdToken, cancellationToken)")
    secret_redemption = ENROLLMENT.index("service.RedeemInvitationAsync(request.InvitationSecret, proof, cancellationToken)")
    assert proof_validation < secret_redemption
    assert "catch (Microsoft.IdentityModel.Tokens.SecurityTokenException) { return Results.Unauthorized(); }" in ENROLLMENT


def test_identity_invitation_secret_response_is_never_cached():
    invitation_route = ENROLLMENT.split('group.MapPost("/invitations"', 1)[1].split('group.MapPost("/redeem"', 1)[0]
    assert 'http.Response.Headers["Cache-Control"] = "no-store"' in invitation_route
    assert 'http.Response.Headers["Pragma"] = "no-cache"' in invitation_route


def test_identity_enrollment_documentation_preserves_one_time_secret_boundaries():
    guide = (ROOT / "docs/central-desktop-first-slice.md").read_text(encoding="utf-8")
    assert "Cache-Control: no-store" in guide
    assert "Pragma: no-cache" in guide
    assert "represented in PostgreSQL by hashes" in guide
    assert "does not immediately grant access" in guide
    assert "still require environment-specific integration testing" in guide



GENERAL_LEDGER_ENDPOINTS = (ROOT / "src/Monarch.Api/Endpoints/GeneralLedgerEndpoints.cs").read_text(encoding="utf-8")


def test_general_ledger_api_never_returns_internal_exception_messages():
    assert "catch (ArgumentException exception)" not in GENERAL_LEDGER_ENDPOINTS
    assert "catch (InvalidOperationException exception)" not in GENERAL_LEDGER_ENDPOINTS
    assert "exception.Message" not in GENERAL_LEDGER_ENDPOINTS
    assert "The central API rejected the request. Review the submitted values." in GENERAL_LEDGER_ENDPOINTS
    assert "The central API reported an operation conflict. Refresh the record and verify its current state." in GENERAL_LEDGER_ENDPOINTS


TENANT_DISCOVERY_ENDPOINTS = (ROOT / "src/Monarch.Api/Endpoints/TenantDiscoveryEndpoints.cs").read_text(encoding="utf-8")


def test_tenant_discovery_api_never_returns_internal_exception_messages():
    assert "catch (ArgumentException exception)" not in TENANT_DISCOVERY_ENDPOINTS
    assert "exception.Message" not in TENANT_DISCOVERY_ENDPOINTS
    assert "The tenant discovery request contains invalid values." in TENANT_DISCOVERY_ENDPOINTS


def test_central_desktop_guide_matches_delivered_read_only_gl_views():
    guide = (ROOT / "docs/central-desktop-first-slice.md").read_text(encoding="utf-8")
    assert "journal list/detail, and trial-balance report" in guide
    assert "No account creation, journal creation, journal posting" in guide
    assert "Keep the delivered account, journal list/detail, and trial-balance UI read-only" in guide
    assert "fixed, generic client messages" in guide

def test_tenant_discovery_database_failures_return_generic_service_unavailable():
    assert "catch (Npgsql.NpgsqlException)" in TENANT_DISCOVERY_ENDPOINTS
    assert "StatusCodes.Status503ServiceUnavailable" in TENANT_DISCOVERY_ENDPOINTS
    assert "Tenant discovery is temporarily unavailable. Retry later." in TENANT_DISCOVERY_ENDPOINTS
    assert "exception.Message" not in TENANT_DISCOVERY_ENDPOINTS

def test_tenant_discovery_documentation_covers_generic_database_failure_response():
    guide = (ROOT / "docs/central-desktop-first-slice.md").read_text(encoding="utf-8")
    assert "maps PostgreSQL provider failures to a fixed HTTP 503 response" in guide
    assert "Database exception text and connection details are not returned" in guide

def test_general_ledger_database_failures_return_generic_service_unavailable():
    assert "catch (Npgsql.NpgsqlException)" in GENERAL_LEDGER_ENDPOINTS
    assert "StatusCodes.Status503ServiceUnavailable" in GENERAL_LEDGER_ENDPOINTS
    assert "The central service is temporarily unavailable. Retry after service recovery." in GENERAL_LEDGER_ENDPOINTS
    assert "exception.Message" not in GENERAL_LEDGER_ENDPOINTS

def test_general_ledger_database_failure_documentation_matches_api_boundary():
    guide = (ROOT / "docs/central-desktop-first-slice.md").read_text(encoding="utf-8")
    assert "The General Ledger API applies the same database error boundary" in guide
    assert "Provider exception text, SQL details, and connection information are not returned" in guide


def test_identity_enrollment_database_failures_are_generic_service_unavailable():
    assert ENROLLMENT.count('catch (Npgsql.NpgsqlException)') == 4
    assert ENROLLMENT.count('StatusCodes.Status503ServiceUnavailable') == 4
    assert ENROLLMENT.count('Identity enrollment is temporarily unavailable. Retry after service recovery.') == 4
    assert 'exception.Message' not in ENROLLMENT
