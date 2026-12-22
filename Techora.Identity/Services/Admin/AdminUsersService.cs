using Microsoft.EntityFrameworkCore;
using Techora.Identity.Data;
using Techora.Identity.Entities;
using Techora.Identity.DTOs;
using Techora.Shared.Exceptions;

namespace Techora.Identity.Services;

public interface IAdminUsersService
{
    Task<AdminUsersListResponse> GetUsersListAsync(int page, int limit, string? search, string? role, string? status, string sortBy, string sortDir, CancellationToken ct = default);
    Task<AdminUserStatsResponse> GetUserStatsAsync(CancellationToken ct = default);
    Task<AdminUserDetailResponse> GetUserDetailAsync(long userId, CancellationToken ct = default);
    Task<AuthUserDto> CreateInternalUserAsync(long actorAdminId, CreateInternalUserRequest request, CancellationToken ct = default);
    Task<AuthUserDto> UpdateUserStatusAsync(long actorAdminId, long targetUserId, UpdateUserStatusRequest request, CancellationToken ct = default);
    Task<AuthUserDto> UpdateUserRoleAsync(long actorAdminId, long targetUserId, UpdateUserRoleRequest request, CancellationToken ct = default);
}

public sealed class AdminUsersService : IAdminUsersService
{
    private readonly IIdentityDbContext _db;

    public AdminUsersService(IIdentityDbContext db)
    {
        _db = db;
    }

    public async Task<AdminUsersListResponse> GetUsersListAsync(
        int page, int limit, string? search, string? role, string? status, string sortBy, string sortDir, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safeLimit = Math.Clamp(limit, 1, 100);

        var query = _db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(u =>
                u.FullName.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term) ||
                (u.Phone != null && u.Phone.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<UserRole>(role.Trim(), true, out var parsedRole))
        {
            query = query.Where(u => u.Role == parsedRole);
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<UserStatus>(status.Trim(), true, out var parsedStatus))
        {
            query = query.Where(u => u.Status == parsedStatus);
        }

        var desc = !string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        query = sortBy.ToLowerInvariant() switch
        {
            "fullname" => desc ? query.OrderByDescending(u => u.FullName) : query.OrderBy(u => u.FullName),
            "email" => desc ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
            "role" => desc ? query.OrderByDescending(u => u.Role) : query.OrderBy(u => u.Role),
            _ => desc ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt)
        };

        var totalElements = await query.LongCountAsync(ct);
        var totalPages = (int)Math.Ceiling(totalElements / (double)safeLimit);

        var pageUsers = await query
            .Skip((safePage - 1) * safeLimit)
            .Take(safeLimit)
            .Select(u => new AdminUserItemDto(
                u.UserId,
                u.FullName,
                u.Email,
                u.Phone ?? string.Empty,
                u.Role.ToString(),
                u.Status.ToString(),
                u.LockReason,
                0,
                0m,
                u.CreatedAt.ToString("O")))
            .ToListAsync(ct);

        var stats = await GetSummaryAsync(ct);

        return new AdminUsersListResponse(
            CurrentPage: safePage,
            PageSize: safeLimit,
            TotalPages: totalPages,
            TotalElements: totalElements,
            Items: pageUsers,
            Content: pageUsers,
            Page: safePage,
            Size: safeLimit,
            HasNext: safePage < totalPages,
            Summary: stats,
            TotalUsers: stats.TotalUsers,
            AdminCount: stats.AdminCount,
            StaffCount: stats.StaffCount,
            CustomerCount: stats.CustomerCount,
            LockedCount: stats.LockedCount);
    }

    public async Task<AdminUserStatsResponse> GetUserStatsAsync(CancellationToken ct = default)
    {
        var summary = await GetSummaryAsync(ct);
        return new AdminUserStatsResponse(summary.TotalUsers, summary.AdminCount, summary.StaffCount, summary.LockedCount);
    }

    public async Task<AdminUserDetailResponse> GetUserDetailAsync(long userId, CancellationToken ct = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Addresses)
            .FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        var logs = await _db.AuditLogs
            .AsNoTracking()
            .Where(l => l.EntityName == "USER" && l.EntityId == userId.ToString())
            .OrderByDescending(l => l.CreatedAt)
            .Take(20)
            .Select(l => new AdminAuditLogDto(
                l.LogId,
                l.Action,
                l.EntityName,
                l.OldValue,
                l.NewValue,
                l.CreatedAt.ToString("O")))
            .ToListAsync(ct);

        var profile = UserMapping.ToProfileResponse(user, user.Addresses);
        return new AdminUserDetailResponse(
            user.UserId,
            user.FullName,
            user.Email,
            user.Phone ?? string.Empty,
            user.Role.ToString(),
            user.Status.ToString(),
            user.LockReason,
            user.CreatedAt.ToString("O"),
            user.UpdatedAt.ToString("O"),
            profile,
            profile.Addresses,
            logs);
    }

    public async Task<AuthUserDto> CreateInternalUserAsync(long actorAdminId, CreateInternalUserRequest request, CancellationToken ct = default)
    {
        if (!Enum.TryParse<UserRole>(request.Role.Trim(), true, out var role) || role == UserRole.CUSTOMER)
        {
            throw AppException.BadRequest("Tài khoản nội bộ chỉ được cấp vai trò STAFF hoặc ADMIN.");
        }

        UserMapping.ValidatePasswordPolicy(request.Password);

        var email = request.Email.Trim().ToLowerInvariant();
        var phone = request.Phone.Trim();

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
        {
            throw AppException.Conflict("Email này đã tồn tại trong hệ thống.");
        }

        if (await _db.Users.AnyAsync(u => u.Phone == phone, ct))
        {
            throw AppException.Conflict("Số điện thoại này đã tồn tại trong hệ thống.");
        }

        var user = new UserEntity
        {
            FullName = request.FullName.Trim(),
            Email = email,
            Phone = phone,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = role,
            Status = UserStatus.ACTIVE,
            TokenVersion = 0
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = actorAdminId,
            Action = "CREATE_INTERNAL_USER",
            EntityName = "USER",
            EntityId = user.UserId.ToString(),
            NewValue = $"{user.Email} ({user.Role})"
        });
        await _db.SaveChangesAsync(ct);

        return UserMapping.ToAuthDto(user);
    }

    public async Task<AuthUserDto> UpdateUserStatusAsync(long actorAdminId, long targetUserId, UpdateUserStatusRequest request, CancellationToken ct = default)
    {
        if (actorAdminId == targetUserId)
        {
            throw AppException.BadRequest("Không thể tự khóa hoặc thay đổi trạng thái tài khoản của chính mình.");
        }

        if (!Enum.TryParse<UserStatus>(request.Status.Trim(), true, out var nextStatus))
        {
            throw AppException.BadRequest("Trạng thái tài khoản không hợp lệ (ACTIVE hoặc LOCKED).");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == targetUserId, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        var oldStatus = user.Status.ToString();
        user.Status = nextStatus;
        user.LockReason = nextStatus == UserStatus.LOCKED ? (request.LockReason?.Trim() ?? "Bị khóa bởi quản trị viên") : null;
        if (nextStatus == UserStatus.LOCKED)
        {
            user.BumpTokenVersion(); // Thu hồi ngay toàn bộ phiên JWT đang hoạt động của user bị khóa.
        }

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = actorAdminId,
            Action = nextStatus == UserStatus.LOCKED ? "LOCK_USER" : "UNLOCK_USER",
            EntityName = "USER",
            EntityId = user.UserId.ToString(),
            OldValue = oldStatus,
            NewValue = $"{nextStatus}{(user.LockReason is not null ? $" ({user.LockReason})" : string.Empty)}"
        });

        await _db.SaveChangesAsync(ct);
        return UserMapping.ToAuthDto(user);
    }

    public async Task<AuthUserDto> UpdateUserRoleAsync(long actorAdminId, long targetUserId, UpdateUserRoleRequest request, CancellationToken ct = default)
    {
        if (actorAdminId == targetUserId)
        {
            throw AppException.BadRequest("Không thể tự thay đổi quyền hạn tài khoản của chính mình.");
        }

        if (!Enum.TryParse<UserRole>(request.Role.Trim(), true, out var nextRole))
        {
            throw AppException.BadRequest("Vai trò không hợp lệ (CUSTOMER, STAFF, ADMIN).");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == targetUserId, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        var oldRole = user.Role.ToString();
        user.Role = nextRole;
        user.BumpTokenVersion(); // Bắt đăng nhập lại để quyền RBAC mới có hiệu lực ngay.

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = actorAdminId,
            Action = "UPDATE_USER_ROLE",
            EntityName = "USER",
            EntityId = user.UserId.ToString(),
            OldValue = oldRole,
            NewValue = nextRole.ToString()
        });

        await _db.SaveChangesAsync(ct);
        return UserMapping.ToAuthDto(user);
    }

    private async Task<UserSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        var grouped = await _db.Users.AsNoTracking()
            .GroupBy(u => new { u.Role, u.Status })
            .Select(g => new { g.Key.Role, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        return new UserSummaryDto(
            TotalUsers: grouped.Sum(x => x.Count),
            AdminCount: grouped.Where(x => x.Role == UserRole.ADMIN).Sum(x => x.Count),
            StaffCount: grouped.Where(x => x.Role == UserRole.STAFF).Sum(x => x.Count),
            CustomerCount: grouped.Where(x => x.Role == UserRole.CUSTOMER).Sum(x => x.Count),
            LockedCount: grouped.Where(x => x.Status == UserStatus.LOCKED).Sum(x => x.Count));
    }
}
