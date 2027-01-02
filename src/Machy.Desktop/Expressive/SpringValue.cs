using System.Diagnostics;
using Avalonia.Controls;

namespace Machy.Desktop.Expressive;

// One live target per visual. Reversing keeps the current velocity, including
// the time since the last frame. Direct manipulation bypasses the spring.
internal sealed class SpringValue(Control owner, double frequency, Action<double> draw)
{
    private double _value, _speed;
    private long _last;
    private bool _pending;

    internal double Target { get; private set; }
    internal bool Moving => _last != 0;

    internal void Move(double target, bool animate)
    {
        if (!animate || !owner.IsLoaded || !owner.IsEffectivelyVisible || TopLevel.GetTopLevel(owner) is not { } host)
        {
            _last = 0;
            _speed = 0;
            draw(_value = Target = target);
            return;
        }
        long now = Stopwatch.GetTimestamp();
        if (Moving) Advance(now);
        _last = now;
        Target = target;
        draw(_value);
        Schedule(host);
    }

    private void Schedule(TopLevel host)
    {
        if (_pending) return;
        _pending = true;
        host.RequestAnimationFrame(Tick);
    }

    private void Tick(TimeSpan _)
    {
        _pending = false;
        if (!Moving) return;
        if (!owner.IsEffectivelyVisible || TopLevel.GetTopLevel(owner) is not { } host)
        {
            Move(Target, false);
            return;
        }
        Advance(Stopwatch.GetTimestamp());
        if (Math.Abs(_value - Target) < .0005 && Math.Abs(_speed) < .01)
        {
            Move(Target, false);
            return;
        }
        draw(_value);
        Schedule(host);
    }

    private void Advance(long now)
    {
        var spring = new Spring(frequency, Stopwatch.GetElapsedTime(_last, now).TotalSeconds);
        (_value, _speed) = spring.Step(_value, _speed, Target);
        _last = now;
    }
}
