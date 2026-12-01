using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Choco.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUploadExpiresAtToMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "upload_expires_at",
                table: "media",
                type: "timestamp with time zone",
                nullable: true,
                comment: "When the upload stops being accepted; media still Pending after this cannot be completed.");

            migrationBuilder.Sql("UPDATE media SET upload_expires_at = created_at + interval '1 hour';");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "upload_expires_at",
                table: "media",
                type: "timestamp with time zone",
                nullable: false,
                comment: "When the upload stops being accepted; media still Pending after this cannot be completed.",
                oldClrType: typeof(DateTimeOffset),
                oldType: "timestamp with time zone",
                oldNullable: true,
                oldComment: "When the upload stops being accepted; media still Pending after this cannot be completed.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "upload_expires_at",
                table: "media");
        }
    }
}
