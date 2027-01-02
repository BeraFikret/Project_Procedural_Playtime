using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Nav;
using ProjectProceduralPlaytime.Core.Sites.Layers;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Takipçinin izleri (DESIGN.md bölüm 24). Hepsi var olan sistemlerin kapılarından geçer: sensörlü lamba, kapı
    /// isteği, lamba titremesi, eşya itişi, eşyanın duruşu. Try olmazsa nedenini döner (hata ayıklama). Kayda yazmaz,
    /// kapı kilitlemez, çözülmemiş kapıya dokunmaz.
    /// </summary>
    internal sealed class StalkerTraces
    {
        public const float DoorFromPlayer = 8f, LampRange = 6f, HiddenSeconds = 20f;
        public const int MaxLamps = 3;

        /// <summary>Try: iş bölündü, aynı tür sonraki karede yeniden denenmeli.</summary>
        public const string Preparing = "hazırlanıyor";
        private const float SensorFromPlayer = 20f, SensorSeconds = 6f, LampFromPlayer = 6f, PropRange = 3f, PropFromPlayer = 6f, PropMost = 40f;
        private const float DoorLeast = 1f, DoorMost = 10f, SeenRange = 15f, ScanEvery = 0.5f;
        private const float Wall = 0.25f, MoveLeast = 1f, MoveMost = 3f, Gap = 0.05f;
        private const int MoveTries = 12, MaxSeenChairs = 64;

        private readonly ChunkStreamer3D streamer;
        private readonly NavGraphBuilder nav;
        private StalkerBrain brain;
        private StalkerBrain sensorBrain;
        private readonly TraceClock clock;
        private readonly ulong seed;
        private readonly float[] phases = new float[MaxLamps];
        private readonly List<KitProp> props = new List<KitProp>(64);
        private readonly List<Chair> chairs = new List<Chair>(MaxSeenChairs);
        private readonly HashSet<ulong> moved = new HashSet<ulong>();
        private readonly List<FloorBox> boxes = new List<FloorBox>(64);
        private readonly List<FloorPoint> fronts = new List<FloorPoint>(8);
        private readonly FloorPlan floor = new FloorPlan();
        private FloorBox roomInner;
        private float roomGround;
        private KitProp preparedChair;
        private ulong counter, sensorCell;
        private float sensorUntil, nextScan;

        private struct Chair
        {
            public KitProp Prop;
            public float SeenAt;
        }

        public StalkerTraces(ChunkStreamer3D streamer, NavGraphBuilder nav, TraceClock clock, int worldSeed)
        {
            this.streamer = streamer;
            this.nav = nav;
            this.clock = clock;
            seed = WorldHash.Mix64((ulong)(uint)worldSeed ^ 0x495AUL);
        }

        /// <summary>Son izin yeri (testler).</summary>
        public Vector3 LastPosition { get; private set; }

        /// <summary>Son kapatılan kapı ve son yer değiştiren eşya (testler).</summary>
        public ulong LastDoorId { get; private set; }
        public KitProp LastMoved { get; private set; }
        public Vector3 LastMovedFrom { get; private set; }

        /// <summary>Süren izler: yanından geçilen sensör dilimleri; oyuncunun gördüğü sandalyelerin defteri.</summary>
        public void Tick(in StalkerView view)
        {
            KitViewSet kit = streamer.KitViews;
            if (sensorCell != 0UL)
            {
                if (clock.Now > sensorUntil || !sensorBrain.IsActive || sensorBrain.Cell != sensorCell || sensorBrain.IsPaused) sensorCell = 0UL;
                else if (Vector3.Distance(sensorBrain.Position, view.Position) >= SensorFromPlayer) kit.TryTouchSensor(sensorCell, sensorBrain.Position, false);
            }

            if (clock.Now < nextScan) return;

            nextScan = clock.Now + ScanEvery;
            for (int i = 0; i < chairs.Count; i++)
            {
                if (!kit.IsShown(chairs[i].Prop.CellId)) continue;
                Chair chair = chairs[i];
                chair.SeenAt = clock.Now;
                chairs[i] = chair;
            }

            if (chairs.Count >= MaxSeenChairs) return;
            props.Clear();
            kit.CollectProps(props, view.Position, SeenRange);
            for (int i = 0; i < props.Count && chairs.Count < MaxSeenChairs; i++)
            {
                KitProp prop = props[i];
                if (prop.Part != KitPart.Sandalye && prop.Part != KitPart.Tekerlekli_Sandalye || moved.Contains(prop.Id) || IsKnown(prop)) continue;
                if (Vector3.Dot(prop.Position - view.Position, view.Forward) <= 0f) continue;
                chairs.Add(new Chair { Prop = prop, SeenAt = clock.Now });
            }
        }

        private bool IsKnown(KitProp prop)
        {
            for (int i = 0; i < chairs.Count; i++) if (chairs[i].Prop == prop) return true;
            return false;
        }

        /// <summary>
        /// Oyun başında bir kez: iz yollarını etkisiz girdilerle çalıştırır (yöntemler o an derlenir), ilk izin karesi uzamasın.
        /// </summary>
        public void Warm(StalkerBrain any)
        {
            brain = any;
            var nowhere = new Vector3(0f, -1e5f, 0f);
            var view = new StalkerView { Position = nowhere, Forward = Vector3.forward };
            KitViewSet kit = streamer.KitViews;
            TrySensor(view);
            TryDoor(view);
            TryMove();
            kit.TryTouchSensor(0UL, nowhere, true);
            kit.CollectProps(props, nowhere, 1f);
            kit.TryGetProps(0UL, out _, out _);
            streamer.Outage.BeginShiver(phases, kit.CollectLamps(nowhere, 1f, nowhere, 0f, phases), 0f, 0f);
            streamer.Growth.Ledger.TryGetCell(0UL, out _);
            streamer.GetDoorState(default);
            streamer.RequestClose(default, ChunkStreamer3D.StalkerRequester);
            var ghost = new KitProp(0UL, KitPart.Sandalye, 0UL, Matrix4x4.identity);
            PrepareRoom(ghost);
            kit.OnPropChanged(ghost);
            fronts.Add(new FloorPoint(0.7, 0.7));
            fronts.Add(new FloorPoint(3, 3));
            boxes.Add(new FloorBox(1, 1, 2, 2));
            floor.Connects(new FloorBox(0, 0, 4, 4), boxes, fronts, 0.5);
            FindPlace(new FloorBox(0, 0, 4, 4), new Vector3(3f, 0f, 1f), 0f, 0.4f, out _);
        }

        /// <summary>by'nin izini bırakır; olmazsa nedeni, olursa null.</summary>
        public string Try(StalkerTraceKind kind, in StalkerView view, StalkerBrain by)
        {
            brain = by;
            if (!brain.IsActive || !brain.IsPlaced) return "takipçi daha yerleşmedi";
            if (brain.IsPaused) return "takipçi bekliyor";

            switch (kind)
            {
                case StalkerTraceKind.Sensor: return TrySensor(view);
                case StalkerTraceKind.Door: return TryDoor(view);
                case StalkerTraceKind.Lamp: return TryLamps(view);
                case StalkerTraceKind.Prop: return TryProp(view);
                case StalkerTraceKind.Move: return TryMove();
                default: return "iz yok";
            }
        }

        private string TrySensor(in StalkerView view)
        {
            if (Vector3.Distance(brain.Position, view.Position) < SensorFromPlayer) return "oyuncu yakın";
            if (!streamer.KitViews.TryTouchSensor(brain.Cell, brain.Position, true)) return "görünen sensörlü koridorda değil";

            sensorBrain = brain;
            sensorCell = brain.Cell;
            sensorUntil = clock.Now + SensorSeconds;
            LastPosition = brain.Position;
            return null;
        }

        private string TryDoor(in StalkerView view)
        {
            if (brain.PassedDoor < 0 || brain.SinceDoor < DoorLeast || brain.SinceDoor > DoorMost) return "yeni geçtiği kapı yok";
            if (!nav.TryGetDoor(brain.PassedDoor, out NavDoor door)) return "kapı ağda yok";

            Vector3 at = StalkerBrain.ToVector(nav.Graph.PositionOf(door.Node));
            if (Vector3.Distance(at, view.Position) <= DoorFromPlayer) return "kapı oyuncuya yakın";

            StructureCell owner = FacilityEntranceLayer.Hall;
            if (door.Cell != owner.Id && !streamer.Growth.Ledger.TryGetCell(door.Cell, out owner)) return "kapının hücresi hazır değil";
            if (owner.IndexOfSlot(door.Slot) < 0) return "kapı bulunamadı";

            var address = new DoorAddress(owner, door.Slot);
            if (streamer.GetDoorState(address) != DoorState.Open) return "geçtiği kapı açık değil";
            if (streamer.RequestClose(address, ChunkStreamer3D.StalkerRequester) != DoorRequestResult.Started) return "kapı kapanamadı";

            LastDoorId = door.DoorId;
            LastPosition = at;
            return null;
        }

        private string TryLamps(in StalkerView view)
        {
            LampOutage outage = streamer.Outage;
            if (outage.IsActive || outage.HasSmall) return "elektrik olayı sürüyor";

            int count = streamer.KitViews.CollectLamps(brain.Position, LampRange, view.Position, LampFromPlayer, phases);
            if (count == 0) return "yakınında görünen yanan lamba yok";

            outage.BeginShiver(phases, count, Time.time, Mathf.Lerp(0.5f, 2f, Unit()));
            LastPosition = brain.Position;
            return null;
        }

        private string TryProp(in StalkerView view)
        {
            props.Clear();
            streamer.KitViews.CollectProps(props, brain.Position, PropRange);
            for (int i = 0; i < props.Count; i++)
            {
                KitProp prop = props[i];
                float distance = Vector3.Distance(prop.Position, view.Position);
                if (distance < PropFromPlayer || distance > PropMost) continue;
                if (!streamer.Props.TryShove(prop, brain.Heading * Mathf.Lerp(0.8f, 1.4f, Unit()))) continue;
                LastPosition = prop.Position;
                return null;
            }

            return "yakınında görünen eşya yok";
        }

        private string TryMove()
        {
            string reason = "görülmüş sandalye yok";
            for (int i = 0; i < chairs.Count; i++)
            {
                KitProp prop = chairs[i].Prop;
                if (clock.Now - chairs[i].SeenAt < HiddenSeconds || streamer.KitViews.IsShown(prop.CellId))
                {
                    reason = "oda 20 sn'dir görünmez değil";
                    continue;
                }

                // İki kare: önce oda okunur, sonra yer aranır.
                if (preparedChair != prop && !prop.IsLive && !prop.IsGone && PrepareRoom(prop))
                {
                    preparedChair = prop;
                    return Preparing;
                }

                bool isReady = preparedChair == prop;
                preparedChair = null;
                if (!isReady || prop.IsLive || prop.IsGone || !FindPlace(roomInner, prop.Position, roomGround, prop.Part == KitPart.Sandalye ? 0.4f : 0.65f, out Matrix4x4 pose))
                {
                    reason = "sandalyeye uygun yer yok";
                    if (!prop.IsLive) chairs.RemoveAt(i); // Her denemede yeniden taranmasın.
                    break;
                }

                LastMovedFrom = prop.Position;
                prop.Pose = pose;
                prop.IsNudged = true; // Yaklaşınca kendiliğinden kıpırdamasın.
                streamer.KitViews.OnPropChanged(prop);
                moved.Add(prop.Id);
                chairs.RemoveAt(i);
                LastMoved = prop;
                LastPosition = prop.Position;
                return null;
            }

            return reason;
        }

        // Odanın eşyası, kapı içleri ve iç sınırı (boxes, fronts, roomInner).
        private bool PrepareRoom(KitProp prop)
        {
            if (!streamer.Growth.Ledger.TryGetPiece(prop.CellId, out GrowthPiece piece) || piece.ModulePlacement != null) return false;
            if (piece.Boxes.Length != 1 || piece.CellIds.Length != 1 || !streamer.KitViews.TryGetProps(prop.CellId, out KitPlan plan, out KitProp[] others)) return false;

            Aabb box = piece.Boxes[0];
            float ground = roomGround = (float)(box.Min.Y + PrismRoom.FloorThicknessMeters);
            boxes.Clear();
            IReadOnlyList<Aabb> solids = plan.Colliders;
            for (int i = 0; i < solids.Count; i++)
            {
                Aabb b = solids[i];
                if (b.Min.Y < ground + 2.0 && b.Max.Y > ground + 0.05) boxes.Add(new FloorBox(b.Min.X, b.Min.Z, b.Max.X, b.Max.Z));
            }

            foreach (KitProp other in others)
            {
                if (other == prop || other.IsGone) continue;
                Vector3 p = other.Position;
                boxes.Add(new FloorBox(p.x - 0.5, p.z - 0.5, p.x + 0.5, p.z + 0.5));
            }

            fronts.Clear();
            for (int i = 0; i < piece.Sockets.Length; i++)
            {
                GrowthSocket s = piece.Sockets[i];
                if (s.CellId != prop.CellId || !s.IsWall) continue;
                double x = s.Facing == SocketFacing.East ? -1 : s.Facing == SocketFacing.West ? 1 : 0, z = s.Facing == SocketFacing.North ? -1 : s.Facing == SocketFacing.South ? 1 : 0;
                fronts.Add(new FloorPoint(s.X + x * (Wall + 0.7), s.Z + z * (Wall + 0.7)));
            }

            if (fronts.Count == 0) return false;
            roomInner = new FloorBox(box.Min.X + Wall, box.Min.Z + Wall, box.Max.X - Wall, box.Max.Z - Wall);
            return true;
        }

        // 1-3 m ötede, hiçbir şeye değmeyen ve kapılar arası 1.2 m yolu bozmayan bir yer; kapıya bakar.
        private bool FindPlace(in FloorBox inner, Vector3 from, float ground, float radius, out Matrix4x4 pose)
        {
            pose = Matrix4x4.identity;
            for (int i = 0; i < MoveTries; i++)
            {
                float angle = Unit() * 2f * Mathf.PI, distance = Mathf.Lerp(MoveLeast + 0.05f, MoveMost - 0.05f, Unit());
                Vector3 at = from + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                at.y = ground;
                var own = new FloorBox(at.x - radius, at.z - radius, at.x + radius, at.z + radius);
                if (own.MinX < inner.MinX + Gap || own.MaxX > inner.MaxX - Gap || own.MinZ < inner.MinZ + Gap || own.MaxZ > inner.MaxZ - Gap) continue;
                if (!IsFree(own)) continue;

                boxes.Add(own);
                bool connects = floor.Connects(inner, boxes, fronts, 0.6);
                boxes.RemoveAt(boxes.Count - 1);
                if (!connects) return false; // Kare bütçesi: çağrı başına tek yürüme denetimi.

                FloorPoint door = fronts[0];
                foreach (FloorPoint f in fronts) if (Square(f, at) < Square(door, at)) door = f;
                var way = new Vector3((float)door.X - at.x, 0f, (float)door.Z - at.z);
                pose = Matrix4x4.TRS(at, Quaternion.LookRotation(way.sqrMagnitude > 0.001f ? way : Vector3.forward), Vector3.one);
                return true;
            }

            return false;
        }

        private bool IsFree(in FloorBox own)
        {
            for (int i = 0; i < boxes.Count; i++)
            {
                FloorBox b = boxes[i];
                if (own.MinX < b.MaxX + Gap && own.MaxX > b.MinX - Gap && own.MinZ < b.MaxZ + Gap && own.MaxZ > b.MinZ - Gap) return false;
            }

            return true;
        }

        private static double Square(in FloorPoint p, Vector3 at) => (p.X - at.x) * (p.X - at.x) + (p.Z - at.z) * (p.Z - at.z);

        private float Unit() => (float)WorldHash.ToUnitDouble(WorldHash.Mix64(seed + counter++));
    }
}
