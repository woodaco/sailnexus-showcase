using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddEnrichmentJobRequestedByUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "RequestedByUserId",
                table: "BoatEnrichmentJobs",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RequestedByUserId",
                table: "BoatEnrichmentJobs");
        }
    }
}
