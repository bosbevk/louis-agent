using LouisAgent.Accounts.Products;
using LouisAgent.Accounts.Store;
using LouisAgent.Accounts.Users;

namespace LouisAgent.Accounts.Tests.Store;

/// <summary>Without a product the store makes no account, before it touches any database.</summary>
public class AccountUserStoreTests
{
    [Test]
    public void Create_WithNoProduct_Refuses()
    {
        // A context that connects to nothing, and a request whose address named no product.
        using var db = new AccountsDbContext(AccountsDbContextFactory.Options("Server=nowhere;Encrypt=true"));
        using var store = new AccountUserStore(db, new CurrentProduct());
        var ann = AccountUser.New("ann@example.com", DateTimeOffset.UtcNow);

        var refused = Assert.ThrowsAsync<InvalidOperationException>(() => store.CreateAsync(ann));

        Assert.That(refused!.Message, Does.StartWith("The request's product isn't set"));
    }
}
