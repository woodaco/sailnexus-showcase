using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddPastDueGraceEndsAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "PastDueGraceEndsAt",
                table: "UserSubscriptions",
                type: "datetime2",
                nullable: true);

            // S08 (FIND-101): rows already past_due had no grace window. Their last
            // UpdatedAt is the latest possible "first failure", so open the default 7-day
            // window from it (the most generous deadline that is still honest). Rows whose
            // window has thus already ended stay Free until the card is fixed, as before.
            migrationBuilder.Sql(
                "UPDATE [UserSubscriptions] SET [PastDueGraceEndsAt] = DATEADD(day, 7, [UpdatedAt]) " +
                "WHERE [Status] = N'past_due' AND [PastDueGraceEndsAt] IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PastDueGraceEndsAt",
                table: "UserSubscriptions");
        }
    }
}
