using LouisAgent.Cli;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.TestHost;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing;
using Microsoft.Extensions.Hosting;

// The terminal's chat to try by hand, composed and started as a program outside this repository does it. Start it from
// this folder with dotnet run, since it reads its settings from the folder it starts in.
const string bench = "bench";
var toolset = FakePack.Toolset(bench, typeof(BenchTools), _ => [new BenchTools()]);

var builder = Host.CreateApplicationBuilder();
builder.AddLouisAgent(agent => agent.Provider(new KeywordProvider()).Console().AddPack(new FakePack(bench, [toolset])));

// A row for each level that means something, so every colour can be seen beside its word.
var look = new CliLook
{
    Name = "Bench",
    Status =
    [
        new CliStatus("Paying tool", "ok", CliStatusLevel.Good) { Note = "pays nothing for real" },
        new CliStatus("Model", "scripted", CliStatusLevel.Warning) { Note = "answers by your last word" },
        new CliStatus("Network", "off", CliStatusLevel.Bad)
    ]
};
await builder.Build().RunCliAsync(args, [bench], KeywordModel.HowToUse, look);
