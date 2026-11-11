using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class RepointSearxngToClawbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SearxngBaseUrl",
                table: "ToolCallingConfigurations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "http://searxng.example.internal:8568",
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldDefaultValue: "http://searxng-legacy.example.internal:8568");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SearxngBaseUrl",
                table: "ToolCallingConfigurations",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "http://searxng-legacy.example.internal:8568",
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldDefaultValue: "http://searxng.example.internal:8568");
        }
    }
}
