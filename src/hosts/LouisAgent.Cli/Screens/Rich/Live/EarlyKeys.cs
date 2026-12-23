namespace LouisAgent.Cli.Screens.Rich.Live;

/// <summary>
/// Keys pressed before a question stood on the screen. They are thrown away once it does, so only what a person types
/// after they could read it answers it.
/// </summary>
/// <param name="isWaiting">Whether a key waits to be read.</param>
/// <param name="takeOne">Takes that key, and shows it nowhere.</param>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0138-a-call-waits-for-a-person-bound-to-its-answer.md">ADR 0138: a call waits for a person, bound to its answer</seealso>
internal sealed class EarlyKeys(Func<bool> isWaiting, Action takeOne)
{
    /// <summary>More keys than a person types or pastes ahead of a question.</summary>
    private const int MostKeys = 1_000_000;

    /// <summary>The keys of the real keyboard, whatever reader a program put in front of it.</summary>
    public static EarlyKeys OfKeyboard() =>
        new(() => Console.KeyAvailable, () => _ = Console.ReadKey(intercept: true));

    /// <summary>Throws away every key that waits now, Enter too. Where there is no keyboard, it does nothing.</summary>
    public void ThrowAway()
    {
        try
        {
            // It is counted because a terminal that hung up says for ever that a key waits.
            for (int thrown = 0; thrown < MostKeys && isWaiting(); thrown++) takeOne();
        }
        catch (Exception failure) when (failure is InvalidOperationException or IOException
                                            or UnauthorizedAccessException)
        {
            // There is no keyboard here, or it is gone or closed to us, and the answer is read all the same.
        }
    }
}
