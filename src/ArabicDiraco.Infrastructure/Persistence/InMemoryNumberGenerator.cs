using System.Threading;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace ArabicDiraco.Infrastructure.Persistence;

/// <summary>
/// Gives increasing numbers to a non-key identity column on the in-memory provider used by tests, which only generates
/// key values. On PostgreSQL the database's identity column numbers the rows instead.
/// </summary>
public sealed class InMemoryNumberGenerator : ValueGenerator<long>
{
    private static long _last;

    public override bool GeneratesTemporaryValues => false;

    public override long Next(EntityEntry entry) => Interlocked.Increment(ref _last);
}
