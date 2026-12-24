using System;
using System.Collections.Generic;

namespace tModMobile.Domain.Input;

public readonly record struct ActiveFinger(
    long FingerId,
    TouchLayer Owner,
    PointF StartScreen,
    PointF CurrentScreen,
    PointF Norm,
    double DownTimestampMs,
    double LastTimestampMs);

public sealed class FingerRouter
{
    private readonly Dictionary<long, ActiveFinger> _active = new();

    public IReadOnlyCollection<ActiveFinger> ActiveFingers => _active.Values;

    public TouchLayer Route(RawTouchEvent evt, PointF screenPos, Func<PointF, TouchLayer> hitTest)
    {
        var norm = new PointF(evt.NormX, evt.NormY);

        switch (evt.Phase)
        {
            case TouchPhase.Down:
            {
                TouchLayer owner = hitTest(screenPos);
                _active[evt.FingerId] = new ActiveFinger(
                    evt.FingerId,
                    owner,
                    screenPos,
                    screenPos,
                    norm,
                    evt.TimestampMs,
                    evt.TimestampMs);
                return owner;
            }

            case TouchPhase.Move:
            {
                if (_active.TryGetValue(evt.FingerId, out ActiveFinger existing))
                {
                    _active[evt.FingerId] = existing with
                    {
                        CurrentScreen = screenPos,
                        Norm = norm,
                        LastTimestampMs = evt.TimestampMs
                    };
                    return existing.Owner;
                }

                TouchLayer owner = hitTest(screenPos);
                _active[evt.FingerId] = new ActiveFinger(
                    evt.FingerId,
                    owner,
                    screenPos,
                    screenPos,
                    norm,
                    evt.TimestampMs,
                    evt.TimestampMs);
                return owner;
            }

            case TouchPhase.Up:
            case TouchPhase.Cancel:
            default:
            {
                if (_active.Remove(evt.FingerId, out ActiveFinger removed))
                    return removed.Owner;

                return TouchLayer.World;
            }
        }
    }

    public bool HasClaimedLayer(TouchLayer layer)
    {
        foreach (ActiveFinger finger in _active.Values)
        {
            if (finger.Owner == layer)
                return true;
        }

        return false;
    }

    public bool TryGetPrimaryUnclaimedFinger(out ActiveFinger finger)
    {
        bool found = false;
        ActiveFinger best = default;

        foreach (ActiveFinger candidate in _active.Values)
        {
            if (candidate.Owner != TouchLayer.Ui && candidate.Owner != TouchLayer.World)
                continue;

            if (!found || candidate.DownTimestampMs < best.DownTimestampMs ||
                (candidate.DownTimestampMs == best.DownTimestampMs && candidate.FingerId < best.FingerId))
            {
                best = candidate;
                found = true;
            }
        }

        finger = best;
        return found;
    }

    public void Reset() => _active.Clear();
}
