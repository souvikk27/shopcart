using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MachineTest.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProductsRolesApprovals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CustomerId",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DecidedAtUtc",
                table: "Orders",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DecidedById",
                table: "Orders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                table: "OrderItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Sku = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    StockQuantity = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_StockQuantity_NonNegative", "[StockQuantity] >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CustomerId_Status",
                table: "Orders",
                columns: new[] { "CustomerId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DecidedById",
                table: "Orders",
                column: "DecidedById");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_Status",
                table: "Orders",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_ProductId",
                table: "OrderItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Sku",
                table: "Products",
                column: "Sku",
                unique: true,
                filter: "[IsDeleted] = 0");

            // --- Backfill existing rows before the foreign keys are enforced. ---

            // 1. Old statuses: Draft and Submitted both become Pending (awaiting admin approval).
            migrationBuilder.Sql("UPDATE [Orders] SET [Status] = N'Pending' WHERE [Status] IN (N'Draft', N'Submitted');");

            // 2. Existing orders predate ownership: give them to the demo customer, or else the oldest user.
            migrationBuilder.Sql("""
                DECLARE @owner uniqueidentifier = (SELECT TOP (1) [Id] FROM [Users] WHERE [NormalizedUserName] = N'DEMO');
                IF @owner IS NULL SET @owner = (SELECT TOP (1) [Id] FROM [Users] ORDER BY [CreatedAtUtc]);
                IF @owner IS NOT NULL UPDATE [Orders] SET [CustomerId] = @owner WHERE [CustomerId] = '00000000-0000-0000-0000-000000000000';
                """);

            // Orders that still have no owner exist only when the database has no users at all; they cannot satisfy the new FK.
            migrationBuilder.Sql("""
                DELETE i FROM [OrderItems] i JOIN [Orders] o ON o.[Id] = i.[OrderId] WHERE o.[CustomerId] = '00000000-0000-0000-0000-000000000000';
                DELETE FROM [Orders] WHERE [CustomerId] = '00000000-0000-0000-0000-000000000000';
                """);

            // 3. Existing order lines were free text: create one inactive, zero-stock product per distinct SKU so history keeps
            //    a product link without putting unreviewed items up for sale.
            migrationBuilder.Sql("""
                INSERT INTO [Products] ([Id], [Sku], [Name], [Description], [Price], [StockQuantity], [IsActive], [IsDeleted], [CreatedAtUtc], [CreatedBy])
                SELECT NEWID(), i.[Sku], LEFT(MAX(i.[Description]), 200), MAX(i.[Description]), MAX(i.[UnitPrice]), 0, 0, 0, SYSUTCDATETIME(), N'migration'
                FROM [OrderItems] i
                GROUP BY i.[Sku];

                UPDATE i SET i.[ProductId] = p.[Id]
                FROM [OrderItems] i JOIN [Products] p ON p.[Sku] = i.[Sku];
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Users_CustomerId",
                table: "Orders",
                column: "CustomerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Users_DecidedById",
                table: "Orders",
                column: "DecidedById",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Users_CustomerId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Users_DecidedById",
                table: "Orders");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CustomerId_Status",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DecidedById",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_Status",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_ProductId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "CustomerId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DecidedAtUtc",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DecidedById",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ProductId",
                table: "OrderItems");

            // Approved/Rejected have no pre-migration equivalent; map them to the nearest old states.
            migrationBuilder.Sql("UPDATE [Orders] SET [Status] = N'Submitted' WHERE [Status] IN (N'Pending', N'Approved');");
            migrationBuilder.Sql("UPDATE [Orders] SET [Status] = N'Cancelled' WHERE [Status] = N'Rejected';");
        }
    }
}
