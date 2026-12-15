using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes.Leases;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.Writers;

/// <summary>
/// This process's lease as a writer of an audit collection: its document, made with the store and renewed a sixth of a
/// lease apart while it isn't revoked, its time always the database's own. The writer counts its lease as held only
/// until half a lease after the moment its last successful renewal was sent, by its own monotonic clock, and refuses
/// to write once revoked or past that moment.
/// </summary>
/// <remarks>
/// Chubby's conservative client lease: counting from before the renewal was sent, and only half the lease, so neither
/// the time its answer spent in flight nor a clock running at another rate lets the writer think it holds a lease the
/// database has already let go.
/// </remarks>
/// <seealso href="https://www.usenix.org/legacy/event/osdi06/tech/full_papers/burrows/burrows_html/">Mike Burrows: The Chubby lock service</seealso>
internal sealed class WriterLease
{
    /// <summary>How many renewals a lease's length holds.</summary>
    private const int RenewalsPerLease = 6;

    /// <summary>How much of its lease a writer may go without a renewal before it stops writing.</summary>
    private const int HeldFor = 2;

    /// <summary>The filters on a writer's document.</summary>
    private static readonly FilterDefinitionBuilder<WriterDocument> Filter = Builders<WriterDocument>.Filter;

    /// <summary>The updates of a writer's document.</summary>
    private static readonly UpdateDefinitionBuilder<WriterDocument> Update = Builders<WriterDocument>.Update;

    /// <summary>The writers' collection the lease's document is in.</summary>
    private readonly IMongoCollection<WriterDocument> _writers;

    /// <summary>Where the record is kept, as its refusals name it.</summary>
    private readonly string _where;

    /// <summary>The writer's own clock, monotonic, which counts how long it holds its lease.</summary>
    private readonly TimeProvider _clock;

    /// <summary>Lets one renewal begin at a time, and one moment of holding be noted at a time.</summary>
    private readonly Lock _gate = new();

    /// <summary>The timer that renews the lease a sixth of a lease apart.</summary>
    private readonly ITimer _timer;

    /// <summary>When the last renewal that succeeded was sent, by the writer's own clock.</summary>
    private long _heldFrom;

    /// <summary>The renewal on its way, if one is.</summary>
    private Task? _renewal;

    /// <summary>Whether a renewal found the lease revoked.</summary>
    private volatile bool _revoked;

    /// <summary>Holds a lease whose document is made, held from when that was sent, and starts its renewals.</summary>
    private WriterLease(IMongoCollection<WriterDocument> writers, string writer, string where, TimeSpan length,
        TimeProvider clock, long heldFrom)
    {
        _writers = writers;
        Writer = writer;
        _where = where;
        Length = length;
        _clock = clock;
        _heldFrom = heldFrom;
        TimeSpan apart = length / RenewalsPerLease;
        _timer = clock.CreateTimer(_ => _ = RenewAsync(), null, apart, apart);
    }

    /// <summary>The writer's id, its document's.</summary>
    public string Writer { get; }

    /// <summary>How long the lease lasts after each renewal, by the database's clock.</summary>
    public TimeSpan Length { get; }

    /// <summary>
    /// Makes the writer's document, its renewal set by the database's clock, its lease length its own, and not
    /// revoked, under a majority, journaled write; then begins renewing it.
    /// </summary>
    public static WriterLease Create(IMongoCollection<WriterDocument> writers, string writer, string where,
        TimeSpan length, TimeProvider clock)
    {
        long sent = clock.GetTimestamp();
        var made = Update.CurrentDate(document => document.RenewedAt)
            .SetOnInsert(document => document.LeaseMs, (long)length.TotalMilliseconds)
            .SetOnInsert(document => document.Revoked, false);
        WithDurableWrites(writers, length).UpdateOne(Filter.Eq(document => document.Id, writer), made,
            new UpdateOptions { IsUpsert = true });
        return new WriterLease(writers, writer, where, length, clock, sent);
    }

    /// <summary>
    /// Refuses, so the sink stops the record, when another writer has revoked this lease, or half of it has passed
    /// since the last successful renewal was sent.
    /// </summary>
    public void EnsureHeld()
    {
        if (_revoked)
        {
            var revoked = new LeaseRevokedHoles(_where, Writer);
            throw new InvalidOperationException(MessageText.Format(MongoAuditErrorMessage.LeaseRevoked, revoked));
        }

        TimeSpan half = Length / HeldFor;
        if (_clock.GetElapsedTime(Interlocked.Read(ref _heldFrom)) < half) return;

        var lapsed = new LeaseLapsedHoles(_where, Writer, half, Length);
        throw new InvalidOperationException(MessageText.Format(MongoAuditErrorMessage.LeaseLapsed, lapsed));
    }

    /// <summary>
    /// Renews the lease, or joins the renewal already on its way, so renewals never overlap; the timer asks a sixth of
    /// a lease apart.
    /// </summary>
    public Task RenewAsync()
    {
        lock (_gate)
        {
            if (_renewal is { IsCompleted: false }) return _renewal;
            return _renewal = RenewOnceAsync();
        }
    }

    /// <summary>
    /// Sets the renewal by the database's clock where the document isn't revoked, noting when it was sent; a renewal
    /// that finds no such document means the writer was revoked, and it renews no more. One that fails, or isn't
    /// answered within half a lease, leaves the lease to run out by the clock.
    /// </summary>
    private async Task RenewOnceAsync()
    {
        if (_revoked) return;

        long sent = _clock.GetTimestamp();
        var notRevoked = Filter.Eq(document => document.Id, Writer) & Filter.Eq(document => document.Revoked, false);
        using var limit = new CancellationTokenSource(Length / HeldFor, _clock);
        try
        {
            UpdateResult renewed = await WithDurableWrites(_writers, Length).UpdateOneAsync(notRevoked,
                Update.CurrentDate(document => document.RenewedAt), cancellationToken: limit.Token);
            if (renewed.MatchedCount == 0) Revoke();
            else NoteHeldFrom(sent);
        }
        catch (Exception failed) when (failed is MongoException or TimeoutException or OperationCanceledException)
        {
            // Not renewed this time; the next try comes with the timer, and the lease runs out by the clock.
        }
    }

    /// <summary>Counts the lease held from when a renewal that succeeded was sent, never from an earlier one.</summary>
    private void NoteHeldFrom(long sent)
    {
        lock (_gate) Interlocked.Exchange(ref _heldFrom, Math.Max(Interlocked.Read(ref _heldFrom), sent));
    }

    /// <summary>Marks the lease revoked for good, and stops renewing it.</summary>
    private void Revoke()
    {
        _revoked = true;
        _timer.Dispose();
    }

    /// <summary>
    /// The writers' collection under a majority, journaled write that waits at most half a lease, so a renewal never
    /// outlasts what it is for.
    /// </summary>
    private static IMongoCollection<WriterDocument> WithDurableWrites(IMongoCollection<WriterDocument> writers,
        TimeSpan length) => writers.WithWriteConcern(WriteConcern.WMajority.With(journal: true,
        wTimeout: length / HeldFor));
}
