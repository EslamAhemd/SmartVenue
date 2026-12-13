using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartVenue.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class UpdateVisitSourceConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Visit_HasSource",
                table: "Visits");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Visit_HasSource",
                table: "Visits",
                sql: "([BookingId] IS NOT NULL AND [CustomerSubscriptionId] IS NULL) OR ([BookingId] IS NULL AND [CustomerSubscriptionId] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Visit_HasSource",
                table: "Visits");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Visit_HasSource",
                table: "Visits",
                sql: "[BookingId] IS NOT NULL OR [CustomerSubscriptionId] IS NOT NULL");
        }
    }
}
