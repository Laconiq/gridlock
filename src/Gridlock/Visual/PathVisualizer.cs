using System;
using System.Collections.Generic;
using System.Numerics;
using Gridlock.Grid;
using Raylib_cs;

namespace Gridlock.Visual
{
    public sealed class PathVisualizer
    {
        private static readonly Color BaseLineColor = new(255, 50, 50, 140);
        private static readonly Color PulseColor = new(255, 100, 80, 255);
        private static readonly Color AmbientPulseColor = new(255, 60, 60, 200);

        private const float LineY = 0.15f;
        private const float DotRadius = 0.2f;
        private const int DotRings = 4;
        private const int DotSlices = 6;

        private const float PulseDuration = 0.96f;
        private const float PulseWidth = 0.15f;
        private const float DotFlashScale = 1.8f;

        private const float AmbientPulseInterval = 4f;
        private const float AmbientPulseVariance = 1.5f;

        private readonly List<Vector3[]> _routes = new();
        private readonly List<Vector3[]> _warpedRoutes = new();
        private readonly List<float[]> _segmentNorms = new();

        private float _nextAmbientPulse;
        private float _elapsedTime;

        private float _pulseElapsed;
        private bool _pulsing;
        private Color _activePulseColor;

        public void Init(GridManager gridManager)
        {
            _routes.Clear();
            _warpedRoutes.Clear();
            _segmentNorms.Clear();

            var def = gridManager.Definition;
            foreach (var path in def.Paths)
            {
                var worldPoints = new Vector3[path.Waypoints.Count];
                for (int i = 0; i < path.Waypoints.Count; i++)
                    worldPoints[i] = gridManager.GridToWorld(path.Waypoints[i]);

                _routes.Add(worldPoints);
                _warpedRoutes.Add(new Vector3[worldPoints.Length]);

                var norms = new float[worldPoints.Length];
                float total = 0f;
                for (int i = 1; i < worldPoints.Length; i++)
                    total += Vector3.Distance(worldPoints[i - 1], worldPoints[i]);
                float cumul = 0f;
                norms[0] = 0f;
                for (int i = 1; i < worldPoints.Length; i++)
                {
                    cumul += Vector3.Distance(worldPoints[i - 1], worldPoints[i]);
                    norms[i] = total > 0f ? cumul / total : 0f;
                }
                _segmentNorms.Add(norms);
            }

            ScheduleNextAmbientPulse();
        }

        public void TriggerPulse(Color color)
        {
            _pulsing = true;
            _pulseElapsed = 0f;
            _activePulseColor = color;
        }

        public void Update(float dt)
        {
            _elapsedTime += dt;

            var warp = GridWarpManager.Instance;

            for (int r = 0; r < _routes.Count; r++)
            {
                var src = _routes[r];
                var dst = _warpedRoutes[r];

                for (int i = 0; i < src.Length; i++)
                {
                    float y = LineY;
                    if (warp != null)
                        y += warp.GetWarpOffset(src[i].X, src[i].Z);

                    dst[i] = new Vector3(src[i].X, y, src[i].Z);
                }
            }

            if (_pulsing)
            {
                _pulseElapsed += dt;
                if (_pulseElapsed >= PulseDuration)
                    _pulsing = false;
            }

            if (!_pulsing && _elapsedTime >= _nextAmbientPulse)
            {
                TriggerPulse(AmbientPulseColor);
                ScheduleNextAmbientPulse();
            }
        }

        private void ScheduleNextAmbientPulse()
        {
            _nextAmbientPulse = _elapsedTime + AmbientPulseInterval
                + (Random.Shared.NextSingle() * 2f - 1f) * AmbientPulseVariance;
        }

        private float PulseT => _pulsing ? (_pulseElapsed / PulseDuration) * (1f + PulseWidth) : -1f;
        private Color CurrentPulseColor => _pulsing ? _activePulseColor : PulseColor;

        public void RenderSolid()
        {
            float t = PulseT;
            var pulseColor = CurrentPulseColor;

            for (int r = 0; r < _warpedRoutes.Count; r++)
            {
                var points = _warpedRoutes[r];
                var norms = _segmentNorms[r];

                for (int i = 0; i < points.Length - 1; i++)
                {
                    float pulse = MathF.Max(GetPulseIntensity(norms[i], t), GetPulseIntensity(norms[i + 1], t));
                    Rendering.LineBatch.ThickLine3D(points[i], points[i + 1], BlendPulse(BaseLineColor, pulseColor, pulse));
                }

                for (int i = 0; i < points.Length; i++)
                {
                    float pulse = GetPulseIntensity(norms[i], t);
                    Raylib.DrawSphereEx(points[i], DotScale(pulse) * 0.5f, DotRings, DotSlices,
                        BlendPulse(BaseLineColor, pulseColor, pulse));
                }
            }
        }

        // Glow pass only: the caller has additive blending on.
        public void RenderGlow()
        {
            float t = PulseT;

            for (int r = 0; r < _warpedRoutes.Count; r++)
            {
                var points = _warpedRoutes[r];
                var norms = _segmentNorms[r];

                for (int i = 0; i < points.Length - 1; i++)
                {
                    float pulse = MathF.Max(GetPulseIntensity(norms[i], t), GetPulseIntensity(norms[i + 1], t));
                    byte glowA = (byte)Math.Clamp(18 + (int)(40 * pulse), 0, 255);
                    Rendering.LineBatch.ThickLine3D(points[i], points[i + 1], new Color((byte)255, (byte)40, (byte)40, glowA));
                }

                for (int i = 0; i < points.Length; i++)
                {
                    float pulse = GetPulseIntensity(norms[i], t);
                    if (pulse <= 0.05f) continue;

                    byte glowA = (byte)Math.Clamp(10 + (int)(55 * pulse), 0, 255);
                    Raylib.DrawSphereEx(points[i], DotScale(pulse), DotRings, DotSlices,
                        new Color(PulseColor.R, PulseColor.G, PulseColor.B, glowA));
                }
            }
        }

        private static float DotScale(float pulse) => DotRadius * (1f + (DotFlashScale - 1f) * pulse);

        private static float GetPulseIntensity(float normalizedPos, float t)
        {
            if (t < 0f) return 0f;

            float dist = MathF.Abs(normalizedPos - t + PulseWidth * 0.5f);
            if (dist > PulseWidth * 0.8f) return 0f;
            return 1f - dist / (PulseWidth * 0.8f);
        }

        private static Color BlendPulse(Color baseCol, Color pulseCol, float t)
        {
            if (t <= 0f) return baseCol;
            t = MathF.Min(t, 1f);
            byte r = (byte)(baseCol.R + (pulseCol.R - baseCol.R) * t);
            byte g = (byte)(baseCol.G + (pulseCol.G - baseCol.G) * t);
            byte b = (byte)(baseCol.B + (pulseCol.B - baseCol.B) * t);
            byte a = (byte)Math.Clamp((int)(baseCol.A + (pulseCol.A - baseCol.A) * t), 0, 255);
            return new Color(r, g, b, a);
        }
    }
}
