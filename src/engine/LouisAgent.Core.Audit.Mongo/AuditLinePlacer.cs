using LouisAgent.Abstractions.Messages;
using LouisAgent.Core.Audit.Mongo.Lines;
using LouisAgent.Core.Audit.Mongo.Messages;
using LouisAgent.Core.Audit.Mongo.Messages.Holes;
using LouisAgent.Core.Audit.Mongo.Writers;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Limits;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo;

/// <summary>
/// Puts one line made after the end the store read at its place in the collection, within what is left of the host's
/// limit, and says whether it is there or another writer's line holds the place.
/// </summary>
/// <remarks>
/// Idempotent Consumer: an insert whose answer was lost is read back at its place, never guessed at, the line's place
/// and its bytes its key.
/// </remarks>
/// <seealso href="https://learn.microsoft.com/azure/architecture/patterns/idempotent-consumer">Microsoft: the Idempotent Consumer pattern</seealso>
internal sealed class AuditLinePlacer
{
    /// <summary>The shortest write timeout an insert is given, since none at all would let it wait forever.</summary>
    private static readonly TimeSpan ShortestWrite = TimeSpan.FromMilliseconds(1);

    /// <summary>How long a read-back waits before it asks a server out of reach again, so it doesn't spin.</summary>
    private static readonly TimeSpan ReadBackPause = TimeSpan.FromMilliseconds(100);

    private readonly IMongoCollection<AuditLineDocument> _lines;
    private readonly MongoAuditWriter _writer;
    private readonly TimeProvider _clock;
    private readonly HostLimits _limits;

    /// <summary>Holds the lines' collection, this process's writer, the store's clock and the host's limits.</summary>
    public AuditLinePlacer(string where, IMongoCollection<AuditLineDocument> lines, MongoAuditWriter writer,
        TimeProvider clock, HostLimits limits)
    {
        Where = where;
        _lines = lines;
        _writer = writer;
        _clock = clock;
        _limits = limits;
    }

    /// <summary>The server, the database and the collection the lines are in, as the refusals name it.</summary>
    private string Where { get; }

    /// <summary>
    /// Inserts the line at its place and says whether it is there, checking the writer's lease before each insert and
    /// again once the line is known in. An insert whose answer was lost is read back at its place: the line's own bytes
    /// there are written, another line means the place is taken, and nothing there means the same bytes go in again.
    /// </summary>
    /// <remarks>Idempotent Consumer: the line's place and its bytes are its key.</remarks>
    public async Task<bool> TryPlaceAsync(AuditLineDocument line, long started)
    {
        bool answerLost = false;
        while (true)
        {
            // A line never sent leaves no part, so its refusal keeps the record; one whose answer was lost may still
            // land, so the record stops.
            TimeSpan left = MeasureTimeLeft(started);
            if (left <= TimeSpan.Zero) throw answerLost ? NotReadBack(line.Sequence, null) : TimedOut();
            _writer.Lease.EnsureHeld();

            InsertAnswer answer = await InsertAsync(line, left);
            if (answer == InsertAnswer.Written) return KnownIn();
            if (answer == InsertAnswer.PlaceTaken && !answerLost) return false;

            answerLost = true;
            AuditLineDocument? there = await ReadBackAsync(line.Sequence, started);
            if (there is null) continue;
            if (!string.Equals(there.Line, line.Line, StringComparison.Ordinal)) return false;
            return KnownIn();
        }
    }

    /// <summary>
    /// Says a line known to be in is written only while the writer's lease is still held; a lease lost while the
    /// answer was on its way stops the record, the line in and no tool run on it.
    /// </summary>
    private bool KnownIn()
    {
        _writer.Lease.EnsureHeld();
        return true;
    }

    /// <summary>
    /// Inserts the line under a majority, journaled write concern, bounded by the time left and by no caller's token,
    /// and says whether it went in, another line holds its place, or the answer was lost.
    /// </summary>
    private async Task<InsertAnswer> InsertAsync(AuditLineDocument line, TimeSpan left)
    {
        TimeSpan timeout = left > ShortestWrite ? left : ShortestWrite;
        WriteConcern concern = WriteConcern.WMajority.With(journal: true, wTimeout: timeout);
        try
        {
            await _lines.WithWriteConcern(concern).InsertOneAsync(line);
            return InsertAnswer.Written;
        }
        catch (MongoWriteException taken) when (taken.WriteError is { Category: ServerErrorCategory.DuplicateKey })
        {
            return InsertAnswer.PlaceTaken;
        }
        catch (Exception failure) when (MayHaveLanded(failure))
        {
            return InsertAnswer.Lost;
        }
    }

    /// <summary>
    /// The line at a place, read under a majority read, or none; asked again a short pause apart while the server
    /// can't be reached, and when it can't be read within the limit the record stops, since whether the line is there
    /// is unknown.
    /// </summary>
    private async Task<AuditLineDocument?> ReadBackAsync(long sequence, long started)
    {
        using CancellationTokenSource limit = LimitFrom(started);
        bool again = false;
        while (true)
        {
            try
            {
                if (again) await Task.Delay(ReadBackPause, _clock, limit.Token);
                again = true;
                return await _lines.WithReadConcern(ReadConcern.Majority)
                    .Find(document => document.Sequence == sequence).FirstOrDefaultAsync(limit.Token);
            }
            catch (OperationCanceledException unread) when (limit.IsCancellationRequested)
            {
                throw NotReadBack(sequence, unread);
            }
            catch (Exception unreachable) when (unreachable is MongoConnectionException or TimeoutException)
            {
                // The server is still out of reach; asked again until the limit ends the wait.
            }
        }
    }

    /// <summary>
    /// The stop of a line whose answer was lost and which wasn't found at its place, or couldn't be read back, within
    /// the host's limit: it may still land, so nothing more is written after it.
    /// </summary>
    private TimeoutException NotReadBack(long sequence, Exception? unread)
    {
        var notReadBack = new LineNotReadBackHoles(Where, sequence, _limits.AuditLockTimeout);
        return new TimeoutException(MessageText.Format(MongoAuditErrorMessage.LineNotReadBack, notReadBack), unread);
    }

    /// <summary>
    /// Whether an insert that failed may still have been made: its connection dropped, its time ran out, or its write
    /// concern wasn't met, which MongoDB says leaves a write that was made in place.
    /// </summary>
    private static bool MayHaveLanded(Exception failure) =>
        failure is MongoConnectionException or TimeoutException or MongoWriteConcernException
            or MongoWriteException { WriteError: null, WriteConcernError: not null };

    /// <summary>What is left of the host's limit since the turn's wait began.</summary>
    public TimeSpan MeasureTimeLeft(long started) => _limits.AuditLockTimeout - _clock.GetElapsedTime(started);

    /// <summary>A token source that ends what is left of the host's limit, by the store's clock.</summary>
    public CancellationTokenSource LimitFrom(long started)
    {
        TimeSpan left = MeasureTimeLeft(started);
        return new CancellationTokenSource(left > TimeSpan.Zero ? left : TimeSpan.Zero, _clock);
    }

    /// <summary>
    /// The refusal of a line that found no place at the end within the host's limit, with the driver's error when it
    /// was the driver that gave up.
    /// </summary>
    public AuditUnavailableException TimedOut(Exception? gaveUp = null)
    {
        var timedOut = new AppendTimedOutHoles(Where, _limits.AuditLockTimeout);
        return new AuditUnavailableException(MessageText.Format(MongoAuditErrorMessage.AppendTimedOut, timedOut),
            gaveUp);
    }

    /// <summary>What the database's answer to an insert says of the line.</summary>
    private enum InsertAnswer
    {
        /// <summary>The line went in at its place.</summary>
        Written,

        /// <summary>Another line already holds its place.</summary>
        PlaceTaken,

        /// <summary>The answer was lost, so whether the line went in is unknown.</summary>
        Lost,
    }
}
