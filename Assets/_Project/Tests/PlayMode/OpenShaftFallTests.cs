using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Coordinates;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Generation;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Ucu açık taşıyıcı ayakta sonsuz düşüş (DESIGN.md bölüm 19): en alt kapının sahanlığının ucundan (korkuluğun ötesi)
    /// atlanır. Tam 4 taşınma, sonra ya ayağın tepesinden sürer ya da (ReturnToLanding, eski davranış) son basılan sahanlık (~18 s); hiçbir şeye çarpmaz, hız (en çok 60 m/sn) ve bakış
    /// sürekli; taşınma karesinden önce ve sonra yaklaşmış sisin içinde kapı, rampa, catwalk ya da küp yoktur ve görünen
    /// parça kümesi (kameraya göre) aynıdır; o karelerde sisin içinde ışık ve hale de yoktur. Noclip açıkken taşınma ve dönüş yok. Uzak halka açık (sahnedeki gibi).
    /// </summary>
    public sealed class OpenShaftFallTests : StructureTestBase
    {
        private const string LibraryPath = "Assets/_Project/Prefabs/ModuleTest/ModuleTestLibrary.asset";
        private const int LegSeed = 12345;
        private const int Openings = 1000;
        private readonly List<ChunkView3D> shown = new List<ChunkView3D>();
        private float lowestDoorY;
        private Shaft legShaft;
        private ShaftInterior legInterior;
        private StructureCell legCell;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator EnAltKapidanAtla_DortTasinma_SonraSahanlik_SisIcindeIcerikYok()
        {
            yield return Prepare();
            EndlessFall fall = targetObject.GetComponent<EndlessFall>();
            fall.ReturnToLanding = true;
            FacilitySupportOpening open = streamer.Growth.Ledger.Facility.Catalog.Support.Open;
            Vector3 safe = fall.LastSafePosition;
            Quaternion rotation = body.rotation;
            float startX = body.position.x, startZ = body.position.z;
            float previousVy = 0f, previousDepth = fall.FogDepthMeters, previousFog = fall.FogEndMeters, top = 0f, worstMs = 0f;
            float worstFogStep = 0f, fogAtWrap = 0f;
            int frames = 0, wraps = 0, mismatched = 0, contentInFog = 0, glowInFog = 0;
            int glowBefore = GlowWithin(fall.FogEndMeters);
            Assert.That(glowBefore, Is.GreaterThan(0), "atlarken hiç ışık görünmüyor (deney boş)");
            HashSet<(ulong, int, int, int)> before = Snapshot(fall.FogEndMeters, open.WrapStepMeters, out bool contentBefore);
            float start = Time.time;
            int seenWraps = fall.WrapCount;
            while (fall.ReturnCount == 0)
            {
                yield return null;
                Assert.Less(Time.time - start, 30f, $"geri dönmedi ({fall.WrapCount} taşınma)");
                if (fall.ReturnCount > 0) break;

                frames++;
                worstMs = Mathf.Max(worstMs, streamer.LastBuildMs + (streamer.LastRefreshFrame == Time.frameCount ? streamer.LastRefreshMs : 0f));
                float vy = body.linearVelocity.y;
                Assert.That(vy - previousVy, Is.LessThan(0.5f), $"{Time.time - start:F1} s: hız sıçradı ({previousVy:F2} → {vy:F2}); bir şeye çarptı");
                Assert.That(Quaternion.Angle(rotation, body.rotation), Is.LessThan(0.01f), "bakış döndü");
                Assert.That(new Vector2(body.position.x - startX, body.position.z - startZ).magnitude, Is.LessThan(0.5f), "yatayda kaydı");
                Assert.That(Physics.SphereCast(body.position, 0.49f, Vector3.down, out _, 0.7f), Is.False, $"{Time.time - start:F1} s: zemine değdi");
                top = Mathf.Max(top, -vy);
                previousVy = vy;

                float fog = fall.FogEndMeters;
                Assert.That(RenderSettings.fogEndDistance, Is.EqualTo(fog).Within(0.01f), "sis uygulanmadı");
                Assert.That(RenderSettings.fogStartDistance, Is.EqualTo(fall.FogStartMeters).Within(0.01f), "sis başlangıcı uygulanmadı");
                int glow = GlowWithin(fog);
                HashSet<(ulong, int, int, int)> now = Snapshot(fog, open.WrapStepMeters, out bool content);
                if (fall.WrapCount != seenWraps)
                {
                    seenWraps = fall.WrapCount;
                    wraps++;
                    fogAtWrap = Mathf.Max(fogAtWrap, Mathf.Max(fog, previousFog));
                    if (contentBefore || content) contentInFog++;
                    glowInFog += glowBefore + glow;
                    Assert.That(fog, Is.EqualTo(previousFog).Within(0.01f), "sis taşınma karesinde değişti");

                    // Kameraya göre aynı küme (sisin bitişi içinde): akış taşınma karesinde aynı parçaları gösterir, yeni yerden
                    // bakınca adım kadar aşağıdadırlar (önceki küme sis + adım uzaklığa kadar toplanır).
                    int shift = Mathf.RoundToInt(open.WrapStepMeters / (float)WorldSettings.Default.ChunkHeightMeters);
                    var expected = new HashSet<(ulong, int, int, int)>();
                    foreach ((ulong cell, int x, int y, int z) in before) expected.Add((cell, x, y - shift, z));
                    Keep(expected, fog);
                    var actual = new HashSet<(ulong, int, int, int)>(now);
                    Keep(actual, fog);
                    if (!expected.SetEquals(actual))
                    {
                        mismatched++;
                        TestContext.WriteLine($"taşınma {wraps}: beklenen {expected.Count}, görünen {actual.Count} parça");
                    }
                }
                else
                {
                    // Sis derinlikle yumuşakça: derinliğin metresi başına en çok 1.5 × 182 / 300 ≈ 0.91 m (smoothstep'in en
                    // dik yeri); fazlası sıçramadır.
                    float step = Mathf.Abs(fog - previousFog) - 0.92f * Mathf.Abs(fall.FogDepthMeters - previousDepth);
                    worstFogStep = Mathf.Max(worstFogStep, step);
                }

                before = now;
                contentBefore = content;
                glowBefore = glow;
                previousFog = fog;
                previousDepth = fall.FogDepthMeters;
            }

            float total = Time.time - start;
            int wrapsAtReturn = fall.WrapCount;
            yield return new WaitForSeconds(0.5f);
            TestContext.WriteLine($"{frames} kare, {wrapsAtReturn} taşınma, {total:F2} s sonra son sahanlıkta (uzaklık {(body.position - safe).magnitude:F2} m); " +
                                  $"en yüksek düşme hızı {top:F1} m/sn, taşınmada sis bitişi {fogAtWrap:F0} m, sisin içinde içerik {contentInFog}, ışık ve hale {glowInFog}, " +
                                  $"küme farkı {mismatched}, sisin derinliğe göre en büyük fazla adımı {worstFogStep:F3} m, akışın en uzun karesi {worstMs:F2} ms; dönünce sis {RenderSettings.fogStartDistance:F0}-{RenderSettings.fogEndDistance:F0} m");
            Assert.That(wrapsAtReturn, Is.EqualTo(open.WrapRepeats), "taşınma sayısı");
            Assert.That(top, Is.LessThanOrEqualTo(60.01f), "düşme hızı");
            Assert.That(top, Is.GreaterThan(59f), "düşme hızı sınıra varmadı");
            Assert.That(contentInFog, Is.Zero, "taşınma karesinden önce ya da sonra sisin içinde kapı, rampa, catwalk ya da küp");
            Assert.That(glowInFog, Is.Zero, "taşınma karesinden önce ya da sonra sisin içinde ışık ya da hale");
            Assert.That(mismatched, Is.Zero, "taşınma karesinde görünen parça kümesi değişti");
            Assert.That(fogAtWrap, Is.EqualTo(open.FogNearEndMeters).Within(0.01f), "taşınmada sis yaklaşmamış");
            Assert.That(worstFogStep, Is.LessThan(0.05f), "sis sıçradı");
            Assert.That(total, Is.InRange(16f, 20f), "toplam süre");
            Assert.That((body.position - safe).magnitude, Is.LessThan(1f), "son basılan sahanlıkta değil");
            Assert.That(body.linearVelocity.magnitude, Is.LessThan(0.5f), "dönünce düşmeye devam ediyor");
            Assert.That(fall.WrapsSinceSafe, Is.Zero, "sayaç sıfırlanmadı");
            Assert.That(RenderSettings.fogEndDistance, Is.EqualTo(streamer.FogEndMeters).Within(0.01f), "dönünce sis normale dönmedi");
        }

        /// <summary>
        /// Tur bitince düşüş tepeden sürer: boş bir sütunda 2 tam tur. Hız ve bakış sürekli, yatay konum aynı; tepeye taşınma
        /// karesinden önce ve sonra sisin içinde ışık, hale ve içerik yok, sis aynı, borunun duvarında eksik parça yok.
        /// </summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator TurBitince_TepedenSurer_IkiTamTur_HizVeBakisSurekli_SisIcindeIsikYok()
        {
            yield return Prepare();
            EndlessFall fall = targetObject.GetComponent<EndlessFall>();
            FacilitySupportOpening open = streamer.Growth.Ledger.Facility.Catalog.Support.Open;
            Vector3 column = FreeColumn();
            body.position = column;
            targetObject.transform.position = column;
            body.linearVelocity = Vector3.zero;
            yield return new WaitForFixedUpdate();
            yield return null;

            Quaternion rotation = body.rotation;
            float highestDoorY = (float)legShaft.Segments[0].StartY, start = Time.time, previousVy = body.linearVelocity.y, previousFog = fall.FogEndMeters;
            float worstFogStep = 0f, worstMs = 0f, loopMs = 0f, previousY = body.position.y, lastMove = 0f;
            int loops = 0, wraps = fall.WrapCount, glowInFog = 0, contentInFog = 0, missing = 0, frames = 0, passedLit = 0;
            int glowBefore = GlowWithin(previousFog);
            Snapshot(previousFog, 0f, out bool contentBefore);
            while (loops < 2 || body.position.y > lowestDoorY - 50f)
            {
                yield return null;
                frames++;
                Assert.Less(Time.time - start, 90f, $"2 tur bitmedi ({loops} tur, {fall.WrapCount} taşınma, y {body.position.y:F0})");
                float vy = body.linearVelocity.y, fog = fall.FogEndMeters;
                Assert.That(vy - previousVy, Is.LessThan(0.5f), $"{Time.time - start:F1} s, y {body.position.y:F0}: hız sıçradı ({previousVy:F2} → {vy:F2}); takıldı");
                Assert.That(Quaternion.Angle(rotation, body.rotation), Is.LessThan(0.01f), "bakış döndü");
                Assert.That(new Vector2(body.position.x - column.x, body.position.z - column.z).magnitude, Is.LessThan(0.01f), "yatayda kaydı");
                int glow = GlowWithin(fog);
                Snapshot(fog, 0f, out bool content);
                float ms = streamer.LastBuildMs + (streamer.LastRefreshFrame == Time.frameCount ? streamer.LastRefreshMs : 0f);
                worstMs = Mathf.Max(worstMs, ms);
                bool looped = fall.LoopCount != loops, wrapped = fall.WrapCount != wraps;
                if (looped || wrapped)
                {
                    glowInFog += glowBefore + glow;
                    if (content || contentBefore) contentInFog++;
                    missing += MissingWalls(fog);
                    Assert.That(fog, Is.EqualTo(previousFog).Within(0.01f), "sis taşınma karesinde değişti");
                }
                else
                {
                    worstFogStep = Mathf.Max(worstFogStep, Mathf.Abs(fog - previousFog) - 2.2f * lastMove);
                }

                if (looped)
                {
                    loops = fall.LoopCount;
                    loopMs = Mathf.Max(loopMs, ms);
                    Assert.That(fall.WrapCount, Is.EqualTo(loops * open.WrapRepeats), "turdaki taşınma sayısı");
                    Assert.That(vy, Is.LessThan(-59f), "tepeye hızını yitirerek vardı");
                    Assert.That(body.position.y, Is.InRange(highestDoorY + open.TopStartMeters - 5f, highestDoorY + open.TopStartMeters + 0.1f), "varış yüksekliği");
                    Assert.That(fog, Is.EqualTo(open.TopFogEndMeters).Within(0.01f), "tepedeki sis");
                }

                wraps = fall.WrapCount;
                if (loops > 0 && body.position.y < highestDoorY && body.position.y > lowestDoorY) passedLit = Mathf.Max(passedLit, glow);
                glowBefore = glow;
                contentBefore = content;
                previousVy = vy;
                previousFog = fog;
                // Sis LateUpdate'te yazılır: bu karede okunan sis önceki karenin konumunundur.
                lastMove = looped || wrapped ? 0f : Mathf.Abs(body.position.y - previousY);
                previousY = body.position.y;
            }

            TestContext.WriteLine($"{loops} tur, {fall.WrapCount} taşınma, {frames} kare, {Time.time - start:F1} s; taşınmalarda sisin içinde ışık ve hale {glowInFog}, içerik {contentInFog}, " +
                                  $"eksik duvar {missing}; kapıların yanından geçerken en çok {passedLit} ışık; akışın en uzun karesi {worstMs:F2} ms (tepeye taşınmada {loopMs:F2}), sisin fazla adımı {worstFogStep:F3} m");
            Assert.That(glowInFog, Is.Zero, "taşınma karesinde görünen ışık");
            Assert.That(contentInFog, Is.Zero, "taşınma karesinde görünen kapı, rampa, köprü ya da küp");
            Assert.That(missing, Is.Zero, "taşınma karesinde duvar eksik");
            Assert.That(passedLit, Is.GreaterThan(0), "kapıların yanından geçerken ışık yok");
            Assert.That(worstFogStep, Is.LessThan(0.05f), "sis sıçradı");
            Assert.That(fall.LoopsSinceSafe, Is.EqualTo(2));
            Assert.That(fall.ReturnCount, Is.Zero);
        }

        /// <summary>Tepeden süren oyuncu rampaya düşünce orada durur ve sayaçlar sıfırlanır (sahanlığın ucundan atlayanın sütunu).</summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator TepedenDusen_RampadaDurur_SayacSifirlanir()
        {
            yield return Prepare();
            EndlessFall fall = targetObject.GetComponent<EndlessFall>();
            Vector3 from = fall.LastSafePosition;
            body.position = from + Vector3.down * 5f;
            targetObject.transform.position = body.position;
            float start = Time.time;
            while (fall.LoopCount == 0 || fall.AirSeconds > 0f)
            {
                yield return null;
                Assert.Less(Time.time - start, 60f, $"bir yere inmedi (y {body.position.y:F0}, {fall.LoopCount} tur)");
            }

            Vector3 landed = body.position;
            yield return new WaitForSeconds(1f);
            TestContext.WriteLine($"{Time.time - start:F1} s sonra y {landed.y:F1} m'de durdu (en alt kapı {lowestDoorY:F1}); 1 s'de {(body.position - landed).magnitude:F2} m kaydı");
            Assert.That(landed.y, Is.GreaterThan(lowestDoorY - 1f), "rampanın altına geçti");
            Assert.That((body.position - landed).magnitude, Is.LessThan(1f), "durmadı");
            Assert.That(fall.LoopCount, Is.EqualTo(1));
            Assert.That(fall.LoopsSinceSafe, Is.Zero, "tur sayacı sıfırlanmadı");
            Assert.That(fall.WrapsSinceSafe, Is.Zero, "taşınma sayacı sıfırlanmadı");
            Assert.That(fall.ReturnCount, Is.Zero);
        }

        // Ayağın içinde, en üstten en alta hiçbir şeye çarpmadan düşülebilen sütun (rampanın içinde, küp ve köprülerden 1.5 m uzak).
        private Vector3 FreeColumn()
        {
            var solids = new List<ConvexSolid>(legInterior.HangingSolids);
            legInterior.AddSolids(legCell.Bounds, solids);
            float cx = (float)legShaft.Room.CenterXMeters, cz = (float)legShaft.Room.CenterZMeters;
            float reach = (float)(legCell.Bounds.Max.X - legCell.Bounds.Min.X) * 0.5f - legShaft.Spec.RampWidth / 16f - 6f;
            for (float r = reach; r > 0f; r -= 4f)
            {
                for (int i = 0; i < 48; i++)
                {
                    float x = cx + r * Mathf.Cos(i * Mathf.PI / 24f), z = cz + r * Mathf.Sin(i * Mathf.PI / 24f);
                    bool free = true;
                    foreach (ConvexSolid s in solids)
                    {
                        if (x < s.Bounds.Min.X - 1.5 || x > s.Bounds.Max.X + 1.5 || z < s.Bounds.Min.Z - 1.5 || z > s.Bounds.Max.Z + 1.5) continue;
                        free = false;
                        break;
                    }

                    if (free) return new Vector3(x, lowestDoorY - 5f, z);
                }
            }

            throw new AssertionException("boş sütun yok");
        }

        // Sisin içinde duvarı olup da çizilmeyen parça sayısı.
        private int MissingWalls(float fog)
        {
            WorldSettings s = WorldSettings.Default;
            Vector3 eye = body.position + Vector3.up * 0.6f;
            var builder = new StructureGeometryBuilder();
            var geometry = new StructureGeometry();
            int cx = Mathf.FloorToInt(eye.x / (float)s.ChunkWorldSizeMeters), cy = Mathf.FloorToInt(eye.y / (float)s.ChunkHeightMeters);
            int cz = Mathf.FloorToInt(eye.z / (float)s.ChunkWorldSizeMeters);
            int rx = Mathf.CeilToInt(fog / (float)s.ChunkWorldSizeMeters), ry = Mathf.CeilToInt(fog / (float)s.ChunkHeightMeters), missing = 0;
            for (int x = cx - rx; x <= cx + rx; x++)
            {
                for (int y = cy - ry; y <= cy + ry; y++)
                {
                    for (int z = cz - rx; z <= cz + rx; z++)
                    {
                        var chunk = new Chunk3Coord(x, y, z);
                        Aabb bounds = Chunk3Math.BoundsOf(s, chunk);
                        if (Distance(eye, chunk) >= fog || !legCell.Bounds.TouchesRegion(bounds)) continue;

                        var part = new CellPart(chunk, legCell.Id);
                        if (streamer.IsNearCovering(part) || streamer.IsFarShowing(part)) continue;
                        builder.Build(legCell, bounds, geometry, true);
                        if (!geometry.IsEmpty) missing++;
                    }
                }
            }

            return missing;
        }

        /// <summary>
        /// Noclip açılınca sayaç sıfırlanır; noclip açıkken taşınma derinliğinin altında taşınma ve dönüş yok, sis yine
        /// yaklaşmıştır.
        /// </summary>
        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator NoclipAcikken_TasinmaVeDonusYok_SayacSifirlanir_SisYaklasir()
        {
            yield return Prepare();
            EndlessFall fall = targetObject.GetComponent<EndlessFall>();
            FacilitySupportOpening open = streamer.Growth.Ledger.Facility.Catalog.Support.Open;
            var noclip = targetObject.AddComponent<NoclipController>();
            noclip.Configure(targetObject.transform, null, streamer);
            fall.Configure(streamer, noclip, ~0);
            while (fall.WrapCount < 2)
            {
                yield return null;
                Assert.That(fall.ReturnCount, Is.Zero);
            }

            noclip.SetActive(true);
            yield return new WaitForFixedUpdate();
            Assert.That(fall.WrapsSinceSafe, Is.Zero, "noclip açılınca sayaç sıfırlanmadı");

            Vector3 deep = new Vector3(body.position.x, lowestDoorY - open.WrapDepthMeters - 40f, body.position.z);
            targetObject.transform.position = deep;
            body.position = deep;
            float start = Time.time;
            while (Time.time - start < 2f) yield return null;

            TestContext.WriteLine($"noclip: {fall.WrapCount} taşınma (2'de kaldı), dönüş {fall.ReturnCount}, sis {RenderSettings.fogStartDistance:F0}-{RenderSettings.fogEndDistance:F0} m");
            Assert.That(fall.WrapCount, Is.EqualTo(2), "noclip açıkken taşındı");
            Assert.That(fall.ReturnCount, Is.Zero, "noclip açıkken döndü");
            Assert.That((targetObject.transform.position - deep).magnitude, Is.LessThan(1f), "noclip açıkken yer değişti");
            Assert.That(RenderSettings.fogEndDistance, Is.EqualTo(open.FogNearEndMeters).Within(0.01f), "noclip'te sis yaklaşmadı");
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

        // Sisin bitişi içinde ışık veren lamba, hale ve ışığın aydınlattığı yer (menzili) sayısı.
        private readonly List<(Vector3 Position, float Reach)> glows = new List<(Vector3, float)>();

        private int GlowWithin(float fogEnd)
        {
            glows.Clear();
            streamer.CollectSupportGlow(glows);
            Vector3 eye = body.position + Vector3.up * 0.6f;
            int count = 0;
            foreach ((Vector3 position, float reach) in glows) if (Vector3.Distance(eye, position) - reach < fogEnd) count++;
            return count;
        }

        private bool AnyBuilt()
        {
            foreach (FacilitySupport s in streamer.Growth.Ledger.Facility.Supports) if (s.IsBuilt) return true;
            return false;
        }

        // Ayak kurulana kadar kayıtta açar; gövdeyi en alt sahanlığa koyar (yer kaydedilir), sonra korkuluğun ötesine,
        // sahanlığın ucunun 2 m ilerisine taşır (aşağısında rampa, catwalk ya da küp yok).
        private IEnumerator Prepare()
        {
            var library = LoadSceneLibrary();
            Assert.IsNotNull(library, "sahnenin modül kütüphanesi yok");
            CreateStreamer(withBody: true, farRange: 512f, definition: Core.Sites.WorldDefinition.Facility, modules: library, seed: LegSeed, kit: KitTestAssets.LoadKit());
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
            legShaft = shaft;
            legInterior = shape.InteriorOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
            legCell = piece.Cells[0];
            int last = shaft.Segments.Count - 1;
            double half = shaft.Spec.RampWidth / 32.0;
            shaft.GetSegmentLine(last, half, out Vec3 a, out Vec3 b);
            Vector3 along = new Vector3((float)(b.X - a.X), 0f, (float)(b.Z - a.Z)).normalized;
            float y = (float)shaft.Segments[last].EndY;
            var landing = new Vector3((float)((a.X + b.X) * 0.5), y + 1.05f, (float)((a.Z + b.Z) * 0.5));
            var jump = new Vector3((float)b.X, y + 1.05f, (float)b.Z) + along * 2f;
            lowestDoorY = y;
            TestContext.WriteLine($"{leg}: en alt kapı {y:F1} m, atlama noktası {jump}");

            // Normal sis (sahnede WorldAtmosphere kurar).
            RenderSettings.fogStartDistance = streamer.FogStartMeters;
            RenderSettings.fogEndDistance = streamer.FogEndMeters;
            var fall = targetObject.AddComponent<EndlessFall>();
            fall.Configure(streamer, null, ~0);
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

        // Çizilen parçalar, kameraya göre (chunk farkı); sisin bitişi içinde yürünen yüzeyli (kapı eşiği, rampa, catwalk,
        // küp) parça var mı? Uzaklık bütün yönlerde (yukarı ve aşağı bakış).
        private HashSet<(ulong, int, int, int)> Snapshot(float fogEnd, float margin, out bool content)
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
                if (distance < fogEnd && view.HasPlates && PlateDistance(eye, view, c) < fogEnd) content = true;
                if (distance < fogEnd + margin) result.Add((view.Part.CellId, c.X - cx, c.Y - cy, c.Z - cz));
            }

            return result;
        }

        // Yürünen yüzeylerin (köşelerinin) sıkı kutusuna uzaklık: chunk kutusu kaba kalır (küpün altındaki boş 32 m).
        private readonly List<Vector3> vertices = new List<Vector3>();

        private float PlateDistance(Vector3 eye, ChunkView3D view, Chunk3Coord c)
        {
            WorldSettings s = WorldSettings.Default;
            var origin = new Vector3(c.X * (float)s.ChunkWorldSizeMeters, c.Y * (float)s.ChunkHeightMeters, c.Z * (float)s.ChunkWorldSizeMeters);
            view.PlateMesh.GetVertices(vertices);
            if (vertices.Count == 0) return float.MaxValue;

            Vector3 min = vertices[0], max = vertices[0];
            foreach (Vector3 v in vertices)
            {
                min = Vector3.Min(min, v);
                max = Vector3.Max(max, v);
            }

            Vector3 q = Vector3.Max(origin + min, Vector3.Min(origin + max, eye));
            return (q - eye).magnitude;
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
