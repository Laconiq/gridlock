namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class OnHitEventStage : EventStage
    {
        public override StagePhase Phase => StagePhase.OnHit;

        protected override bool ShouldFire(ref ModContext ctx) => true;
    }
}
