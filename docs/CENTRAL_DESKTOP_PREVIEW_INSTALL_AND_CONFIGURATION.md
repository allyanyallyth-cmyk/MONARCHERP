# MONARCH Central Desktop Preview — Installation and Runtime Configuration

Status: controlled preview; this guide does not certify the full ERP as production-ready.

## 1. What this package is

The Central Desktop Preview is a Windows WPF client targeting `.NET 8.0-windows`. It is a read-oriented central client that signs in with Microsoft Entra ID using MSAL public-client authentication, then calls the Central API over HTTPS to discover authorized companies/branches and read General Ledger data.

The desktop client does **not** connect directly to Neon/PostgreSQL. The API is the server-side boundary; PostgreSQL authorization and tenant context must be enforced by the API on every request.

## 2. Install

1. Extract the downloaded `MONARCH-Release-Win-x64.zip`.
2. Keep the inner archive structure intact. Do not separate files from the `Payload` directory.
3. Run `Installer/MONARCH-Central-Desktop-Setup.exe`.
4. If Windows reports a publisher or SmartScreen warning, verify the source and the release checksum with the project maintainer before proceeding.
5. The installer package requires Windows x64 and the .NET 8 Desktop Runtime x64. Install the official Microsoft .NET 8 Desktop Runtime if it is not already present.

## 3. Required runtime configuration

The client reads these four environment variables when it starts:

| Variable | Required value |
|---|---|
| `MONARCH_CENTRAL_API_BASE_URL` | Absolute API base URL ending with `/`; HTTPS is mandatory except HTTP loopback for development. Example shape: `https://api.example.invalid/`. |
| `MONARCH_OIDC_AUTHORITY` | The identity-provider authority/tenant URL configured for the API's OIDC issuer. |
| `MONARCH_OIDC_DESKTOP_CLIENT_ID` | Public client application (desktop/native) client ID. Never put a client secret in the desktop app. |
| `MONARCH_OIDC_API_SCOPES` | Space- or semicolon-separated delegated API scopes requested by the desktop client. |

Do not copy the example URL literally. Obtain the production API URL, issuer/authority, desktop client ID, and exact delegated scopes from the deployment configuration owner. The issuer, audience, client registration, redirect URI, and API scope must agree with the server-side OIDC configuration.

### Set variables for the current PowerShell session

Replace every placeholder with values supplied by the deployment owner:

```powershell
$env:MONARCH_CENTRAL_API_BASE_URL = "https://YOUR-API-HOST/"
$env:MONARCH_OIDC_AUTHORITY = "https://login.microsoftonline.com/YOUR-TENANT-ID"
$env:MONARCH_OIDC_DESKTOP_CLIENT_ID = "YOUR-PUBLIC-DESKTOP-CLIENT-ID"
$env:MONARCH_OIDC_API_SCOPES = "api://YOUR-API-APP-ID/access_as_user"
```

Then launch the installed Central Desktop application from that same PowerShell session. These session-scoped values disappear when the session closes. For a managed deployment, use the organization's approved device configuration process rather than embedding credentials in source code or installer files.

Do not set an API URL or OIDC values to guessed values. Do not use a client secret in a native desktop public client.

## 4. First sign-in and expected behavior

1. Start the application after configuring all four variables.
2. Choose **Sign in**. MSAL opens the system browser for interactive authentication when silent authentication is unavailable.
3. Complete the identity-provider sign-in and consent flow, if the tenant requires consent.
4. The application requests the list of companies granted to the signed-in identity.
5. Select an authorized company, then an authorized branch.
6. The client requests the branch's active General Ledger accounts from the API.
7. Journal list/details views are read-only in this preview. This client slice does not provide journal posting or general ledger mutation controls.

An empty company list means the authenticated identity currently has no active company grants returned by the API; it is not proof that the database is empty or that the user should be granted broader access.

## 5. Security and operational requirements

- Use HTTPS for every non-loopback API endpoint.
- Treat the desktop application as a public client. No client secret belongs in the app, repository, installer, or environment variables on user devices.
- Enforce token issuer, audience, scope, and authorization checks in the API.
- Re-check company, branch, and permission access on the server for every operation. Client-side selection is not an authorization boundary.
- Bind tenant context transaction-locally on the PostgreSQL connection and prevent context reuse across pooled connections.
- Do not expose database connection strings or Neon credentials to the desktop client.
- Do not retry an uncertain financial write automatically. Reconcile server state before a user retries.
- The MSAL provider in this preview uses an in-memory token cache; sign-in may be required again after the application closes.

## 6. Troubleshooting

| Symptom | Check |
|---|---|
| Sign in button is disabled or configuration warning appears | Confirm all four required environment variables are present in the process environment and correctly formatted. Restart the app after changing them. |
| Browser sign-in fails | Verify tenant authority, public desktop client ID, native/public-client registration, redirect URI `http://localhost`, and tenant policy. |
| API returns 401 | Verify issuer, audience, delegated scope, token validation, and that the desktop app requests the scope exposed by this API. |
| API returns 403 | Verify the identity's company/branch grants and server-side role/permission assignments. Do not work around this by trusting client-supplied tenant IDs. |
| Company list is empty | Confirm the API's identity-to-company grants and active status. |
| Accounts or journals fail to load | Check API health/logs, route contract, database connectivity, and PostgreSQL authorization context on the server. A successful desktop build alone does not validate these runtime dependencies. |

## 7. Release verification still required

This preview is not a complete commercial ERP. Before production approval, verify on supported Windows 10/11 x64 machines:

- Install, first launch, sign-in, sign-out, upgrade, and uninstall.
- Real OIDC token issuance and API validation against the deployed issuer/audience/scopes.
- API-to-PostgreSQL runtime connectivity, migrations, pooling, and transaction-local tenant context.
- Cross-company and cross-branch isolation, including denied reads and writes.
- Financial posting invariants, duplicate prevention, concurrency, retry/restart recovery, and audit trails.
- Backup/restore, operational monitoring, and deployment rollback.

No production readiness claim should be made until these tests have passing evidence.
