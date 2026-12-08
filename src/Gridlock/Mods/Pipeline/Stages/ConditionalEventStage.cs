using Gridlock.Combat;

namespace Gridlock.Mods.Pipeline.Stages
{
    public sealed class ConditionalEventStage : EventStage
    {
        private const float LowHpThreshold = 0.3f;

        public ModType ConditionType;

        public override StagePhase Phase => StagePhase.OnHit;

        protected override bool ShouldFire(ref ModContext ctx)
        {
            var hit = ctx.HitTarget;
            if (hit == null) return false;

            return ConditionType switch
            {
                ModType.IfBurning => hit.StatusEffects?.HasEffectOfType(StatusEffectType.DamageOverTime) ?? false,
                ModType.IfFrozen => hit.StatusEffects?.HasEffectOfType(StatusEffectType.Slow) ?? false,
                ModType.IfLow => hit.MaxHP > 0f && hit.CurrentHP / hit.MaxHP < LowHpThreshold,
                _ => false
            };
        }
    }
}
