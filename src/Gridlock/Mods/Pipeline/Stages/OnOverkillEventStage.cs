namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class OnOverkillEventStage : EventStage
    {
        public override StagePhase Phase => StagePhase.PostHit;

        protected override bool ShouldFire(ref ModContext ctx) => ctx.OverkillAmount > 0f;
    }
}
