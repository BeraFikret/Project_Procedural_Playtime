using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Ucu açık taşıyıcı ayakta sonsuz düşüş (DESIGN.md bölüm 19): en alt kapının sahanlığının ucundan (korkuluğun ötesi)
    /// atlanır. Geri dönüş kapalıyken 30 saniye hiçbir şeye çarpmaz; hız (en çok 60 m/sn) ve bakış sürekli; her taşınma
    /// karesinde görüş içinde kapı, rampa ya da küp yoktur ve görünen parça kümesi (kameraya göre) aynıdır. Geri dönüş
    /// açıkken 10 saniyede son basılan sahanlığa dönülür. Uzak halka açık (sahnedeki gibi).
    /// </summary>
    public sealed class OpenShaftFallTests : StructureTestBase
    {
        private const string LibraryPath = "Assets/_Project/Prefabs/ModuleTest/ModuleTestLibrary.asset";
        private const int LegSeed = 12345;
        private const int Openings = 1000;
        private const float FallSeconds = 30f;
        private const float CompareMeters = 480f;
        private const float ViewMeters = 512f;

        private readonly List<ChunkView3D> shown = new List<ChunkView3D>();

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator EnAltKapidanAtla_OtuzSaniyeCarpmaz_HizVeBakisSurekli_TasinmaGorunmez()
        {
            yield return Prepare(false);
            EndlessFall fall = targetObject.GetComponent<EndlessFall>();
            Quaternion rotation = body.rotation;
            float startX = body.position.x, startZ = body.position.z;
            float previousVy = 0f, top = 0f, worstMs = 0f;
            int frames = 0, wraps = 0, mismatched = 0, contentInView = 0;
            HashSet<(ulong, int, int, int)> before = Snapshot(out bool contentBefore);
            float start = Time.time;
            int seenWraps = fall.WrapCount;
            while (Time.time - start < FallSeconds)
            {
                yield return null;
                frames++;
                worstMs = Mathf.Max(worstMs, streamer.LastBuildMs + (streamer.LastRefreshFrame == Time.frameCount ? streamer.LastRefreshMs : 0f));
                float vy = body.linearVelocity.y;
                Assert.That(vy - previousVy, Is.LessThan(0.5f), $"{Time.time - start:F1} s: hız sıçradı ({previousVy:F2} → {vy:F2}); bir şeye çarptı");
                Assert.That(Quaternion.Angle(rotation, body.rotation), Is.LessThan(0.01f), "bakış döndü");
                Assert.That(new Vector2(body.position.x - startX, body.position.z - startZ).magnitude, Is.LessThan(0.5f), "yatayda kaydı");
                Assert.That(Physics.SphereCast(body.position, 0.49f, Vector3.down, out _, 0.7f), Is.False, $"{Time.time - start:F1} s: zemine değdi");
                top = Mathf.Max(top, -vy);
                previousVy = vy;

                HashSet<(ulong, int, int, int)> now = Snapshot(out bool content);
                if (fall.WrapCount != seenWraps)
                {
                    seenWraps = fall.WrapCount;
                    wraps++;
                    if (contentBefore || content) contentInView++;

                    // Kameraya göre aynı küme: önceki karenin parçaları iki chunk aşağı kaymış olmalı.
                    int shift = Mathf.RoundToInt(64f / (float)WorldSettings.Default.ChunkHeightMeters);
                    var expected = new HashSet<(ulong, int, int, int)>();
                    foreach ((ulong cell, int x, int y, int z) in before) expected.Add((cell, x, y - shift, z));
                    Keep(expected, CompareMeters - 64f);
                    var actual = new HashSet<(ulong, int, int, int)>(now);
                    Keep(actual, CompareMeters - 64f);
                    if (!expected.SetEquals(actual))
                    {
                        mismatched++;
                        TestContext.WriteLine($"taşınma {wraps}: beklenen {expected.Count}, görünen {actual.Count} parça");
                    }
                }

                before = now;
                contentBefore = content;
            }

            TestContext.WriteLine($"{frames} kare, {wraps} taşınma, en yüksek düşme hızı {top:F1} m/sn, akışın en uzun karesi {worstMs:F2} ms; " +
                                  $"taşınma karesinde görüşte içerik {contentInView}, küme farkı {mismatched}");
            Assert.That(fall.ReturnCount, Is.Zero);
            Assert.That(top, Is.LessThanOrEqualTo(60.01f), "düşme hızı");
            Assert.That(top, Is.GreaterThan(59f), "düşme hızı sınıra varmadı");
            // -640 m'ye ~14 s'de varılır, sonra 60 m/sn ile her 64 m'de bir taşınma.
            Assert.That(wraps, Is.GreaterThanOrEqualTo(12), "taşınma sayısı");
            Assert.That(contentInView, Is.Zero, "taşınma karesinde görüş içinde kapı, rampa ya da küp");
            Assert.That(mismatched, Is.Zero, "taşınma karesinde görünen parça kümesi değişti");
        }

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator GeriDonusAcik_OnSaniyedeSonSahanlikta()
        {
            yield return Prepare(true);
            EndlessFall fall = targetObject.GetComponent<EndlessFall>();
            Vector3 safe = fall.LastSafePosition;
            float start = Time.time;
            while (fall.ReturnCount == 0)
            {
                yield return null;
                Assert.Less(Time.time - start, 12f, "geri dönmedi");
            }

            float waited = Time.time - start;
            yield return new WaitForSeconds(0.5f);
            TestContext.WriteLine($"{waited:F2} s sonra geri döndü; sahanlıktan uzaklık {(body.position - safe).magnitude:F2} m");
            Assert.That(waited, Is.InRange(9.5f, 10.6f), "geri dönüş süresi");
            Assert.That((body.position - safe).magnitude, Is.LessThan(1f), "son basılan sahanlıkta değil");
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.5f), "dönünce düşmeye devam ediyor");
        }

        /// <summary>
        /// N ve Shift+N noclip kapalıyken de çalışır: noclip'i kendisi açar, ışınlar. Shift+N'nin yazısı iş başlamadan
        /// görünür; iş bir sonraki karede yapılır, sonunda bir ayak kuruludur ve oyuncu onun en üst sahanlığındadır.
        /// </summary>
        [UnityTest]
        [Timeout(900000)]
        public IEnumerator NVeShiftN_NoclipKapaliykenCalisir_ShiftNYaziGosterir()
        {
            var library = LoadSceneLibrary();
            CreateStreamer(withBody: true, farRange: 512f, definition: Core.Sites.WorldDefinition.Facility, modules: library, seed: -7);
            body.isKinematic = true;
            yield return WaitUntilIdle();
            body.isKinematic = false;
            var noclip = targetObject.AddComponent<NoclipController>();
            noclip.Configure(targetObject.transform, null, streamer);
            Assert.That(noclip.IsActive, Is.False);

            // Shift+N: yazı hemen, iş sonraki karede.
            noclip.PressJump(true);
            Assert.That(noclip.IsActive, "Shift+N noclip'i açmadı");
            Assert.That(noclip.Message, Is.Not.Empty, "Shift+N çalışırken yazı yok");
            Assert.That(streamer.Growth.Ledger.Facility.Supports.Count == 0 || !AnyBuilt(), "iş aynı karede yapıldı (yazı görünmezdi)");
            yield return null;
            yield return null;
            Assert.That(AnyBuilt(), "Shift+N ayak kurmadı");
            Vector3 top = targetObject.transform.position;
            TestContext.WriteLine($"Shift+N: {noclip.Message} → {top}");

            // N: noclip kapalıyken de en yakın ayağa.
            noclip.SetActive(false);
            targetObject.transform.position = top + new Vector3(300f, 0f, 0f);
            body.position = targetObject.transform.position;
            noclip.PressJump(false);
            Assert.That(noclip.IsActive, "N noclip'i açmadı");
            Assert.That((targetObject.transform.position - top).magnitude, Is.LessThan(1f), "N en yakın ayağa ışınlamadı");
        }

        private bool AnyBuilt()
        {
            foreach (FacilitySupport s in streamer.Growth.Ledger.Facility.Supports) if (s.IsBuilt) return true;
            return false;
        }

        // Ayak kurulana kadar kayıtta açar; gövdeyi en alt sahanlığa koyar (yer kaydedilir), sonra korkuluğun ötesine,
        // sahanlığın ucunun 2 m ilerisine taşır (aşağısında rampa, catwalk ya da küp yok).
        private IEnumerator Prepare(bool returnEnabled)
        {
            var library = LoadSceneLibrary();
            Assert.IsNotNull(library, "sahnenin modül kütüphanesi yok");
            CreateStreamer(withBody: true, farRange: 512f, definition: Core.Sites.WorldDefinition.Facility, modules: library, seed: LegSeed);
            body.isKinematic = true;
            yield return WaitUntilIdle();

            GrowthEngine growth = streamer.Growth;
            growth.Ledger.DeferUnreadyCells = false;
            new FacilityExplorer(growth).Open(Openings, false);
            growth.Ledger.DeferUnreadyCells = true;
            FacilitySupport leg = null;
            foreach (FacilitySupport s in growth.Ledger.Facility.Supports) if (s.IsBuilt && s.Layout.IsOpen) leg = s;
            Assert.IsNotNull(leg, $"seed {LegSeed}: kurulu, ucu açık ayak yok");

            GrowthPiece piece = growth.Ledger.Pieces[leg.PieceIndex];
            var shape = (FacilitySupportShape)piece.Shape;
            LedgerEntry e = piece.Entry;
            Shaft shaft = shape.ShaftOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
            int last = shaft.Segments.Count - 1;
            double half = shaft.Spec.RampWidth / 32.0;
            shaft.GetSegmentLine(last, half, out Vec3 a, out Vec3 b);
            Vector3 along = new Vector3((float)(b.X - a.X), 0f, (float)(b.Z - a.Z)).normalized;
            float y = (float)shaft.Segments[last].EndY;
            var landing = new Vector3((float)((a.X + b.X) * 0.5), y + 1.05f, (float)((a.Z + b.Z) * 0.5));
            var jump = new Vector3((float)b.X, y + 1.05f, (float)b.Z) + along * 2f;
            TestContext.WriteLine($"{leg}: en alt kapı {y:F1} m, atlama noktası {jump}");

            var fall = targetObject.AddComponent<EndlessFall>();
            fall.Configure(streamer, null, ~0);
            fall.ReturnEnabled = returnEnabled;
            body.position = landing;
            targetObject.transform.position = landing;
            streamer.TeleportTarget(landing);
            yield return WaitUntilIdle();

            // Sahanlıkta durur (son basılan yer), sonra korkuluğun ötesine atlar.
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            Assert.That((fall.LastSafePosition - landing).magnitude, Is.LessThan(0.5f), "sahanlıkta yer kaydedilmedi");

            body.position = jump;
            targetObject.transform.position = jump;
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
        }

        // Çizilen parçalar, kameraya göre (chunk farkı); görüş içinde yürünen yüzeyli (rampa, catwalk, küp) parça var mı?
        private HashSet<(ulong, int, int, int)> Snapshot(out bool content)
        {
            streamer.GetShownViews(shown);
            WorldSettings s = WorldSettings.Default;
            Vector3 eye = body.position + Vector3.up * 0.6f;
            int cx = Mathf.FloorToInt(eye.x / (float)s.ChunkWorldSizeMeters), cy = Mathf.FloorToInt(eye.y / (float)s.ChunkHeightMeters);
            int cz = Mathf.FloorToInt(eye.z / (float)s.ChunkWorldSizeMeters);
            var result = new HashSet<(ulong, int, int, int)>();
            content = false;
            foreach (ChunkView3D view in shown)
            {
                Chunk3Coord c = view.Part.Chunk;
                float distance = Distance(eye, c);
                if (distance < ViewMeters && view.HasPlates) content = true;
                if (distance < CompareMeters) result.Add((view.Part.CellId, c.X - cx, c.Y - cy, c.Z - cz));
            }

            return result;
        }

        // Kümeden kameraya bu uzaklıktan uzak (chunk farkı) parçaları çıkarır.
        private void Keep(HashSet<(ulong, int, int, int)> set, float meters)
        {
            WorldSettings s = WorldSettings.Default;
            Vector3 eye = body.position + Vector3.up * 0.6f;
            int cx = Mathf.FloorToInt(eye.x / (float)s.ChunkWorldSizeMeters), cy = Mathf.FloorToInt(eye.y / (float)s.ChunkHeightMeters);
            int cz = Mathf.FloorToInt(eye.z / (float)s.ChunkWorldSizeMeters);
            set.RemoveWhere(k => Distance(eye, new Chunk3Coord(k.Item2 + cx, k.Item3 + cy, k.Item4 + cz)) >= meters);
        }

        private static float Distance(Vector3 p, Chunk3Coord c)
        {
            WorldSettings s = WorldSettings.Default;
            float size = (float)s.ChunkWorldSizeMeters, height = (float)s.ChunkHeightMeters;
            var min = new Vector3(c.X * size, c.Y * height, c.Z * size);
            var max = min + new Vector3(size, height, size);
            Vector3 q = Vector3.Max(min, Vector3.Min(max, p));
            return (q - p).magnitude;
        }

        private static ModuleLibrary LoadSceneLibrary()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<ModuleLibrary>(LibraryPath);
#else
            return null;
#endif
        }
    }
}
