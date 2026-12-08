using System;
using System.Numerics;
using Gridlock.Enemies;
using Gridlock.Grid;
using Gridlock.Loot;
using Gridlock.Mods;
using Gridlock.Mods.Pipeline;
using Gridlock.Rendering;
using Gridlock.Visual;
using Gridlock.UI;
using Raylib_cs;
using rlImGui_cs;
using Color = Raylib_cs.Color;

namespace Gridlock.Core
{
    public sealed partial class GameLoop
    {
        // Two phases, so the blend state (and with it the draw batch) flips once per frame instead
        // of once per system: everything opaque first, then every glow in a single additive pass
        // that tests depth without writing it, so glows never hide one another.
        private void Render3D()
        {
            var prof = Profiler.Instance;
            float time = (float)Raylib.GetTime();

            prof.Begin("  R.Grid");
            _gridVisual.Render();
            if (!_gridVisual.HasShader)
                DrawFallbackGrid();
            prof.End();

            prof.Begin("  R.Solid");
            _pathVisualizer.RenderSolid();
            DrawTowersSolid(time);
            DrawEnemiesSolid(time);
            int projectileCount = CacheProjectiles(time);
            DrawBillboardBatch(projectileCount, 1f, 255);
            DrawPickups(time, glow: false);
            DrawPlacementPreview(time, glow: false);
            _voxelPool.RenderSolid();
            prof.End();

            Raylib.BeginBlendMode(BlendMode.Additive);
            Rlgl.DisableDepthMask();

            prof.Begin("  R.Glow");
            _pathVisualizer.RenderGlow();
            DrawTowersGlow(time);
            DrawEnemiesGlow(time);
            DrawBillboardBatch(projectileCount, 1.6f, 30);
            DrawBillboardBatch(projectileCount, 2.4f, 12);
            DrawPickups(time, glow: true);
            DrawPlacementPreview(time, glow: true);
            _voxelPool.RenderGlow();
            prof.End();

            prof.Begin("  R.Trails");
            _trails.Render();
            prof.End();

            prof.Begin("  R.ImpactFlash");
            _impactFlash.Render();
            prof.End();

            prof.Begin("  R.Particles");
            _particles.Render();
            prof.End();

            Raylib.EndBlendMode();
            Rlgl.EnableDepthMask();
        }

        private void DrawFallbackGrid()
        {
            var def = _gridManager.Definition;
            var origin = _gridManager.GridOrigin;
            float totalW = def.Width * def.CellSize;
            float totalH = def.Height * def.CellSize;

            for (int y = 0; y < def.Height; y++)
            {
                for (int x = 0; x < def.Width; x++)
                {
                    var cell = _gridManager.GetRuntimeCell(x, y);
                    if (cell == CellType.Blocked && _gridManager.Definition.GetCell(x, y) == CellType.Blocked) continue;

                    var worldPos = _gridManager.GridToWorld(new Vector2Int(x, y));
                    float warpY = _warpManager.GetWarpOffset(worldPos.X, worldPos.Z);

                    var color = cell switch
                    {
                        CellType.Path => new Color(255, 0, 180, 40),
                        CellType.TowerSlot => new Color(0, 255, 100, 25),
                        CellType.Spawn => new Color(0, 255, 255, 60),
                        CellType.Objective => new Color(255, 255, 0, 60),
                        CellType.Blocked => new Color(100, 100, 100, 20),
                        _ => new Color(40, 40, 40, 15),
                    };

                    var rlPos = new Vector3(worldPos.X, 0.01f + warpY, worldPos.Z);
                    var rlSize = new Vector3(def.CellSize * 0.95f, 0.02f, def.CellSize * 0.95f);
                    Raylib.DrawCubeV(rlPos, rlSize, color);
                }
            }

            for (int x = 0; x <= def.Width; x++)
            {
                float wx = origin.X + x * def.CellSize;
                var a = new Vector3(wx, 0f, origin.Z);
                var b = new Vector3(wx, 0f, origin.Z + totalH);
                LineBatch.ThickLine3D(a, b, new Color(60, 60, 60, 80));
            }
            for (int y = 0; y <= def.Height; y++)
            {
                float wz = origin.Z + y * def.CellSize;
                var a = new Vector3(origin.X, 0f, wz);
                var b = new Vector3(origin.X + totalW, 0f, wz);
                LineBatch.ThickLine3D(a, b, new Color(60, 60, 60, 80));
            }
        }

        private const float TowerSpinSpeed = 30f * MathF.PI / 180f;
        private const float TowerBobSpeed = 2f;
        private const float TowerBobHeight = 0.06f;
        // Golden angle: spreads the per-tower animation phase without storing any state.
        private const float TowerPhaseStep = 2.399963f;

        private static readonly Color TowerSelectedColor = new(0, 255, 200, 255);
        private static readonly Color TowerBaseColor = new(0, 180, 255, 200);
        private static readonly Color TowerBaseHoverColor = new(0, 230, 255, 240);
        private static readonly Color TowerTurretColor = new(0, 220, 255, 220);
        private static readonly Color TowerTurretHoverColor = new(0, 245, 255, 245);

        private void DrawTowersSolid(float time)
        {
            var lb = _lineBatch;

            lb.Begin();
            foreach (var tower in _towerPlacement.PlacedTowers)
            {
                TowerPose(tower, time, out var pos, out var turretPos, out float spin, out var baseColor, out var turretColor);

                lb.CubeWires(pos, 1.6f, 1.0f, 1.6f, baseColor);
                lb.CubeWires(pos, 1.58f, 0.98f, 1.58f, baseColor);
                lb.CubeWires(pos, 1.62f, 1.02f, 1.62f, baseColor);

                lb.OctahedronWires(turretPos, 0.35f, 0.63f, spin, turretColor);
                lb.OctahedronWires(turretPos, 0.34f, 0.62f, spin, turretColor);
                lb.OctahedronWires(turretPos, 0.36f, 0.64f, spin, turretColor);
            }
            lb.Flush();
        }

        private void DrawTowersGlow(float time)
        {
            var lb = _lineBatch;

            lb.Begin();
            foreach (var tower in _towerPlacement.PlacedTowers)
            {
                TowerPose(tower, time, out var pos, out var turretPos, out float spin, out var baseColor, out var turretColor);

                lb.CubeWires(pos, 1.75f, 1.15f, 1.75f, WithAlpha(baseColor, 50));
                lb.OctahedronWires(turretPos, 0.45f, 0.78f, spin, WithAlpha(turretColor, 45));
                lb.OctahedronWires(turretPos, 0.12f, 0.12f, spin, WithAlpha(turretColor, 30));
            }

            var ranged = _selectedTower ?? _hoveredTower;
            if (ranged != null && _gameManager.CurrentState == GameState.Preparing)
            {
                float range = ranged.Data.BaseRange;
                var rangeColor = new Color(0, 255, 200, 50);

                const int segments = 64;
                var prev = new Vector3(ranged.Position.X + range, 0.02f, ranged.Position.Z);
                for (int i = 1; i <= segments; i++)
                {
                    float a = (float)i / segments * MathF.Tau;
                    var next = new Vector3(ranged.Position.X + MathF.Cos(a) * range, 0.02f, ranged.Position.Z + MathF.Sin(a) * range);
                    lb.Line(prev, next, rangeColor);
                    prev = next;
                }
            }
            lb.Flush();
        }

        private void TowerPose(Towers.Tower tower, float time, out Vector3 pos, out Vector3 turretPos,
            out float spin, out Color baseColor, out Color turretColor)
        {
            float warpY = _warpManager.GetWarpOffset(tower.Position.X, tower.Position.Z);
            float phase = tower.EntityId * TowerPhaseStep;
            float bob = MathF.Sin(time * TowerBobSpeed + phase) * TowerBobHeight;

            pos = new Vector3(tower.Position.X, 0.5f + warpY, tower.Position.Z);
            turretPos = new Vector3(tower.Position.X, 1.2f + warpY + bob, tower.Position.Z);
            spin = time * TowerSpinSpeed + phase;

            if (_selectedTower == tower)
            {
                baseColor = TowerSelectedColor;
                turretColor = TowerSelectedColor;
            }
            else if (_hoveredTower == tower)
            {
                baseColor = TowerBaseHoverColor;
                turretColor = TowerTurretHoverColor;
            }
            else
            {
                baseColor = TowerBaseColor;
                turretColor = TowerTurretColor;
            }
        }

        private static Color WithAlpha(Color c, byte alpha) => new(c.R, c.G, c.B, alpha);

        private const float HitFlashDuration = 0.1f;

        private void DrawEnemiesSolid(float time)
        {
            var lb = _lineBatch;

            lb.Begin();
            foreach (var enemy in _enemySpawner.ActiveEnemies)
            {
                if (!enemy.IsAlive) continue;

                var pos = WarpedPosition(enemy.Position);
                float scale = enemy.Data.Scale.X;
                var color = WithAlpha(UintToColor(enemy.Data.Color), 255);

                float hitElapsed = time - enemy.Health.LastHitTime;
                if (enemy.Health.LastHitTime >= 0f && hitElapsed < HitFlashDuration)
                {
                    float t = hitElapsed / HitFlashDuration;
                    color = new Color(
                        (byte)(255 + (color.R - 255) * t),
                        (byte)(255 + (color.G - 255) * t),
                        (byte)(255 + (color.B - 255) * t),
                        (byte)255);
                }

                lb.PyramidThick(pos, scale, color);

                float hpPct = enemy.Health.CurrentHP / enemy.Health.MaxHP;
                float barWidth = scale * 1.2f;
                var barPos = new Vector3(pos.X - barWidth * 0.5f, pos.Y + scale * 0.8f, pos.Z);
                var barEnd = new Vector3(barPos.X + barWidth, barPos.Y, barPos.Z);
                var barFilled = new Vector3(barPos.X + barWidth * hpPct, barPos.Y, barPos.Z);

                lb.Line(barPos, barEnd, new Color(60, 0, 0, 200));
                lb.Line(barPos, barFilled, new Color(255, 50, 50, 255));
            }
            lb.Flush();
        }

        private void DrawEnemiesGlow(float time)
        {
            var lb = _lineBatch;

            lb.Begin();
            foreach (var enemy in _enemySpawner.ActiveEnemies)
            {
                if (!enemy.IsAlive) continue;

                float glowPulse = 0.85f + 0.15f * MathF.Sin(time * 4f + enemy.EntityId * 1.7f);
                lb.PyramidWires(WarpedPosition(enemy.Position), enemy.Data.Scale.X * 1.15f * glowPulse,
                    WithAlpha(UintToColor(enemy.Data.Color), 40));
            }
            lb.Flush();
        }

        private Vector3 WarpedPosition(Vector3 p) =>
            new(p.X, p.Y + _warpManager.GetWarpOffset(p.X, p.Z), p.Z);

        // Position, colour and radius are computed once and replayed by the solid and glow passes.
        private int CacheProjectiles(float time)
        {
            int count = _projectiles.Count;
            if (count > _projDrawCache.Length)
                _projDrawCache = new ProjectileDrawData[count * 2];
            int cached = 0;

            for (int i = 0; i < count; i++)
            {
                var proj = _projectiles[i];
                if (proj.IsDestroyed) continue;

                var tags = proj.Context.Tags;
                float radius = Math.Clamp(0.12f + proj.Context.Damage / 20f * 0.3f, 0.1f, 0.5f);
                if (tags != ModTags.None)
                    radius *= 0.9f + 0.1f * MathF.Sin(time * 6f + proj.EntityId * 0.3f);

                _projDrawCache[cached++] = new ProjectileDrawData
                {
                    Position = WarpedPosition(proj.Position),
                    Color = GetProjectileColor(tags),
                    Radius = radius
                };
            }

            return cached;
        }

        private const int DiscSegments = 8;
        private static readonly float[] _discCos = new float[DiscSegments + 1];
        private static readonly float[] _discSin = new float[DiscSegments + 1];

        static GameLoop()
        {
            for (int i = 0; i <= DiscSegments; i++)
            {
                float angle = i * MathF.Tau / DiscSegments;
                _discCos[i] = MathF.Cos(angle);
                _discSin[i] = MathF.Sin(angle);
            }
        }

        private void DrawBillboardBatch(int count, float scale, byte alpha)
        {
            if (count == 0) return;

            var forward = Vector3.Normalize(_lastCamera.Target - _lastCamera.Position);
            var right = Vector3.Normalize(Vector3.Cross(forward, _lastCamera.Up));
            var up = Vector3.Normalize(Vector3.Cross(right, forward));

            Rlgl.Begin(0x0004); // GL_TRIANGLES
            for (int i = 0; i < count; i++)
            {
                ref var d = ref _projDrawCache[i];
                float r = d.Radius * scale;
                var p = d.Position;

                Rlgl.Color4ub(d.Color.R, d.Color.G, d.Color.B, alpha);
                var prev = p + right * r;
                for (int s = 1; s <= DiscSegments; s++)
                {
                    var next = p + (right * _discCos[s] + up * _discSin[s]) * r;
                    Rlgl.Vertex3f(p.X, p.Y, p.Z);
                    Rlgl.Vertex3f(prev.X, prev.Y, prev.Z);
                    Rlgl.Vertex3f(next.X, next.Y, next.Z);
                    prev = next;
                }
            }
            Rlgl.End();
        }

        private struct ProjectileDrawData
        {
            public Vector3 Position;
            public Color Color;
            public float Radius;
        }
        private ProjectileDrawData[] _projDrawCache = new ProjectileDrawData[64];

        private void DrawPickups(float time, bool glow)
        {
            foreach (var pickup in _lootDropper.ActivePickups)
            {
                if (pickup.Collected || pickup.Expired) continue;

                var pos = pickup.Position;
                pos.Y += MathF.Sin(time * 3f + pos.X * 2f + pos.Z * 3f) * 0.05f;
                float s = pickup.Scale;
                var color = GetRarityColor(pickup.Rarity);

                if (glow)
                {
                    Raylib.DrawCube(pos, s * 1.4f, s * 1.4f, s * 1.4f, WithAlpha(color, 30));
                }
                else
                {
                    Raylib.DrawCube(pos, s, s, s, color);
                    Raylib.DrawCubeWires(pos, s * 1.1f, s * 1.1f, s * 1.1f, new Color(255, 255, 255, 120));
                }
            }
        }

        private static readonly Color PreviewValidColor = new(0, 255, 100, 255);
        private static readonly Color PreviewInvalidColor = new(255, 50, 50, 255);

        private void DrawPlacementPreview(float time, bool glow)
        {
            if (!_towerPlacement.IsPreviewVisible || _modPanel.IsOpen) return;

            var pos = _towerPlacement.PreviewPosition;
            var drawPos = new Vector3(pos.X, 0.5f + _warpManager.GetWarpOffset(pos.X, pos.Z), pos.Z);
            var color = _towerPlacement.IsPreviewValid ? PreviewValidColor : PreviewInvalidColor;

            if (glow)
            {
                float pulse = 0.8f + 0.2f * MathF.Sin(time * 4f);
                Raylib.DrawCubeWires(drawPos, 1.8f * pulse, 1.2f * pulse, 1.8f * pulse, WithAlpha(color, 35));
            }
            else
            {
                Raylib.DrawCube(drawPos, 1.6f, 1.0f, 1.6f, WithAlpha(color, 80));
                Raylib.DrawCubeWires(drawPos, 1.7f, 1.1f, 1.7f, WithAlpha(color, 180));
            }
        }

        // Below the HUD top bar, whose right-hand side holds the operator status.
        private const int FpsCounterY = 64;

        private void DrawHUD()
        {
            var state = _gameManager.CurrentState;

            _hud.Render(state,
                _waveManager.CurrentWave, _waveManager.TotalWaves,
                _gameStats.TotalKills,
                _objective.CurrentHP, _objective.MaxHP,
                _waveManager.EnemiesRemaining,
                _towerPlacement.PlacedTowers.Count, _towerPlacement.MaxTowers);

            if (_hud.WaveStartRequested && state == GameState.Preparing)
                StartWave();

            // Drawn before ImGui so damage numbers stay under the panels and game-over overlay.
            _damageText.Render(_lastCamera);

            if (_imguiInitialized)
            {
                float dt = Raylib.GetFrameTime();
                rlImGui.Begin(dt);

                if (_modPanel.IsOpen)
                    _modPanel.Render();

                if (state == GameState.GameOver)
                {
                    _gameOverScreen.Render(_waveManager.CurrentWave, _gameStats.TotalKills);

                    if (_gameOverScreen.RestartRequested)
                        ResetGame();
                }

                rlImGui.End();
            }

            Raylib.DrawFPS(Raylib.GetScreenWidth() - 100, (int)(FpsCounterY * Raylib.GetScreenHeight() / 1080f));
        }

        private static Color GetProjectileColor(ModTags tags) => ModTagsUtil.GetColor(tags);

        private static Color GetRarityColor(Rarity rarity) => rarity switch
        {
            Rarity.Common => new Color(200, 200, 200, 255),
            Rarity.Uncommon => new Color(100, 255, 100, 255),
            Rarity.Rare => new Color(100, 150, 255, 255),
            Rarity.Epic => new Color(200, 100, 255, 255),
            _ => new Color(200, 200, 200, 255)
        };

        private static Color UintToColor(uint rgba)
        {
            byte r = (byte)((rgba >> 24) & 0xFF);
            byte g = (byte)((rgba >> 16) & 0xFF);
            byte b = (byte)((rgba >> 8) & 0xFF);
            byte a = (byte)(rgba & 0xFF);
            return new Color(r, g, b, a);
        }
    }
}
