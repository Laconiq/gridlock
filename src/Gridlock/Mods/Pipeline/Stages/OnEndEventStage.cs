namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class OnEndEventStage : EventStage
    {
        public override StagePhase Phase => StagePhase.OnExpire;

        protected override bool FromImpact => false;

        protected override bool ShouldFire(ref ModContext ctx) => true;
    }
}
