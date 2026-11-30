namespace LouisAgent.SiteNow.Reading;

/// <summary>
/// The last three weeks up to today, today among them: what landed in them is shown, and an open item worked on in
/// them is busy.
/// </summary>
public sealed record RecentDays(DateOnly First, DateOnly Last)
{
    /// <summary>How many days back the page looks, today among them.</summary>
    public const int Length = 21;

    /// <summary>Today and the twenty days before it.</summary>
    public static RecentDays For(DateOnly today) => new(today.AddDays(1 - Length), today);

    /// <summary>The day falls in these weeks.</summary>
    public bool Holds(DateOnly day) => day >= First && day <= Last;
}
