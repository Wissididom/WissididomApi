namespace WissididomApi.Logic;

/// <summary>Per-client-IP request limit, configured in the "RateLimiting" section. PermitLimit 0 disables it.</summary>
public class RateLimitSettings
{
    public int PermitLimit { get; set; } = 300;
    public int WindowSeconds { get; set; } = 60;
}
