using System;
using ProjectProceduralPlaytime.Core.Generation;

namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>
    /// Bir siteyi üretir: saf fonksiyon (seed, site hücresi, dünya tanımı). Tanımdaki katmanları üç aşamada
    /// (Plan → Connect → Build) Order sırasıyla çalıştırır; hiçbir katmanı adıyla bilmez. Bkz. DESIGN.md, Motor.
    /// </summary>
    public static class SiteGenerator
    {
        private static readonly SiteStage[] Stages = { SiteStage.Plan, SiteStage.Connect, SiteStage.Build };

        public static Site Generate(int worldSeed, WorldSettings settings, SiteCoord coord, WorldDefinition definition = null)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            definition = definition ?? WorldDefinition.Default;
            var context = new SiteContext(worldSeed, settings, coord);
            foreach (SiteStage stage in Stages)
            {
                context.Stage = stage;
                for (int i = 0; i < definition.Layers.Count; i++) definition.Layers[i].Generate(context);

                // Şaft Connect'te kurulur; kuran katman yoksa sonraki aşama anlamsızdır.
                if (stage == SiteStage.Connect && !context.HasShaft)
                {
                    throw new InvalidOperationException($"{coord}: dünya tanımında şaftı kuran katman yok.");
                }
            }

            if (!context.HasShaftCell) throw new InvalidOperationException($"{coord}: dünya tanımında şaft hücresini kuran katman yok.");

            bool hasParent = SiteTree.TryGetParent(worldSeed, coord, out SiteDirection parent);
            return new Site(coord, context.Shape, context.Shaft, context.ShaftCell, hasParent, parent, context.Links.ToArray(),
                context.Chambers.ToArray(), context.Stairwells.ToArray(), context.Trunks.ToArray(), context.Cells.ToArray(),
                context.LabEntrances.ToArray(), context.LabStats, context.Modules.ToArray());
        }
    }
}
