using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumidityService.Infrastructure.Persistence.Dwh.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DeviceType",
                schema: "dwh",
                table: "DimLocationRoom",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeviceType",
                schema: "dwh",
                table: "DimLocationRoom");
        }
    }
}
