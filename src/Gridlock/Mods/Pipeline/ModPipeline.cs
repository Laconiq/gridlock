using System.Collections.Generic;

namespace Gridlock.Mods.Pipeline
{
    public sealed class ModPipeline
    {
        private readonly List<(IModStage stage, ModTags tag)> _allStages = new();
        private readonly Dictionary<StagePhase, List<IModStage>> _byPhase = new();
        private ModTags _accumulatedTags;

        public ModTags AccumulatedTags => _accumulatedTags;

        public void AddStage(IModStage stage, ModTags tag)
        {
            _allStages.Add((stage, tag));
            _accumulatedTags |= tag;
            RebuildPhaseMap();
        }

        public void RunPhase(StagePhase phase, ref ModContext ctx)
        {
            if (!_byPhase.TryGetValue(phase, out var stages))
                return;

            for (int i = 0; i < stages.Count; i++)
                stages[i].Execute(ref ctx);
        }

        // Stages hold no per-projectile state, so a derived pipeline shares the stage instances.
        public ModPipeline WithoutPhase(StagePhase phase)
        {
            var result = new ModPipeline();
            foreach (var (stage, tag) in _allStages)
            {
                if (stage.Phase == phase) continue;
                result._allStages.Add((stage, tag));
                result._accumulatedTags |= tag;
            }
            result.RebuildPhaseMap();
            return result;
        }

        private void RebuildPhaseMap()
        {
            _byPhase.Clear();
            foreach (var (stage, _) in _allStages)
            {
                if (!_byPhase.TryGetValue(stage.Phase, out var list))
                {
                    list = new List<IModStage>();
                    _byPhase[stage.Phase] = list;
                }
                list.Add(stage);
            }
        }
    }
}
