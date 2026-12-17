using Lilly.CustomGene.Gene;
using Verse;

namespace Lilly.CustomGene
{
    public sealed class CustomGeneGameComponent : GameComponent
    {
        private int nextScanTick;

        public CustomGeneGameComponent(Game game)
        {
        }

        public override void LoadedGame()
        {
            nextScanTick = 0;
        }

        public override void StartedNewGame()
        {
            nextScanTick = 0;
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager == null || Find.TickManager.TicksGame < nextScanTick)
                return;

            nextScanTick = Find.TickManager.TicksGame + 250;
            GeneDefConfigurator.ApplyToExistingPawns();
        }
    }
}
