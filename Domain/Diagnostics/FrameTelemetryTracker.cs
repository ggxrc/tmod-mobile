using System;
using System.Globalization;
using System.Text;
using tModMobile.Domain.Input;

namespace tModMobile.Domain.Diagnostics;

public readonly record struct TelemetrySnapshot(
    int SampleCount,
    float AvgFrameMs,
    float P95FrameMs,
    float Fps,
    long AvgAllocBytesPerFrame,
    int Gen0Delta5s,
    int Gen1Delta5s,
    int Gen2Delta5s,
    int Gen0Total,
    int Gen1Total,
    int Gen2Total);

public sealed class FrameTelemetryTracker
{
    public const int WindowSize = 120;
    public const int RefreshIntervalMs = 250;
    public const int LogIntervalMs = 5000;
    public const float MaxValidFrameMs = 500f;
    private const long DefaultFrequency = 10_000_000L;

    private readonly double _ticksToMs;
    private readonly long _refreshIntervalTicks;
    private readonly long _logIntervalTicks;

    private readonly float[] _frameTimesMs = new float[WindowSize];
    private readonly long[] _allocBytes = new long[WindowSize];
    private readonly float[] _sortScratch = new float[WindowSize];

    private int _writeIndex;
    private int _sampleCount;

    private bool _hasTimestamp;
    private long _lastTimestamp;
    private bool _hasRefreshTimestamp;
    private long _lastRefreshTimestamp;
    private long _lastLogTimestamp;

    private bool _hasGcBaseline;
    private int _baseGen0;
    private int _baseGen1;
    private int _baseGen2;
    private int _lastLogGen0;
    private int _lastLogGen1;
    private int _lastLogGen2;
    private int _lastWindowGen0;
    private int _lastWindowGen1;
    private int _lastWindowGen2;
    private int _currentGen0;
    private int _currentGen1;
    private int _currentGen2;

    public FrameTelemetryTracker(long stopwatchFrequency)
    {
        long freq = stopwatchFrequency > 0 ? stopwatchFrequency : DefaultFrequency;
        _ticksToMs = 1000.0 / freq;
        _refreshIntervalTicks = Math.Max(1L, (long)(freq * (RefreshIntervalMs / 1000.0)));
        _logIntervalTicks = Math.Max(1L, (long)(freq * (LogIntervalMs / 1000.0)));
    }

    public int SampleCount => _sampleCount;

    public void RecordFrame(long timestampTicks, long frameAllocBytes, int gen0, int gen1, int gen2)
    {
        if (!_hasGcBaseline)
        {
            _hasGcBaseline = true;
            _baseGen0 = gen0;
            _baseGen1 = gen1;
            _baseGen2 = gen2;
            _lastLogGen0 = gen0;
            _lastLogGen1 = gen1;
            _lastLogGen2 = gen2;
            _lastLogTimestamp = timestampTicks;
        }

        _currentGen0 = gen0;
        _currentGen1 = gen1;
        _currentGen2 = gen2;

        if (!_hasTimestamp)
        {
            _hasTimestamp = true;
            _lastTimestamp = timestampTicks;
            return;
        }

        long dtTicks = timestampTicks - _lastTimestamp;
        if (dtTicks <= 0)
            return;

        _lastTimestamp = timestampTicks;

        float dtMs = (float)(dtTicks * _ticksToMs);
        if (!float.IsFinite(dtMs) || dtMs <= 0f || dtMs > MaxValidFrameMs)
            return;

        long safeAlloc = frameAllocBytes > 0 ? frameAllocBytes : 0;

        _frameTimesMs[_writeIndex] = dtMs;
        _allocBytes[_writeIndex] = safeAlloc;
        _writeIndex = (_writeIndex + 1) % WindowSize;
        if (_sampleCount < WindowSize)
            _sampleCount++;
    }

    public bool TryConsumeRefreshTick(long timestampTicks)
    {
        if (!_hasRefreshTimestamp)
        {
            _hasRefreshTimestamp = true;
            _lastRefreshTimestamp = timestampTicks;
            return true;
        }

        if (timestampTicks - _lastRefreshTimestamp < _refreshIntervalTicks)
            return false;

        _lastRefreshTimestamp = timestampTicks;
        return true;
    }

    public bool TryConsumeLogTick(long timestampTicks)
    {
        if (_sampleCount <= 0 || !_hasGcBaseline)
            return false;

        if (timestampTicks - _lastLogTimestamp < _logIntervalTicks)
            return false;

        _lastLogTimestamp = timestampTicks;
        _lastWindowGen0 = Math.Max(0, _currentGen0 - _lastLogGen0);
        _lastWindowGen1 = Math.Max(0, _currentGen1 - _lastLogGen1);
        _lastWindowGen2 = Math.Max(0, _currentGen2 - _lastLogGen2);
        _lastLogGen0 = _currentGen0;
        _lastLogGen1 = _currentGen1;
        _lastLogGen2 = _currentGen2;
        return true;
    }

    public TelemetrySnapshot ComputeSnapshot()
    {
        if (_sampleCount <= 0)
        {
            return new TelemetrySnapshot(
                0, 0f, 0f, 0f, 0L,
                _lastWindowGen0, _lastWindowGen1, _lastWindowGen2,
                0, 0, 0);
        }

        double sumMs = 0.0;
        long sumAlloc = 0L;
        for (int i = 0; i < _sampleCount; i++)
        {
            float ms = _frameTimesMs[i];
            _sortScratch[i] = ms;
            sumMs += ms;
            sumAlloc += _allocBytes[i];
        }

        Array.Sort(_sortScratch, 0, _sampleCount);
        int p95Idx = Math.Clamp((int)MathF.Ceiling(_sampleCount * 0.95f) - 1, 0, _sampleCount - 1);

        float avgMs = (float)(sumMs / _sampleCount);
        float p95Ms = _sortScratch[p95Idx];
        float fps = avgMs > 0f ? 1000f / avgMs : 0f;
        long avgAlloc = sumAlloc / _sampleCount;

        int g0Total = _hasGcBaseline ? Math.Max(0, _currentGen0 - _baseGen0) : 0;
        int g1Total = _hasGcBaseline ? Math.Max(0, _currentGen1 - _baseGen1) : 0;
        int g2Total = _hasGcBaseline ? Math.Max(0, _currentGen2 - _baseGen2) : 0;

        return new TelemetrySnapshot(
            _sampleCount,
            avgMs,
            p95Ms,
            fps,
            avgAlloc,
            _lastWindowGen0,
            _lastWindowGen1,
            _lastWindowGen2,
            g0Total,
            g1Total,
            g2Total);
    }

    public static void FormatPerfLine1(StringBuilder sb, in TelemetrySnapshot snap)
    {
        sb.Append("Perf: avg ");
        AppendFloat1(sb, snap.AvgFrameMs);
        sb.Append("ms | p95 ");
        AppendFloat1(sb, snap.P95FrameMs);
        sb.Append("ms | ");
        AppendFloat0(sb, snap.Fps);
        sb.Append("fps");
    }

    public static void FormatPerfLine2(StringBuilder sb, in TelemetrySnapshot snap)
    {
        sb.Append("Alloc: ");
        if (snap.AvgAllocBytesPerFrame >= 1024)
        {
            AppendFloat1(sb, snap.AvgAllocBytesPerFrame / 1024f);
            sb.Append("KB/f");
        }
        else
        {
            AppendLong(sb, snap.AvgAllocBytesPerFrame);
            sb.Append("B/f");
        }

        sb.Append(" | GC5s ");
        AppendInt(sb, snap.Gen0Delta5s);
        sb.Append('/');
        AppendInt(sb, snap.Gen1Delta5s);
        sb.Append('/');
        AppendInt(sb, snap.Gen2Delta5s);
        sb.Append(" | tot ");
        AppendInt(sb, snap.Gen0Total);
        sb.Append('/');
        AppendInt(sb, snap.Gen1Total);
        sb.Append('/');
        AppendInt(sb, snap.Gen2Total);
    }

    public static void FormatLogLine(StringBuilder sb, in TelemetrySnapshot snap, InputMode mode, string screenName)
    {
        string safeScreen = string.IsNullOrEmpty(screenName) ? "unknown" : screenName;
        sb.Append("[tModMobile][Perf] mode=");
        sb.Append(mode == InputMode.Touch ? "Touch" : "MouseKeyboard");
        sb.Append(" screen=");
        sb.Append(safeScreen);
        sb.Append(" n=");
        AppendInt(sb, snap.SampleCount);
        sb.Append(" avg=");
        AppendFloat1(sb, snap.AvgFrameMs);
        sb.Append("ms p95=");
        AppendFloat1(sb, snap.P95FrameMs);
        sb.Append("ms fps=");
        AppendFloat0(sb, snap.Fps);
        sb.Append(" alloc=");
        if (snap.AvgAllocBytesPerFrame >= 1024)
        {
            AppendFloat1(sb, snap.AvgAllocBytesPerFrame / 1024f);
            sb.Append("KB/f");
        }
        else
        {
            AppendLong(sb, snap.AvgAllocBytesPerFrame);
            sb.Append("B/f");
        }

        sb.Append(" gc5s=");
        AppendInt(sb, snap.Gen0Delta5s);
        sb.Append('/');
        AppendInt(sb, snap.Gen1Delta5s);
        sb.Append('/');
        AppendInt(sb, snap.Gen2Delta5s);
        sb.Append(" gcTot=");
        AppendInt(sb, snap.Gen0Total);
        sb.Append('/');
        AppendInt(sb, snap.Gen1Total);
        sb.Append('/');
        AppendInt(sb, snap.Gen2Total);
    }

    private static void AppendFloat1(StringBuilder sb, float value)
    {
        Span<char> buf = stackalloc char[32];
        if (value.TryFormat(buf, out int written, "0.0", CultureInfo.InvariantCulture))
            sb.Append(buf[..written]);
    }

    private static void AppendFloat0(StringBuilder sb, float value)
    {
        Span<char> buf = stackalloc char[32];
        if (value.TryFormat(buf, out int written, "0", CultureInfo.InvariantCulture))
            sb.Append(buf[..written]);
    }

    private static void AppendInt(StringBuilder sb, int value)
    {
        Span<char> buf = stackalloc char[16];
        if (value.TryFormat(buf, out int written, default, CultureInfo.InvariantCulture))
            sb.Append(buf[..written]);
    }

    private static void AppendLong(StringBuilder sb, long value)
    {
        Span<char> buf = stackalloc char[24];
        if (value.TryFormat(buf, out int written, default, CultureInfo.InvariantCulture))
            sb.Append(buf[..written]);
    }

    public void ResetTimestamp()
    {
        _hasTimestamp = false;
        _lastTimestamp = 0L;
    }

    public void Reset()
    {
        Array.Clear(_frameTimesMs, 0, WindowSize);
        Array.Clear(_allocBytes, 0, WindowSize);
        Array.Clear(_sortScratch, 0, WindowSize);
        _writeIndex = 0;
        _sampleCount = 0;
        _hasTimestamp = false;
        _lastTimestamp = 0L;
        _hasRefreshTimestamp = false;
        _lastRefreshTimestamp = 0L;
        _lastLogTimestamp = 0L;
        _hasGcBaseline = false;
        _baseGen0 = 0;
        _baseGen1 = 0;
        _baseGen2 = 0;
        _lastLogGen0 = 0;
        _lastLogGen1 = 0;
        _lastLogGen2 = 0;
        _lastWindowGen0 = 0;
        _lastWindowGen1 = 0;
        _lastWindowGen2 = 0;
        _currentGen0 = 0;
        _currentGen1 = 0;
        _currentGen2 = 0;
    }
}
