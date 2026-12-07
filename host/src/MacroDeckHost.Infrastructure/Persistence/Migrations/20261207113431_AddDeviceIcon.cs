using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MacroDeckHost.DatabaseMigrations;

/// <inheritdoc />
public partial class _20261207113431_AddDeviceIcon : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "d_icon_version",
            table: "device",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "device_icon",
            columns: table => new
            {
                di_id = table.Column<Guid>(type: "TEXT", nullable: false),
                di_content_type = table.Column<string>(type: "TEXT", nullable: false),
                di_data = table.Column<byte[]>(type: "BLOB", nullable: false),
                di_created_at = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_device_icon", x => x.di_id);
                table.ForeignKey(
                    name: "FK_device_icon_device_di_id",
                    column: x => x.di_id,
                    principalTable: "device",
                    principalColumn: "d_id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "device_icon");

        migrationBuilder.DropColumn(
            name: "d_icon_version",
            table: "device");
    }
}
