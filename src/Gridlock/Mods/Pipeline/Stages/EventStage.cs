using System.Numerics;

namespace Gridlock.Mods.Pipeline.Stages
{
    public abstract class EventStage : IModStage
    {
        public ModPipeline? SubPipeline;
        public float DamageScale = 0.6f;

        public abstract StagePhase Phase { get; }

        // Impact events scatter their child away from the parent's heading and hand it the enemy
        // that was just hit; flight events keep the parent's heading and current target.
        protected virtual bool FromImpact => true;

        protected abstract bool ShouldFire(ref ModContext ctx);

        public void Execute(ref ModContext ctx)
        {
            if (SubPipeline == null || !ShouldFire(ref ctx)) return;

            ctx.SpawnRequests.Add(new SpawnRequest
            {
                Origin = new Vector3(ctx.Position.X, 0.5f, ctx.Position.Z),
                Direction = FromImpact ? SpawnRequest.RandomDirectionExcluding(ctx.Direction) : ctx.Direction,
                Pipeline = SubPipeline,
                DamageScale = DamageScale,
                Target = FromImpact ? ctx.HitTarget ?? ctx.Target : ctx.ValidTarget
            });
        }
    }
}
