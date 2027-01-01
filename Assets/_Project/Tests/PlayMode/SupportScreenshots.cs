using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Taşıyıcı ayağın karanlığının görüntüleri (DESIGN.md bölüm 21), gerçek sahnede. Yalnızca PPP_SCREENSHOTS varken ve
    /// grafikli; Masaüstü/PPP-Screenshots/Ayak'a yazar.
    /// </summary>
    public sealed class SupportScreenshots : SceneShotBase
    {
        private Shaft shaft;
        private ShaftInterior interior;
        private Vector3 center;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator AyakGoruntuleri()
        {
            IgnoreUnless("PPP_SCREENSHOTS");
            yield return LoadScene("Ayak");
            FacilitySupport support = FindLeg();
            GrowthPiece piece = streamer.Growth.Ledger.Pieces[support.PieceIndex];
            int entry = support.Layout.Entry;

            // 1) Galeriden açık büyük kapıya.
            Door(piece, entry, out Vector3 sill, out Vector3 inward);
            Vector3 eye = sill - inward * 14f + Vector3.up * 1.7f;
            yield return LookFrom(eye, sill + Vector3.up * 2.2f);
            Assert.IsTrue(streamer.TryGetDoor(DoorId(piece, entry), out DoorView door), "büyük kapı görünmüyor");
            if (door.State == DoorState.Closed) Assert.IsTrue(streamer.TryToggleDoor(door));
            for (int i = 0; i < 20000 && door.State != DoorState.Open; i++) yield return null;
            yield return Capture(eye, sill + Vector3.up * 2.2f, "1-galeriden-kapiya");

            Vector3 platform = sill + inward * 4f + Vector3.up * 1.7f;
            yield return Capture(platform, platform + inward * 50f + Vector3.down * 9f, "2-platformdan-karsiya");
            Vector3 edge = sill + inward * 4.7f + Vector3.up * 1.7f;
            yield return Capture(edge, edge + Vector3.down * 50f + inward * 9f, "3-platformdan-asagi");
            yield return Capture(edge, edge + Vector3.up * 50f + inward * 9f, "4-platformdan-yukari");

            // 5) Rampada, girişten sonra iki kapının ortasında.
            int segment = NearestSegment(sill.y - 0.45f * support.Layout.IntervalMeters);
            shaft.GetSegmentLine(segment, 2.3, out Vec3 a, out Vec3 b);
            Vector3 from = ToVector(a) + Vector3.up * ((float)shaft.Segments[segment].StartY + 1.7f);
            Vector3 to = ToVector(b) + Vector3.up * ((float)shaft.Segments[segment].EndY + 1.7f);
            yield return Capture(from, from + (to - from).normalized * 12f + (center - from).normalized * 1.5f + Vector3.down * 2.5f, "5-rampada");

            // 6) Bağlantı köprüsünün ucundan en yakın kapıya.
            FindBridge(piece, out Vector3 bridge);
            Vector3 best = Vector3.zero;
            float nearest = float.MaxValue;
            for (int k = 0; k < piece.Sockets.Length; k++)
            {
                Door(piece, k, out Vector3 s, out _);
                float d = Vector3.Distance(s, bridge);
                if (d < nearest) (nearest, best) = (d, s);
            }

            yield return Capture(bridge, best + Vector3.up * 2f, "6-koprude-kapiya");
            TestContext.WriteLine($"  kapı {nearest:F0} m uzakta");

            // 7) Düşerken yukarı: en alt kapının 45 m altında.
            Door(piece, piece.Sockets.Length - 1, out Vector3 last, out Vector3 lastIn);
            Vector3 falling = last + lastIn * 14f + Vector3.down * 45f;
            yield return Capture(falling, last + Vector3.up * 20f + lastIn * 30f, "7-duserken-yukari");
            TestContext.WriteLine($"{support}; {streamer.SupportLightCount} ışık, {streamer.SupportShadowedCount} gölgeli. Görüntüler: {folder}");
        }

        private FacilitySupport FindLeg()
        {
            Assert.IsTrue(player.GetComponent<NoclipController>().JumpToNearestSupport(true, out FacilitySupport support), "ayak yok");
            GrowthPiece piece = streamer.Growth.Ledger.Pieces[support.PieceIndex];
            var shape = (FacilitySupportShape)piece.Shape;
            LedgerEntry e = piece.Entry;
            shaft = shape.ShaftOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
            interior = shape.InteriorOf(piece.CellIds[0], e.Frame, e.QuarterTurns, e.OffsetX, e.OffsetY, e.OffsetZ);
            center = new Vector3((float)shaft.Room.CenterXMeters, 0f, (float)shaft.Room.CenterZMeters);
            return support;
        }

        private ulong DoorId(GrowthPiece piece, int k)
        {
            StructureCell cell = piece.Cells[0];
            return cell.Portals[cell.IndexOfSlot(piece.Sockets[k].Slot)].DoorId;
        }

        // Eşiğin iç yüzdeki ortası (duvar 1 m) ve ayağın içine bakan yön.
        private void Door(GrowthPiece piece, int k, out Vector3 sill, out Vector3 inward)
        {
            GrowthSocket s = piece.Sockets[k];
            sill = new Vector3((float)s.X, s.Y / 16f, (float)s.Z);
            Vector3 toCenter = center - new Vector3(sill.x, 0f, sill.z);
            inward = toCenter.normalized;
            sill += inward;
        }

        private int NearestSegment(float y)
        {
            int best = 0;
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                if (Mathf.Abs((float)shaft.Segments[i].StartY - y) < Mathf.Abs((float)shaft.Segments[best].StartY - y)) best = i;
            }

            return best;
        }

        // Bir kapıya ~45 m uzaktaki bağlantı köprüsü: rampanın iç kenarından 8 m içeride.
        private void FindBridge(GrowthPiece piece, out Vector3 eye)
        {
            var bridges = new List<InteriorBandSpec>();
            for (int b = 0; b < interior.BandCount; b++) if (interior.GetBandSpec(b).HasConnector) bridges.Add(interior.GetBandSpec(b));
            Assert.That(bridges, Is.Not.Empty, "köprü yok");
            eye = Vector3.zero;
            float score = float.MaxValue;
            foreach (InteriorBandSpec band in bridges)
            {
                float x = (float)band.LandingEdge / 16f - 2.5f, nearest = float.MaxValue;
                var at = new Vector3((float)(band.CenterX + band.AxisX * x), band.LandingY / 16f + 1.7f, (float)(band.CenterZ + band.AxisZ * x));
                for (int k = 0; k < piece.Sockets.Length; k++)
                {
                    Door(piece, k, out Vector3 s, out _);
                    nearest = Mathf.Min(nearest, Vector3.Distance(s, at));
                }

                // Kapıya 45 m'ye en yakın olanı.
                if (Mathf.Abs(nearest - 45f) < score) (score, eye) = (Mathf.Abs(nearest - 45f), at);
            }
        }
    }
}
