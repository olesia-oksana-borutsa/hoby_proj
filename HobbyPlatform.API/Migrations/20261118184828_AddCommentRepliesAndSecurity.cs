using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HobbyPlatform.API.Migrations
{
    /// <inheritdoc />
    public partial class AddCommentRepliesAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ParentCommentId",
                table: "HobbyComments",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ParentCommentId",
                table: "HobbyComments");
        }
    }
}
