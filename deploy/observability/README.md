# Observability stack (F18)

Production telemetry for APEC Shield: the API (and later the AI service) export **traces, metrics and logs over
OTLP** to an OpenTelemetry Collector, which forwards them to **Tempo** (traces), **Prometheus** (metrics) and
**Loki** (logs). **Grafana** shows the two provisioned dashboards and evaluates the alert rules.

```
api ──OTLP──▶ otel-collector ──▶ tempo        (traces, W3C traceparent: browser → API → SQL → AI service)
                     │──────────▶ prometheus  (scrapes the collector's :8889)
                     └──────────▶ loki        (logs, correlated by trace id)
                                    ▲
                               grafana (dashboards + alerts)
```

## Start

```bash
cd deploy
docker compose -f docker-compose.yml -f observability/docker-compose.observability.yml up -d
```

Grafana listens on `127.0.0.1:3000` only (reach it through an SSH tunnel or the college VPN). Set
`GRAFANA_ADMIN_PASSWORD` in `.env` first. Image tags are pinned in the compose file; review and bump them on purpose.

## What is provisioned

| File | Content |
|---|---|
| `otel-collector.yaml` | OTLP receivers (gRPC 4317, HTTP 4318), batch, exporters to Tempo, Prometheus, Loki |
| `prometheus.yml` | Scrapes the collector |
| `tempo.yaml`, `loki.yaml` | Single-node, local storage; retention 14 days (traces) / 30 days (logs) |
| `grafana/provisioning/datasources/datasources.yaml` | Prometheus, Tempo, Loki with trace ↔ log links |
| `grafana/dashboards/exam-operations.json` | Active attempts, terminations by reason, violations by type, answer-save p50/p95/p99, 5xx rate |
| `grafana/dashboards/platform-ai.json` | Request rate/latency per route, AI jobs by status, LLM budget, notifications, outbox failures |
| `grafana/provisioning/alerting/rules.yaml` | The five alert rules below |

## Alert rules

| Alert | Condition | Meaning |
|---|---|---|
| Answer save slow | p95 of `apec_answer_save_duration_ms` > 500 ms for 5 min | DB or lock contention during an exam (SLO is 300 ms) |
| 5xx rate | 5xx responses > 1 % of requests for 5 min | Server errors |
| Lab connection loss | `increase(apec_attempts_terminated_total{reason="ConnectionLost"}[2m]) > 5` | Network problem in a computer lab |
| AI job failures | failed / all AI jobs > 20 % over 15 min | AI service or OpenRouter problem |
| LLM budget low | `apec_llm_daily_budget_remaining` < 0.1 | Less than 10 % of the daily LLM budget left (exported by the AI service) |

Contact points are not provisioned: add the college's channel (e-mail or Telegram) in Grafana → Alerting.

## Metric names

Meter `ApecShield.Exam` (see `ApecTelemetry` in the backend). Prometheus adds `_total` to counters:
`apec_attempts_active`, `apec_attempts_terminated_total{reason}`, `apec_violations_total{type}`,
`apec_answer_save_duration_ms_bucket`, `apec_ai_jobs_total{type,status}`, `apec_notifications_delivered_total{channel}`,
`apec_outbox_failures_total{dead}`. ASP.NET Core: `http_server_request_duration_seconds_*{http_route,http_response_status_code}`.

Business audit (who did what) stays in the `AuditLogs` table and is **not** exported here; technical logs never contain
personal data, answers or secrets.
