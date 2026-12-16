using LouisAgent.Api.Sessions.Store;
using Microsoft.Extensions.DependencyInjection;

namespace LouisAgent.Api.Testing;

/// <summary>
/// The chats two runs of the API share, as a database's outlive a restart, for a test of a library beside the API,
/// which can't see the API's own store.
/// </summary>
internal sealed class KeptChats
{
    private readonly InMemorySessionStore _store = new();

    /// <summary>Has this run of the API keep its chats here.</summary>
    public void AddTo(IServiceCollection services) => services.AddSingleton<ISessionStore>(_store);
}
