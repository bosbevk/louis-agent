using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using LouisAgent.Core.Audit.Mongo.Lines;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Store;

/// <summary>
/// The network between a store and its server, which carries every message as it is, but fails the next insert of a
/// line the way a real network or server can: the insert lost on its way, its answer lost on the way back, its answer
/// a write-concern timeout, or its answer lost and the server out of reach from then on.
/// </summary>
/// <remarks>
/// Proxy: it reads MongoDB's wire protocol only far enough to find a line's insert and the answer to it, so the store
/// and its driver meet the failure exactly as they would on a real network, with nothing of the store replaced.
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

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly MongoServerAddress _server;
    private readonly CancellationTokenSource _closing = new();
    private readonly ConcurrentDictionary<Task, CancellationTokenSource> _connections = new();
    private readonly Lock _gate = new();
    private readonly Task _accepting;
    private Fault? _next;
    private Action _meanwhile = () => { };
    private (int Request, Fault Fault)? _answerToFail;
    private volatile bool _gone;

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

    /// <summary>The server is out of reach from now on: every connection is cut, and none gets through again.</summary>
    public void GoAwayNow() => _ = CutEverything();

    /// <summary>Stops taking connections, and cuts every one it carries.</summary>
    public async ValueTask DisposeAsync()
    {
        await _closing.CancelAsync();
        _listener.Stop();
        await _accepting;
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
            catch (Exception ended) when (ended is OperationCanceledException or IOException or SocketException)
            {
                // The connection was cut, by the fault, by one of its ends or by the network closing.
            }
        }
    }

    /// <summary>
    /// Passes each whole message from one end to the other as the check lets it, until one end closes or the check
    /// cuts the connection by answering nothing.
    /// </summary>
    private static async Task PumpAsync(Stream from, Stream to, Func<byte[], byte[]?> check, CancellationToken cut)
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
            await to.WriteAsync(passed, cut);
        }
    }

    /// <summary>A message on its way to the server, the next line's insert failed as told.</summary>
    private byte[]? Sent(byte[] message)
    {
        if (_gone) return null;
        if (!IsLineInsert(message)) return message;

        lock (_gate)
        {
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

    /// <summary>A message on its way back from the server, the answer to a failed insert failed as told.</summary>
    private byte[]? Answered(byte[] message)
    {
        if (_gone) return null;
        int answers = BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(8));
        Fault fault;
        lock (_gate)
        {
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

    /// <summary>Whether a message is a command to insert into the lines' collection.</summary>
    private static bool IsLineInsert(byte[] message)
    {
        if (BinaryPrimitives.ReadInt32LittleEndian(message.AsSpan(12)) != CommandMessage) return false;
        if (message[BodyStart - 1] != 0) return false;

        BsonDocument body = BodyOf(message);
        return body.ElementCount > 0 &&
               body.GetElement(0) is { Name: "insert", Value: BsonString { Value: AuditLineDocument.Collection } };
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
