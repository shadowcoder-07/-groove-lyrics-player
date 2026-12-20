# Sentry

The optional Sentry build requires a .NET SDK capable of building .NET Framework 4.8 projects on Windows and access to NuGet.

Set `SENTRY_DSN` to the project's DSN, or put it in the ignored file `.sentry-dsn.local`. The DSN is read at launch. The standard Framework build remains available through `scripts/build.ps1`.

Run `./scripts/run-sentry.ps1` to build and launch the instrumented app. Run `./scripts/run-sentry.ps1 -Test` to send a setup message and exit. Check the Sentry project for the message “Groove Sentry setup test”.

The instrumented build captures unhandled exceptions. Default personal information collection is disabled. Review event contents and obtain appropriate consent before distributing a build that sends telemetry.
