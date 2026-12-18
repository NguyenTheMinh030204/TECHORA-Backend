using Microsoft.EntityFrameworkCore;
using Techora.Identity.Entities;

namespace Techora.Identity.Data;

public interface IIdentityDbContext
{
    DbSet<UserEntity> Users { get; }
    DbSet<UserAddressEntity> UserAddresses { get; }
    DbSet<AuditLogEntity> AuditLogs { get; }
    DbSet<UserSearchHistoryEntity> UserSearchHistories { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
