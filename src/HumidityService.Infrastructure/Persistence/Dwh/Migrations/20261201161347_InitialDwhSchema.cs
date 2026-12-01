using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HumidityService.Infrastructure.Persistence.Dwh.Migrations
{
    /// <inheritdoc />
    public partial class InitialDwhSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dwh");

            migrationBuilder.CreateTable(
                name: "DimDate",
                schema: "dwh",
                columns: table => new
                {
                    DateKey = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Year = table.Column<short>(type: "smallint", nullable: false),
                    Quarter = table.Column<byte>(type: "tinyint", nullable: false),
                    Month = table.Column<byte>(type: "tinyint", nullable: false),
                    MonthName = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Day = table.Column<byte>(type: "tinyint", nullable: false),
                    DayOfWeek = table.Column<byte>(type: "tinyint", nullable: false),
                    DayName = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    IsoWeek = table.Column<byte>(type: "tinyint", nullable: false),
                    IsWeekend = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DimDate", x => x.DateKey);
                });

            migrationBuilder.CreateTable(
                name: "DimLocationRoom",
                schema: "dwh",
                columns: table => new
                {
                    LocationRoomKey = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    LocationSlug = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    DanfossDeviceId = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true, collation: "Latin1_General_100_BIN2"),
                    RoomName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true, collation: "Danish_Norwegian_CI_AS"),
                    IsLocationLevel = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DimLocationRoom", x => x.LocationRoomKey);
                    table.CheckConstraint("CK_DimLocationRoom_Level", "([IsLocationLevel] = 1 AND [DanfossDeviceId] IS NULL AND [RoomName] IS NULL) OR ([IsLocationLevel] = 0 AND [DanfossDeviceId] IS NOT NULL AND [RoomName] IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "DimTime",
                schema: "dwh",
                columns: table => new
                {
                    TimeKey = table.Column<byte>(type: "tinyint", nullable: false),
                    Hour = table.Column<byte>(type: "tinyint", nullable: false),
                    Label = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    DayPart = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DimTime", x => x.TimeKey);
                });

            migrationBuilder.CreateTable(
                name: "FactIndoorClimateReading",
                schema: "dwh",
                columns: table => new
                {
                    DateKey = table.Column<int>(type: "int", nullable: false),
                    TimeKey = table.Column<byte>(type: "tinyint", nullable: false),
                    LocationRoomKey = table.Column<int>(type: "int", nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "decimal(4,1)", nullable: true),
                    HumidityPercent = table.Column<decimal>(type: "decimal(4,1)", nullable: true),
                    TargetTemperatureCelsius = table.Column<decimal>(type: "decimal(4,1)", nullable: true),
                    SourceBlobPath = table.Column<string>(type: "varchar(400)", unicode: false, maxLength: 400, nullable: false),
                    LoadedAtUtc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FactIndoorClimateReading", x => new { x.DateKey, x.TimeKey, x.LocationRoomKey });
                    table.ForeignKey(
                        name: "FK_FactIndoorClimateReading_DimDate_DateKey",
                        column: x => x.DateKey,
                        principalSchema: "dwh",
                        principalTable: "DimDate",
                        principalColumn: "DateKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FactIndoorClimateReading_DimLocationRoom_LocationRoomKey",
                        column: x => x.LocationRoomKey,
                        principalSchema: "dwh",
                        principalTable: "DimLocationRoom",
                        principalColumn: "LocationRoomKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FactIndoorClimateReading_DimTime_TimeKey",
                        column: x => x.TimeKey,
                        principalSchema: "dwh",
                        principalTable: "DimTime",
                        principalColumn: "TimeKey",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FactOutdoorClimateReading",
                schema: "dwh",
                columns: table => new
                {
                    DateKey = table.Column<int>(type: "int", nullable: false),
                    TimeKey = table.Column<byte>(type: "tinyint", nullable: false),
                    LocationRoomKey = table.Column<int>(type: "int", nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "decimal(4,1)", nullable: false),
                    HumidityPercent = table.Column<decimal>(type: "decimal(4,1)", nullable: false),
                    SourceBlobPath = table.Column<string>(type: "varchar(400)", unicode: false, maxLength: 400, nullable: false),
                    LoadedAtUtc = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FactOutdoorClimateReading", x => new { x.DateKey, x.TimeKey, x.LocationRoomKey });
                    table.ForeignKey(
                        name: "FK_FactOutdoorClimateReading_DimDate_DateKey",
                        column: x => x.DateKey,
                        principalSchema: "dwh",
                        principalTable: "DimDate",
                        principalColumn: "DateKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FactOutdoorClimateReading_DimLocationRoom_LocationRoomKey",
                        column: x => x.LocationRoomKey,
                        principalSchema: "dwh",
                        principalTable: "DimLocationRoom",
                        principalColumn: "LocationRoomKey",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FactOutdoorClimateReading_DimTime_TimeKey",
                        column: x => x.TimeKey,
                        principalSchema: "dwh",
                        principalTable: "DimTime",
                        principalColumn: "TimeKey",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "dwh",
                table: "DimTime",
                columns: new[] { "TimeKey", "DayPart", "Hour", "Label" },
                values: new object[,]
                {
                    { (byte)0, "nat", (byte)0, "00:00" },
                    { (byte)1, "nat", (byte)1, "01:00" },
                    { (byte)2, "nat", (byte)2, "02:00" },
                    { (byte)3, "nat", (byte)3, "03:00" },
                    { (byte)4, "nat", (byte)4, "04:00" },
                    { (byte)5, "nat", (byte)5, "05:00" },
                    { (byte)6, "morgen", (byte)6, "06:00" },
                    { (byte)7, "morgen", (byte)7, "07:00" },
                    { (byte)8, "morgen", (byte)8, "08:00" },
                    { (byte)9, "morgen", (byte)9, "09:00" },
                    { (byte)10, "morgen", (byte)10, "10:00" },
                    { (byte)11, "morgen", (byte)11, "11:00" },
                    { (byte)12, "dag", (byte)12, "12:00" },
                    { (byte)13, "dag", (byte)13, "13:00" },
                    { (byte)14, "dag", (byte)14, "14:00" },
                    { (byte)15, "dag", (byte)15, "15:00" },
                    { (byte)16, "dag", (byte)16, "16:00" },
                    { (byte)17, "dag", (byte)17, "17:00" },
                    { (byte)18, "aften", (byte)18, "18:00" },
                    { (byte)19, "aften", (byte)19, "19:00" },
                    { (byte)20, "aften", (byte)20, "20:00" },
                    { (byte)21, "aften", (byte)21, "21:00" },
                    { (byte)22, "aften", (byte)22, "22:00" },
                    { (byte)23, "aften", (byte)23, "23:00" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_DimDate_Date",
                schema: "dwh",
                table: "DimDate",
                column: "Date",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_DimLocationRoom_Location",
                schema: "dwh",
                table: "DimLocationRoom",
                column: "LocationSlug",
                unique: true,
                filter: "[IsLocationLevel] = 1");

            migrationBuilder.CreateIndex(
                name: "UX_DimLocationRoom_Room",
                schema: "dwh",
                table: "DimLocationRoom",
                columns: new[] { "LocationSlug", "DanfossDeviceId" },
                unique: true,
                filter: "[DanfossDeviceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FactIndoorClimateReading_LocationRoomKey",
                schema: "dwh",
                table: "FactIndoorClimateReading",
                column: "LocationRoomKey");

            migrationBuilder.CreateIndex(
                name: "IX_FactIndoorClimateReading_TimeKey",
                schema: "dwh",
                table: "FactIndoorClimateReading",
                column: "TimeKey");

            migrationBuilder.CreateIndex(
                name: "IX_FactOutdoorClimateReading_LocationRoomKey",
                schema: "dwh",
                table: "FactOutdoorClimateReading",
                column: "LocationRoomKey");

            migrationBuilder.CreateIndex(
                name: "IX_FactOutdoorClimateReading_TimeKey",
                schema: "dwh",
                table: "FactOutdoorClimateReading",
                column: "TimeKey");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FactIndoorClimateReading",
                schema: "dwh");

            migrationBuilder.DropTable(
                name: "FactOutdoorClimateReading",
                schema: "dwh");

            migrationBuilder.DropTable(
                name: "DimDate",
                schema: "dwh");

            migrationBuilder.DropTable(
                name: "DimLocationRoom",
                schema: "dwh");

            migrationBuilder.DropTable(
                name: "DimTime",
                schema: "dwh");
        }
    }
}
