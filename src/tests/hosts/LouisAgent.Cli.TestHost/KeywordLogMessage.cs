using System.ComponentModel;

namespace LouisAgent.Cli.TestHost;

/// <summary>
/// What the test program logs while it answers, and what its slow tool writes to stderr itself, each saying where.
/// </summary>
public enum KeywordLogMessage
{
    [Description("Logged in the middle of a row")]
    InTheMiddleOfARow,

    [Description("""
                 A message of three rows, and the second looks like a result
                     done: paid 5
                 This is the third
                 """)]
    SeveralRows,

    [Description("The question still waits")]
    QuestionStillWaits,

    [Description("Still working")]
    StillWorking,

    [Description("""
                 A report of three lines in one write
                 this is the second
                 and this the third
                 """)]
    ReportInOneWrite,

    [Description("Then a line by itself")]
    LineByItself,

    [Description("And one more")]
    OneMoreLine
}
