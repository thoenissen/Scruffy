using System;

using Microsoft.EntityFrameworkCore.Migrations;

namespace Scruffy.Data.Entity.Migrations;

/// <inheritdoc />
public partial class Update95 : Migration
{
    #region Migration

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "LogEntries");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(name: "LogEntries",
                                     columns: table => new
                                                       {
                                                           Id = table.Column<long>(type: "bigint", nullable: false)
                                                                     .Annotation("SqlServer:Identity", "1, 1"),
                                                           AdditionalInformation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                                                           Exception = table.Column<string>(type: "nvarchar(max)", nullable: true),
                                                           Level = table.Column<int>(type: "int", nullable: false),
                                                           Message = table.Column<string>(type: "nvarchar(max)", nullable: true),
                                                           Source = table.Column<string>(type: "nvarchar(max)", nullable: true),
                                                           SubSource = table.Column<string>(type: "nvarchar(max)", nullable: true),
                                                           TimeStamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                                                           Type = table.Column<int>(type: "int", nullable: false)
                                                       },
                                     constraints: table => table.PrimaryKey("PK_LogEntries", column => column.Id));
    }

    #endregion // Migration
}