using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Vairas.DocumentManagement.Persistence.Migrations;

[DbContext(typeof(DocumentDbContext)), Migration("202611240001_InitialDocuments")]
public sealed class InitialDocuments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(SqlScripts.Read("schema.sql"));
        migrationBuilder.Sql(SqlScripts.Read("postgresql-constraints.sql"));
        migrationBuilder.Sql(SqlScripts.Read("implementation.sql"));
    }
    protected override void Down(MigrationBuilder migrationBuilder) => throw new NotSupportedException("Retained document history requires a reviewed restore or retention migration.");
}
