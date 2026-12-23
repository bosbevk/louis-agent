using System.ComponentModel;

namespace LouisAgent.Cli.TestHost;

/// <summary>What the test program logs while it answers, each line saying where it was logged.</summary>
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
    QuestionStillWaits
}
