using LouisAgent.Cli;
using LouisAgent.Cli.Lines;
using LouisAgent.Cli.Looks;
using LouisAgent.Cli.TestHost;
using LouisAgent.Cli.TestHost.News;
using LouisAgent.Core.Hosting.Builder;
using LouisAgent.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// The terminal's chat to try by hand, composed and started as a program outside this repository does it. Start it from
// this folder with dotnet run, since it reads its settings from the folder it starts in.
const string bench = "bench";
var toolset = FakePack.Toolset(bench, typeof(BenchTools), _ => [new BenchTools()]);

using var news = new GateNews();
var builder = Host.CreateApplicationBuilder();
builder.AddLouisAgent(agent =>
    agent.Provider(new KeywordProvider(news)).Console().ChatLines().AddPack(new FakePack(bench, [toolset])));

// All a program can give, and a row for each level that means something, so every part and colour of the opening shows.
var look = new CliLook
{
    Name = "Bench",
    Version = "0.1.0",
    Purpose = "Tries the terminal's chat by hand, for free and offline.",
    Address = "bench.example",
    Status =
    [
        new CliStatus("Paying tool", "ok")
        {
            Level = CliStatusLevel.Good,
            Note = "pays nothing for real"
        },
        new CliStatus("Model", "scripted")
        {
            Level = CliStatusLevel.Warning,
            Note = "answers by your last word"
        },
        new CliStatus("Network", "off") { Level = CliStatusLevel.Bad }
    ]
};
var host = builder.Build();
news.Lines = host.Services.GetRequiredService<ChatLines>();
await host.RunCliAsync(args, [bench], KeywordModel.HowToUse, look);
