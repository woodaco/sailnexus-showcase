using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <summary>
    /// S12 (FIND-105, FIND-066): an admin grant carries no Stripe ids. The three Stripe id columns
    /// become nullable, the unique index on StripeSubscriptionId is filtered to non-null values
    /// (SQL Server treats NULLs as equal in a unique index), and existing grants lose the
    /// synthetic <c>admin_…</c> subscription/customer ids and <c>price_{plan}</c> price id the
    /// old admin endpoint minted. A grant row whose ids are real (a pre-S02 checkout adopted it)
    /// keeps them: only the synthetic shapes are cleared.
    /// </summary>
    public partial class AdminGrantNullableStripeIds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserSubscriptions_StripeSubscriptionId",
                table: "UserSubscriptions");

            migrationBuilder.AlterColumn<string>(
                name: "StripeSubscriptionId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "StripePriceId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.AlterColumn<string>(
                name: "StripeCustomerId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_StripeSubscriptionId",
                table: "UserSubscriptions",
                column: "StripeSubscriptionId",
                unique: true,
                filter: "[StripeSubscriptionId] IS NOT NULL");

            // SET expressions read the pre-update values, so the price id is cleared exactly on
            // rows whose subscription id was synthetic.
            migrationBuilder.Sql(@"
UPDATE [UserSubscriptions]
SET [StripePriceId] = CASE WHEN [StripeSubscriptionId] LIKE N'admin[_]%' THEN NULL ELSE [StripePriceId] END,
    [StripeSubscriptionId] = CASE WHEN [StripeSubscriptionId] LIKE N'admin[_]%' THEN NULL ELSE [StripeSubscriptionId] END,
    [StripeCustomerId] = CASE WHEN [StripeCustomerId] LIKE N'admin[_]%' THEN NULL ELSE [StripeCustomerId] END
WHERE [Source] = N'admin_grant';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The columns become NOT NULL again: give every null id back the synthetic shape the
            // old endpoint used (unique per row, so the unfiltered unique index can be rebuilt).
            migrationBuilder.Sql(@"
UPDATE [UserSubscriptions]
SET [StripeSubscriptionId] = COALESCE([StripeSubscriptionId],
        CONCAT(N'admin_', [AspNetUserId], N'_', REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''))),
    [StripeCustomerId] = COALESCE([StripeCustomerId], CONCAT(N'admin_', [AspNetUserId])),
    [StripePriceId] = COALESCE([StripePriceId], CONCAT(N'price_', [PlanId]))
WHERE [StripeSubscriptionId] IS NULL OR [StripeCustomerId] IS NULL OR [StripePriceId] IS NULL;");

            migrationBuilder.DropIndex(
                name: "IX_UserSubscriptions_StripeSubscriptionId",
                table: "UserSubscriptions");

            migrationBuilder.AlterColumn<string>(
                name: "StripeSubscriptionId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "StripePriceId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "StripeCustomerId",
                table: "UserSubscriptions",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_StripeSubscriptionId",
                table: "UserSubscriptions",
                column: "StripeSubscriptionId",
                unique: true);
        }
    }
}
