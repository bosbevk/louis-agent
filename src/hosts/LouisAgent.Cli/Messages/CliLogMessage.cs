using System.ComponentModel;

namespace LouisAgent.Cli.Messages;

/// <summary>What the chat logs about itself, to stderr as every part of a program does.</summary>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0009-message-text-as-enum-templates.md">ADR 0009: message text as enum templates</seealso>
internal enum CliLogMessage
{
    [Description("""
                 A line of this chat didn't come through the reader that ChatLines() puts in Console.In, so a log message waits for Enter. Call ChatLines() before Console.SetIn and after setting Console.InputEncoding, and let your own reader read from the one that was there. If you do that already, this LouisAgent.Cli may not know the console of the .NET it runs on.
                 """)]
    ChatLinesPassedBy
}
