using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Structures;
using static ProjectProceduralPlaytime.Core.Sites.SiteRules;

namespace ProjectProceduralPlaytime.Core.Sites.Layers
{
    /// <summary>
    /// İskeletin sahanlık kapıları (M8): şaft boyunca dikeyde yaklaşık her aralıkta bir kapı (dev şaftta
    /// GiantShaftDoorSpacingMeters, ortada MediumShaftDoorSpacingMeters), yalnızca 4 ana yöne. Kapıların arkası
    /// boştur (çözülmemiş soket): karar oyuncu kapıyı açmaya çalışınca verilir. Trunk ya da spawn kapısına çok
    /// yakın, bölüm/kenarı dolu ya da rampanın sığdıramadığı kapı atlanır: aralık açılır, eğim gevşetilmez.
    /// </summary>
    public sealed class LandingLayer : SiteLayer
    {
        public const string LayerId = "landings";

        // Kapı ile bölüm üst sınırı arasındaki pay (Shaft'ın kapı payı 39'un 0.25 m'ye yuvarlanmışı).
        private const int DoorClearance = 40;

        // Her kapının yükseklik oynaması: ±2 m, 1 m adımlı (aralık en az 7 m kalsın).
        private const int JitterSteps = 5;
        private const int JitterStep = 16;

        private const int DrawPhase = 1;
        private const int DrawDirection = 2;
        private const int DrawJitter = 100;

        public override string Id => LayerId;

        /// <summary>Trunk (10) ve spawn (20) kapılarından sonra: onlara yer bırakır.</summary>
        public override int Order => 30;

        public override int Channel => (int)HashChannel.SkeletonDoors;

        protected override void Plan(SiteContext context)
        {
            ShaftShape shape = context.Shape;
            List<RampPortal> portals = context.Portals;
            int fixedCount = portals.Count;
            int spacing = (shape.Size == ShaftSize.Giant
                ? context.Settings.GiantShaftDoorSpacingMeters
                : context.Settings.MediumShaftDoorSpacingMeters) * StructureUnits.PerMeter;

            ulong hash = context.LayerHash(this);
            int top = Coordinates.WorldMath.FloorDiv(shape.MaxPortalY, Socket.Grid) * Socket.Grid;
            int y = top - SiteRandom.Pick(hash, DrawPhase, spacing / StructureUnits.PerMeter) * StructureUnits.PerMeter;
            int direction = SiteRandom.Pick(hash, DrawDirection, 4);
            var used = new HashSet<int>();
            foreach (RampPortal p in portals) used.Add(CellPortal.SlotOf(shape.SectionOf(p.Y), p.Edge));

            for (int k = 0; y >= shape.MinPortalY; k++, y -= spacing)
            {
                int candidate = y + (SiteRandom.Pick(hash, DrawJitter + k, JitterSteps) - JitterSteps / 2) * JitterStep;
                candidate = Math.Max(shape.MinPortalY, Math.Min(top, candidate));
                candidate = Coordinates.WorldMath.FloorDiv(candidate, Socket.Grid) * Socket.Grid;

                // Kapı bölüm sınırına taşmasın: taşarsa sınırın altına iner.
                int section = shape.SectionOf(candidate);
                if (candidate + DoorClearance > shape.SectionTop(section))
                {
                    candidate = Coordinates.WorldMath.FloorDiv(shape.SectionTop(section) - DoorClearance, Socket.Grid) * Socket.Grid;
                }

                if (candidate < shape.MinPortalY || candidate < shape.SectionBottom(section) || TooClose(portals, candidate)) continue;

                // Sıradaki ana yön; o bölümde o kenar doluysa sonraki ana yön.
                for (int turn = 0; turn < 4; turn++)
                {
                    int edge = shape.DoorEdge(2 * ((direction + k + turn) % 4));
                    if (!used.Add(CellPortal.SlotOf(section, edge))) continue;

                    portals.Add(new RampPortal(edge, candidate));
                    break;
                }
            }

            // Rampa hepsine uğrayamıyorsa önce her ikinci, sonra bütün sahanlık kapıları kalkar.
            if (portals.Count == fixedCount || Plannable(shape, portals)) return;

            var landings = portals.GetRange(fixedCount, portals.Count - fixedCount);
            portals.RemoveRange(fixedCount, landings.Count);
            for (int i = 0; i < landings.Count; i += 2) portals.Add(landings[i]);
            if (Plannable(shape, portals)) return;

            portals.RemoveRange(fixedCount, portals.Count - fixedCount);
        }

        private static bool TooClose(List<RampPortal> portals, int y)
        {
            foreach (RampPortal p in portals)
            {
                if (Math.Abs(p.Y - y) < MinPortalSpacing) return true;
            }

            return false;
        }

        private static bool Plannable(in ShaftShape shape, List<RampPortal> portals) =>
            RampPlanner.TryPlan(SpecFor(shape, portals), portals, new List<RampSegment>(), out _);
    }
}
