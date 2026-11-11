# SailNexus Grafana Dashboards

Dashboard-as-code for the Prometheus `/metrics` endpoint exposed by the
ASP.NET backend (see `Program.cs` — `app.MapMetrics()`). Two dashboards
ship out of the box:

- **`dashboards/api-latency.json`** — request rates, error rates, and
  per-route latency percentiles for the HTTP API.
- **`dashboards/scraper-success.json`** — scraper run outcomes, success
  rate over time, and per-operation duration.

Both source from the `prometheus_http_requests_total`,
`http_request_duration_seconds`, `api_request_duration_ms`, and
`scraper_operations_total` series defined by
`Monitoring/MetricsService.cs` and `prometheus-net.AspNetCore`.

## Wiring up locally

The provisioning files in `provisioning/` are picked up automatically by
the standard Grafana Docker image:

```bash
docker run -d --name=grafana \
  -p 3000:3000 \
  -v "$(pwd)/monitoring/grafana/provisioning:/etc/grafana/provisioning" \
  -v "$(pwd)/monitoring/grafana/dashboards:/var/lib/grafana/dashboards" \
  -e GF_SECURITY_ADMIN_PASSWORD=admin \
  grafana/grafana:11.1.0
```

The provisioned datasource expects Prometheus reachable at
`http://prometheus:9090`. If you run Prometheus on the host instead,
override `PROMETHEUS_URL` in `provisioning/datasources/prometheus.yml`.

## Adding a new dashboard

1. Drop the exported JSON in `dashboards/`.
2. Make sure the `uid` is stable (so dashboard URLs don't churn between
   restarts) and that the datasource reference uses
   `${DS_PROMETHEUS}` rather than a hardcoded uid.
3. Restart Grafana — `provisioning/dashboards/sailnexus.yml` reloads
   every 30s in dev.
