using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace server.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.CreateTable(
                name: "Stops",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GtfsStopId = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Location = table.Column<Point>(type: "geometry(Point, 4326)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stops", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TransitLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GtfsRouteId = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Mode = table.Column<string>(type: "text", nullable: false),
                    Color = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransitLines", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoutePatterns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TransitLineId = table.Column<int>(type: "integer", nullable: false),
                    DirectionId = table.Column<int>(type: "integer", nullable: false),
                    Headsign = table.Column<string>(type: "text", nullable: false),
                    GtfsShapeId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoutePatterns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoutePatterns_TransitLines_TransitLineId",
                        column: x => x.TransitLineId,
                        principalTable: "TransitLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PatternStops",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoutePatternId = table.Column<int>(type: "integer", nullable: false),
                    StopId = table.Column<int>(type: "integer", nullable: false),
                    SequenceIndex = table.Column<int>(type: "integer", nullable: false),
                    ShapeDistTraveled = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PatternStops", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PatternStops_RoutePatterns_RoutePatternId",
                        column: x => x.RoutePatternId,
                        principalTable: "RoutePatterns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PatternStops_Stops_StopId",
                        column: x => x.StopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RouteSegments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoutePatternId = table.Column<int>(type: "integer", nullable: false),
                    SequenceIndex = table.Column<int>(type: "integer", nullable: false),
                    FromStopId = table.Column<int>(type: "integer", nullable: false),
                    ToStopId = table.Column<int>(type: "integer", nullable: false),
                    Geometry = table.Column<LineString>(type: "geometry(LineString, 4326)", nullable: false),
                    LengthMeters = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RouteSegments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RouteSegments_RoutePatterns_RoutePatternId",
                        column: x => x.RoutePatternId,
                        principalTable: "RoutePatterns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RouteSegments_Stops_FromStopId",
                        column: x => x.FromStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RouteSegments_Stops_ToStopId",
                        column: x => x.ToStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserTripLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    RoutePatternId = table.Column<int>(type: "integer", nullable: false),
                    BoardingStopId = table.Column<int>(type: "integer", nullable: false),
                    DeboardingStopId = table.Column<int>(type: "integer", nullable: false),
                    BoardingSequenceIndex = table.Column<int>(type: "integer", nullable: false),
                    DeboardingSequenceIndex = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserTripLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserTripLogs_RoutePatterns_RoutePatternId",
                        column: x => x.RoutePatternId,
                        principalTable: "RoutePatterns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserTripLogs_Stops_BoardingStopId",
                        column: x => x.BoardingStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserTripLogs_Stops_DeboardingStopId",
                        column: x => x.DeboardingStopId,
                        principalTable: "Stops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserSegmentCompletions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    RouteSegmentId = table.Column<int>(type: "integer", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSegmentCompletions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserSegmentCompletions_RouteSegments_RouteSegmentId",
                        column: x => x.RouteSegmentId,
                        principalTable: "RouteSegments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PatternStops_RoutePatternId_SequenceIndex",
                table: "PatternStops",
                columns: new[] { "RoutePatternId", "SequenceIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PatternStops_StopId",
                table: "PatternStops",
                column: "StopId");

            migrationBuilder.CreateIndex(
                name: "IX_RoutePatterns_TransitLineId_DirectionId",
                table: "RoutePatterns",
                columns: new[] { "TransitLineId", "DirectionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RouteSegments_FromStopId",
                table: "RouteSegments",
                column: "FromStopId");

            migrationBuilder.CreateIndex(
                name: "IX_RouteSegments_Geometry",
                table: "RouteSegments",
                column: "Geometry")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_RouteSegments_RoutePatternId_SequenceIndex",
                table: "RouteSegments",
                columns: new[] { "RoutePatternId", "SequenceIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RouteSegments_ToStopId",
                table: "RouteSegments",
                column: "ToStopId");

            migrationBuilder.CreateIndex(
                name: "IX_Stops_GtfsStopId",
                table: "Stops",
                column: "GtfsStopId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stops_Location",
                table: "Stops",
                column: "Location")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_TransitLines_GtfsRouteId",
                table: "TransitLines",
                column: "GtfsRouteId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TransitLines_Mode",
                table: "TransitLines",
                column: "Mode");

            migrationBuilder.CreateIndex(
                name: "IX_UserSegmentCompletions_RouteSegmentId",
                table: "UserSegmentCompletions",
                column: "RouteSegmentId");

            migrationBuilder.CreateIndex(
                name: "IX_UserSegmentCompletions_UserId_RouteSegmentId",
                table: "UserSegmentCompletions",
                columns: new[] { "UserId", "RouteSegmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserTripLogs_BoardingStopId",
                table: "UserTripLogs",
                column: "BoardingStopId");

            migrationBuilder.CreateIndex(
                name: "IX_UserTripLogs_DeboardingStopId",
                table: "UserTripLogs",
                column: "DeboardingStopId");

            migrationBuilder.CreateIndex(
                name: "IX_UserTripLogs_RoutePatternId",
                table: "UserTripLogs",
                column: "RoutePatternId");

            migrationBuilder.CreateIndex(
                name: "IX_UserTripLogs_UserId_CreatedAt",
                table: "UserTripLogs",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PatternStops");

            migrationBuilder.DropTable(
                name: "UserSegmentCompletions");

            migrationBuilder.DropTable(
                name: "UserTripLogs");

            migrationBuilder.DropTable(
                name: "RouteSegments");

            migrationBuilder.DropTable(
                name: "RoutePatterns");

            migrationBuilder.DropTable(
                name: "Stops");

            migrationBuilder.DropTable(
                name: "TransitLines");
        }
    }
}
