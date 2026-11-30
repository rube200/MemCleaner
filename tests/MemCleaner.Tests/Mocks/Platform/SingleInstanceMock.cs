using MemCleaner.Platform;

namespace MemCleaner.Tests.Mocks.Platform;

internal sealed class SingleInstanceMock : ISingleInstance
{
    public bool AlreadyClaimed { get; set; }

    public bool Released { get; private set; }

    public IDisposable? TryClaim()
    {
        return AlreadyClaimed ? null : new Claim(this);
    }

    private sealed class Claim(SingleInstanceMock owner) : IDisposable
    {
        public void Dispose()
        {
            owner.Released = true;
        }
    }
}
