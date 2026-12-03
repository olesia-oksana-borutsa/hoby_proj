using HobbyPlatform.API.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HobbyPlatform.API.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261202223900_AddFollowsAndMessages")]
public partial class AddFollowsAndMessages : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "DirectMessages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "char(36)", nullable: false),
                SenderId = table.Column<Guid>(type: "char(36)", nullable: false),
                ReceiverId = table.Column<Guid>(type: "char(36)", nullable: false),
                Text = table.Column<string>(type: "longtext", nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_DirectMessages", message => message.Id))
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateTable(
            name: "UserFollows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "char(36)", nullable: false),
                FollowerId = table.Column<Guid>(type: "char(36)", nullable: false),
                FollowedUserId = table.Column<Guid>(type: "char(36)", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_UserFollows", follow => follow.Id));

        migrationBuilder.CreateIndex(
            name: "IX_DirectMessages_ReceiverId_SenderId_CreatedAt",
            table: "DirectMessages",
            columns: new[] { "ReceiverId", "SenderId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_DirectMessages_SenderId_ReceiverId_CreatedAt",
            table: "DirectMessages",
            columns: new[] { "SenderId", "ReceiverId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_UserFollows_FollowedUserId",
            table: "UserFollows",
            column: "FollowedUserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserFollows_FollowerId_FollowedUserId",
            table: "UserFollows",
            columns: new[] { "FollowerId", "FollowedUserId" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "DirectMessages");
        migrationBuilder.DropTable(name: "UserFollows");
    }
}
