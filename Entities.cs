using System.ComponentModel.DataAnnotations;

namespace Gam106Shop;

public sealed class Player
{
    public int PlayerId { get; set; }
    [MaxLength(20)] public required string Username { get; set; }
    [MaxLength(50)] public required string DisplayName { get; set; }
    [MaxLength(255)] public required string PasswordHash { get; set; }
    public int Gold { get; set; }
    [MaxLength(10)] public required string Role { get; set; }
    public bool IsLocked { get; set; }
    public int TokenVersion { get; set; } = 1;
    public ICollection<Inventory> Inventory { get; set; } = [];
    public ICollection<Purchase> Purchases { get; set; } = [];
}

public sealed class Item
{
    public int ItemId { get; set; }
    [MaxLength(50)] public required string ItemName { get; set; }
    [MaxLength(10)] public required string Type { get; set; }
    public int Price { get; set; }
    public int Stock { get; set; }
    public bool IsActive { get; set; }
    public ICollection<Inventory> Inventory { get; set; } = [];
    public ICollection<Purchase> Purchases { get; set; } = [];
}

public sealed class Inventory
{
    public int PlayerId { get; set; }
    public Player Player { get; set; } = null!;
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    public int Quantity { get; set; }
}

public sealed class Purchase
{
    public int PurchaseId { get; set; }
    public int PlayerId { get; set; }
    public Player Player { get; set; } = null!;
    public int ItemId { get; set; }
    public Item Item { get; set; } = null!;
    public int Quantity { get; set; }
    public int UnitPrice { get; set; }
    public int TotalPrice { get; set; }
    public DateTime CreatedAt { get; set; }
}
