using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PromiseOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "offer_answer",
                table: "promises",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "offer_answered_utc",
                table: "promises",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "offered_utc",
                table: "promises",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "helped_by_button",
                table: "promise_switches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "helped_by_offer",
                table: "promise_switches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "last_offer_promise_id",
                table: "promise_switches",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_offer_utc",
                table: "promise_switches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "offer_counter_since_utc",
                table: "promise_switches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "offer_since_utc",
                table: "promise_switches",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "offer_stopped_by_counter_utc",
                table: "promise_switches",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "offer_answer",
                table: "promises");

            migrationBuilder.DropColumn(
                name: "offer_answered_utc",
                table: "promises");

            migrationBuilder.DropColumn(
                name: "offered_utc",
                table: "promises");

            migrationBuilder.DropColumn(
                name: "helped_by_button",
                table: "promise_switches");

            migrationBuilder.DropColumn(
                name: "helped_by_offer",
                table: "promise_switches");

            migrationBuilder.DropColumn(
                name: "last_offer_promise_id",
                table: "promise_switches");

            migrationBuilder.DropColumn(
                name: "last_offer_utc",
                table: "promise_switches");

            migrationBuilder.DropColumn(
                name: "offer_counter_since_utc",
                table: "promise_switches");

            migrationBuilder.DropColumn(
                name: "offer_since_utc",
                table: "promise_switches");

            migrationBuilder.DropColumn(
                name: "offer_stopped_by_counter_utc",
                table: "promise_switches");
        }
    }
}
