using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddFKIndexesT0245 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents");

            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents",
                column: "CatalogDomainEventId",
                filter: "[CatalogDomainEventId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents",
                column: "RolledUpIntoId",
                filter: "[RolledUpIntoId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents");

            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents",
                column: "CatalogDomainEventId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents",
                column: "RolledUpIntoId");
        }
    }
}
