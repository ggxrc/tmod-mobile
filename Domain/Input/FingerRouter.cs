using System;
using System.Collections.Generic;
using tModMobile.Domain.Hud;

namespace tModMobile.Domain.Input;

public readonly record struct TouchTarget(
    TouchLayer Layer,
    string Id = "",
    HudControlId ControlId = HudControlId.None,
    bool Consumed = false);

public readonly record struct ActiveFinger(
    long FingerId,
    TouchLayer Owner,
    PointF StartScreen,
    PointF CurrentScreen,
    PointF Norm,
    double DownTimestampMs,
    double LastTimestampMs,
    TouchTarget Target = default);

public sealed class FingerRouter
{
    private readonly Dictionary<long, ActiveFinger> _active = new();

    public IReadOnlyCollection<ActiveFinger> ActiveFingers => _active.Values;

    public bool TryRoute(
        RawTouchEvent evt,
        PointF screenPos,
        Func<PointF, TouchTarget> hitTest,
        out ActiveFinger routed)
    {
        var norm = new PointF(evt.NormX, evt.NormY);

        switch (evt.Phase)
        {
            case TouchPhase.Down:
            {
                if (_active.ContainsKey(evt.FingerId))
                {
                    routed = default;
                    return false;
                }

                TouchTarget target = hitTest(screenPos);
                routed = new ActiveFinger(
                    evt.FingerId,
                    target.Layer,
                    screenPos,
                    screenPos,
                    norm,
                    evt.TimestampMs,
                    evt.TimestampMs,
                    target);
                _active[evt.FingerId] = routed;
                return true;
            }

            case TouchPhase.Move:
            {
                if (_active.TryGetValue(evt.FingerId, out ActiveFinger existing))
                {
                    routed = existing with
                    {
                        CurrentScreen = screenPos,
                        Norm = norm,
                        LastTimestampMs = evt.TimestampMs
                    };
                    _active[evt.FingerId] = routed;
                    return true;
                }

                routed = default;
                return false;
            }

            case TouchPhase.Up:
            case TouchPhase.Cancel:
            default:
            {
                if (_active.Remove(evt.FingerId, out ActiveFinger removed))
                {
                    routed = removed with
                    {
                        CurrentScreen = screenPos,
                        Norm = norm,
                        LastTimestampMs = evt.TimestampMs
                    };
                    return true;
                }

                routed = default;
                return false;
            }
        }
    }

    public TouchLayer Route(RawTouchEvent evt, PointF screenPos, Func<PointF, TouchLayer> hitTest)
    {
        if (TryRoute(evt, screenPos, p => new TouchTarget(hitTest(p)), out ActiveFinger routed))
            return routed.Owner;

        return TouchLayer.World;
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
            if (candidate.Target.Consumed)
                continue;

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

    public void CancelAll() => _active.Clear();

    public void Reset() => CancelAll();
}
