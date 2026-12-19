using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace Lilly.CustomGene.Settings
{
    /// <summary>
    /// Per-FixedPawnDef gene customization. Def references are stored by DefName so
    /// settings remain safe when optional mods are temporarily unavailable.
    /// </summary>
    public sealed class FixedPawnGeneSetting : IExposable
    {
        public string FixedPawnDefName;
        public bool OverrideXenotype;
        public bool RestoreOriginalXenotype;
        public string XenotypeDefName;
        public List<string> GeneDefNames = new List<string>();

        public FixedPawnGeneSetting()
        {
        }

        public FixedPawnGeneSetting(string fixedPawnDefName)
        {
            FixedPawnDefName = fixedPawnDefName;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref FixedPawnDefName, "fixedPawnDefName");
            Scribe_Values.Look(ref OverrideXenotype, "overrideXenotype", false);
            Scribe_Values.Look(ref RestoreOriginalXenotype, "restoreOriginalXenotype", false);
            Scribe_Values.Look(ref XenotypeDefName, "xenotypeDefName");
            Scribe_Collections.Look(ref GeneDefNames, "geneDefNames", LookMode.Value);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                GeneDefNames = (GeneDefNames ?? new List<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
            }
        }

        public FixedPawnGeneSetting Clone()
        {
            return new FixedPawnGeneSetting(FixedPawnDefName)
            {
                OverrideXenotype = OverrideXenotype,
                RestoreOriginalXenotype = RestoreOriginalXenotype,
                XenotypeDefName = XenotypeDefName,
                GeneDefNames = GeneDefNames?.Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.Ordinal).ToList() ?? new List<string>()
            };
        }
    }
}