using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <summary>
    /// S18 (FIND-097, FIND-098): a UserSessions row names the refresh-token family of its
    /// sign-in, which is also the sid claim of the session's access tokens, so revoking the row
    /// revokes the family and the sid. Rows written before S18 keep a null family; revoking one
    /// can only flip the row.
    /// </summary>
    public partial class S18UserSessionRefreshFamily : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RefreshTokenFamilyId",
                table: "UserSessions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSessions_User_RefreshTokenFamily",
                table: "UserSessions",
                columns: new[] { "UserId", "RefreshTokenFamilyId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserSessions_User_RefreshTokenFamily",
                table: "UserSessions");

            migrationBuilder.DropColumn(
                name: "RefreshTokenFamilyId",
                table: "UserSessions");
        }
    }
}
