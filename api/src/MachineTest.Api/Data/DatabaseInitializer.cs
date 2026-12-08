using MachineTest.Api.Auth;
using MachineTest.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MachineTest.Api.Data;

public static class DatabaseInitializer
{
    private static readonly (string Sku, string Name, string Description, decimal Price, int Stock)[] Catalogue =
    [
        ("KB-100", "Mechanical Keyboard", "Tenkeyless keyboard with hot-swappable switches.", 89.00m, 25),
        ("MS-200", "Wireless Mouse", "Ergonomic mouse with a 70-day battery.", 39.50m, 40),
        ("MN-270", "27\" 4K Monitor", "IPS panel, USB-C with 90 W power delivery.", 329.00m, 8),
        ("HS-310", "Noise-cancelling Headset", "Over-ear headset with boom microphone.", 149.00m, 12),
        ("DK-400", "USB-C Dock", "Dual display dock with 2.5 GbE.", 199.00m, 6),
        ("WC-500", "1080p Webcam", "Auto-focus webcam with privacy shutter.", 59.00m, 30),
        ("CH-600", "Ergonomic Chair", "Mesh chair with adjustable lumbar support.", 449.00m, 4),
        ("DL-700", "Desk Lamp", "Dimmable LED lamp with wireless charger base.", 45.00m, 50),
        ("SS-800", "Standing Desk", "Dual-motor sit/stand desk, 160 x 80 cm.", 599.00m, 3),
        ("LE-900", "Limited Edition Keycaps", "Numbered keycap set. Only one left.", 120.00m, 1)
    ];

    public static async Task InitializeAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        bool localSqlServerStartupMigration = app.Configuration.GetValue<bool>("Database:RunMigrationsOnStartup")
            && string.Equals(app.Configuration["Database:Mode"], "LocalSqlServer", StringComparison.OrdinalIgnoreCase);
        if (!app.Environment.IsDevelopment() && !localSqlServerStartupMigration)
        {
            return;
        }

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.MigrateAsync(cancellationToken);

        UserManager<User> userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
        RoleManager<Role> roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<Role>>();
        foreach (string roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                (await roleManager.CreateAsync(new Role { Id = Guid.NewGuid(), Name = roleName, NormalizedName = roleName.ToUpperInvariant() })).ThrowIfFailed();
            }
        }

        // Development accounts: one admin and two customers, so ownership rules can be tried from the UI.
        User demo = await EnsureUserAsync(userManager, Guid.Parse("11111111-1111-1111-1111-111111111111"), "demo", "demo@shopcart.local", "Demo1234", AppRoles.Customer);
        await EnsureUserAsync(userManager, Guid.Parse("22222222-2222-2222-2222-222222222222"), "jane", "jane@shopcart.local", "Jane1234", AppRoles.Customer);
        await EnsureUserAsync(userManager, Guid.Parse("99999999-9999-9999-9999-999999999999"), "admin", "admin@shopcart.local", "Admin1234", AppRoles.Admin);

        foreach ((string sku, string name, string description, decimal price, int stock) in Catalogue)
        {
            if (!await context.Products.IgnoreQueryFilters().AnyAsync(product => product.Sku == sku, cancellationToken))
            {
                context.Products.Add(new Product { Sku = sku, Name = name, Description = description, Price = price, StockQuantity = stock });
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        if (await context.Orders.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        // Two pending orders for demo. Their stock is subtracted here exactly as OrderService would.
        Dictionary<string, Product> bySku = await context.Products.ToDictionaryAsync(product => product.Sku, cancellationToken);
        (string Number, (string Sku, int Quantity)[] Lines)[] seedOrders =
        [
            ("ORD-SEED-0001", [("KB-100", 1), ("MS-200", 2)]),
            ("ORD-SEED-0002", [("WC-500", 1)])
        ];
        foreach ((string number, (string Sku, int Quantity)[] lines) in seedOrders)
        {
            Order order = new() { Number = number, CustomerId = demo.Id, Status = OrderStatus.Pending };
            foreach ((string sku, int quantity) in lines)
            {
                Product product = bySku[sku];
                product.StockQuantity -= quantity;
                order.Items.Add(new OrderItem { ProductId = product.Id, Sku = product.Sku, Description = product.Name, Quantity = quantity, UnitPrice = product.Price });
            }

            order.TotalAmount = order.Items.Sum(item => item.Quantity * item.UnitPrice);
            context.Orders.Add(order);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static async Task<User> EnsureUserAsync(UserManager<User> userManager, Guid id, string userName, string email, string password, string role)
    {
        User? user = await userManager.FindByNameAsync(userName);
        if (user is null)
        {
            user = new User
            {
                Id = id,
                UserName = userName,
                Email = email,
                EmailConfirmed = true,
                TenantId = "demo-tenant",
                CreatedAtUtc = DateTimeOffset.UtcNow
            };
            (await userManager.CreateAsync(user, password)).ThrowIfFailed();
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            (await userManager.AddToRoleAsync(user, role)).ThrowIfFailed();
        }

        return user;
    }
}

internal static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }
}
