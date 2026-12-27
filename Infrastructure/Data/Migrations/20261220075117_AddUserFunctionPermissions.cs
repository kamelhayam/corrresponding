using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUserFunctionPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserFunctionPermissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmpCode = table.Column<int>(type: "int", nullable: false),
                    FunctionKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    GrantedByEmpCode = table.Column<int>(type: "int", nullable: false),
                    GrantedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserFunctionPermissions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserFunctionPermissions_EmpCode_FunctionKey",
                table: "UserFunctionPermissions",
                columns: new[] { "EmpCode", "FunctionKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserFunctionPermissions");
        }
    }
}
