using System.ComponentModel.DataAnnotations;

namespace Gam106Shop;

public sealed record MessageDto(string Message);
public sealed record AccountDto(int PlayerId, string Username, string DisplayName, int Gold, string Role);
public sealed record ProfileDto(string Username, string DisplayName, int Gold, string Role, int TotalItems);
public sealed record ShopItemDto(int ItemId, string ItemName, string Type, int Price, int Stock);
public sealed record AdminItemDto(int ItemId, string ItemName, string Type, int Price, int Stock, bool IsActive);
public sealed record InventoryDto(int ItemId, string ItemName, string Type, int Quantity);
public sealed record PurchaseDto(string ItemName, int Quantity, int UnitPrice, int TotalPrice, DateTime CreatedAt);
public sealed record TradeResultDto(int Gold, int Quantity);
public sealed record AdminPlayerDto(int PlayerId, string Username, string DisplayName, int Gold, bool IsLocked);

public sealed class RegisterRequest
{
    [Required, RegularExpression("^[a-zA-Z0-9]{4,20}$")] public string Username { get; init; } = "";
    [Required, MinLength(6)] public string Password { get; init; } = "";
    [Required, MinLength(1), MaxLength(50)] public string DisplayName { get; init; } = "";
}

public sealed class LoginRequest
{
    [Required] public string Username { get; init; } = "";
    [Required] public string Password { get; init; } = "";
}

public sealed class ChangePasswordRequest
{
    [Required] public string CurrentPassword { get; init; } = "";
    [Required, MinLength(6)] public string NewPassword { get; init; } = "";
}

public sealed class TradeRequest
{
    [Range(1, int.MaxValue)] public int ItemId { get; init; }
    [Range(1, 99)] public int Quantity { get; init; }
}

public sealed class CreateItemRequest
{
    [Required, MaxLength(50)] public string ItemName { get; init; } = "";
    [Required] public string Type { get; init; } = "";
    [Range(1, 100000)] public int Price { get; init; }
    [Range(0, int.MaxValue)] public int Stock { get; init; }
}

public sealed class UpdateItemRequest
{
    [Range(1, 100000)] public int Price { get; init; }
    [Range(0, int.MaxValue)] public int Stock { get; init; }
    public bool IsActive { get; init; }
}

public sealed class SetPlayerLockRequest
{
    public bool IsLocked { get; init; }
}
