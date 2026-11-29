using Choco.Domain.Primitives.Persistence;

namespace Choco.Domain.MediaItems;

public interface IMediaRepository : IRepository<Media>
{
    Task<Media?> GetByIdForReadAsync(Guid id, CancellationToken cancellationToken = default);
}
