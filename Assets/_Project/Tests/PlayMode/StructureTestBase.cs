using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Geometry;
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
        private PhysicsMaterial noFriction;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            Object.Destroy(streamerObject);
            Object.Destroy(targetObject);
            Object.Destroy(noFriction);
            yield return null;
        }

        protected void CreateStreamer(bool withBody = false, float grace = 3f)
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
            }

            streamerObject = new GameObject("Streamer");
            streamerObject.SetActive(false);
            streamer = streamerObject.AddComponent<ChunkStreamer3D>();
            streamer.Configure(targetObject.transform, Seed, 3, 5, 1, 2f, null, null, null, null, grace);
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

        // Kompleksin dışındaki rastgele odalar, orijine yakından uzağa.
        protected static List<StructureCell> RandomCells(Predicate<PrismRoom> match)
        {
            var cells = new List<StructureCell>();
            new PlaceholderStructureSource().Query(
                Seed, new Aabb(new Vec3(-700, -300, -700), new Vec3(700, 100, 700)), cells);
            cells.RemoveAll(c => TestComplex.TryGetCell(c.Id, out _) || !match(c.Rooms[0]));
            cells.Sort((a, b) => Distance(a).CompareTo(Distance(b)));
            return cells;
        }

        private static double Distance(StructureCell cell)
        {
            PrismRoom room = cell.Rooms[0];
            return room.CenterXMeters * room.CenterXMeters + room.CenterZMeters * room.CenterZMeters;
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
                bool isClosedDoor = state == EdgeState.Door && DoorAt(cell, edge).State == DoorState.Closed;
                Assert.AreEqual(state == EdgeState.Solid || isClosedDoor, hit, $"{room} kenar {edge} {state}");

                // Kanat duvarın dış yüzüne yaslıdır ve 0.1 m kalındır: içeriden 0.2 m geride görünür.
                if (hit) Assert.AreEqual(isClosedDoor ? 1.2f : 1f, wall.distance, 0.002f);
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

        /// <summary>Kompleksin yüklü parçalarının collider mesh'lerinin köşeleri.</summary>
        protected Dictionary<CellPart, Vector3[]> Snapshot()
        {
            var result = new Dictionary<CellPart, Vector3[]>();
            foreach (StructureCell cell in TestComplex.Cells)
            {
                for (int y = -5; y <= 5; y++)
                {
                    for (int z = -4; z <= 4; z++)
                    {
                        for (int x = -4; x <= 8; x++)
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
