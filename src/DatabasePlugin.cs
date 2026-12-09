using Adioke.Providers.Usdb;

namespace Adistar.Sources.Database;

internal sealed class DatabasePlugin : IUsdbSourceFactory
{
    public ISongSource Create(string? username, string? password) => new UsdbClient(password);
}
