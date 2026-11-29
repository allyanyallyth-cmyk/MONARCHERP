# MONARCH central desktop — first GL read-only slice

**Status:** isolated .NET 8 WPF client builds and its configuration validation tests pass in GitHub Actions. This is not a production release and has not completed a live identity-provider login or a hosted API/Neon runtime smoke test.

## Scope delivered

- Separate Monarch.Desktop.Central WPF application targeting net8.0-windows.
- MSAL public-client authentication using the existing Monarch.Desktop.Authentication component.
- Authenticated tenant discovery for companies and branches.
- Read-only General Ledger account listing, journal list/detail, and trial-balance report through the existing HttpGeneralLedgerStore.
- HTTPS-only API transport, bounded 30-second client timeout, and fail-closed error handling.
- No SQLite store is constructed or used by this application. It has no automatic local-mode fallback.
- The existing Monarch.Desktop net461 local application and its SQLite workflow are unchanged.
- No account creation, journal creation, journal posting, offline financial posting, or module cutover is exposed by this first slice.

## Required machine environment

Set these variables for the Windows user/process that launches the central client:

| Variable | Required value |
|---|---|
| MONARCH_CENTRAL_API_BASE_URL | Absolute HTTPS API origin/base URL ending in / |
| MONARCH_OIDC_AUTHORITY | HTTPS authority of the configured identity provider |
| MONARCH_OIDC_DESKTOP_CLIENT_ID | Registered desktop public-client application ID (GUID for the current MSAL options) |
| MONARCH_OIDC_API_SCOPES | One or more delegated API scopes, separated by spaces or semicolons |

The desktop is a public client. Do not create or embed a client secret. The current MSAL component uses the system browser and the http://localhost loopback redirect; register that exact redirect URI in the identity provider.

Do not put the PostgreSQL connection string or tenant-context HMAC key in the desktop. Those secrets remain server-side in the API host.

## Server prerequisites

The API must have valid MONARCH_OIDC_AUTHORITY and MONARCH_OIDC_AUDIENCE settings and a working PostgreSQL runtime connection. The identity provider must issue an access token for the API audience and configured scope. The authenticated identity must already be linked to an active MONARCH user, company, branch grant, and the relevant database permissions.

A READY Vercel deployment alone does not establish that these prerequisites are satisfied. The existing Preview deployment's SSO protection and the live Npgsql-to-Neon runtime connection must be tested through an authorized session.

## CI acceptance performed

Workflow: MONARCH central desktop slice

- Restored the central WPF project on windows-2022.
- Built the WPF client for .NET 8.
- Ran seven configuration security assertions: valid HTTPS config, scope parsing, missing config rejection, non-loopback HTTP rejection, insecure authority rejection, invalid client ID rejection, and reserved OIDC scope rejection.
- Published a framework-dependent win-x64 package.
- Verified required executable/runtime/authentication files and confirmed the PostgreSQL server provider assembly is not shipped with the desktop client.

These checks do not simulate an actual interactive MSAL login or a real hosted API call.

## Remaining acceptance gates

1. Register/configure the actual identity provider and desktop public client; validate redirect URI, issuer, audience, scopes, PKCE, token refresh, logout, and API authorization.
2. Run an authorized end-to-end sign-in against the Preview API and verify company/branch discovery plus account reads from Neon.
3. Add UI-level tests for expired tokens, revoked grants, 401/403, timeouts, cancellation, and rapid tenant switching.
4. Keep the delivered account, journal list/detail, and trial-balance UI read-only until the live hosted test passes; any future draft creation or posting workflow requires a separate approval, audit, idempotency, and reconciliation design.
5. Keep offline financial posting disabled until durable outbox synchronization, idempotency, revocation, conflict handling, and reconciliation are implemented and tested.
6. Do not merge this slice into the existing production desktop or mark MONARCH customer-ready until installer, Windows 10/11 runtime, upgrade, backup/restore, and release gates pass.


## UI safety hardening (2026-11-28)

- Central UI actions are serialized through one busy-state gate; sign-in, sign-out, tenant selectors, and ledger tabs are disabled while a request is running.
- Ledger views remain unavailable until an authenticated session and a selected authorized branch are present.
- Selection-binding changes use `try/finally` so an exception cannot leave the selection-change guard permanently enabled.
- User-facing failures are mapped to safe categories rather than displaying arbitrary exception messages.
- The desktop sends company and branch selectors only. It does not send a user ID header; the API must derive the authenticated user from the validated bearer token and re-check tenant grants server-side.
- A Python regression contract checks these safety properties. It is a source-contract test, not a substitute for WPF UI automation or a live identity/API integration test.


## Journal detail view

The central desktop now supports selecting a journal from the read-only journal list and explicitly requesting its detail from the authenticated General Ledger API. The detail panel displays journal metadata and line-level account IDs, descriptions, debit and credit minor units, plus created/posted/reversal audit identifiers. It does not expose draft creation, posting, reversal, or any other write action. The journal detail adapter contract is covered by the existing HTTP adapter tests; the UI path is additionally guarded by a Python source-contract regression. Live API/Neon execution remains a separate release gate.


## Identity enrollment API security boundary

The API identity-enrollment endpoints are a separate server-side identity-linking flow; they do not replace the desktop's MSAL sign-in or automatically provision users.

- Invitation creation, pending-list access, and approval require an authenticated principal and server-side authorization; all enrollment routes are rate-limited.
- Redemption is anonymous by design but rate-limited, HTTPS-only outside Development, and requires a separately validated OIDC ID-token proof before the one-time invitation secret is redeemed.
- Invitation secrets and OIDC nonces are random, short-lived, and represented in PostgreSQL by hashes. The database redemption function enforces expiry, nonce matching, and one-time use.
- The one-time invitation response sets `Cache-Control: no-store` and `Pragma: no-cache`; the response must never be logged, cached, or copied into analytics.
- Approval is a separate authorized action. A successful redemption only creates a pending claim; it does not immediately grant access.
- The live identity provider, enrollment client registration, and end-to-end issuance/redemption/approval sequence still require environment-specific integration testing before production use.


## API error disclosure hardening

The General Ledger and tenant-discovery HTTP boundaries return fixed, generic client messages for validation failures and operation conflicts. They do not serialize raw exception messages into Problem Details responses. Regression contracts assert that neither endpoint reintroduces `exception.Message` disclosure. This source-level check complements, but does not replace, runtime API security testing.

Tenant discovery also maps PostgreSQL provider failures to a fixed HTTP 503 response. Database exception text and connection details are not returned to desktop clients; transient failures can be retried after service recovery.

The General Ledger API applies the same database error boundary: PostgreSQL provider failures return a fixed HTTP 503 response. Provider exception text, SQL details, and connection information are not returned to desktop clients.


### Identity-enrollment database failure boundary

All four identity-enrollment operations (invitation creation, invitation redemption, pending-list retrieval, and approval) map PostgreSQL provider failures to a fixed HTTP 503 response. Provider exception text, SQL details, and connection information are not returned to callers; clients may retry after service recovery.
