using LouisAgent.Cli;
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
await builder.Build().RunCliAsync(args, [bench], KeywordModel.HowToUse);
