using Choco.Domain.MediaItems;

using Microsoft.EntityFrameworkCore;

namespace Choco.Infrastructure.Persistence.Repositories;

internal sealed class MediaRepository(ChocoDbContext dbContext) : Repository<Media>(dbContext), IMediaRepository
{
    public Task<Media?> GetByIdForReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return DbSet
            .AsNoTracking()
            .FirstOrDefaultAsync(media => media.Id == id, cancellationToken);
    }
}
