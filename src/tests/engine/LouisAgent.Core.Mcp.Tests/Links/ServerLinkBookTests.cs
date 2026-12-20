using System.Runtime.CompilerServices;
using LouisAgent.Core.Agent;
using LouisAgent.Core.Config.Limits;
using LouisAgent.Core.Mcp.Links;
using LouisAgent.Core.Prompting.Providers;
using Microsoft.Extensions.Time.Testing;

namespace LouisAgent.Core.Mcp.Tests.Links;

/// <summary>
/// A server's links, kept for each chat apart: a handle is found only in the chat that got it and only by the server
/// that gave it, and a chat's links go when the chat does.
/// </summary>
public class ServerLinkBookTests
{
    /// <summary>An address a server gave, which the model never reads.</summary>
    private const string Address = "file:///secret/gate.log";

    /// <summary>The kind the server said the link holds.</summary>
    private const string Picture = "image/png";

    /// <summary>How many times the collector is asked to run before a chat still held counts as kept.</summary>
    private const int CollectionsTried = 10;

    /// <summary>How many new chats each get their first two links at the same moment.</summary>
    private const int Rounds = 50;

    /// <summary>A real engine, whose chats are where the keys come from.</summary>
    private static readonly Lazy<AgentEngine> Engine = new(() =>
        AgentEngine.CreateBuilder(new CompositeSkillProvider(), new FakeChatClient(), TestPaths.Agent(),
            new EngineLimits()).Build());

    /// <summary>The key of a new chat.</summary>
    private static ChatKey Chat() => Engine.Value.StartConversation().Key;

    /// <summary>The links of a server with this name, at the host's default limits.</summary>
    private static ServerLinkBook Book(string server) => new(server, new McpServerLimits(), new FakeTimeProvider());

    /// <summary>Another chat never finds a handle one chat got, though the chat that got it does.</summary>
    [Test]
    public void AnotherChat_NeverFindsAChatsHandle()
    {
        var book = Book("gate");
        ChatKey first = Chat();
        ChatKey second = Chat();

        string handle = book.Keep(first, Address, Picture).Handle;

        Assert.Multiple(() =>
        {
            Assert.That(book.Find(second, handle), Is.Null);
            Assert.That(book.Find(first, handle)?.Uri, Is.EqualTo(Address));
        });
    }

    /// <summary>Each chat counts its handles from one.</summary>
    [Test]
    public void EachChat_CountsItsOwnHandles()
    {
        var book = Book("gate");
        ChatKey first = Chat();
        ChatKey second = Chat();

        string firstHandle = book.Keep(first, Address, Picture).Handle;
        string secondHandle = book.Keep(second, Address, Picture).Handle;

        Assert.That(new[] { firstHandle, secondHandle }, Is.EqualTo(new[] { "gate-1", "gate-1" }));
    }

    /// <summary>A server never finds a handle another server gave the same chat, and names its own for itself.</summary>
    [Test]
    public void AnotherServer_NeverFindsAServersHandle()
    {
        var gate = Book("gate");
        var barn = Book("barn");
        ChatKey chat = Chat();

        string gates = gate.Keep(chat, Address, Picture).Handle;
        string barns = barn.Keep(chat, Address, Picture).Handle;

        Assert.Multiple(() =>
        {
            Assert.That(barn.Find(chat, gates), Is.Null);
            Assert.That(barns, Is.EqualTo("barn-1"));
        });
    }

    /// <summary>Once nothing holds a chat any more and it is collected, its links go with it.</summary>
    [Test]
    public void OnceAChatIsCollected_ItsLinksGo()
    {
        var book = Book("gate");
        (WeakReference chat, WeakReference link) = KeepInAChatNobodyHolds(book);

        // A collection may leave a young object for the next one, so it is asked for a few times, never forever.
        for (var tried = 0; tried < CollectionsTried && (chat.IsAlive || link.IsAlive); tried++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        Assert.Multiple(() =>
        {
            Assert.That(chat.IsAlive, Is.False, "the book kept the chat alive");
            Assert.That(link.IsAlive, Is.False, "the chat's link outlived the chat");
        });
    }

    /// <summary>A new chat's first two links, kept at the same moment, land in one list with a handle each.</summary>
    [Test]
    public async Task TheFirstTwoKeepsOfAChatAtOnce_ShareOneList()
    {
        var book = Book("gate");
        var shared = 0;
        for (var round = 0; round < Rounds; round++)
        {
            ChatKey chat = Chat();
            string[] handles = await AtOnce.RunAsync(Handle, Handle);
            if (handles[0] == handles[1]) shared++;

            string Handle() => book.Keep(chat, Address, Picture).Handle;
        }

        Assert.That(shared, Is.Zero, "rounds in which two keeps got the same handle");
    }

    /// <summary>
    /// A chat's whole life in one frame that ends before the collection, so nothing here keeps it or its link alive.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Chat, WeakReference Link) KeepInAChatNobodyHolds(ServerLinkBook book)
    {
        ChatKey chat = Chat();
        ServerLink link = book.Keep(chat, Address, Picture);
        return (new WeakReference(chat), new WeakReference(link));
    }
}
