using System.Diagnostics;

namespace ThavynInstaller.App.Infrastructure;

public sealed class ProgressThrottler
{
    private readonly long _minimumIntervalTicks;
    private readonly Func<long> _timestampProvider;
    private long _lastReportTimestamp;
    private bool _hasReported;

    public ProgressThrottler(TimeSpan minimumInterval)
        : this(
            minimumInterval,
            Stopwatch.GetTimestamp,
            Stopwatch.Frequency)
    {
    }

    public ProgressThrottler(
        TimeSpan minimumInterval,
        Func<long> timestampProvider,
        long timestampFrequency)
    {
        ArgumentNullException.ThrowIfNull(timestampProvider);

        if (minimumInterval < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minimumInterval));
        }

        if (timestampFrequency <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(timestampFrequency));
        }

        _timestampProvider = timestampProvider;
        _minimumIntervalTicks = checked(
            (long)(minimumInterval.TotalSeconds *
                timestampFrequency));
    }

    public bool ShouldReport(bool force = false)
    {
        long now = _timestampProvider();

        if (force ||
            !_hasReported ||
            now - _lastReportTimestamp >= _minimumIntervalTicks)
        {
            _hasReported = true;
            _lastReportTimestamp = now;
            return true;
        }

        return false;
    }
}
