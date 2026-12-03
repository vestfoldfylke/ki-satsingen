using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace kisatsingen.Migrations
{
    /// <inheritdoc />
    public partial class AddUsageRecordQuotaUnits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UsageRecords_UserId_Timestamp",
                table: "UsageRecords");

            migrationBuilder.AddColumn<long>(
                name: "QuotaUnits",
                table: "UsageRecords",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_UserId_Timestamp",
                table: "UsageRecords",
                columns: new[] { "UserId", "Timestamp" })
                .Annotation("Npgsql:IndexInclude", new[] { "QuotaUnits" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UsageRecords_UserId_Timestamp",
                table: "UsageRecords");

            migrationBuilder.DropColumn(
                name: "QuotaUnits",
                table: "UsageRecords");

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_UserId_Timestamp",
                table: "UsageRecords",
                columns: new[] { "UserId", "Timestamp" });
        }
    }
}
