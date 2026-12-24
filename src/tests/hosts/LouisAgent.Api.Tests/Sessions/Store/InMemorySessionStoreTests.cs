using LouisAgent.Api.Sessions.Store;
using LouisAgent.Api.Testing.Sessions;

namespace LouisAgent.Api.Tests.Sessions.Store;

/// <summary>
/// The in-memory session store keeps the contract every store keeps (<see cref="SessionStoreContract" />, and what
/// <see cref="ApprovalStoreContract" /> asks of an approval): the store a test and a host with no database use.
/// </summary>
public class InMemorySessionStoreTests
{
    /// <summary>A saved opening loads back as it was saved.</summary>
    [Test]
    public Task AnOpening_LoadsBackAsItWasSaved() =>
        SessionStoreContract.AnOpening_LoadsBackAsItWasSaved(new InMemorySessionStore());

    /// <summary>Turns append and load in order.</summary>
    [Test]
    public Task Turns_AppendAndLoadInOrder() =>
        SessionStoreContract.Turns_AppendAndLoadInOrder(new InMemorySessionStore());

    /// <summary>A failed result, a string result and a JSON result load back as they were sent.</summary>
    [Test]
    public Task ToolResults_ComeBackAsTheyWereSent() =>
        SessionStoreContract.ToolResults_ComeBackAsTheyWereSent(new InMemorySessionStore());

    /// <summary>A chat the store never saw loads as none.</summary>
    [Test]
    public Task AnUnknownChat_LoadsAsNone() =>
        SessionStoreContract.AnUnknownChat_LoadsAsNone(new InMemorySessionStore());

    /// <summary>A turn number the chat already keeps is refused, as MongoDB refuses it.</summary>
    [Test]
    public Task ATurnNumberAlreadyKept_IsRefused() =>
        SessionStoreContract.ATurnNumberAlreadyKept_IsRefused(new InMemorySessionStore());

    /// <summary>A delete forgets the chat and its turns.</summary>
    [Test]
    public Task ADelete_ForgetsTheChatAndItsTurns() =>
        SessionStoreContract.ADelete_ForgetsTheChatAndItsTurns(new InMemorySessionStore());

    /// <summary>A call approved for this chat is remembered by the chat loaded back from the store.</summary>
    [Test]
    public Task ACallApprovedForThisChat_IsRememberedFromTheStore() =>
        ApprovalStoreContract.ACallApprovedForThisChat_IsRememberedFromTheStore(new InMemorySessionStore());

    /// <summary>A question asked every time still says so in the chat loaded back from the store.</summary>
    [Test]
    public Task AQuestionAskedEachTime_KeepsItsMarkInTheStore() =>
        ApprovalStoreContract.AQuestionAskedEachTime_KeepsItsMarkInTheStore(new InMemorySessionStore());
}
