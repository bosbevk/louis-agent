using LouisAgent.Api.Testing;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

// The API as the skills' owner, in a process of its own: it owns the skills folder named first, checks the key named
// second, and writes the one address it listens on as its only line on stdout, which the test reads to reach it.
string folder = args[0];
string key = args[1];
var app = ApiTestHost.Build(apiKey: key, skillsFolder: folder, onAPort: true);
await app.StartAsync();

var addresses = app.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>();
Console.WriteLine(addresses.Addresses.Single());
await app.WaitForShutdownAsync();
