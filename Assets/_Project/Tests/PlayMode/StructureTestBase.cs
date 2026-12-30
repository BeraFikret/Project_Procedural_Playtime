using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Yapı hattı testlerinin ortak kurulumu: hedef, akış, ışın denetimleri ve yürüyen kapsül.</summary>
    public abstract class StructureTestBase
    {
        protected const int Seed = 12345;
        protected const float Eye = 1.1f;

        protected GameObject targetObject;
        protected GameObject streamerObject;
        protected ChunkStreamer3D streamer;
        protected Rigidbody body;

        /// <summary>CharacterMovement'ın kuralı; gövdeyle birlikte yaratılır.</summary>
        protected PlayerMotor motor;
        private PhysicsMaterial noFriction;
        private Vec3[] tourStops;
        private int nextTourStop;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Object.Destroy(streamerObject);
            Object.Destroy(targetObject);
            Object.Destroy(noFriction);
            yield return null;
        }

        /// <param name="farRange">Uzak halka mesafesi (metre); 0 ise kapalı (yalnızca yakın halka sınanır).</param>
        /// <param name="definition">Dünya tanımı (test katmanları için); null ise eski şaft iskeleti (ShaftSites).</param>
        protected void CreateStreamer(
            bool withBody = false, float grace = 3f, float farRange = 0f, WorldDefinition definition = null, ModuleLibrary modules = null,
            int seed = Seed, int maxPortalHops = -1, KitSet kit = null)
        {
            targetObject = new GameObject("Target");
            targetObject.transform.position = ChunkStreamer3D.SpawnPosition;
            if (withBody)
            {
                noFriction = new PhysicsMaterial { dynamicFriction = 0f, staticFriction = 0f };
                var capsule = targetObject.AddComponent<CapsuleCollider>();
                capsule.height = 2f;
                capsule.radius = 0.5f;
                capsule.material = noFriction;
                body = targetObject.AddComponent<Rigidbody>();
                body.constraints = RigidbodyConstraints.FreezeRotation;
                motor = new PlayerMotor(body);
            }

            tourStops = null;
            nextTourStop = SiteTour.RootShaftTop;
            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            streamer = streamerObject.AddComponent<ChunkStreamer3D>();
            streamer.Configure(targetObject.transform, seed, 3, 5, 1, 2f, null, null, null, null, grace, farRange, maxPortalHops);
            // Eski testler eski iskelet dünyasında çalışır; tesis testleri WorldDefinition.Facility verir.
            streamer.UseDefinition(definition ?? WorldDefinition.ShaftSites);
            if (modules != null) streamer.UseModules(modules);
            if (kit != null) streamer.UseKit(kit);
            streamerObject.SetActive(true);
        }

        protected IEnumerator WaitUntilIdle()
        {
            int frames = 0;
            while (!streamer.IsIdle)
            {
                yield return null;
                Assert.Less(++frames, 5000, "Akış bitmiyor.");
            }
        }

        /// <summary>
        /// M8: odalar kapı açılınca büyür. Akışın büyüme motoruyla kök sitenin kapılarından count oda büyütülür
        /// (merdiven boşluğu hariç, tek odalı parçalar), orijine yakından uzağa.
        /// </summary>
        protected List<StructureCell> GrownCells(Predicate<PrismRoom> match, int count)
        {
            var cells = new List<StructureCell>();
            GrowUntil(piece =>
            {
                foreach (StructureCell cell in piece.Cells)
                {
                    if (cell.Kind != CellKind.Stairwell && cell.Rooms.Count == 1 && match(cell.Rooms[0])) cells.Add(cell);
                }

                return cells.Count >= count;
            }, out _, 4000);
            cells.Sort((a, b) => Distance(a).CompareTo(Distance(b)));
            return cells;
        }

        /// <summary>Kök sitenin hiçbir hücresinin görülemeyeceği kadar uzak (tier 3) bir trunk (M8'e kadar bir odaydı).</summary>
        protected static StructureCell FarCell()
        {
            var source = new SiteStructureSource();
            foreach (SiteCoord coord in new[] { new SiteCoord(3, 0), new SiteCoord(2, 1), new SiteCoord(1, 2), new SiteCoord(0, 3), new SiteCoord(-3, 0) })
            {
                Site site = source.GetSite(Seed, coord);
                if (site.Trunks.Count > 0) return site.Trunks[0];
            }

            throw new AssertionException("Tier 3'te trunk yok.");
        }

        /// <summary>Köke en yakın, haritanın dibine (-MaxWorldDepth, 3000 m) inen şaftın en alt platformu (zemin noktası).</summary>
        protected static Vec3 DeepestLanding(out Site site)
        {
            var source = new SiteStructureSource();
            for (int radius = 1; radius <= 8; radius++)
            {
                for (int z = -radius; z <= radius; z++)
                {
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (Math.Abs(x) + Math.Abs(z) != radius) continue;

                        site = source.GetSite(Seed, new SiteCoord(x, z));
                        if (site.Shape.FloorY != -WorldSettings.Default.MaxWorldDepthMeters * 16) continue;

                        int landings = 0;
                        foreach (RampSegment segment in site.Shaft.Segments) if (segment.IsLanding) landings++;
                        return site.Shaft.GetLandingCenter(landings - 1);
                    }
                }
            }

            throw new AssertionException($"Köke yakın {WorldSettings.Default.MaxWorldDepthMeters} m'lik şaft yok.");
        }

        /// <summary>Uğrak noktaları (zemin; sıra SiteTour'da). İlk istekte akışın kaynağından hesaplanır.</summary>
        protected IReadOnlyList<Vec3> TourStops => tourStops ?? (tourStops = SiteTour.Build(streamer.Source, streamer.WorldSeed));

        /// <summary>Hedefi sıradaki uğrak noktasına ışınlar (eski F5 sırası: kök şaft, trunk ortası, ..., spawn).</summary>
        protected void TeleportToNextStop()
        {
            Vec3 floor = TourStops[nextTourStop];
            nextTourStop = (nextTourStop + 1) % TourStops.Count;
            streamer.TeleportTarget(ToVector(floor) + Vector3.up * Eye);
        }

        /// <summary>Akışın kendi kaynağından kök site (aynı nesneler).</summary>
        protected Site RootSite => streamer.Source.GetSite(streamer.WorldSeed, SiteCoord.Root);

        /// <summary>
        /// M8: akışın büyüme motoruyla kök sitenin çözülmemiş kapılarını (ve büyüyen parçaların çıkışlarını) sırayla
        /// açar; istenen ilk parçayı döndürür. Akış kaydın sürümünü görüp sahneyi yeniler.
        /// </summary>
        protected GrowthPiece GrowUntil(Predicate<GrowthPiece> match, out int openings, int maxOpenings = 600)
        {
            GrowthEngine growth = streamer.Growth;
            var queue = new Queue<(ulong Cell, int Slot, StructureCell Skeleton)>();
            foreach (StructureCell cell in RootSite.Cells) EnqueueDoors(growth, cell, cell, queue);

            for (openings = 0; openings < maxOpenings && queue.Count > 0;)
            {
                (ulong id, int slot, StructureCell skeleton) = queue.Dequeue();
                StructureCell cell = skeleton;
                if (cell == null && !growth.Ledger.TryGetCell(id, out cell)) continue;

                int index = cell.IndexOfSlot(slot);
                if (!growth.IsUnresolved(cell.Portals[index])) continue;

                int before = growth.Ledger.Pieces.Count;
                growth.Open(cell, index);
                openings++;
                for (int i = before; i < growth.Ledger.Pieces.Count; i++)
                {
                    GrowthPiece piece = growth.Ledger.Pieces[i];
                    if (match(piece)) return piece;

                    foreach (StructureCell grown in piece.Cells) EnqueueDoors(growth, grown, null, queue);
                }
            }

            Assert.Fail($"{openings} açılışta istenen parça büyümedi.");
            return null;
        }

        private static void EnqueueDoors(GrowthEngine growth, StructureCell cell, StructureCell skeleton,
            Queue<(ulong Cell, int Slot, StructureCell Skeleton)> queue)
        {
            foreach (CellPortal portal in cell.Portals)
            {
                if (growth.IsUnresolved(portal) && GrowthEngine.CanGrow(portal)) queue.Enqueue((cell.Id, portal.Slot, skeleton));
            }
        }

        protected static CellPortal PortalAtSlot(StructureCell cell, int slot)
        {
            int index = cell.IndexOfSlot(slot);
            if (index < 0) throw new AssertionException($"{cell} slot {slot}: portal yok");
            return cell.Portals[index];
        }

        protected DoorView DoorAtSlot(StructureCell cell, int slot)
        {
            Assert.IsTrue(streamer.TryGetDoor(PortalAtSlot(cell, slot).DoorId, out DoorView door), $"{cell} slot {slot}: kapı sahnede yok");
            return door;
        }

        private static double Distance(StructureCell cell)
        {
            PrismRoom room = cell.Rooms[0];
            return room.CenterXMeters * room.CenterXMeters + room.CenterZMeters * room.CenterZMeters;
        }

        // CharacterMovement ile aynı kural (PlayerMotor): yatay hız doğrudan verilir; yürürken yerden kesilince
        // yarıya iner, koşarken (5 m/sn üstü) havada dokunulmaz; eğimde dikey hız yüzeyi izler.
        protected IEnumerator WalkTo(Vector3 goal, float speed, WalkStats stats)
        {
            int stuck = 0;
            while (true)
            {
                Vector3 toGoal = goal - body.position;
                toGoal.y = 0f;
                if (toGoal.magnitude < 0.3f) yield break;

                // CharacterMovement'ın yer kontrolü: kapsül merkezinden 1.2 m aşağı, "Ground" layer'ı.
                Assert.IsTrue(
                    Physics.Raycast(body.position, Vector3.down, out RaycastHit floor, 10f, LayerMask.GetMask("Ground")),
                    $"altında zemin yok: {body.position}");
                motor.Step(toGoal.normalized, speed, speed > 5f);
                bool grounded = motor.IsGrounded;
                Vector3 before = body.position;
                yield return new WaitForFixedUpdate();

                stats.Steps++;
                stats.OnStep?.Invoke();
                if (!grounded) stats.Airborne++;
                stats.HighestGap = Mathf.Max(stats.HighestGap, floor.distance);
                Vector3 step = body.position - before;
                step.y = 0f;
                stats.Distance += step.magnitude;
                stuck = step.magnitude < speed * Time.fixedDeltaTime * 0.2f ? stuck + 1 : 0;
                Assert.Less(stuck, 10, $"takıldı: {body.position} hedef {goal}");
            }
        }

        protected sealed class WalkStats
        {
            public int Steps;
            public int Airborne;
            public float HighestGap;
            public float Distance;

            /// <summary>Her fizik adımında çağrılır (ölçüm için).</summary>
            public System.Action OnStep;
        }

        /// <summary>
        /// Rampanın orta çizgisinin dilim sınırlarındaki noktaları: <paramref name="fromLanding"/>. platformun
        /// ortasından <paramref name="toLanding"/>. platformun ortasına (aşağı doğru).
        /// </summary>
        protected static List<Vector3> RampPath(Shaft shaft, int fromLanding, int toLanding)
        {
            ShaftSpec spec = shaft.Spec;
            Assert.IsTrue(spec.TurnsCounterClockwise, "yol saat yönü tersine dönen rampalar için");
            var footprint = new RoomFootprint();
            footprint.Compute(Shaft.BareRoom(spec, shaft.Room.CenterXMeters, shaft.Room.CenterZMeters));
            var path = new List<Vector3> { ToVector(shaft.GetLandingCenter(fromLanding)) };
            int landings = 0;
            bool started = false;
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                RampSegment segment = shaft.Segments[i];
                if (segment.IsLanding)
                {
                    if (landings == toLanding) break;
                    if (landings++ == fromLanding) started = true;
                }

                if (!started) continue;

                // Çokgende dilimin sonu duvardan 2 m içerideki köşe; dikdörtgenin köşe sahanlığında iki duvardan 2 m.
                Vector3 point;
                if (spec.IsCornerPathEdge(segment.Edge))
                {
                    point = ToVector(footprint.InsetCorner(spec.RoomEdgeOfPathEdge(spec.NextEdge(segment.Edge)), 2.0));
                }
                else
                {
                    shaft.GetSegmentLine(i, 2.0, out _, out Vec3 end);
                    point = ToVector(end);
                }

                point.y = (float)segment.EndY;
                path.Add(point);
            }

            path.Add(ToVector(shaft.GetLandingCenter(toLanding)));
            return path;
        }

        /// <summary>Kapının (kenar, y) önündeki platformun sırası.</summary>
        protected static int LandingIndexOf(Shaft shaft, int edge, double y)
        {
            int index = 0;
            foreach (RampSegment segment in shaft.Segments)
            {
                if (!segment.IsLanding) continue;
                if (segment.Edge == edge && Math.Abs(segment.StartY - y) < 1e-6) return index;
                index++;
            }

            throw new AssertionException($"Kenar {edge}, y {y}: platform yok.");
        }

        protected static CellPortal PortalAt(StructureCell cell, int edge)
        {
            foreach (CellPortal portal in cell.Portals) if (portal.Edge == edge) return portal;
            throw new AssertionException($"{cell} kenar {edge}: portal yok");
        }

        protected DoorView DoorAt(StructureCell cell, int edge)
        {
            Assert.IsTrue(streamer.TryGetDoor(PortalAt(cell, edge).DoorId, out DoorView door), $"{cell} kenar {edge}: kapı sahnede yok");
            return door;
        }

        /// <summary>Kapıyı istenen duruma getirir ve animasyonun bitmesini bekler.</summary>
        protected IEnumerator SetDoor(DoorView door, bool open)
        {
            bool isOpening = door.State != DoorState.Closed && !door.IsClosing;
            if (isOpening != open) Assert.IsTrue(streamer.TryToggleDoor(door));
            int frames = 0;
            while (door.IsMoving)
            {
                yield return null;
                Assert.Less(++frames, 20000);
            }

            Assert.AreEqual(open ? DoorState.Open : DoorState.Closed, door.State);
            yield return new WaitForFixedUpdate();
        }

        protected static void AssertHeadroom(PrismRoom room)
        {
            Vector3 position = ChunkStreamer3D.StandingPosition(room);
            Assert.IsTrue(Physics.Raycast(position, Vector3.down, out RaycastHit floor, 3f), $"zemin yok: {room}");
            Assert.AreEqual((float)room.FloorYMeters, floor.point.y, 0.001f);
            Assert.AreEqual(LayerMask.NameToLayer("Ground"), floor.collider.gameObject.layer);

            bool hit = Physics.Raycast(position, Vector3.up, out RaycastHit ceiling, 45f);
            Assert.AreEqual(room.HasCeiling, hit, $"tavan: {room}");
            if (hit) Assert.AreEqual(room.HeightMeters, ceiling.point.y - floor.point.y, 0.001f, $"{room}");
        }

        // Her kenarın ortasına içeriden, 1.7 m yükseklikte (kapının ve pencerenin içinde) ışın atar.
        protected void AssertEdges(StructureCell cell)
        {
            PrismRoom room = cell.Rooms[0];
            for (int edge = 0; edge < room.SideCount; edge++)
            {
                MiddleOf(room, edge, out Vector3 middle, out Vector3 outward);
                Vector3 origin = middle - outward * 1f + Vector3.up * 1.7f;
                bool hit = Physics.Raycast(origin, outward, out RaycastHit wall, 1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                EdgeState state = room.GetEdge(edge);

                // M8: büyüyen parçaların kapıları duvar ortasındaki ek açıklıklardır; ışın kapalı kanadına değer.
                if (hit && state == EdgeState.Solid && streamer.TryGetDoor(wall.collider, out DoorView extra))
                {
                    Assert.AreEqual(DoorState.Closed, extra.State, $"{room} kenar {edge}: ek kapı");
                    // 25 cm'lik duvar: sahibin içinden 0.15 m, karşı taraftan 0.25 m geride.
                    bool atLeaf = Mathf.Abs(wall.distance - 1.15f) < 0.002f || Mathf.Abs(wall.distance - 1.25f) < 0.002f;
                    Assert.IsTrue(atLeaf, $"{room} kenar {edge}: ek kapının kanadı duvarda değil ({wall.distance:F3} m)");
                    continue;
                }

                bool isClosedDoor = state == EdgeState.Door && DoorAt(cell, edge).State == DoorState.Closed;
                Assert.AreEqual(state == EdgeState.Solid || isClosedDoor, hit, $"{room} kenar {edge} {state}");

                // Kanat, sahibinin duvarının içinde, dış yüze yaslı ve 0.1 m kalındır: sahibin içinden 0.2 m
                // geride, karşı odanın içinden tam ortak düzlemde (0.3 m geride) görünür.
                bool owns = state != EdgeState.Door || PortalAt(cell, edge).OwnsDoor;
                if (hit) Assert.AreEqual(isClosedDoor ? (owns ? 1.2f : 1.3f) : 1f, wall.distance, 0.002f);
            }
        }

        protected static void MiddleOf(PrismRoom room, int edge, out Vector3 middle, out Vector3 outward)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(room);
            Vec3 m = (footprint.Inner[edge] + footprint.Inner[footprint.Next(edge)]) * 0.5;
            Vec3 n = footprint.Normals[edge];
            middle = new Vector3((float)m.X, (float)room.FloorYMeters, (float)m.Z);
            outward = new Vector3((float)n.X, 0f, (float)n.Z);
        }

        protected static Vector3 ToVector(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        /// <summary>Kök sitenin (kompleks, şaft, trunk'lar, kollar) yüklü parçalarının collider mesh'lerinin köşeleri.</summary>
        protected Dictionary<CellPart, Vector3[]> Snapshot() => Snapshot(RootSite.Cells);

        /// <summary>Verilen hücrelerin yüklü parçalarının collider mesh'lerinin köşeleri.</summary>
        protected Dictionary<CellPart, Vector3[]> Snapshot(IEnumerable<StructureCell> cells)
        {
            var result = new Dictionary<CellPart, Vector3[]>();
            WorldSettings settings = WorldSettings.Default;
            foreach (StructureCell cell in cells)
            {
                Aabb b = cell.Bounds;
                Chunk3Coord min = Chunk3Math.FromWorld(settings, b.Min.X, b.Min.Y, b.Min.Z);
                Chunk3Coord max = Chunk3Math.FromWorld(settings, b.Max.X, b.Max.Y, b.Max.Z);
                for (int y = min.Y; y <= max.Y; y++)
                {
                    for (int z = min.Z; z <= max.Z; z++)
                    {
                        for (int x = min.X; x <= max.X; x++)
                        {
                            var part = new CellPart(new Chunk3Coord(x, y, z), cell.Id);
                            if (!streamer.TryGetPartView(part, out ChunkView3D view)) continue;

                            Assert.AreEqual(ChunkViewState.Ready, view.State);
                            var vertices = new List<Vector3>();
                            if (view.HasWalls) vertices.AddRange(view.WallCollider.sharedMesh.vertices);
                            if (view.HasPlates) vertices.AddRange(view.PlateCollider.sharedMesh.vertices);
                            result.Add(part, vertices.ToArray());
                        }
                    }
                }
            }

            return result;
        }

        protected static void AssertSame(Dictionary<CellPart, Vector3[]> before, Dictionary<CellPart, Vector3[]> after)
        {
            CollectionAssert.AreEquivalent(before.Keys, after.Keys);
            foreach (KeyValuePair<CellPart, Vector3[]> pair in before)
            {
                CollectionAssert.AreEqual(pair.Value, after[pair.Key], pair.Key.ToString());
            }
        }
    }
}
