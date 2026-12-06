namespace Elpriskollen.Api.Prices;

/// <summary>
/// Elpriserna gäller svenska dygn, oavsett vilken tidszon servern kör i.
/// Här räknar vi om "nu" till svensk tid (inklusive sommartid).
/// </summary>
public static class SwedishTime
{
    private static readonly TimeZoneInfo Stockholm =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");

    public static DateTimeOffset Now(TimeProvider clock) =>
        ToSwedish(clock.GetUtcNow());

    public static DateTimeOffset ToSwedish(DateTimeOffset time) =>
        TimeZoneInfo.ConvertTime(time, Stockholm);

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(Now(clock).DateTime);
}
