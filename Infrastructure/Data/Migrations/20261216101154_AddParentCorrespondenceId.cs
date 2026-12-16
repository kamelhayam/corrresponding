using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddParentCorrespondenceId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ParentCorrespondenceId",
                table: "Correspondences",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "CorrespondenceAttachments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Correspondences_ParentCorrespondenceId",
                table: "Correspondences",
                column: "ParentCorrespondenceId");

            migrationBuilder.AddForeignKey(
                name: "FK_Correspondences_Correspondences_ParentCorrespondenceId",
                table: "Correspondences",
                column: "ParentCorrespondenceId",
                principalTable: "Correspondences",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Correspondences_Correspondences_ParentCorrespondenceId",
                table: "Correspondences");

            migrationBuilder.DropIndex(
                name: "IX_Correspondences_ParentCorrespondenceId",
                table: "Correspondences");

            migrationBuilder.DropColumn(
                name: "ParentCorrespondenceId",
                table: "Correspondences");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "CorrespondenceAttachments");
        }
    }
}
