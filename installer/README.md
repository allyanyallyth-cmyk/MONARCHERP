# MONARCH Central Preview release packaging

This automation publishes the .NET 8 Windows x64 central desktop preview into a Release folder, validates required files, and compiles an Inno Setup installer.

**Preview limitations:** this is not the complete ERP. It is framework-dependent and requires .NET 8 Desktop Runtime x64 plus configured API and OIDC settings. Authentication and live service integration are not yet fully configured for end users.

Trigger the workflow manually in GitHub Actions after this branch is available. Download the artifact named `MONARCH-CENTRAL-RELEASE-AND-INSTALLER`.
