using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Labs;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>M6b: L koridoruyla bloğa yürüyüş, döngü, merdivenle iki kat iniş (A); mobilya çarpışması, iki katlı oda (B).</summary>
    public class LabFloorTests : StructureTestBase
    {
        private const float Speed = 5f;

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Lab_LGirisindenBlogaYurur_DonguyuDolasir_IkiKatIner()
        {
            CreateStreamer(withBody: true);
            yield return WaitUntilIdle();

            LabEntrance entrance = RootSite.LabEntrances[0];
            LabBlock block = entrance.Block;
            float y = (float)entrance.First.FloorYMeters + Eye;
            Teleport(Center(entrance.First, y));
            yield return WaitUntilIdle();

            // L: ilk kol, dönüş, ikinci kol; sonra bloğun giriş kapısı, giriş holü ve köşe kavşağı.
            TestContext.WriteLine($"L: ilk kol {Describe(entrance.First)}, dönüş {Describe(entrance.Corner)}, ikinci kol {Describe(entrance.Second)}");
            // Dönüş holünün iki kapısı: ilk kolun ucu (doğu kenarı) ve dönüş kenarı.
            Assert.IsTrue(RootSite.TryGetCell(entrance.First.Id, out StructureCell first));
            Assert.IsTrue(RootSite.TryGetCell(entrance.Corner.Id, out StructureCell corner));
            var stats = new WalkStats();
            yield return SetDoor(DoorAt(first, 1), true);
            yield return WalkTo(Center(entrance.Corner, y), Speed, stats);
            yield return SetDoor(DoorAt(corner, entrance.CornerTurnEdge), true);
            // Hol koldan geniş: önce kapının önüne (dönüş kenarının ortası), sonra kola.
            Vector3 cornerCenter = Center(entrance.Corner, y);
            Vector3 turn = (Center(entrance.Second, y) - cornerCenter).normalized;
            yield return WalkTo(cornerCenter + turn * ((float)entrance.Corner.HalfWidthMeters - 0.6f), Speed, stats);
            yield return WalkTo(Center(entrance.Second, y), Speed, stats);
            Assert.IsTrue(RootSite.TryGetCell(entrance.Second.Id, out StructureCell second));
            yield return SetDoor(DoorAt(second, 1), true);

            LabFloor floor = block.GetFloor(block.EntryFloor);
            Vector3 entry = Junction(floor, block.EntryLine, block.EntryColumn, y);
            StructureCell porch = floor.AtLocal(LabBlock.PorchLocal);
            TestContext.WriteLine($"{block}: giriş kenarı {block.EntryEdge}; ikinci kol {second.Bounds}, hol {porch.Bounds}, " +
                $"kavşak {floor.AtLocal(LabBlock.JunctionLocal(block.EntryLine, block.EntryColumn)).Bounds}");
            yield return WalkTo(Center(porch.Rooms[0], y), Speed, stats);
            yield return WalkTo(entry, Speed, stats);

            // Döngü: dış çevredeki dört köşe kavşağı, başlangıca dönüş.
            int lastLine = block.Nx - 1, lastColumn = block.Nz - 1;
            var corners = new List<Vector3>
            {
                Junction(floor, 0, 0, y), Junction(floor, 0, lastColumn, y),
                Junction(floor, lastLine, lastColumn, y), Junction(floor, lastLine, 0, y),
            };
            int start = corners.FindIndex(c => (c - entry).sqrMagnitude < 0.01f);
            Assert.GreaterOrEqual(start, 0, "giriş bir köşe kavşağında olmalı");
            for (int i = 1; i <= 4; i++) yield return WalkTo(corners[(start + i) % 4], Speed, stats);
            Assert.That((body.position - entry).magnitude, Is.LessThan(0.5f), "döngü başa döner");
            TestContext.WriteLine($"{block}: L + döngü {stats.Distance:F1} m, {stats.Steps} adım, havada {stats.Airborne}");
            Assert.Zero(stats.Airborne, "düz koridorda havalanmaz");

            // Merdiven: en üst katın önündeki parçadan girip iki kat in.
            Stairwell well = LabFloorBuilder.CreateStairwell(block, 0);
            block.GetStairDoor(0, 0, out ulong pieceId, out int pieceEdge);
            Assert.IsTrue(RootSite.TryGetCell(pieceId, out StructureCell piece));
            float top = (float)block.FloorY(0) / 16f + Eye;
            Teleport(Center(piece.Rooms[0], top));
            yield return WaitUntilIdle();
            yield return SetDoor(DoorAt(piece, pieceEdge), true);

            var stair = new WalkStats();
            float laneA = well.LanesNorth ? well.Width / 16f - 1f : 1f;
            float laneB = well.LanesNorth ? well.Width / 16f - 3f : 3f;
            float near = 1.25f, far = well.Length / 16f - 1.25f;
            yield return WalkTo(Local(well, 0.6f, well.Width / 32f, top), Speed, stair); // kapının içi
            yield return WalkTo(Local(well, near, laneA, top), Speed, stair);
            for (int floorIndex = 0; floorIndex < 2; floorIndex++)
            {
                yield return WalkTo(Local(well, far, laneA, top), Speed, stair);
                yield return WalkTo(Local(well, far, laneB, top), Speed, stair);
                yield return WalkTo(Local(well, near, laneB, top), Speed, stair);
                yield return WalkTo(Local(well, near, laneA, top), Speed, stair);
            }

            float expected = (float)block.FloorY(2) / 16f + 1f;
            TestContext.WriteLine($"merdiven: {stair.Distance:F1} m, y {body.position.y:F2} (beklenen ≈ {expected:F2}), havada {stair.Airborne}");
            Assert.That(body.position.y, Is.EqualTo(expected).Within(0.3f), "iki kat (7 m) indi");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Lab_MobilyaCarpisir_IkiKatliOdaninTavaniIkiKatYuksekte()
        {
            CreateStreamer(withBody: true);
            yield return WaitUntilIdle();

            // Kök sitede ilk iki katlı oda ve ilk mobilyalı oda.
            StructureCell tall = null, furnished = null;
            FurnitureSlot slot = default;
            foreach (LabBlock block in RootSite.LabBlocks)
            {
                for (int f = 0; f < block.FloorCount && (tall == null || furnished == null); f++)
                {
                    LabFloor floor = block.GetFloor(f);
                    foreach (StructureCell cell in floor.Cells)
                    {
                        if (tall == null && cell.Rooms[0].Height == LabBlock.TallRoomHeight) tall = cell;
                    }

                    if (furnished == null && floor.Furniture.Count > 0)
                    {
                        slot = floor.Furniture[0];
                        Assert.IsTrue(RootSite.TryGetCell(slot.CellId, out furnished));
                    }
                }
            }

            Assert.IsNotNull(tall, "kök sitede iki katlı oda yok");
            Assert.IsNotNull(furnished, "kök sitede mobilya yok");

            // Mobilya: yukarıdan aşağı ışın kutunun üstüne çarpar.
            PrismRoom room = furnished.Rooms[0];
            Teleport(Center(room, (float)room.FloorYMeters + Eye));
            yield return WaitUntilIdle();
            Physics.SyncTransforms();
            var above = new Vector3((float)slot.Center.X, (float)room.FloorYMeters + 2.6f, (float)slot.Center.Z);
            Assert.IsTrue(Physics.Raycast(above, Vector3.down, out RaycastHit top, 3f), $"{slot}: çarpışma yok");
            Assert.AreEqual((float)(room.FloorYMeters + slot.Height), top.point.y, 0.01f, $"{slot}: kutunun üstü");
            TestContext.WriteLine($"mobilya {slot}: üstü {top.point.y:F2}");

            // İki katlı oda: zeminden tavana 6.25 m.
            PrismRoom high = tall.Rooms[0];
            Teleport(Center(high, (float)high.FloorYMeters + Eye));
            yield return WaitUntilIdle();
            Physics.SyncTransforms();
            // Kapı önündeki boş şeritten (mobilya yok) aşağı zemine, yukarı tavana.
            float toDoor = high.GetEdge(2) == EdgeState.Door ? 1f : -1f;
            var free = new Vector3((float)high.CenterXMeters, (float)high.FloorYMeters + 1f,
                (float)high.CenterZMeters + toDoor * (float)(high.HalfDepth / 16.0 - 0.6));
            Assert.IsTrue(Physics.Raycast(free, Vector3.down, out RaycastHit floorHit, 2f), "iki katlı oda: zemin");
            Assert.IsTrue(Physics.Raycast(free, Vector3.up, out RaycastHit ceilingHit, 10f), "iki katlı oda: tavan");
            Assert.AreEqual(6.25f, ceilingHit.point.y - floorHit.point.y, 0.01f, "iki katlı oda iki kat yüksek");
            TestContext.WriteLine($"iki katlı oda {tall}: zemin {floorHit.point.y:F2}, tavan {ceilingHit.point.y:F2}");
        }

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Lab_KoridordaIkiTur_NesneSinirli_KareButcesi_KatlarArkaPlanda()
        {
            CreateStreamer(withBody: true);
            yield return WaitUntilIdle();

            LabEntrance entrance = RootSite.LabEntrances[0];
            LabBlock block = entrance.Block;
            LabFloor floor = block.GetFloor(block.EntryFloor);
            float y = (float)block.FloorY(block.EntryFloor) / 16f + Eye;
            int lastLine = block.Nx - 1, lastColumn = block.Nz - 1;
            var corners = new List<Vector3>
            {
                Junction(floor, 0, 0, y), Junction(floor, 0, lastColumn, y),
                Junction(floor, lastLine, lastColumn, y), Junction(floor, lastLine, 0, y),
            };
            Teleport(corners[0]);
            yield return WaitUntilIdle();

            int maxObjects = 0, overBudget = 0, steps = 0;
            float maxBuildMs = 0f;
            var stats = new WalkStats
            {
                OnStep = () =>
                {
                    steps++;
                    maxObjects = Mathf.Max(maxObjects, streamer.GameObjectCount);
                    maxBuildMs = Mathf.Max(maxBuildMs, streamer.LastBuildMs);
                    if (streamer.LastBuildMs > 2f) overBudget++;
                },
            };

            // İlk tur ısıtır (havuz, kat önbelleği); ikinci turda yeni görünüm, kapı ya da ana iş parçacığında kat yok.
            for (int i = 1; i <= 4; i++) yield return WalkTo(corners[i % 4], Speed, stats);
            long views = streamer.ViewsCreated, doors = streamer.DoorsCreated;
            int mainThread = MainThreadFloors();
            int firstMax = maxObjects;
            for (int i = 1; i <= 4; i++) yield return WalkTo(corners[i % 4], Speed, stats);

            TestContext.WriteLine($"{block}: {stats.Distance:F0} m, {steps} adım; en çok {maxObjects} GameObject (ilk tur {firstMax}), " +
                $"en uzun kurulum {maxBuildMs:F2} ms, bütçeyi (2 ms) aşan {overBudget} adım; görünüm {streamer.ViewsCreated}, " +
                $"kapı {streamer.DoorsCreated}; kat: ana iş parçacığında {MainThreadFloors()}, arka planda {PrefetchedFloors()}");
            Assert.AreEqual(views, streamer.ViewsCreated, "ısınan havuz yeni görünüm yaratmaz");
            Assert.AreEqual(doors, streamer.DoorsCreated, "kapılar havuzdan");
            Assert.AreEqual(mainThread, MainThreadFloors(), "ikinci turda ana iş parçacığında kat üretilmez");
            Assert.LessOrEqual(maxObjects, firstMax, "nesne sayısı turla büyümez");
            Assert.Less(maxObjects, 300, "koridor ortasında nesne sınırı (plan bütçesi)");
            Assert.LessOrEqual(overBudget, steps / 20, "adımların %95'i kurulum bütçesinde");
            Assert.Zero(stats.Airborne);
        }

        private int MainThreadFloors()
        {
            int count = 0;
            foreach (LabBlock block in RootSite.LabBlocks) count += block.GeneratedFloorCount - block.PrefetchedFloorCount;
            return count;
        }

        private int PrefetchedFloors()
        {
            int count = 0;
            foreach (LabBlock block in RootSite.LabBlocks) count += block.PrefetchedFloorCount;
            return count;
        }

        private void Teleport(Vector3 position)
        {
            targetObject.transform.position = position;
            body.position = position;
            body.linearVelocity = Vector3.zero;
        }

        private static Vector3 Junction(LabFloor floor, int line, int column, float y) =>
            Center(floor.AtLocal(LabBlock.JunctionLocal(line, column)).Rooms[0], y);

        private static string Describe(PrismRoom room) =>
            $"({room.CenterXMeters:F2}, {room.CenterZMeters:F2}) ±({room.HalfWidthMeters:F2}, {room.HalfDepth / 16.0:F2}) " +
            $"kenarlar {room.GetEdge(0)} {room.GetEdge(1)} {room.GetEdge(2)} {room.GetEdge(3)}";

        private static Vector3 Center(PrismRoom room, float y) => new Vector3((float)room.CenterXMeters, y, (float)room.CenterZMeters);

        // Merdivenin yerel çerçevesi: a uzun eksen (giriş duvarından), b kısa eksen (güney duvarından).
        private static Vector3 Local(Stairwell well, float a, float b, float y) => new Vector3(
            (float)(well.OriginX + well.AxisX * a - well.AxisZ * b), y, (float)(well.OriginZ + well.AxisZ * a + well.AxisX * b));
    }
}
