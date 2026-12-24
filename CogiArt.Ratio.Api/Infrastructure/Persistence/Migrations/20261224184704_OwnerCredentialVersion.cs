using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OwnerCredentialVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "credential_version",
                table: "owner_account",
                type: "bigint",
                nullable: false,
                defaultValueSql: "(floor(random() * 281474976710656))::bigint + 2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "credential_version",
                table: "owner_account");
        }
    }
}
