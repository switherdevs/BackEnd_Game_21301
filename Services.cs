using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gam106Shop;

public sealed class ShopService(ShopDbContext db, IPasswordHasher<Player> hasher)
{
    public Task<bool> UsernameExists(string username) => db.Players.AnyAsync(x => EF.Functions.Like(x.Username, username));

    public async Task<AccountDto> Register(RegisterRequest request)
    {
        var username = request.Username.Trim();
        if (await UsernameExists(username)) throw new ApiException(409, "Tên đăng nhập đã được sử dụng");
        var player = new Player { Username = username, DisplayName = request.DisplayName.Trim(), PasswordHash = "", Gold = 1000, Role = "Player", IsLocked = false };
        player.PasswordHash = hasher.HashPassword(player, request.Password);
        db.Players.Add(player); await db.SaveChangesAsync();
        return Account(player);
    }

    public async Task<Player> Authenticate(string username, string password)
    {
        var player = await db.Players.SingleOrDefaultAsync(x => EF.Functions.Like(x.Username, username.Trim()));
        if (player is null || hasher.VerifyHashedPassword(player, player.PasswordHash, password) == PasswordVerificationResult.Failed) throw new ApiException(401, "Tên đăng nhập hoặc mật khẩu không đúng");
        if (player.IsLocked) throw new ApiException(403, "Tài khoản đã bị khóa");
        return player;
    }

    public static AccountDto Account(Player p) => new(p.PlayerId, p.Username, p.DisplayName, p.Gold, p.Role);

    public async Task<ProfileDto> Profile(int id)
    {
        var p = await db.Players.AsNoTracking().Where(x => x.PlayerId == id).Select(x => new { x.Username, x.DisplayName, x.Gold, x.Role, TotalItems = x.Inventory.Sum(i => (int?)i.Quantity) ?? 0 }).SingleAsync();
        return new(p.Username, p.DisplayName, p.Gold, p.Role, p.TotalItems);
    }

    public async Task ChangePassword(int id, ChangePasswordRequest request)
    {
        var p = await db.Players.SingleAsync(x => x.PlayerId == id);
        if (hasher.VerifyHashedPassword(p, p.PasswordHash, request.CurrentPassword) == PasswordVerificationResult.Failed) throw new ApiException(400, "Mật khẩu hiện tại không đúng");
        if (request.CurrentPassword == request.NewPassword) throw new ApiException(400, "Mật khẩu mới phải khác mật khẩu hiện tại");
        p.PasswordHash = hasher.HashPassword(p, request.NewPassword); p.TokenVersion++;
        await db.SaveChangesAsync();
    }

    public async Task Revoke(int id)
    {
        var p = await db.Players.SingleAsync(x => x.PlayerId == id); p.TokenVersion++; await db.SaveChangesAsync();
    }

    public async Task<List<ShopItemDto>> ShopItems(string? search, string? type) => await db.Items.AsNoTracking().Where(x => x.IsActive && (string.IsNullOrWhiteSpace(search) || EF.Functions.Like(x.ItemName, $"%{search.Trim()}%")) && (string.IsNullOrWhiteSpace(type) || x.Type == type)).OrderBy(x => x.Price).Select(x => new ShopItemDto(x.ItemId, x.ItemName, x.Type, x.Price, x.Stock)).ToListAsync();

    public async Task<TradeResultDto> Buy(int playerId, TradeRequest request)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var player = await db.Players.SingleOrDefaultAsync(x => x.PlayerId == playerId) ?? throw new ApiException(401, "Tài khoản không còn tồn tại");
            var item = await db.Items.SingleOrDefaultAsync(x => x.ItemId == request.ItemId && x.IsActive) ?? throw new ApiException(404, "Không tìm thấy vật phẩm đang bán");
            var total = checked(item.Price * request.Quantity);
            if (item.Stock < request.Quantity) throw new ApiException(400, "Số lượng vật phẩm trong kho không đủ");
            if (player.Gold < total) throw new ApiException(400, "Bạn không đủ vàng để mua vật phẩm");
            player.Gold -= total; item.Stock -= request.Quantity;
            var inventory = await db.Inventories.FindAsync(playerId, item.ItemId);
            if (inventory is null) db.Inventories.Add(new Inventory { PlayerId = playerId, ItemId = item.ItemId, Quantity = request.Quantity }); else inventory.Quantity = checked(inventory.Quantity + request.Quantity);
            db.Purchases.Add(new Purchase { PlayerId = playerId, ItemId = item.ItemId, Quantity = request.Quantity, UnitPrice = item.Price, TotalPrice = total, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync(); await tx.CommitAsync();
            return new(player.Gold, inventory?.Quantity ?? request.Quantity);
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<List<InventoryDto>> Inventory(int playerId) => await db.Inventories.AsNoTracking().Where(x => x.PlayerId == playerId).OrderBy(x => x.Item.ItemName).Select(x => new InventoryDto(x.ItemId, x.Item.ItemName, x.Item.Type, x.Quantity)).ToListAsync();

    public async Task<TradeResultDto> Sell(int playerId, TradeRequest request)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var player = await db.Players.SingleOrDefaultAsync(x => x.PlayerId == playerId) ?? throw new ApiException(401, "Tài khoản không còn tồn tại");
            var inventory = await db.Inventories.Include(x => x.Item).SingleOrDefaultAsync(x => x.PlayerId == playerId && x.ItemId == request.ItemId) ?? throw new ApiException(400, "Bạn không sở hữu vật phẩm này");
            if (request.Quantity > inventory.Quantity) throw new ApiException(400, "Số lượng bán vượt quá số lượng đang sở hữu");
            player.Gold = checked(player.Gold + (inventory.Item.Price / 2) * request.Quantity);
            inventory.Item.Stock = checked(inventory.Item.Stock + request.Quantity);
            inventory.Quantity -= request.Quantity; var remaining = inventory.Quantity;
            if (remaining == 0) db.Inventories.Remove(inventory);
            await db.SaveChangesAsync(); await tx.CommitAsync(); return new(player.Gold, remaining);
        }
        catch { await tx.RollbackAsync(); throw; }
    }

    public async Task<List<PurchaseDto>> History(int id) => await db.Purchases.AsNoTracking().Where(x => x.PlayerId == id).OrderByDescending(x => x.CreatedAt).Select(x => new PurchaseDto(x.Item.ItemName, x.Quantity, x.UnitPrice, x.TotalPrice, x.CreatedAt)).ToListAsync();

    public async Task<List<AdminItemDto>> AdminItems(string? search) => await db.Items.AsNoTracking().Where(x => string.IsNullOrWhiteSpace(search) || EF.Functions.Like(x.ItemName, $"%{search!.Trim()}%")).OrderBy(x => x.ItemId).Select(x => new AdminItemDto(x.ItemId, x.ItemName, x.Type, x.Price, x.Stock, x.IsActive)).ToListAsync();

    public async Task<AdminItemDto> CreateItem(CreateItemRequest request)
    {
        var name = request.ItemName.Trim();
        if (await db.Items.AnyAsync(x => x.ItemName == name)) throw new ApiException(409, "Tên vật phẩm đã tồn tại");
        if (request.Type is not ("Weapon" or "Armor" or "Potion")) throw new ApiException(400, "Loại vật phẩm không hợp lệ");
        var item = new Item { ItemName = name, Type = request.Type, Price = request.Price, Stock = request.Stock, IsActive = true };
        db.Items.Add(item); await db.SaveChangesAsync(); return AdminItem(item);
    }

    public async Task<AdminItemDto> UpdateItem(int id, UpdateItemRequest request)
    {
        var item = await db.Items.FindAsync(id) ?? throw new ApiException(404, "Không tìm thấy vật phẩm");
        item.Price = request.Price; item.Stock = request.Stock; item.IsActive = request.IsActive; await db.SaveChangesAsync(); return AdminItem(item);
    }

    public async Task DeleteItem(int id)
    {
        var item = await db.Items.FindAsync(id) ?? throw new ApiException(404, "Không tìm thấy vật phẩm");
        if (await db.Purchases.AnyAsync(x => x.ItemId == id) || await db.Inventories.AnyAsync(x => x.ItemId == id)) throw new ApiException(409, "Không thể xóa vật phẩm đã có giao dịch hoặc tồn kho người chơi");
        db.Items.Remove(item); await db.SaveChangesAsync();
    }

    public async Task<List<AdminPlayerDto>> AdminPlayers(string? search) => await db.Players.AsNoTracking().Where(x => string.IsNullOrWhiteSpace(search) || EF.Functions.Like(x.Username, $"%{search!.Trim()}%")).OrderBy(x => x.PlayerId).Select(x => new AdminPlayerDto(x.PlayerId, x.Username, x.DisplayName, x.Gold, x.IsLocked)).ToListAsync();

    public async Task SetLock(int id, bool locked)
    {
        var player = await db.Players.FindAsync(id) ?? throw new ApiException(404, "Không tìm thấy tài khoản");
        if (player.Role == "Admin") throw new ApiException(403, "Không thể khóa tài khoản quản trị viên");
        player.IsLocked = locked;
        if (locked) player.TokenVersion++;
        await db.SaveChangesAsync();
    }

    private static AdminItemDto AdminItem(Item i) => new(i.ItemId, i.ItemName, i.Type, i.Price, i.Stock, i.IsActive);
}
