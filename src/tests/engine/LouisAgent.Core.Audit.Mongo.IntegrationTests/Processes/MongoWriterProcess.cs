using System.Diagnostics;
using LouisAgent.Choices;
using LouisAgent.Core.Config.Choices;
using MongoDB.Driver;

namespace LouisAgent.Core.Audit.Mongo.IntegrationTests.Processes;

/// <summary>
/// A writer of the audit record in a process of its own, the test host: started on a database's MongoDB store, its
/// address handed through the environment variable the tests read, and then waited for, its errors kept for a failure.
/// </summary>
internal static class MongoWriterProcess
{
    /// <summary>How long a writer is given to do what the test waits for.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Starts a writer of that many records on the database the address names, named for the writer, once the go file
    /// is there; the address reaches it in the variable the setting names, never on its command line.
    /// </summary>
    public static Process Start(string setting, MongoUrl database, int records, string writer, string go)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.Environment[setting] = database.ToString();
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "LouisAgent.Audit.TestHost.dll"));
        start.ArgumentList.Add(AuditStoreKind.Mongo.Wire());
        start.ArgumentList.Add(setting);
        start.ArgumentList.Add($"{records}");
        start.ArgumentList.Add(writer);
        start.ArgumentList.Add(go);

        return Process.Start(start)!;
    }

    /// <summary>Waits for the writer to end, and fails the test with its errors if it didn't end well.</summary>
    public static async Task FinishedAsync(Process writer)
    {
        using (writer)
        {
            Task<string> errors = writer.StandardError.ReadToEndAsync();
            await writer.WaitForExitAsync().WaitAsync(Patience);
            Assert.That(writer.ExitCode, Is.Zero, await errors);
        }
    }
}
