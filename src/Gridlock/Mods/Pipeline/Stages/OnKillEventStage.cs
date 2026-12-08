namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class OnKillEventStage : EventStage
    {
        public override StagePhase Phase => StagePhase.PostHit;

        protected override bool ShouldFire(ref ModContext ctx) => ctx.KilledThisHit;
    }
}
