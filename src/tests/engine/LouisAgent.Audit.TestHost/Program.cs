using System.Globalization;
using LouisAgent.Choices;
using LouisAgent.Core.Audit.Files;
using LouisAgent.Core.Audit.Hashing;
using LouisAgent.Core.Audit.Mongo;
using LouisAgent.Core.Audit.Platform;
using LouisAgent.Core.Audit.Records;
using LouisAgent.Core.Audit.Records.Attribution;
using LouisAgent.Core.Audit.Sinks;
using LouisAgent.Core.Config.Choices;
using LouisAgent.Core.Config.Limits;

// One writer of the audit record in a process of its own, on the store named first, file or mongo: it appends as many
// records as the third argument says to the place named second, their operations named for the fourth, each flushed,
// as fast as it can, then exits. The place is a folder for the file store, and for MongoDB the environment variable
// whose address names the database, so no password is on a command line. It starts once the file named fifth is
// there, so two of it begin at the same moment and append to one chain together. Given "hold" sixth, it says
// "written" once its records are kept and then waits, its writer held, until it is killed, as a process that dies
// with a call still running would.
if (!SettingChoice.TryParse(args[0], out AuditStoreKind? kind) || kind is null)
    throw new ArgumentOutOfRangeException(nameof(args), args[0], null);
string place = args[1];
int count = int.Parse(args[2], CultureInfo.InvariantCulture);
string writer = args[3];
string go = args[4];
bool holds = args is [_, _, _, _, _, "hold"];

var limits = new HostLimits();
IAuditStore store = kind == AuditStoreKind.Mongo ? MongoStore() : FileStore();
var sink = new ChainedAuditSink(store);
var effect = new AuditEffect(ReadOnly: false, Destructive: false, Idempotent: true, OpenWorld: false,
    Source: EffectSource.Declared);

while (!File.Exists(go)) await Task.Delay(TimeSpan.FromMilliseconds(5));

for (int number = 1; number <= count; number++)
{
    var record = new AuditEvent.ToolCall($"{writer}-{number}", null, "WriteFile", effect, Arguments: [],
        AuditHashKey.Process.Id, AuditStage.Started,
        Outcome: null, Session: null, Turn: null, "test", AuditAttribution.Ungated, TimeProvider.System.GetUtcNow());
    await sink.WriteAsync(record, CancellationToken.None);
}

if (holds)
{
    Console.WriteLine("written");
    await Task.Delay(Timeout.Infinite);
}

/// <summary>The file store in the folder the place names.</summary>
IAuditStore FileStore() =>
    AuditFileStore.Create(place, new OsFileLock(), new OsFolderSync(), TimeProvider.System, limits);

/// <summary>
/// The MongoDB store at the address in the environment variable the place names, its writer's lease the shortest a
/// writer may have, so a test waits only seconds for a killed one to be gone.
/// </summary>
IAuditStore MongoStore()
{
    var options = new MongoAuditOptions
    {
        Url = Environment.GetEnvironmentVariable(place),
        WriterLease = TimeSpan.FromSeconds(5)
    };
    return MongoAuditStore.Create(options, TimeProvider.System, limits);
}
