using Lilly.CustomGene;
using Lilly.CustomGene.Settings;
using RimWorld;
using System;
using Verse;

namespace Lilly.CustomGene.Gene
{
    /// <summary>
    /// Activates the custom gene's permanent mood thought only while its Mod Option is enabled.
    /// Gene ownership and gene activation are already checked by ThoughtUtility through requiredGenes.
    /// </summary>
    public sealed class ThoughtWorker_CustomGeneMood : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            CustomGeneSettings settings = LillyCustomGeneMod.Instance?.Settings;
            if (settings == null || !settings.MoodEffectEnabled
                || Math.Abs(settings.MoodEffectValue) < 0.000001f)
                return ThoughtState.Inactive;

            return ThoughtState.ActiveAtStage(0);
        }
    }
}