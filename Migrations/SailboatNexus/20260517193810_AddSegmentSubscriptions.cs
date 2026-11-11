using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddSegmentSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SegmentSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ClusterKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    LastDigestSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SegmentSubscriptions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SegmentSubscriptions_Cluster",
                table: "SegmentSubscriptions",
                column: "ClusterKey");

            migrationBuilder.CreateIndex(
                name: "IX_SegmentSubscriptions_User",
                table: "SegmentSubscriptions",
                column: "AspNetUserId");

            migrationBuilder.CreateIndex(
                name: "IX_SegmentSubscriptions_User_Cluster",
                table: "SegmentSubscriptions",
                columns: new[] { "AspNetUserId", "ClusterKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SegmentSubscriptions");
        }
    }
}
