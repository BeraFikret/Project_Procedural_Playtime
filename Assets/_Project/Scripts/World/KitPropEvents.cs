using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// "Az önce biri geçti" (DESIGN.md bölüm 23): ilk kez girilen merdivende, şaftta ve gizli koridorlarda arada bir, ileride
    /// tek bir eşya itilir. Aynı yerde bir kez; iki olay arası en az 90 sn; takipçinin izleriyle aynı saati paylaşır (TraceClock). Yalnızca görüntü ve fizik.
    /// </summary>
    internal sealed class KitPropEvents
    {
        public const float Cooldown = 90f, Near = 8f, Far = 18f;
        private const int StairPercent = 35, ShaftPercent = 25, CorridorPercent = 6;
        private const float GiveUp = 30f;
        private static readonly KitPart[] Dropped = { KitPart.Koli, KitPart.Kova, KitPart.Varil, KitPart.Gaz_Tupu, KitPart.Sandalye };

        private readonly KitPropSet props;
        private readonly KitViewSet kit;
        private readonly ulong seed;
        private readonly TraceClock clock;
        private readonly HashSet<ulong> visited = new HashSet<ulong>();
        private readonly List<KitProp> candidates = new List<KitProp>(64);
        private StructureCell pending;
        private float giveUpAt, readyAt;

        public KitPropEvents(KitPropSet props, KitViewSet kit, int seed, TraceClock clock)
        {
            this.clock = clock;
            this.props = props;
            this.kit = kit;
            this.seed = (ulong)(uint)seed;
        }

        public int Count { get; private set; }

        /// <summary>Son olayın eşyası.</summary>
        public KitProp Last { get; private set; }

        /// <summary>Testler ve çekimler: her uygun yerde olur, ara beklenmez.</summary>
        internal bool IsForced { get; set; }

        /// <summary>Gezilen yerleri unutur (çekimler).</summary>
        internal void Forget() => visited.Clear();

        public void Tick(Vector3 target, Vector3 forward, StructureCell cell)
        {
            if (cell != null && (pending == null || pending.Id != cell.Id))
            {
                pending = null;
                if (visited.Add(cell.Id) && (IsForced || Time.time >= readyAt && clock.IsFree) && IsChosen(cell))
                {
                    pending = cell;
                    giveUpAt = Time.time + GiveUp;
                }
            }

            if (pending == null) return;
            if (Time.time > giveUpAt || !IsForced && !clock.IsFree) pending = null;
            else if (TryStart(target, forward))
            {
                readyAt = Time.time + Cooldown;
                clock.Mark();
                pending = null;
                Count++;
            }
        }

        private bool IsChosen(StructureCell cell)
        {
            int percent = cell.Kind == CellKind.Stairwell ? StairPercent : cell.Kind == CellKind.Shaft ? ShaftPercent : 0;
            if (percent == 0)
            {
                KitCellContext context = kit.History.ContextOf(cell);
                string area = context.Piece.AreaId;
                if (context.Coverage == KitCoverage.Corridor && (area == FacilityCatalog.Gizli || area == FacilityCatalog.EskiTesis)) percent = CorridorPercent;
            }

            return percent > 0 && (IsForced || WorldHash.Mix64(cell.Id ^ seed * 0x9E3779B97F4A7C15UL) % 100UL < (ulong)percent);
        }

        private bool TryStart(Vector3 target, Vector3 forward)
        {
            if (!props.IsBuilt(pending.Id)) return false;

            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            return pending.Kind == CellKind.Stairwell ? TryStairs(target, forward) : pending.Kind == CellKind.Shaft ? TryShaft(target, forward) : TryCorridor(target, forward);
        }

        // Koridorda ileride duran bir eşya, koridoru enine savrulur.
        private bool TryCorridor(Vector3 target, Vector3 forward)
        {
            candidates.Clear();
            kit.CollectProps(candidates, target, Far);
            for (int i = 0; i < candidates.Count; i++)
            {
                KitProp prop = candidates[i];
                Vector3 way = prop.Position - target;
                if (Mathf.Abs(way.y) > 3f || way.magnitude < Near || Vector3.Dot(way.normalized, forward) < 0.8f || !IsSeen(target, prop.Position + Vector3.up * 0.8f)) continue;

                Vector3 across = Vector3.Cross(Vector3.up, forward) * (props.Next() < 0.5f ? -1f : 1f);
                if (!props.TryShove(prop, (across + forward * (props.Next() - 0.3f)).normalized * Speed())) continue;
                Last = prop;
                return true;
            }

            return false;
        }

        // Merdivende yukarıdaki bir basamakta beliren eşya oyuncuya doğru, aşağı yuvarlanır.
        private bool TryStairs(Vector3 target, Vector3 forward)
        {
            Bounds cell = BoundsOf(pending);
            for (int i = 0; i < 12; i++)
            {
                var from = new Vector3(Mathf.Lerp(cell.min.x + 0.8f, cell.max.x - 0.8f, props.Next()), target.y + Mathf.Lerp(0.5f, 6f, props.Next()), Mathf.Lerp(cell.min.z + 0.8f, cell.max.z - 0.8f, props.Next()));
                if (from.y > cell.max.y - 0.5f || !Physics.Raycast(from, Vector3.down, out RaycastHit floor, 3.5f, ~0, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.7f) continue;

                // Merdiven boşluğu dardır: uzaklık yürüyüşe değil düz çizgiye göre daha yakın olabilir.
                Vector3 at = floor.point + Vector3.up * 0.7f;
                float distance = Vector3.Distance(at, target);
                if (distance < Near * 0.5f || distance > Far || Physics.CheckSphere(at, 0.5f) || !IsSeen(target, at)) continue;

                // Eğimin aşağı yönü; düz sahanlıkta oyuncuya doğru.
                Vector3 down = new Vector3(floor.normal.x, 0f, floor.normal.z), push = down.sqrMagnitude > 0.01f ? down.normalized : Flat(target - at);
                return Drop(at, push);
            }

            return false;
        }

        // Şaftta yukarıdan bir eşya düşer: oyuncunun önünde, boşlukta.
        private bool TryShaft(Vector3 target, Vector3 forward)
        {
            for (int i = 0; i < 8; i++)
            {
                float angle = (props.Next() - 0.5f) * 1.6f;
                Vector3 way = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f) * forward;
                Vector3 at = target + way * Mathf.Lerp(4f, 9f, props.Next()) + Vector3.up * Mathf.Lerp(7f, 14f, props.Next());
                if (!BoundsOf(pending).Contains(at) || Vector3.Distance(at, target) > Far || Physics.CheckSphere(at, 0.8f)) continue;
                if (Physics.Raycast(at, Vector3.down, 25f) || !IsSeen(target, at + Vector3.down * 3f)) continue;
                return Drop(at, Vector3.Cross(Vector3.up, way));
            }

            return false;
        }

        private bool Drop(Vector3 at, Vector3 direction)
        {
            KitPart part = Dropped[(int)(props.Next() * Dropped.Length) % Dropped.Length];

            // Silindirler yan yatık başlar: yuvarlansın.
            Quaternion turn = Quaternion.LookRotation(Flat(direction)) * (part == KitPart.Varil || part == KitPart.Gaz_Tupu ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.identity);
            KitProp prop = props.AddExtra(part, pending.Id, Matrix4x4.TRS(at, turn, Vector3.one));
            Last = prop;
            return props.TryShove(prop, Flat(direction) * Speed());
        }

        private float Speed() => Mathf.Lerp(2f, 3.5f, props.Next());

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.001f ? v.normalized : Vector3.forward;
        }

        private static Bounds BoundsOf(StructureCell cell)
        {
            var b = new Bounds();
            b.SetMinMax(KitCellView.ToVector(cell.Bounds.Min), KitCellView.ToVector(cell.Bounds.Max));
            return b;
        }

        private static bool IsSeen(Vector3 target, Vector3 at)
        {
            Vector3 eye = target + Vector3.up * 0.6f, way = at - eye;
            return !Physics.Raycast(eye + way.normalized * 0.7f, way.normalized, way.magnitude - 1.5f, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
