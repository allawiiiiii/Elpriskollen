namespace Elpriskollen.Api.Prices;

/// <summary>Inställningar för bakgrundsjobbet, läses från "PriceFetcher" i appsettings.json.</summary>
public class PriceFetcherOptions
{
    public const string SectionName = "PriceFetcher";

    /// <summary>Slå av jobbet helt, t.ex. under utveckling.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Hur ofta jobbet vaknar och kollar om priser saknas.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>Klockslag (svensk tid) då morgondagens priser brukar vara publicerade.</summary>
    public TimeOnly TomorrowPublishedAt { get; set; } = new(13, 0);
}
