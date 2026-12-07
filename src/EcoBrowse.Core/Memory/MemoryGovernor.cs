using EcoBrowse.Core.Settings;

namespace EcoBrowse.Core.Memory;

public readonly record struct GovernorDecision(
    int DesiredLiveViews,
    bool UseLowMemoryTarget,
    bool DeepSleep,
    string Reason)
{
    public static GovernorDecision None(int live) => new(live, false, false, "ok");
}

/// <summary>
/// Pure decision logic: given how much RAM we measure and how long the window has been idle,
/// decide whether to shrink the warm-view pool, tell Chromium to use the low memory target,
/// or release every controller (deep sleep).
/// No timers / no Win32 here, which keeps it unit-testable on any OS.
/// </summary>
public sealed class MemoryGovernor
{
    public GovernorDecision Evaluate(
        AppSettings settings,
        DateTime nowUtc,
        DateTime lastActivityUtc,
        bool windowVisible,
        bool windowFocused,
        int liveViews,
        long totalMemoryMB)
    {
        liveViews = Math.Max(1, liveViews);
        var desired = settings.MaxLiveViews;
        var reason = "ok";
        var lowTarget = false;
        var deepSleep = false;

        if (!windowFocused && settings.IdleLowMemoryAfterSeconds > 0)
        {
            var idle = (nowUtc - lastActivityUtc).TotalSeconds;
            if (idle >= settings.IdleLowMemoryAfterSeconds)
            {
                lowTarget = true;
                reason = "idle";
            }
        }

        if (settings.AutoShrink && totalMemoryMB > settings.MemoryBudgetMB && liveViews > 1)
        {
            desired = Math.Max(1, liveViews - 1);
            lowTarget = true;
            reason = "over-budget";
        }
        else if (settings.AutoShrink && totalMemoryMB > settings.MemoryBudgetMB * 9 / 10)
        {
            lowTarget = true;
            reason = "near-budget";
        }

        if (!windowVisible &&
            settings.DeepSleepAfterMinutes > 0 &&
            (nowUtc - lastActivityUtc).TotalMinutes >= settings.DeepSleepAfterMinutes)
        {
            deepSleep = true;
            desired = 0;
            reason = "deep-sleep";
        }

        return new GovernorDecision(desired, lowTarget, deepSleep, reason);
    }
}
