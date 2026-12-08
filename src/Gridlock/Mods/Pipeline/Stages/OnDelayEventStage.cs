namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class OnDelayEventStage : EventStage
    {
        public float Delay = 0.5f;

        public override StagePhase Phase => StagePhase.OnUpdate;

        protected override bool FromImpact => false;

        protected override bool ShouldFire(ref ModContext ctx)
        {
            if (ctx.DelayFired || ctx.Lifetime < Delay) return false;
            ctx.DelayFired = true;
            ctx.Consumed = true;
            return true;
        }
    }
}
