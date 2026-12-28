using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace LouisAgent.Accounts.IntegrationTests.Store.Upgrade;

/// <summary>
/// Cuts a start off right after one of the commands it sends, as a stopped container does: the command ran, and
/// nothing after it is sent.
/// </summary>
/// <param name="after">Which command is the last one, counted from one.</param>
internal sealed class CutOffInterceptor(int after) : DbCommandInterceptor
{
    private int _sent;

    /// <summary>The command it was cut off after; none when the start ended before it came.</summary>
    public string? LastCommand { get; private set; }

    /// <inheritdoc />
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    {
        Count(command);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        object? result, CancellationToken cancellationToken = default)
    {
        Count(command);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command,
        CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        try
        {
            Count(command);
        }
        catch (CutOffException)
        {
            // Nobody gets this reader now, so it is closed here.
            await result.DisposeAsync();
            throw;
        }

        return await base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <summary>Counts the command that ran, and cuts off when it is the one.</summary>
    private void Count(DbCommand command)
    {
        _sent++;
        if (_sent != after) return;
        LastCommand = command.CommandText;
        throw new CutOffException();
    }
}

/// <summary>The cut itself, which nothing in the program knows or tries again after.</summary>
internal sealed class CutOffException : Exception;
