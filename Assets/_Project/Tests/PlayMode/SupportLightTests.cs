using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Taşıyıcı ayağın karanlığı ve lambaları (DESIGN.md bölüm 21, "Taşıyıcı ayak").</summary>
    public sealed class SupportLightTests : StructureTestBase
    {
        private const int Openings = 1000;
        private FacilitySupport leg;
        private GrowthSocket door;
        private Vector3 sill, outward;

        /// <summary>
        /// Galeride büyük kapıya 80 m kala kararmaya başlar, eşikte tam siyahtır, geri çıkınca açılır; karede sıçramaz; sis
        /// mesafesi değişmez; L ayakta da eski düz griyi getirir.
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Karanlik_KonumdanGelir_EsikteSiyah_GeriAcilir_LEskiGri()
        {
            yield return CreateLeg();
            var host = new GameObject("Atmosphere");
            Time.captureFramerate = 60; // Kare süresi sabit: adımlar 5 m/sn'lik yürüyüştür.
            try
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.transform.SetParent(host.transform);
                var camera = new GameObject("Camera").AddComponent<Camera>();
                camera.transform.SetParent(host.transform);
                host.AddComponent<WorldAtmosphere>().Configure(streamer, sun, camera);

                float length = GalleryLength();
                Put(length);
                streamer.TeleportTarget(targetObject.transform.position);
                for (int i = 0; i < 200; i++) yield return null;
                float far = Sky(), expected = Mathf.SmoothStep(1f, 0f, length / 80f);
                Assert.That(streamer.SupportDarkness, Is.EqualTo(expected).Within(0.02f));

                // 5 m/sn'lik adımlarla içeri ve geri; karede en çok 1/60 sn'lik yol.
                float largest = 0f, last = far, atSill = 1f, fogAtSill = 1f;
                for (float d = length; d > -6f; d -= 5f / 60f)
                {
                    Put(d);
                    yield return null;
                    largest = Mathf.Max(largest, Mathf.Abs(Sky() - last));
                    last = Sky();
                    if (d >= 0f) (atSill, fogAtSill) = (last, RenderSettings.fogColor.linear.maxColorComponent);
                }

                float inside = Sky();
                for (float d = -6f; d < length; d += 5f / 60f)
                {
                    Put(d);
                    yield return null;
                    largest = Mathf.Max(largest, Mathf.Abs(Sky() - last));
                    last = Sky();
                }

                TestContext.WriteLine($"galeri {length:F0} m; ortam {far:F4} -> eşikte {atSill:F4} -> ayakta {inside:F4} -> geri {last:F4}; karede en çok {largest:F5}; eşikte sis {fogAtSill:F4}");
                Assert.That(atSill, Is.EqualTo(0.004f).Within(0.0007f), "eşikte siyah değil");
                Assert.That(inside, Is.EqualTo(0.004f).Within(0.0007f));
                Assert.That(fogAtSill, Is.LessThan(0.002f), "eşikte sis siyah değil");
                Assert.That(last, Is.EqualTo(far).Within(0.003f), "geri açılmadı");
                Assert.That(largest, Is.LessThan(0.002f), "ortam sıçradı");

                Put(-3f);
                streamer.TeleportTarget(targetObject.transform.position);
                yield return null;
                yield return null;
                Assert.That(Sky(), Is.EqualTo(0.004f).Within(0.0007f), "ışınlanınca hemen kararmalı");
                Assert.That(RenderSettings.fogEndDistance, Is.EqualTo(streamer.FogEndMeters).Within(0.01f), "sis mesafesi değişti");
                Assert.AreEqual(RenderSettings.fogColor, camera.backgroundColor);
                streamer.IsLampLit = false;
                yield return null;
                yield return null;
                Assert.AreEqual(0.5f, RenderSettings.fogColor.r, 0.001f, "L ayakta eski griye dönmeli");
                Assert.IsTrue(sun.enabled);
            }
            finally
            {
                Time.captureFramerate = 0;
                Object.Destroy(host);
            }
        }

        /// <summary>
        /// Galeriden açık kapıdan girip rampadan iki aralık iner: gölge haritaları hiçbir karede atlası aşmaz; ayakta bütün kapı
        /// ışıkları açıktır, küçüklerden en çok 12'si (ve sönenler); L hepsini kapatır; dururken bellek ayırmaz.
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator Isiklar_AtlasaSigar_KapilarHepAcik_LKapatir()
        {
            yield return CreateLeg();
            Time.captureFramerate = 60;
            try
            {
                GrowthPiece piece = streamer.Growth.Ledger.Pieces[leg.PieceIndex];
                var shape = (FacilitySupportShape)piece.Shape;
                LedgerEntry e = piece.Entry;
                Shaft shaft = shape.ShaftOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
                Put(8f);
                streamer.TeleportTarget(targetObject.transform.position);
                yield return WaitUntilIdle();
                StructureCell cell = piece.Cells[0];
                Assert.IsTrue(streamer.TryGetDoor(cell.Portals[cell.IndexOfSlot(door.Slot)].DoorId, out DoorView view), "büyük kapı yok");
                if (view.State == DoorState.Closed) Assert.IsTrue(streamer.TryToggleDoor(view));
                for (int i = 0; i < 240; i++) yield return null;
                Assert.That(view.State, Is.EqualTo(DoorState.Open));
                Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
                int most = 0, mostSupport = 0, fewestDoors = int.MaxValue, mostLit = 0, frames = 0;
                float worst = 0f;
                for (float d = 8f; d > -3f; d -= 0.1f)
                {
                    Put(d);
                    yield return null;
                    most = Mathf.Max(most, streamer.ShadowAtlasUnits);
                }

                // Rampada 7.5 m/sn; girişten aşağıya iki aralık.
                int from = 0;
                while (shaft.Segments[from].EndY > sill.y - 0.1f) from++;
                for (int i = from; i < shaft.Segments.Count && shaft.Segments[i].EndY > sill.y - 2f * leg.Layout.IntervalMeters; i++)
                {
                    shaft.GetSegmentLine(i, 2.0, out Core.Geometry.Vec3 a, out Core.Geometry.Vec3 b);
                    var p = new Vector3((float)a.X, (float)shaft.Segments[i].StartY + Eye, (float)a.Z);
                    var q = new Vector3((float)b.X, (float)shaft.Segments[i].EndY + Eye, (float)b.Z);
                    int steps = Mathf.CeilToInt((q - p).magnitude / 0.125f);
                    for (int k = 0; k < steps; k++)
                    {
                        targetObject.transform.position = Vector3.Lerp(p, q, k / (float)steps);
                        yield return null;
                        frames++;
                        most = Mathf.Max(most, streamer.ShadowAtlasUnits);
                        mostSupport = Mathf.Max(mostSupport, streamer.SupportShadowedCount);
                        mostLit = Mathf.Max(mostLit, streamer.SupportLightCount);
                        if (frames > 120) fewestDoors = Mathf.Min(fewestDoors, LitDoors(lights));
                        worst = Mathf.Max(worst, streamer.LastSupportLightMs);
                    }
                }

                TestContext.WriteLine($"{frames} kare rampada: gölge atlası en çok {most}/64 birim (ayağın {mostSupport} haritası), ışık en çok {mostLit}, yanan kapı ışığı en az {fewestDoors}/{leg.Layout.DoorCount}, yönetici en uzun {worst:F3} ms");
                Assert.That(most, Is.InRange(1, 64), "gölge atlası");
                Assert.That(mostSupport, Is.GreaterThan(0));
                Assert.That(fewestDoors, Is.EqualTo(leg.Layout.DoorCount), "kapı ışıkları hep açık olmalı");
                Assert.That(mostLit, Is.LessThanOrEqualTo(leg.Layout.DoorCount + 16));

                for (int i = 0; i < 120; i++) yield return null;
                Assert.That(() => streamer.TickLamps(0.016f), Is.Not.AllocatingGCMemory());
                streamer.IsLampLit = false;
                yield return null;
                yield return null;
                Assert.That(Shadowed(lights), Is.Zero);
                Assert.That(streamer.SupportLightCount, Is.Zero, "L ayağın ışıklarını kapatmalı");
            }
            finally
            {
                Time.captureFramerate = 0;
            }
        }

        private static int Shadowed(Light[] lights)
        {
            int count = 0;
            foreach (Light light in lights) if (light.isActiveAndEnabled && light.type != LightType.Directional && light.shadows != LightShadows.None) count++;
            return count;
        }

        // Kapı ışıkları en uzun menzillilerdir.
        private static int LitDoors(Light[] lights)
        {
            int count = 0;
            foreach (Light light in lights) if (light.isActiveAndEnabled && light.name == "SupportLight" && light.range > 20f) count++;
            return count;
        }

        private static float Sky() => RenderSettings.ambientSkyColor.linear.maxColorComponent;

        // Kapıya uzaklık (eksi: ayağın içinde), galerinin ekseninde, göz yüksekliğinde.
        private void Put(float distance) => targetObject.transform.position = sill + outward * distance + Vector3.up * Eye;

        // Kapının önündeki galeri hücrelerinin kapıya kadar boyu (uçtan 2 m pay).
        private float GalleryLength()
        {
            float length = 0f;
            foreach (GrowthPiece piece in streamer.Growth.Ledger.Pieces)
            {
                if (!streamer.Growth.Ledger.Facility.TryGetPiece(piece.Index, out FacilityPieceInfo info) || info.Kind != FacilityPieceKind.Gallery) continue;

                foreach (StructureCell cell in piece.Cells)
                {
                    PrismRoom r = cell.Rooms[0];
                    Vector3 offset = new Vector3((float)r.CenterXMeters, (float)r.FloorYMeters, (float)r.CenterZMeters) - sill;
                    float along = Vector3.Dot(offset, outward), side = (offset - outward * along).magnitude;
                    if (side > 1f || along < 0f || along > 170f) continue;
                    length = Mathf.Max(length, along + (Mathf.Abs(outward.x) > 0.5f ? r.HalfWidth : r.HalfDepth) / 16f - 2f);
                }
            }

            Assert.That(length, Is.GreaterThan(20f), "galeri yok");
            return Mathf.Min(length, 95f);
        }

        // Kurulu, ucu açık bir ayak ve girişi (arkasında yaklaşma galerisi olan büyük kapı).
        private IEnumerator CreateLeg()
        {
            CreateStreamer(farRange: 512f, definition: WorldDefinition.Facility, modules: KitTestAssets.LoadLibrary(), kit: KitTestAssets.LoadKit());
            yield return WaitUntilIdle();
            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(Openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            leg = null;
            foreach (FacilitySupport s in growth.Ledger.Facility.Supports) if (s.IsBuilt && s.Layout.IsOpen) leg = s;
            Assert.IsNotNull(leg, "kurulu ayak yok");
            door = growth.Ledger.Pieces[leg.PieceIndex].Sockets[leg.Layout.Entry];
            sill = new Vector3((float)door.X, door.Y / 16f, (float)door.Z);
            outward = door.Facing == SocketFacing.East ? Vector3.right : door.Facing == SocketFacing.North ? Vector3.forward
                : door.Facing == SocketFacing.West ? Vector3.left : Vector3.back;
            TestContext.WriteLine($"{leg}, giriş {sill}");
        }
    }
}
