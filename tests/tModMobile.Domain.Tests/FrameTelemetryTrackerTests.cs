using System;
using System.Text;
using tModMobile.Domain.Diagnostics;
using tModMobile.Domain.Input;
using Xunit;

namespace tModMobile.Domain.Tests;

public class FrameTelemetryTrackerTests
{
    private const long Freq = 10_000_000L; // 10,000 ticks per ms

    private static long MsToTicks(double ms) => (long)(ms * 10_000.0);

    [Fact]
    public void RingBuffer_WrapsBeyond120Samples_AndComputesAvgP95Fps()
    {
        var tracker = new FrameTelemetryTracker(Freq);
        long t = 0;
        tracker.RecordFrame(t, 0, 0, 0, 0);

        // Push 10 old slow frames (100ms each) that should be evicted after 120 new frames.
        for (int i = 0; i < 10; i++)
        {
            t += MsToTicks(100.0);
            tracker.RecordFrame(t, 5000, 0, 0, 0);
        }

        // Push 114 frames at 10ms and 6 frames at 20ms -> 120 samples total.
        for (int i = 0; i < 114; i++)
        {
            t += MsToTicks(10.0);
            tracker.RecordFrame(t, 100, 1, 0, 0);
        }
        for (int i = 0; i < 6; i++)
        {
            t += MsToTicks(20.0);
            tracker.RecordFrame(t, 200, 1, 0, 0);
        }

        TelemetrySnapshot snap = tracker.ComputeSnapshot();
        Assert.Equal(FrameTelemetryTracker.WindowSize, snap.SampleCount);
        Assert.InRange(snap.AvgFrameMs, 10.49f, 10.51f);
        Assert.Equal(10f, snap.P95FrameMs, precision: 2);
        Assert.InRange(snap.Fps, 95.0f, 95.5f);
        Assert.Equal(105L, snap.AvgAllocBytesPerFrame);
    }

    [Fact]
    public void InvalidAndStallFrames_AreIgnoredWithoutPoisoningMetrics()
    {
        var tracker = new FrameTelemetryTracker(0L); // Sanitizes non-positive frequency
        long t = MsToTicks(1000.0);
        tracker.RecordFrame(t, -500, 1, 0, 0);

        // Negative / zero delta ignored
        tracker.RecordFrame(t, 100, 1, 0, 0);
        tracker.RecordFrame(t - MsToTicks(5.0), 100, 1, 0, 0);
        Assert.Equal(0, tracker.SampleCount);

        // Valid 16ms frame with negative alloc clamped to 0
        t += MsToTicks(16.0);
        tracker.RecordFrame(t, -250, 1, 0, 0);
        Assert.Equal(1, tracker.SampleCount);

        // Stall gap > 500ms ignored
        t += MsToTicks(600.0);
        tracker.RecordFrame(t, 9999, 1, 0, 0);
        Assert.Equal(1, tracker.SampleCount);

        // Pause/resume via ResetTimestamp ignores next delta
        tracker.ResetTimestamp();
        t += MsToTicks(50.0);
        tracker.RecordFrame(t, 500, 1, 0, 0);
        Assert.Equal(1, tracker.SampleCount);

        TelemetrySnapshot snap = tracker.ComputeSnapshot();
        Assert.InRange(snap.AvgFrameMs, 15.9f, 16.1f);
        Assert.Equal(0L, snap.AvgAllocBytesPerFrame);
    }

    [Fact]
    public void CadenceTimers_Enforce4HzRefreshAnd5sLogWithGcDeltas()
    {
        var tracker = new FrameTelemetryTracker(Freq);
        long t = 0;

        Assert.True(tracker.TryConsumeRefreshTick(t));
        Assert.False(tracker.TryConsumeRefreshTick(t + MsToTicks(249.0)));
        Assert.True(tracker.TryConsumeRefreshTick(t + MsToTicks(250.0)));

        tracker.RecordFrame(t, 0, gen0: 10, gen1: 2, gen2: 1);
        Assert.False(tracker.TryConsumeLogTick(t + MsToTicks(5000.0))); // no samples yet

        t += MsToTicks(16.0);
        tracker.RecordFrame(t, 512, gen0: 13, gen1: 3, gen2: 1);
        Assert.False(tracker.TryConsumeLogTick(t + MsToTicks(4900.0)));
        Assert.True(tracker.TryConsumeLogTick(MsToTicks(5000.0)));

        TelemetrySnapshot snap1 = tracker.ComputeSnapshot();
        Assert.Equal(3, snap1.Gen0Delta5s);
        Assert.Equal(1, snap1.Gen1Delta5s);
        Assert.Equal(0, snap1.Gen2Delta5s);
        Assert.Equal(3, snap1.Gen0Total);
        Assert.Equal(1, snap1.Gen1Total);
        Assert.Equal(0, snap1.Gen2Total);

        t = MsToTicks(10000.0);
        tracker.RecordFrame(t, 512, gen0: 15, gen1: 3, gen2: 2);
        Assert.True(tracker.TryConsumeLogTick(t));

        TelemetrySnapshot snap2 = tracker.ComputeSnapshot();
        Assert.Equal(2, snap2.Gen0Delta5s);
        Assert.Equal(0, snap2.Gen1Delta5s);
        Assert.Equal(1, snap2.Gen2Delta5s);
        Assert.Equal(5, snap2.Gen0Total);
        Assert.Equal(1, snap2.Gen1Total);
        Assert.Equal(1, snap2.Gen2Total);
    }

    [Fact]
    public void Formatters_EmitInvariantExpectedStrings_ForBytesAndKilobytes()
    {
        var sb = new StringBuilder(256);

        var bytesSnap = new TelemetrySnapshot(120, 16.5f, 22.0f, 60.6f, 512L, 1, 0, 0, 4, 1, 0);
        FrameTelemetryTracker.FormatPerfLine1(sb, in bytesSnap);
        Assert.Equal("Perf: avg 16.5ms | p95 22.0ms | 61fps", sb.ToString());

        sb.Clear();
        FrameTelemetryTracker.FormatPerfLine2(sb, in bytesSnap);
        Assert.Equal("Alloc: 512B/f | GC5s 1/0/0 | tot 4/1/0", sb.ToString());

        sb.Clear();
        FrameTelemetryTracker.FormatLogLine(sb, in bytesSnap, InputMode.Touch, "Gameplay");
        Assert.StartsWith("[tModMobile][Perf] mode=Touch screen=Gameplay ", sb.ToString());
        Assert.Contains("alloc=512B/f", sb.ToString());

        var kbSnap = bytesSnap with { AvgAllocBytesPerFrame = 2048L };
        sb.Clear();
        FrameTelemetryTracker.FormatPerfLine2(sb, in kbSnap);
        Assert.Equal("Alloc: 2.0KB/f | GC5s 1/0/0 | tot 4/1/0", sb.ToString());

        sb.Clear();
        FrameTelemetryTracker.FormatLogLine(sb, in kbSnap, InputMode.MouseKeyboard, "");
        Assert.Contains("screen=unknown", sb.ToString());
        Assert.Contains("alloc=2.0KB/f", sb.ToString());
    }

    [Fact]
    public void SteadyState_RecordRefreshComputeFormat_AllocatesZeroBytes()
    {
        var tracker = new FrameTelemetryTracker(Freq);
        var sb = new StringBuilder(256);
        long t = 0;

        // Warm-up to eliminate one-time JIT / tiered-compilation allocations.
        for (int i = 0; i < 16; i++)
        {
            t += MsToTicks(16.67);
            tracker.RecordFrame(t, 256, 1, 0, 0);
            if (tracker.TryConsumeRefreshTick(t))
            {
                TelemetrySnapshot warm = tracker.ComputeSnapshot();
                sb.Clear();
                FrameTelemetryTracker.FormatPerfLine1(sb, in warm);
                sb.Clear();
                FrameTelemetryTracker.FormatPerfLine2(sb, in warm);
            }
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 240; i++)
        {
            t += MsToTicks(16.67);
            tracker.RecordFrame(t, 256, 1, 0, 0);
            if (tracker.TryConsumeRefreshTick(t))
            {
                TelemetrySnapshot snap = tracker.ComputeSnapshot();
                sb.Clear();
                FrameTelemetryTracker.FormatPerfLine1(sb, in snap);
                sb.Clear();
                FrameTelemetryTracker.FormatPerfLine2(sb, in snap);
            }
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
    }
}
