# 9. Use OpenTelemetry with Grafana Cloud

Date: 2026-11-17

## Status

Accepted

## Context

The API writes structured JSON to the console on Render. Operators need to
search past events, group repeated exceptions, see HTTP latency and error
rates, and get an alert when errors rise. The application needs to work if
telemetry delivery fails, and the team needs to be able to change backends.
Terraform in `choco-infrastructure` manages the application's infrastructure.

The console currently includes request paths and can include a Clerk identity
in the log scope. Account deletion is tracked in
[#70](https://github.com/trduc2712/choco-api/issues/70). Telemetry sent to a
new destination must exclude personal data before it leaves the application.

## Considered Options

- **Render dashboard.** Search and filter runtime logs and inspect HTTP
  request volume. The Hobby workspace costs $0 plus compute and retains logs
  and metrics for 7 days. Pro costs $25 per month plus compute and adds
  public HTTP request logs, response latency percentiles, 14-day retention,
  and OpenTelemetry streaming for Render service metrics. The dashboard
  supports inspection of HTTP status counts, while documented notifications
  cover service events such as failures and restarts. Grouping application
  exceptions and alerting on the HTTP error rate would need another tool.
  [Plans](https://render.com/changelog/updated-plans-for-render-workspaces) ·
  [Logs](https://render.com/docs/logging) ·
  [Metrics](https://render.com/docs/service-metrics) ·
  [Plan features](https://render.com/docs/platform-features-by-plan) ·
  [Notifications](https://render.com/docs/notifications)
- **Grafana Cloud.** Send logs and metrics over OpenTelemetry Protocol (OTLP)
  to Loki and Mimir. Group exceptions in LogQL using a field supplied by the
  application. Use Grafana dashboards and alerts for HTTP latency and errors.
  After the 14-day unlimited-usage trial, the account automatically moves
  to the ongoing $0 Free plan. Free includes 50 GB of logs ingested per
  month and 10,000 active metric series per month. Logs and metrics each
  have a rolling 14-day retention window. Pro starts at $19 per month,
  with usage charges above the included quotas.
  [OTLP](https://grafana.com/docs/grafana-cloud/send-data/otlp/send-data-otlp/) ·
  [LogQL](https://grafana.com/docs/loki/latest/query/metric_queries/) ·
  [Pricing](https://grafana.com/pricing/) ·
  [Trial and billing](https://grafana.com/docs/grafana-cloud/platform/cost-management-and-billing/manage-invoices/understand-your-invoice/)
- **Self-hosted SigNoz Community.** Send logs, metrics and traces over OTLP to
  a single backend with log search, HTTP dashboards, alerts and a dedicated
  exception view backed by span events. Exception messages and stack traces
  can contain user data, so exception events would need to be sanitized
  before export. The Community edition has no license fee or vendor ingest
  quota. Compute, storage, and backups cost money, and the team sets the
  retention and capacity limits. The Docker install needs at least 4 GB of
  memory and defaults to 7 days for logs and traces and 30 days for metrics.
  [Pricing](https://signoz.io/pricing/) ·
  [Self-hosting](https://signoz.io/docs/install/docker/) ·
  [Exceptions](https://signoz.io/docs/userguide/exceptions/)

## Decision

choco-api uses OpenTelemetry with Grafana Cloud Free for logs, exception
grouping, and HTTP metrics.

- Export explicitly constructed operational events over OTLP. A log can
  include a timestamp, severity, a fixed event name, service, environment,
  release, matched route template, HTTP method, response status, and
  duration. Group faults in Loki by a stable key built from exception type
  and a code-owned operation or application frame name. Export the key and
  type with the event. Keep the key as log metadata and group it at query
  time so it does not create a metric series per exception group.
- Export aggregate request counts and duration histograms. Use bounded
  dimensions such as route template, method, and status class. The dashboard
  shows request rate, the share returning 5xx, and p95 latency. Grafana
  alerts on sustained increases in the 5xx rate.
- Build the export payload from an allowlist. Exclude raw console records,
  log scopes, audit records, account and Clerk IDs, names, emails, IP
  addresses, request and response bodies, raw URLs, headers, cookies,
  tokens, exception messages, and raw stack traces. Export no spans or
  user-linked correlation IDs. Use a fixed value for unmatched routes.
- Account deletion in #70 needs no Grafana lookup or purge in normal
  operation because the exported fields carry no account identifiers or
  user content. Aggregate metrics and sanitized events age out after
  14 days. For accidental disclosure, stop the affected export, identify
  and delete the affected Loki records, and contact the provider if data
  outside Loki needs removal.
  [Grafana Cloud log deletion](https://grafana.com/docs/grafana-cloud/send-data/logs/delete-log-lines/)
- The integration belongs in a follow-up issue. The API work covers
  instrumentation, batching, and failure isolation. Use Terraform in
  `choco-infrastructure` to manage one shared Grafana Cloud stack, its
  access policies, dashboards, alert rules, and the Render configuration
  for the OTLP endpoint and credentials. A Free account has one stack
  slot. Import the existing stack by slug if it already occupies that
  slot. Label telemetry by environment and filter dashboards and alerts
  by that label. Bootstrap the Grafana Cloud account and its initial
  Terraform credential through the Cloud Portal. Keep credentials out
  of version control.
  [Stack limits](https://grafana.com/docs/grafana-cloud/platform/pricing-and-usage/stack-plans/) ·
  [Terraform stack resource](https://registry.terraform.io/providers/grafana/grafana/latest/docs/resources/cloud_stack) ·
  [Terraform provider setup](https://github.com/grafana/terraform-provider-grafana/blob/main/docs/index.md)
- In staging, check outbound payloads for representative requests and
  failures, test alert delivery, and verify that operators can delete a
  test log. Check projected log and metric usage against the Free plan
  quotas before enabling production export.

Render's dashboard remains useful for host and deploy diagnostics. Even at
Pro, it leaves exception grouping and error-rate alerts to an additional
tool. SigNoz has a dedicated exceptions view, but running its storage,
upgrades, and backups adds a service for a small API to maintain.

## Consequences

Easier

- One service covers log search, error groups, HTTP metrics, and alerts.
- The OTLP endpoint can change without replacing the application
  instrumentation.

Harder

- Free retains only 14 days. Ingest and series usage need monitoring, and
  longer retention or sustained growth may require paid capacity.
- The team owns the exception grouping key, its LogQL queries, and its
  alert rules. A key based on code can change when the code moves.
- Sanitized telemetry has less detail for diagnosing individual failures.
  Each new field needs an explicit allowlist entry and export tests.
- Dashboards and alerts use Grafana queries and need porting if the backend
  changes. Application metrics cover requests the API receives, so
  operators still consult Render for failures before traffic reaches it.
- The first rollout needs coordinated changes in the application and
  infrastructure repositories.
