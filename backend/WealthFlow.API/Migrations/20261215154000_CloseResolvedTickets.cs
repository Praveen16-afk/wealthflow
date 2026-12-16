using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using WealthFlow.API.Data;

namespace WealthFlow.API.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261215154000_CloseResolvedTickets")]
public class CloseResolvedTickets : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""UPDATE "SupportTickets" SET "Status" = 'Closed' WHERE "Status" = 'Resolved';""");

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The previous version also supports Closed. Never reopen historical tickets.
    }
}
