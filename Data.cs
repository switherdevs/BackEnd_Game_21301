using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam106Shop;

public sealed class ShopDbContext(DbContextOptions<ShopDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Inventory> Inventories => Set<Inventory>();
    public DbSet<Purchase> Purchases => Set<Purchase>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Player>(e =>
        {
            e.ToTable("Player"); e.HasKey(x => x.PlayerId);
            e.Property(x => x.PlayerId).ValueGeneratedOnAdd();
            e.Property(x => x.Username).HasColumnType("varchar(20)").UseCollation("utf8mb4_0900_ai_ci");
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.DisplayName).HasColumnType("nvarchar(50)").UseCollation("utf8mb3_general_ci");
            e.Property(x => x.PasswordHash).HasColumnType("varchar(255)");
            e.Property(x => x.Role).HasColumnType("varchar(10)");
            e.Property(x => x.TokenVersion).HasDefaultValue(1);
        });
        model.Entity<Item>(e =>
        {
            e.ToTable("Item"); e.HasKey(x => x.ItemId);
            e.Property(x => x.ItemId).ValueGeneratedOnAdd();
            e.Property(x => x.ItemName).HasColumnType("nvarchar(50)").UseCollation("utf8mb3_general_ci");
            e.HasIndex(x => x.ItemName).IsUnique();
            e.Property(x => x.Type).HasColumnType("varchar(10)");
        });
        model.Entity<Inventory>(e =>
        {
            e.ToTable("Inventory"); e.HasKey(x => new { x.PlayerId, x.ItemId });
            e.HasOne(x => x.Player).WithMany(x => x.Inventory).HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Item).WithMany(x => x.Inventory).HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Purchase>(e =>
        {
            e.ToTable("Purchase"); e.HasKey(x => x.PurchaseId);
            e.Property(x => x.PurchaseId).ValueGeneratedOnAdd();
            e.Property(x => x.CreatedAt).HasColumnType("datetime");
            e.HasOne(x => x.Player).WithMany(x => x.Purchases).HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Item).WithMany(x => x.Purchases).HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public static class SeedData
{
    public static async Task SeedAsync(ShopDbContext db)
    {
        if (await db.Players.AnyAsync()) return;
        var hasher = new PasswordHasher<Player>();
        var players = new List<Player>();
        foreach (var (name, role) in new[] { ("admin", "Admin"), ("player1", "Player"), ("player2", "Player"), ("player3", "Player"), ("player4", "Player"), ("player5", "Player") })
        {
            var player = new Player { Username = name, DisplayName = name == "admin" ? "Quản trị viên" : $"Người chơi {name[^1]}", PasswordHash = "", Gold = 1000, Role = role, IsLocked = false, TokenVersion = 1 };
            player.PasswordHash = hasher.HashPassword(player, "Abc@123");
            players.Add(player);
        }
        db.Players.AddRange(players);
        var sword = new Item { ItemName = "Kiếm sắt", Type = "Weapon", Price = 200, Stock = 18, IsActive = true };
        var potion = new Item { ItemName = "Bình máu nhỏ", Type = "Potion", Price = 50, Stock = 47, IsActive = true };
        db.Items.AddRange(sword, potion,
            new Item { ItemName = "Kiếm lửa", Type = "Weapon", Price = 500, Stock = 5, IsActive = true },
            new Item { ItemName = "Kiếm cổ", Type = "Weapon", Price = 300, Stock = 10, IsActive = false },
            new Item { ItemName = "Giáp da", Type = "Armor", Price = 150, Stock = 15, IsActive = true },
            new Item { ItemName = "Giáp thép", Type = "Armor", Price = 450, Stock = 0, IsActive = true },
            new Item { ItemName = "Bình mana", Type = "Potion", Price = 75, Stock = 40, IsActive = true },
            new Item { ItemName = "Thuốc hồi sinh", Type = "Potion", Price = 1000, Stock = 3, IsActive = true });
        db.Inventories.AddRange(new Inventory { Player = players[1], Item = sword, Quantity = 2 }, new Inventory { Player = players[2], Item = potion, Quantity = 3 });
        db.Purchases.AddRange(
            new Purchase { Player = players[1], Item = sword, Quantity = 2, UnitPrice = 200, TotalPrice = 400, CreatedAt = DateTime.UtcNow.AddDays(-1) },
            new Purchase { Player = players[2], Item = potion, Quantity = 3, UnitPrice = 50, TotalPrice = 150, CreatedAt = DateTime.UtcNow.AddDays(-2) });
        await db.SaveChangesAsync();
    }
}
