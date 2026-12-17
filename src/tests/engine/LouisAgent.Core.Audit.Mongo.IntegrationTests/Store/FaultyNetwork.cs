using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Writers;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// The network between a store and its server, which carries every message as it is, but fails the next insert of a
/// line the way a real network or server can (lost on its way, its answer lost, its answer a write-concern timeout, or
/// its answer lost and the server gone), holds the next find or update of a collection unanswered, as a stalled
/// server does, or stalls or cuts every find of a collection, the driver's own retry of it too.
/// </summary>
/// <remarks>
/// Proxy: it reads MongoDB's wire protocol only far enough to find a command and the answer to it, so the store and
/// its driver meet the failure exactly as they would on a real network, with nothing of the store replaced.
/// </remarks>
/// <seealso href="https://www.mongodb.com/docs/manual/reference/mongodb-wire-protocol/">MongoDB's wire protocol</seealso>
internal sealed class FaultyNetwork : IAsyncDisposable
{
    /// <summary>A message's header: its length, its request's id, the id it answers, and its kind.</summary>
    private const int HeaderLength = 16;

    /// <summary>The kind of message every command and its answer is, <c>OP_MSG</c>.</summary>
    private const int CommandMessage = 2013;

    /// <summary>Where a command's body starts: after the header, its flags and its section's kind.</summary>
    private const int BodyStart = HeaderLength + 4 + 1;

    /// <summary>
    /// What a check hands back for a message it holds: passed on to neither end, its connection kept open.
    /// </summary>
    private static readonly byte[] Held = new byte[1];

    /// <summary>
    /// What a check hands back for an insert it delivers to the server only once the test releases it.
    /// </summary>
    private static readonly byte[] DeliveredOnRelease = new byte[1];

    /// <summary>
    /// What a check hands back for an answer it passes on to the store only once the test releases it.
    /// </summary>
    private static readonly byte[] AnsweredOnRelease = new byte[1];

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly MongoServerAddress _server;
    private readonly CancellationTokenSource _closing = new();
    private readonly ConcurrentDictionary<Task, CancellationTokenSource> _connections = new();
    private readonly Lock _gate = new();
    private readonly Task _accepting;
    private Fault? _next;
    private Action _meanwhile = () => { };
    private (int Request, Fault Fault)? _answerToFail;
    private (string Command, string Collection)? _commandToHold;
    private (string Collection, FindFault Fault)? _findsToFail;
    private bool _holdingInserts;
    private bool _oneInsertHeld;
    private bool _holdingTheNextAnswer;
    private int? _answerToHold;
    private volatile bool _losingWritersUpdates;
    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _gone;
    private readonly TaskCompletionSource _heldCommandArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Starts carrying connections to the server on a port of its own.</summary>
    private FaultyNetwork(MongoServerAddress server)
    {
        _server = server;
        _listener.Start();
        _accepting = AcceptAsync();
    }

    /// <summary>How the next line's insert fails.</summary>
    private enum Fault
    {
        /// <summary>The insert never reaches the server: the connection is cut as it is sent.</summary>
        InsertLost,

        /// <summary>The insert reaches the server, and the connection is cut before its answer comes back.</summary>
        AnswerLost,

        /// <summary>The insert reaches the server, and its answer says the write concern timed out.</summary>
        WriteConcernTimedOut,

        /// <summary>The insert reaches the server, its answer is lost, and no connection gets through again.</summary>
        ServerGone,
    }

    /// <summary>How every find of a collection fails.</summary>
    private enum FindFault
    {
        /// <summary>The find never reaches the server and is never answered, its connection held open.</summary>
        Stalled,

        /// <summary>The find never reaches the server: the connection is cut as it is sent.</summary>
        Cut,
    }

    /// <summary>Done once the command a test told the network to hold has arrived and is being held.</summary>
    public Task HeldCommandArrived => _heldCommandArrived.Task;

    /// <summary>A network to the first server the address names, carrying every message as it is until told.</summary>
    public static FaultyNetwork To(MongoUrl url) => new(url.Server);

    /// <summary>The address through this network: its user, database and options, on this network's port.</summary>
    public MongoAuditOptions Through(MongoUrl url)
    {
        int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        var through = new MongoUrlBuilder(url.ToString()) { Server = new MongoServerAddress("127.0.0.1", port) };
        return new MongoAuditOptions { Url = through.ToString() };
    }

    /// <summary>The next line's insert never reaches the server; what the test does meanwhile runs then.</summary>
    public void LoseTheNextInsert(Action meanwhile)
    {
        lock (_gate) (_next, _meanwhile) = (Fault.InsertLost, meanwhile);
    }

    /// <summary>The next line's insert reaches the server, and its answer is lost.</summary>
    public void LoseTheNextAnswer()
    {
        lock (_gate) _next = Fault.AnswerLost;
    }

    /// <summary>The next line's insert reaches the server, and its answer says the write concern timed out.</summary>
    public void TimeOutTheNextWriteConcern()
    {
        lock (_gate) _next = Fault.WriteConcernTimedOut;
    }

    /// <summary>The next line's insert reaches the server, its answer is lost, and the server is then gone.</summary>
    public void GoAwayAfterTheNextInsert()
    {
        lock (_gate) _next = Fault.ServerGone;
    }

    /// <summary>
    /// The next find of this collection never reaches the server and is never answered, its connection held open, as
    /// a stalled server leaves it; only the driver giving up on it, or the network closing, ends the wait.
    /// </summary>
    public void StallTheNextFind(string collection)
    {
        lock (_gate) _commandToHold = ("find", collection);
    }

    /// <summary>
    /// Every find of this collection from now on is held the same way, so the driver's retry of one stalls too and
    /// the driver gives up.
    /// </summary>
    public void StallEveryFind(string collection)
    {
        lock (_gate) _findsToFail = (collection, FindFault.Stalled);
    }

    /// <summary>
    /// Every find of this collection from now on has its connection cut as it is sent, the driver's retry of it too,
    /// as a server that drops its connections does; the server still answers everything else.
    /// </summary>
    public void CutEveryFind(string collection)
    {
        lock (_gate) _findsToFail = (collection, FindFault.Cut);
    }

    /// <summary>Every find sent from now on gets through again; one already held is never answered.</summary>
    public void LetTheFindsThrough()
    {
        lock (_gate) _findsToFail = null;
    }

    /// <summary>The next update of this collection is held the same way as a stalled find.</summary>
    public void StallTheNextUpdate(string collection)
    {
        lock (_gate) _commandToHold = ("update", collection);
    }

    /// <summary>
    /// The next line's insert is taken and its connection cut on the store's side, while the server's side keeps it
    /// until <see cref="Release"/>; every line insert after it, until then, is lost on its way.
    /// </summary>
    public void HoldTheLineInsertsUntilReleased()
    {
        lock (_gate) _holdingInserts = true;
    }

    /// <summary>
    /// The next line's insert reaches the server, and its answer is kept from the store until <see cref="Release"/>,
    /// as a slow network keeps it.
    /// </summary>
    public void HoldTheNextAnswer()
    {
        lock (_gate) _holdingTheNextAnswer = true;
    }

    /// <summary>
    /// Every update of the writers' documents from now on is lost on its way, so no lease is renewed or revoked.
    /// </summary>
    public void LoseTheWritersUpdates() => _losingWritersUpdates = true;

    /// <summary>
    /// Delivers the held insert to the server, or the held answer to the store, and lets what follows through.
    /// </summary>
    public void Release()
    {
        lock (_gate) _holdingInserts = false;
        _released.TrySetResult();
    }

    /// <summary>The server is out of reach from now on: every connection is cut, and none gets through again.</summary>
    public void GoAwayNow() => _ = CutEverything();

    /// <summary>Stops taking connections, and cuts every one it carries.</summary>
    public async ValueTask DisposeAsync()
    {
        await _closing.CancelAsync();
        // The listener stops only once the loop is done: a loop between two accepts would ask a stopped listener.
        await _accepting;
        _listener.Stop();
        await Task.WhenAll(_connections.Keys);
        _closing.Dispose();
    }

    /// <summary>Takes each connection the store's driver opens, until the network is closed.</summary>
    private async Task AcceptAsync()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_closing.Token);
            }
            catch (Exception stopped) when (stopped is OperationCanceledException or SocketException)
            {
                return;
            }

            var cut = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
            Task carried = CarryAsync(client, cut);
            _connections[carried] = cut;
            _ = carried.ContinueWith(done => _connections.TryRemove(done, out _), TaskScheduler.Default);
        }
    }

    /// <summary>Carries one connection both ways until either side or the fault ends it, then closes both.</summary>
    private async Task CarryAsync(TcpClient client, CancellationTokenSource cut)
    {
        // The cut is left undisposed, since the fault may still cancel it as the connection ends; the network's own
        // closing lets it go.
        using (client)
        using (var server = new TcpClient())
        {
            try
            {
                if (_gone) return;
                await server.ConnectAsync(_server.Host, _server.Port, cut.Token);
                NetworkStream fromClient = client.GetStream(), fromServer = server.GetStream();
                Task sent = PumpAsync(fromClient, fromServer, Sent, cut.Token);
                Task answered = PumpAsync(fromServer, fromClient, Answered, cut.Token);
                await Task.WhenAny(sent, answered);
                await cut.CancelAsync();
                await Task.WhenAll(sent, answered);
            }
            catch (Exception ended) when (ended is OperationCanceledException or IOException or SocketException
                                              or ObjectDisposedException)
            {
                // The connection was cut, by the fault, by one of its ends or by the network closing; an answer to a
                // delivered insert finds the store's end already gone.
            }
        }
    }

    /// <summary>
    /// Passes each whole message from one end to the other as the check lets it, until one end closes, the check cuts
    /// the connection by answering nothing, it holds the message until the connection is cut, or it delivers the
    /// message once released, the sending end cut first.
    /// </summary>
    private async Task PumpAsync(Stream from, Stream to, Func<byte[], byte[]?> check, CancellationToken cut)
    {
        var length = new byte[4];
        while (true)
        {
            await from.ReadExactlyAsync(length, cut);
            var message = new byte[BinaryPrimitives.ReadInt32LittleEndian(length)];
            length.CopyTo(message, 0);
            await from.ReadExactlyAsync(message.AsMemory(4), cut);

            byte[]? passed = check(message);
            if (passed is null) return;
            if (ReferenceEquals(passed, DeliveredOnRelease))
            {
                await DeliverOnReleaseAsync(from, to, message, cut);
                return;
            }

            if (ReferenceEquals(passed, Held)) await Task.Delay(Timeout.Infinite, cut);
            if (ReferenceEquals(passed, AnsweredOnRelease))
            {
                await _released.Task.WaitAsync(cut);
                passed = message;
            }

            await to.WriteAsync(passed, cut);
        }
    }

    /// <summary>
    /// Cuts the store's end, so its driver counts the answer lost, then sends the message on the server's end once
    /// released and keeps that end open until the answer comes back, so the server makes the write.
    /// </summary>
    private async Task DeliverOnReleaseAsync(Stream store, Stream server, byte[] message, CancellationToken cut)
    {
        await store.DisposeAsync();
        await _released.Task.WaitAsync(cut);
        await server.WriteAsync(message, cut);
        await Task.Delay(Timeout.Infinite, cut);
    }

    /// <summary>
    /// A message on its way to the server: the command to hold held, and the finds and the next line's insert failed
    /// as told.
    /// </summary>
    private byte[]? Sent(byte[] message)
    {
        if (_gone) return null;
        if (TakeTheCommandToHold(message))
        {
            _heldCommandArrived.TrySetResult();
            return Held;
        }

        if (FaultOfTheFind(message) is { } failing) return failing == FindFault.Stalled ? Held : null;
        if (_losingWritersUpdates && IsCommand(message, "update", WriterDocument.Collection)) return null;
        if (!IsCommand(message, "insert", AuditLineDocument.Collection)) return message;

        lock (_gate)
        {
            if (_holdingInserts) return TakeTheInsertToHold();
            if (_holdingTheNextAnswer)
            {
                _holdingTheNextAnswer = false;
                _answerToHold = BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(4));
                return message;
            }

            if (_next is not { } fault) return message;
            _next = null;
            if (fault != Fault.InsertLost)
            {
                _answerToFail = (BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(4)), fault);
                return message;
            }
        }

        _meanwhile();
        return null;
    }

    /// <summary>The first insert while inserts are held, delivered once released; every one after it, lost.</summary>
    private byte[]? TakeTheInsertToHold()
    {
        if (_oneInsertHeld) return null;
        _oneInsertHeld = true;
        return DeliveredOnRelease;
    }

    /// <summary>A message on its way back from the server, the answer to a failed insert failed as told.</summary>
    private byte[]? Answered(byte[] message)
    {
        if (_gone) return null;
        int answers = BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(8));
        Fault fault;
        lock (_gate)
        {
            if (_answerToHold == answers)
            {
                _answerToHold = null;
                return AnsweredOnRelease;
            }

            if (_answerToFail is not { } failing || failing.Request != answers) return message;
            (_answerToFail, fault) = (null, failing.Fault);
        }

        return fault switch
        {
            Fault.WriteConcernTimedOut => WithWriteConcernTimedOut(message),
            Fault.ServerGone => CutEverything(),
            _ => null,
        };
    }

    /// <summary>Cuts every connection now, and every one opened later, as a server out of reach would.</summary>
    private byte[]? CutEverything()
    {
        _gone = true;
        foreach (CancellationTokenSource cut in _connections.Values) cut.Cancel();
        return null;
    }

    /// <summary>Whether a message is the command to hold, which it then no longer is.</summary>
    private bool TakeTheCommandToHold(byte[] message)
    {
        lock (_gate)
        {
            if (_commandToHold is not { } held || !IsCommand(message, held.Command, held.Collection)) return false;
            _commandToHold = null;
            return true;
        }
    }

    /// <summary>How a message fails as one of the finds that all fail, or nothing when it isn't one of them.</summary>
    private FindFault? FaultOfTheFind(byte[] message)
    {
        lock (_gate)
        {
            if (_findsToFail is not { } failing) return null;
            return IsCommand(message, "find", failing.Collection) ? failing.Fault : null;
        }
    }

    /// <summary>Whether a message is this command on this collection, such as an insert into the lines.</summary>
    private static bool IsCommand(byte[] message, string command, string collection)
    {
        if (BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(12)) != CommandMessage) return false;
        if (message[BodyStart - 1] != 0) return false;

        BsonDocument body = BodyOf(message);
        return body.ElementCount > 0 && body.GetElement(0) is var first && first.Name == command &&
               first.Value is BsonString name && name.Value == collection;
    }

    /// <summary>
    /// The server's answer with a write-concern timeout added, as a server answers when the write was made.
    /// </summary>
    private static byte[] WithWriteConcernTimedOut(byte[] answer)
    {
        BsonDocument body = BodyOf(answer);
        body["writeConcernError"] = new BsonDocument
        {
            { "code", 64 },
            { "codeName", "WriteConcernFailed" },
            { "errmsg", "waiting for replication timed out" },
            { "errInfo", new BsonDocument("wtimeout", true) },
        };
        byte[] written = body.ToBson();

        var rewritten = new byte[BodyStart + written.Length];
        answer.AsSpan(0, BodyStart).CopyTo(rewritten);
        BinaryPrimitives.WriteInt32LittleEndian(rewritten, rewritten.Length);
        BinaryPrimitives.WriteInt32LittleEndian(rewritten.AsSpan(HeaderLength), 0);
        written.CopyTo(rewritten, BodyStart);
        return rewritten;
    }

    /// <summary>A command's or an answer's body, the one document of its first section.</summary>
    private static BsonDocument BodyOf(byte[] message)
    {
        int length = BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(BodyStart));
        return BsonSerializer.Deserialize<BsonDocument>(message.AsSpan(BodyStart, length).ToArray());
    }
}
