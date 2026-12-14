using LouisAgent.AuditCheck;

// Reads an audit folder back and says in words whether its record is one unbroken chain. Give it the folder
// that holds format-3/, or a copy of it. The verdict is printed on stdout; the exit code is 0 when the chain holds, 1
// when it breaks, and 2 when the folder can't be read as a record.
//
//   dotnet run --project src/tools/LouisAgent.AuditCheck -- <audit folder>
return AuditCheckCommand.Run(args, Console.Out);
