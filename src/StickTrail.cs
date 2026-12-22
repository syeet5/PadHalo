using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PadHalo
{
    /// <summary>One normalized stick position. Alpha is already fade-adjusted.</summary>
    internal struct StickTrailPoint
    {
        public float X;
        public float Y;
        public float Alpha;
    }

    /// <summary>Immutable frame shared by every screen showing the same controller.</summary>
    internal sealed class StickTrailFrame
    {
        public readonly StickTrailPoint[] Left;
        public readonly StickTrailPoint[] Right;

        public StickTrailFrame(StickTrailPoint[] left, StickTrailPoint[] right)
        {
            Left = left;
            Right = right;
        }
    }

    /// <summary>Monotonic time source shared by trail sampling and fade frames.</summary>
    internal static class StickTrailClock
    {
        private static readonly double Scale = 1000.0 / Stopwatch.Frequency;
        public static double NowMs()
        {
            return Stopwatch.GetTimestamp() * Scale;
        }
    }

    /// <summary>
    /// Bounded history per controller slot. Recording continues at rest
    /// (cheaply) so a new movement connects to the stick's resting position;
    /// Update only requests an animation frame while a visible segment exists.
    /// </summary>
    internal sealed class StickTrailHistory
    {
        public const int DefaultDurationMs = 600;
        public const int MaxDurationMs = 2000;
        public const int StepMs = 100;
        private const int MaxSamples = 256;

        private struct Sample
        {
            public double TimeMs;
            public float X;
            public float Y;
        }

        private readonly List<Sample> _left = new List<Sample>();
        private readonly List<Sample> _right = new List<Sample>();
        private bool _wasAnimating;

        public bool Update(PadState state, double nowMs, int durationMs)
        {
            int duration = Math.Max(0, Math.Min(MaxDurationMs, durationMs));
            if (!state.Connected || duration <= 0)
            {
                bool wasVisible = _wasAnimating || _left.Count > 0 || _right.Count > 0;
                _left.Clear();
                _right.Clear();
                _wasAnimating = false;
                return wasVisible;
            }

            Prune(_left, nowMs, duration);
            Prune(_right, nowMs, duration);
            // Sample on every poll. The UI timer (~60 Hz) is the practical lower
            // bound; adding a throttle here only made the path look polygonal.
            AddSample(_left, state.LeftX, state.LeftY, nowMs);
            AddSample(_right, state.RightX, state.RightY, nowMs);

            bool animating = HasMotion(_left, nowMs, duration) || HasMotion(_right, nowMs, duration);
            bool changed = animating || _wasAnimating;
            _wasAnimating = animating;
            return changed;
        }

        public void Clear()
        {
            _left.Clear();
            _right.Clear();
            _wasAnimating = false;
        }

        public StickTrailFrame Capture(double nowMs, int durationMs)
        {
            int duration = Math.Max(0, Math.Min(MaxDurationMs, durationMs));
            if (duration <= 0 || (!HasMotion(_left, nowMs, duration) && !HasMotion(_right, nowMs, duration)))
                return null;
            return new StickTrailFrame(CaptureSamples(_left, nowMs, duration),
                CaptureSamples(_right, nowMs, duration));
        }

        private static void AddSample(List<Sample> samples, short rawX, short rawY, double nowMs)
        {
            float x = rawX / 32767f;
            float y = rawY / 32767f;
            float magnitude = (float)Math.Sqrt(x * x + y * y);
            if (magnitude > 1f)
            {
                x /= magnitude;
                y /= magnitude;
                magnitude = 1f;
            }
            if (magnitude < 0.04f)
            {
                x = 0f;
                y = 0f;
            }
            Sample sample = new Sample();
            sample.TimeMs = nowMs;
            sample.X = x;
            sample.Y = y;
            samples.Add(sample);
            if (samples.Count > MaxSamples) samples.RemoveAt(0);
        }

        private static void Prune(List<Sample> samples, double nowMs, int duration)
        {
            while (samples.Count > 0 && nowMs - samples[0].TimeMs > duration) samples.RemoveAt(0);
        }

        private static bool HasMotion(List<Sample> samples, double nowMs, int duration)
        {
            if (samples.Count < 2) return false;
            for (int i = 1; i < samples.Count; i++)
            {
                Sample a = samples[i - 1];
                Sample b = samples[i];
                if (nowMs - b.TimeMs > duration) continue;
                float dx = b.X - a.X;
                float dy = b.Y - a.Y;
                if (dx * dx + dy * dy < 0.00006f) continue;
                if (Math.Max(a.X * a.X + a.Y * a.Y, b.X * b.X + b.Y * b.Y) < 0.0036f) continue;
                return true;
            }
            return false;
        }

        private static StickTrailPoint[] CaptureSamples(List<Sample> samples, double nowMs, int duration)
        {
            List<StickTrailPoint> points = new List<StickTrailPoint>(samples.Count);
            for (int i = 0; i < samples.Count; i++)
            {
                Sample sample = samples[i];
                double age = nowMs - sample.TimeMs;
                if (age > duration) continue;
                float remaining = (float)Math.Max(0.0, Math.Min(1.0, 1.0 - age / duration));
                StickTrailPoint point = new StickTrailPoint();
                point.X = sample.X;
                point.Y = sample.Y;
                point.Alpha = remaining;
                points.Add(point);
            }
            return points.ToArray();
        }
    }
}
