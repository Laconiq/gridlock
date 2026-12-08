namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class OnPulseEventStage : EventStage
    {
        public float Interval = 0.3f;

        public override StagePhase Phase => StagePhase.OnUpdate;

        protected override bool FromImpact => false;

        protected override bool ShouldFire(ref ModContext ctx)
        {
            ctx.PulseTimer += ctx.DeltaTime;
            if (ctx.PulseTimer < Interval) return false;
            ctx.PulseTimer -= Interval;
            return true;
        }
    }
}
