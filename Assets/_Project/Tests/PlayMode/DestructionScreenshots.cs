using System;
using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Kopuk, yıkıntı, oda takımı ve fizik çekimleri (PPP-Screenshots/Yikim); yalnızca PPP_SCREENSHOTS varken.</summary>
    public sealed class DestructionScreenshots : SceneShotBase
    {
        private static bool IsCorridor(FacilityPieceInfo info) => info.Kind == FacilityPieceKind.SideCorridor || info.Kind == FacilityPieceKind.MainCorridor || info.Kind == FacilityPieceKind.FloorCorridor;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator KopukVeYikinti()
        {
            yield return Begin();
            StructureCell cell = BestCell((info, id) => IsCorridor(info), plan => Has(plan, KitPart.Moloz_Yigin) && Has(plan, KitPart.Tavan_Krater_A) && Has(plan, KitPart.Duvar_Krater) ? 1 + plan.Lamps.Count : 0);
            KitPlan own = Planner().Plan(cell);
            TryFind(own, KitPart.Tavan_Krater_A, out KitPlacement crater);
            TryFind(own, KitPart.Duvar_Krater, out KitPlacement wall);
            Vector3 along = AlongOf(cell.Rooms[0]), middle = MiddleOf(cell.Rooms[0]), at = Foot(ToVector(crater.Position), middle);
            if (Vector3.Dot(middle - at, along) < 0f) along = -along;
            Vector3 center = middle + along * Vector3.Dot(at - middle, along);
            yield return Shoot("kopuk-1-tavan", center + along * 4f + Vector3.up * 1.6f, ToVector(crater.Position) + Vector3.down * 0.9f);
            Vector3 hole = ToVector(wall.Position), side = middle + along * Vector3.Dot(hole - middle, along);
            yield return Shoot("kopuk-2-duvar", side + along * 2.5f + Vector3.up * 1.6f + (side - Foot(hole, middle)) * 0.4f, hole);

            cell = BestCell((info, id) => true, plan => Pile(plan, out _) ? 1 + plan.Lamps.Count : 0);
            Pile(Planner().Plan(cell), out Vector3 pile);
            middle = MiddleOf(cell.Rooms[0]);
            along = AlongOf(cell.Rooms[0]);
            if (Vector3.Dot(middle - pile, along) < 0f) along = -along;
            yield return Shoot("yikinti-1-onden", pile + along * 6.5f + Vector3.up * 1.6f, pile + Vector3.up * 1.6f);
            yield return Shoot("yikinti-2-aralik", pile + along * 3.6f + Vector3.up * 2f, pile + Vector3.up * 2.8f);
            yield return Shoot("yikinti-3-arkadan", pile - along * 5.5f + Vector3.up * 1.6f, pile + Vector3.up * 1.6f);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Odalar()
        {
            yield return Begin();
            yield return Room("ameliyathane", KitPart.Ameliyat_Masasi);
            yield return Room("iskence-odasi", KitPart.Baglama_Koltugu);
            yield return Room("kogus", KitPart.Hasta_Yatagi);
            yield return Room("ofis", KitPart.Calisma_Masasi);
            yield return Room("soyunma", KitPart.Metal_Dolap);
            yield return Room("depo", KitPart.Palet);
        }

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator Fizik()
        {
            yield return Begin();
            StructureCell cell = BestCell((info, id) => IsCorridor(info), plan => IsUpturned(plan, out _) ? 1 + plan.Lamps.Count : 0);
            IsUpturned(Planner().Plan(cell), out Vector3 lamp);
            Vector3 along = AlongOf(cell.Rooms[0]), middle = MiddleOf(cell.Rooms[0]), foot = Foot(lamp, middle);
            if (Vector3.Dot(middle - foot, along) < 0f) along = -along;
            Vector3 center = middle + along * Vector3.Dot(foot - middle, along);
            streamer.Props.IsNudging = false;
            yield return Shoot("projektor-devrik", center + along * 5f + Vector3.up * 1.6f, foot + Vector3.up * 1.6f);
            streamer.Props.IsNudging = true;

            GrowthPiece piece = Find(p => p.Shape is StairwellGrowthShape s && s.Flights >= 6 && s.Width != s.Length);
            Stairwell well = piece.CreateStairwell();
            int level = well.Flights - 2;
            Vector3 eye = In(well, 14f, 32f, well.LandingY(level) + 26), look = In(well, well.Length * 0.6f, 32f, well.LandingY(level) + 50);
            yield return LookFrom(eye, look);
            streamer.Props.Events.IsForced = true;
            streamer.Props.Events.Forget();
            for (float until = Time.time + 25f; Time.time < until && streamer.Props.Events.Count == 0;) yield return null;
            Assert.Greater(streamer.Props.Events.Count, 0, "olay olmadı");
            for (int i = 1; i <= 3; i++)
            {
                Vector3 at = streamer.Props.Events.Last.Position;
                shot.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye));
                Save($"merdiven-{i}");
                TestContext.WriteLine($"  {streamer.Props.Events.Last.Part} {at}");
                for (float until = Time.time + 0.5f; Time.time < until;) yield return null;
            }
        }

        private IEnumerator Room(string name, KitPart part)
        {
            StructureCell cell = BestCell((info, id) => info.Kind == FacilityPieceKind.Room || info.Kind == FacilityPieceKind.Support, plan => Has(plan, part) ? plan.Placements.Count : 0);
            PrismRoom room = cell.Rooms[0];
            Vector3 middle = MiddleOf(room), corner = new Vector3(room.HalfWidth / 16f - 0.7f, 0f, room.HalfDepth / 16f - 0.7f), best = middle;
            KitPlan plan = Planner().Plan(cell);

            // Eşyaya en uzak köşeden.
            float clear = -1f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 at = middle + new Vector3((i & 1) == 0 ? corner.x : -corner.x, 1.65f, (i & 2) == 0 ? corner.z : -corner.z);
                float near = 99f;
                foreach (KitPlacement p in plan.Placements) if (p.Position.Y < middle.y + 1f) near = Mathf.Min(near, Vector3.Distance(Foot(ToVector(p.Position), middle), Foot(at, middle)));
                if (near > clear) (clear, best) = (near, at);
            }

            yield return Shoot(name, best, middle + Vector3.up * 0.8f);
        }

        private IEnumerator Begin()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Yikim");
        }

        private static Vector3 Foot(Vector3 at, Vector3 middle) => new Vector3(at.x, middle.y, at.z);

        private static bool Pile(KitPlan plan, out Vector3 at)
        {
            bool found = TryFind(plan, KitPart.Cokme_5x4, out KitPlacement p) || TryFind(plan, KitPart.Cokme_4x3, out p) || TryFind(plan, KitPart.Cokme_3x3, out p);
            at = found ? ToVector(p.Position) : default;
            return found;
        }

        private static bool IsUpturned(KitPlan plan, out Vector3 at)
        {
            foreach (KitLamp lamp in plan.Lamps)
            {
                if (lamp.Kind != KitLampKind.Projector || lamp.Facing.Y < 0.5 || lamp.State != KitLampState.Lit) continue;
                at = ToVector(lamp.Position);
                return true;
            }

            at = default;
            return false;
        }
    }
}
