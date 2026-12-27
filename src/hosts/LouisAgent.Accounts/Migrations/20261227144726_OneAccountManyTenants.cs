using System;
using LouisAgent.Abstractions.Messages;
using LouisAgent.Accounts.Messages;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LouisAgent.Accounts.Migrations;

/// <summary>
/// From one tenant on every account to a membership for each: every account keeps its id and all that opens it, and is
/// a member of the tenant it was in. It counts before it changes anything, and stops when there are accounts and
/// nobody said a copy was taken, or when two share an email or a user name.
/// </summary>
/// <remarks>
/// All of it is one migration on purpose: EF Core gives each migration one transaction, so the count, the move and the
/// new rules are kept together or not at all. Nothing in it may be taken out of that transaction.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/ef/core/managing-schemas/migrations/applying">Applying migrations: the lock and the transaction</seealso>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0147-one-account-many-tenants-the-host-names-the-product.md">ADR 0147: one account, many tenants</seealso>
public partial class OneAccountManyTenants : Migration
{
    /// <summary>The number SQL Server gives back when accounts share an email or a user name.</summary>
    internal const int AccountsDoubled = 50147;

    /// <summary>The number SQL Server gives back when there are accounts and nobody said a copy was taken.</summary>
    internal const int CopyNeeded = 50148;

    /// <summary>
    /// The value a connection carries once a person said a copy was taken. One that lost it is refused, never let
    /// through.
    /// </summary>
    internal const string CopyTaken = "AccountsCopyTaken";

    /// <summary>
    /// Counts under a lock on both tables, so no account is added or changed between the count and the commit. The
    /// tenants come first, as they do when somebody registers, so neither waits for the other.
    /// </summary>
    private static readonly string StopBeforeAnyChange =
        $"""
         DECLARE @tenants int = (SELECT COUNT(*) FROM [Tenants] WITH (TABLOCKX, HOLDLOCK));
         IF SESSION_CONTEXT(N'{CopyTaken}') IS NULL
             AND EXISTS (SELECT 1 FROM [AspNetUsers] WITH (TABLOCKX, HOLDLOCK))
             THROW {CopyNeeded}, N'There are accounts, and nobody said a copy of the database was taken.', 1;
         IF EXISTS (SELECT 1 FROM [AspNetUsers] WITH (TABLOCKX, HOLDLOCK)
                    WHERE [NormalizedEmail] IS NOT NULL GROUP BY [NormalizedEmail] HAVING COUNT(*) > 1)
             OR EXISTS (SELECT 1 FROM [AspNetUsers] WITH (TABLOCKX, HOLDLOCK)
                        WHERE [NormalizedUserName] IS NOT NULL GROUP BY [NormalizedUserName] HAVING COUNT(*) > 1)
             THROW {AccountsDoubled}, N'Accounts share an email or a user name.', 1;
         """;

    /// <summary>Everybody becomes a member of the tenant their account is in.</summary>
    private const string MoveEverybody =
        """
        INSERT INTO [Memberships] ([AccountId], [TenantId], [Role])
        SELECT [Id], [TenantId], N'member' FROM [AspNetUsers];
        """;

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(StopBeforeAnyChange);
        AddTheNewTables(migrationBuilder);
        migrationBuilder.Sql(MoveEverybody);
        DropTheOldTenant(migrationBuilder);
        OneEmailAndUserName(migrationBuilder);
    }

    /// <summary>Refuses: an account in two tenants or in none has no way back, so the copy taken before is.</summary>
    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException(MessageText.Format(AccountErrorMessage.NoWayBack));

    /// <summary>The memberships, the products of a tenant, and whether a tenant is active, which all are today.</summary>
    private static void AddTheNewTables(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "State",
            table: "Tenants",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "active");

        migrationBuilder.CreateTable(
            name: "Memberships",
            columns: table => new
            {
                AccountId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Role = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Memberships", x => new { x.AccountId, x.TenantId });
                table.ForeignKey(
                    name: "FK_Memberships_AspNetUsers_AccountId",
                    column: x => x.AccountId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Memberships_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "TenantProducts",
            columns: table => new
            {
                TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ProductId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Since = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Until = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TenantProducts", x => new { x.TenantId, x.ProductId });
                table.ForeignKey(
                    name: "FK_TenantProducts_Tenants_TenantId",
                    column: x => x.TenantId,
                    principalTable: "Tenants",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_TenantId",
            table: "Memberships",
            column: "TenantId");
    }

    /// <summary>The tenant goes from the account, and the address from the tenant.</summary>
    private static void DropTheOldTenant(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_AspNetUsers_Tenants_TenantId",
            table: "AspNetUsers");

        migrationBuilder.DropIndex(
            name: "EmailIndex",
            table: "AspNetUsers");

        migrationBuilder.DropIndex(
            name: "UserNameIndex",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "TenantId",
            table: "AspNetUsers");

        migrationBuilder.DropIndex(
            name: "IX_Tenants_Host",
            table: "Tenants");

        migrationBuilder.DropColumn(
            name: "Host",
            table: "Tenants");
    }

    /// <summary>From here on an email and a user name each stand once in the whole table.</summary>
    private static void OneEmailAndUserName(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail",
            unique: true,
            filter: "[NormalizedEmail] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true,
            filter: "[NormalizedUserName] IS NOT NULL");
    }
}
