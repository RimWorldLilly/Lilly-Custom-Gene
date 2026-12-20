using Verse;

namespace Lilly.CustomGene.Settings
{
    public sealed class StartingPawnXenotypeRaceRule : IExposable
    {
        public string RaceDefName;
        public bool UseReplacement;
        public string ReplacementXenotypeDefName;

        public StartingPawnXenotypeRaceRule() { }
        public StartingPawnXenotypeRaceRule(string raceDefName) { RaceDefName = raceDefName; }

        public void ExposeData()
        {
            Scribe_Values.Look(ref RaceDefName, "raceDefName");
            Scribe_Values.Look(ref UseReplacement, "useReplacement", false);
            Scribe_Values.Look(ref ReplacementXenotypeDefName, "replacementXenotypeDefName");
        }

        public StartingPawnXenotypeRaceRule Clone()
        {
            return new StartingPawnXenotypeRaceRule(RaceDefName)
            {
                UseReplacement = UseReplacement,
                ReplacementXenotypeDefName = ReplacementXenotypeDefName
            };
        }
    }
}
