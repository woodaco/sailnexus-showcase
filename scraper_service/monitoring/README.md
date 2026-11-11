# Health Monitoring System

This directory contains the comprehensive health monitoring system for the Python Scraper Service. The health monitor provides real-time monitoring of all service dependencies, system resources, performance metrics, and automatic recovery mechanisms.

## 🎯 Features

### 1. Comprehensive Health Check Endpoints
- **Basic Health Checks**: Quick connectivity tests for all services
- **Detailed Health Checks**: Response time measurements and service status
- **Deep Health Checks**: Service-specific diagnostics and functionality tests

### 2. Service Dependency Monitoring
- **Redis**: Cache service monitoring with Redis-specific metrics
- **Qdrant**: Vector database health and collection status
- **Local LLM**: LLM service availability and model status
- **ASP.NET Core API**: Backend API connectivity
- **FlareSolverr**: Cloudflare bypass service (optional)

### 3. Performance Metrics Collection
- **System Metrics**: CPU, memory, disk usage, network connections
- **Application Metrics**: Request rates, response times, error counts
- **Performance Baselines**: Automatic baseline establishment for anomaly detection
- **Historical Tracking**: Metrics storage with configurable retention

### 4. Resource Usage Tracking
- **Real-time Monitoring**: 30-second intervals for system metrics
- **Alert Thresholds**: Configurable thresholds for CPU, memory, disk
- **Load Monitoring**: System load averages and connection tracking
- **Swap Monitoring**: Memory swap usage tracking

### 5. Auto-Recovery Mechanisms
- **Circuit Breaker Pattern**: Prevent cascading failures
- **Automatic Recovery**: Retry failed services with exponential backoff
- **Service Restart**: Docker container restart capabilities (Linux/macOS)
- **Connection Pool Recovery**: Database and cache connection recovery

## 🏗️ Architecture

### Core Components

#### `HealthMonitor` Class
- Main orchestrator for all health monitoring activities
- Manages service registry and health status tracking
- Coordinates background monitoring tasks
- Provides a single canonical health status API

#### `ServiceHealth` Class
- Individual service health tracking
- Status history and failure counting
- Recovery attempt tracking
- Service-specific configuration

#### `SystemMetrics` Class
- System resource monitoring
- Performance baseline comparison
- Historical metrics storage
- Alert threshold checking

#### `PerformanceBaseline` Class
- Automatic baseline establishment
- Anomaly detection capabilities
- Adaptive threshold adjustment
- Performance trend analysis

## 📊 Health Check Types

### Basic Health Checks
```python
health_status = await health_monitor.get_health_status("basic")
```
- Quick connectivity tests
- Binary status (healthy/unhealthy)
- Minimal system resource usage
- Response time: ~100-500ms

### Detailed Health Checks
```python
health_status = await health_monitor.get_health_status("detailed")
```
- Response time measurements
- Service-specific status details
- System resource metrics
- Error count tracking
- Response time: ~500-2000ms

### Deep Health Checks
```python
health_status = await health_monitor.get_health_status("deep")
```
- Service-specific functionality tests
- Database query tests
- Model inference tests (Local LLM)
- Collection verification (Qdrant)
- Response time: ~2-10 seconds

## 🔧 Configuration

### Configuration Source

**IMPORTANT**: All configuration values come from the DATABASE via the ASP.NET Core API.
The Python service fetches configuration from the .NET backend at startup.

#### Bootstrap Environment Variables (Required)
Only these bootstrap variables are set via environment:
```bash
# Required - URL to fetch all other configuration from
ASPNET_BASE_URL=http://your-backend:7106

# Required - Authentication for API calls
PYTHON_SCRAPER_API_KEY=your_api_key
REQUEST_SIGNING_SECRET=your_signing_secret

# Optional - Logging and environment
LOG_LEVEL=INFO
ENVIRONMENT=development
```

#### Database-Sourced Configuration
The following are configured in the database and loaded via the .NET API:
- `REDIS_URL` - Redis connection string
- `QDRANT_URL` - Qdrant vector database URL
- `LLM_URL` - Local LLM server URL
- `FLARESOLVERR_URL` - FlareSolverr service URL (optional)
- `HEALTH_CHECK_INTERVAL` - Basic check interval in seconds
- `DEEP_CHECK_INTERVAL` - Deep check interval in seconds
- `METRICS_RETENTION_HOURS` - How long to retain metrics
- Alert thresholds (CPU, memory, disk, response time, failure counts)

### Alert Thresholds
Alert thresholds are configured in the database. Example values:
- `cpu_percent`: Threshold for CPU usage alerts
- `memory_percent`: Threshold for memory usage alerts
- `disk_usage_percent`: Threshold for disk usage alerts
- `response_time_ms`: Maximum acceptable response time
- `consecutive_failures`: Number of failures before alerting

## 🛠️ API Endpoints

### Health Status
```http
GET /api/v1/monitoring/health?check_type=basic|detailed|deep
```
Returns comprehensive health status for all monitored services.

### Performance Metrics
```http
GET /api/v1/monitoring/health/performance?hours=24
```
Returns performance metrics for the specified time period.

### Service Dependencies
```http
GET /api/v1/monitoring/health/dependencies
```
Returns categorized status of all service dependencies.

### System Resources
```http
GET /api/v1/monitoring/health/system-resources
```
Returns current system resource usage and baseline comparison.

### Alerts
```http
GET /api/v1/monitoring/health/alerts?hours=24
```
Returns alerts for the specified time period.

### Force Recovery
```http
POST /api/v1/monitoring/health/recovery/{service_name}
```
Forces a recovery attempt for the specified service.

### Health Summary
```http
GET /api/v1/monitoring/health/summary
```
Returns a comprehensive summary of system health.

## 🚨 Alerting System

### Alert Levels
- **ERROR**: Critical issues requiring immediate attention
- **WARNING**: Issues that may affect performance
- **INFO**: Informational messages (recoveries, status changes)

### Alert Types
- **Performance Alerts**: CPU, memory, disk usage above thresholds
- **Service Alerts**: Service unavailability or degradation
- **Recovery Alerts**: Successful or failed recovery attempts
- **Baseline Alerts**: Performance significantly above baseline

### Alert Storage
- Alerts stored in Redis with 7-day retention
- In-memory buffer for recent alerts
- Alert deduplication and aggregation
- Integration with ASP.NET Core notification system

## 🔄 Auto-Recovery Strategies

### Redis Recovery
1. Close existing connection
2. Reinitialize Redis client
3. Test connection with ping
4. Update service status

### Qdrant Recovery
1. Test connectivity to health endpoint
2. Verify collection accessibility
3. Reset connection pool if needed

### Local LLM Recovery
1. Test API availability
2. Verify model accessibility
3. Perform quick inference test

### FlareSolverr Recovery
1. Test service connectivity
2. Attempt Docker container restart (if available)
3. Verify service functionality

### ASP.NET Core Recovery
1. Test health endpoint
2. Verify API accessibility
3. Check authentication

## 📈 Performance Baselines

### Automatic Baseline Establishment
- Collects metrics for initial 5 minutes
- Calculates average resource usage
- Adds buffer for normal variations
- Updates baseline weekly

### Baseline Metrics
- **CPU Baseline**: Average + 10% buffer (max 50%)
- **Memory Baseline**: Average + 15% buffer (max 70%)
- **Response Time Baseline**: P95 response time + 20%

### Anomaly Detection
- Alerts when current metrics exceed baseline by:
  - CPU: +30% above baseline
  - Memory: +20% above baseline
  - Response Time: +50% above baseline

## 🧪 Testing

### Test Health Monitor
```bash
cd scraper_service/monitoring
python test_health_monitor.py
```

### Integration Testing
```python
from monitoring import get_health_monitor

async def test_integration():
    health_monitor = get_health_monitor()
    await health_monitor.initialize()
    
    # Test basic functionality
    health_status = await health_monitor.get_health_status("detailed")
    assert health_status['overall_status'] in ['healthy', 'degraded', 'unhealthy']
    
    await health_monitor.shutdown()
```

## 🔍 Monitoring Best Practices

### 1. Health Check Frequency
- **Basic checks**: Every 30 seconds
- **Detailed checks**: Every 2 minutes
- **Deep checks**: Every 5 minutes
- **Avoid over-monitoring**: Don't check too frequently to prevent resource exhaustion

### 2. Alert Management
- Set appropriate thresholds for your environment
- Use alert suppression during maintenance
- Implement alert escalation for critical services
- Monitor alert fatigue and adjust thresholds

### 3. Recovery Strategy
- Implement gradual backoff for recovery attempts
- Limit maximum recovery attempts per service
- Use circuit breakers to prevent cascading failures
- Monitor recovery success rates

### 4. Performance Tuning
- Adjust baseline establishment period for your workload
- Tune alert thresholds based on historical data
- Optimize deep check frequency for critical services
- Monitor health monitor resource usage

## 🐛 Troubleshooting

### Common Issues

#### Health Monitor Not Starting
1. Check Redis connectivity
2. Verify environment variables
3. Check service availability
4. Review error logs

#### Services Showing as Unhealthy
1. Verify service URLs in configuration
2. Check network connectivity
3. Verify service is actually running
4. Check authentication/authorization

#### High Alert Volume
1. Review and adjust thresholds
2. Check for performance issues
3. Verify baseline establishment
4. Implement alert suppression

#### Recovery Not Working
1. Check service-specific recovery logic
2. Verify recovery attempt limits
3. Check service dependencies
4. Review service startup sequence

### Debug Mode
```python
import logging
logging.getLogger('monitoring').setLevel(logging.DEBUG)
```

## 📝 Contributing

When adding new service monitoring:

1. **Add Service Definition**: Update `_initialize_service_definitions()`
2. **Implement Health Check**: Add service-specific health check logic
3. **Add Deep Check**: Implement service-specific deep diagnostics
4. **Add Recovery**: Implement service-specific recovery strategy
5. **Update Tests**: Add tests for the new service
6. **Update Documentation**: Document the new service monitoring

### Example: Adding New Service
```python
# 1. Add to service definitions
services_config['new_service'] = {
    'service_type': ServiceType.HTTP_API,
    'url': config.get('NEW_SERVICE_URL'),
    'health_endpoint': '/health',
    'max_recovery_attempts': 3
}

# 2. Add health check logic
async def _check_new_service_health(self, service: ServiceHealth):
    # Service-specific health check logic
    pass

# 3. Add deep check
async def _deep_check_new_service(self, service: ServiceHealth):
    # Service-specific deep diagnostics
    pass

# 4. Add recovery strategy
async def _recover_new_service(self) -> bool:
    # Service-specific recovery logic
    pass
```

## 📄 License

This health monitoring system is part of the SailNexus project and follows the same license terms.