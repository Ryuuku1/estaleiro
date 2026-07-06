using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Estaleiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanTaskUnitPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "unit_price",
                table: "plan_tasks",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "unit_price",
                table: "plan_tasks");
        }
    }
}
