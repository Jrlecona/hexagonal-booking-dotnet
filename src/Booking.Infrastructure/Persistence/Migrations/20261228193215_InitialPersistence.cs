using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Booking.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialPersistence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Rooms",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Capacity = table.Column<int>(type: "INTEGER", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Rooms", x => x.Id);
                table.CheckConstraint("CK_Rooms_Capacity", "Capacity > 0 AND Capacity <= 2147483647");
                table.CheckConstraint("CK_Rooms_Id", "Id <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("CK_Rooms_IsActive", "IsActive IN (0, 1)");
                table.CheckConstraint("CK_Rooms_Name", "length(trim(Name, char(9) || char(10) || char(13) || ' ')) > 0");
            });

        migrationBuilder.CreateTable(
            name: "Bookings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                StartUtcTicks = table.Column<long>(type: "INTEGER", nullable: false),
                EndUtcTicks = table.Column<long>(type: "INTEGER", nullable: false),
                Status = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bookings", x => x.Id);
                table.CheckConstraint("CK_Bookings_Duration", "EndUtcTicks - StartUtcTicks BETWEEN 18000000000 AND 144000000000");
                table.CheckConstraint("CK_Bookings_Id", "Id <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("CK_Bookings_Status", "Status IN (0, 1)");
                table.CheckConstraint("CK_Bookings_Timestamps", "StartUtcTicks >= 0 AND EndUtcTicks <= 3155378975999999999 AND EndUtcTicks > StartUtcTicks");
                table.ForeignKey(
                    name: "FK_Bookings_Rooms_RoomId",
                    column: x => x.RoomId,
                    principalTable: "Rooms",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_Confirmed_Range",
            table: "Bookings",
            columns: new[] { "RoomId", "StartUtcTicks", "EndUtcTicks" },
            filter: "Status = 0");

        migrationBuilder.CreateIndex(
            name: "IX_Bookings_RoomId_StartUtcTicks",
            table: "Bookings",
            columns: new[] { "RoomId", "StartUtcTicks" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Bookings");

        migrationBuilder.DropTable(
            name: "Rooms");
    }
}
