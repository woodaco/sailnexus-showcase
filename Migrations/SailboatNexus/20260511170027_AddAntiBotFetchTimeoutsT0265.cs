using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddAntiBotFetchTimeoutsT0265 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Fetch Timeouts (Python anti-bot HTTP transport).
            migrationBuilder.AddColumn<int>(
                name: "FetchTimeoutBaseMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 60000);

            migrationBuilder.AddColumn<int>(
                name: "FetchTimeoutCapMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 120000);

            migrationBuilder.AddColumn<int>(
                name: "FetchHttpBufferMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 30000);

            migrationBuilder.AddColumn<int>(
                name: "DirectHttpConnectTimeoutMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 15000);

            migrationBuilder.AddColumn<int>(
                name: "FlareSolverrCreateSessionTimeoutMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 30000);

            migrationBuilder.AddColumn<int>(
                name: "FlareSolverrDestroySessionTimeoutMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 15000);

            migrationBuilder.AddColumn<int>(
                name: "FlareSolverrListSessionsTimeoutMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 10000);

            migrationBuilder.AddColumn<int>(
                name: "FlareSolverrHealthCheckTimeoutMs",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 5000);

            // Session Pool Background Maintenance.
            migrationBuilder.AddColumn<int>(
                name: "SessionCleanupIntervalSeconds",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 60);

            // Circuit Breaker Failure Thresholds.
            migrationBuilder.AddColumn<int>(
                name: "CircuitBreakerGenericFailureThreshold",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "CircuitBreakerCloudflareFailureThreshold",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "CircuitBreakerBotDetectionFailureThreshold",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<int>(
                name: "CircuitBreakerGeoBlockFailureThreshold",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "CircuitBreakerRateLimitFailureThreshold",
                table: "AntiBotConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 2);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "FetchTimeoutBaseMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "FetchTimeoutCapMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "FetchHttpBufferMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "DirectHttpConnectTimeoutMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "FlareSolverrCreateSessionTimeoutMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "FlareSolverrDestroySessionTimeoutMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "FlareSolverrListSessionsTimeoutMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "FlareSolverrHealthCheckTimeoutMs", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "SessionCleanupIntervalSeconds", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "CircuitBreakerGenericFailureThreshold", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "CircuitBreakerCloudflareFailureThreshold", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "CircuitBreakerBotDetectionFailureThreshold", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "CircuitBreakerGeoBlockFailureThreshold", table: "AntiBotConfigurations");
            migrationBuilder.DropColumn(name: "CircuitBreakerRateLimitFailureThreshold", table: "AntiBotConfigurations");
        }
    }
}
