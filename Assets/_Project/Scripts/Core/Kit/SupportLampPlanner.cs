using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Hashing;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Taşıyıcı ayağın lambaları: (ayağın seed'i, şaft, iç dolgu)'nun saf fonksiyonu; kendi hash kanalı. Yerleşimi ve kaydı
    /// etkilemez. Durumlar tamsayıyla seçilir.
    /// <para>
    /// Rampada güvence: iki kapı arasındaki lambaların aralığı RampSpacing'i geçmez ve yanmayan bir lambadan sonraki hep
    /// yanar; yanan iki ışık (ya da kapı) arası böylece en çok iki aralıktır (40 m). Yanma şansı bu kurala göre
    /// ayarlanır ki toplam oran RampLitPercent'te kalsın.
    /// </para>
    /// </summary>
    public static class SupportLampPlanner
    {
        // Lamba 1.2 m'dir: kenarın köşesine bundan yakın durmaz; aralık hesabı iki uçtaki bu kaymayı önceden düşer.
        private const double CornerMargin = 0.7;

        // Köprü lambası korkuluğun üstünde dik durur (boyu 1.2 × 0.7 m).
        private const double CatwalkScale = 0.7, TubeLength = 1.2;

        private static readonly Vec3 Up = new Vec3(0.0, 1.0, 0.0), Down = new Vec3(0.0, -1.0, 0.0), East = new Vec3(1.0, 0.0, 0.0);

        public static SupportLamp[] Plan(int seed, Shaft shaft, ShaftInterior interior, SupportLampRule rule = null)
        {
            if (shaft == null) throw new ArgumentNullException(nameof(shaft));
            rule ??= SupportLampRule.Default;
            ulong id = shaft.Spec.Id;
            ulong hash = WorldHash.Hash(seed, unchecked((int)id), unchecked((int)(id >> 32)), HashChannel.SupportLamps);
            var footprint = new RoomFootprint();
            footprint.Compute(shaft.Room);
            var lamps = new List<SupportLamp>();
            var doorSegments = new List<int>();
            double lowest = AddDoors(shaft, footprint, SiteRandom.Draw(hash, (int)SupportLampKind.Door), rule, lamps, doorSegments);
            AddRamp(shaft, footprint, SiteRandom.Draw(hash, (int)SupportLampKind.Ramp), rule, lamps, doorSegments);
            if (interior != null)
            {
                AddCatwalks(shaft, interior, footprint, SiteRandom.Draw(hash, (int)SupportLampKind.Catwalk), rule, lamps);
                AddCubes(interior, SiteRandom.Draw(hash, (int)SupportLampKind.Cube), rule, lowest, lamps);
            }

            if (!shaft.Spec.HasCeiling) AddUpper(shaft, footprint, SiteRandom.Draw(hash, (int)SupportLampKind.Upper), rule, lamps);
            return lamps.ToArray();
        }

        /// <summary>Rampa diliminin orta çizgideki (yürüyüş) boyu.</summary>
        public static double WalkLength(Shaft shaft, RoomFootprint footprint, int segment)
        {
            RampSegment s = shaft.Segments[segment];
            Shaft.GetPathLine(shaft.Spec, footprint, s.Edge, StructureUnits.ToMeters(shaft.Spec.RampWidth) * 0.5, out Vec3 a, out Vec3 b);
            return Length(new Vec3(b.X - a.X, s.EndY - s.StartY, b.Z - a.Z));
        }

        private static double AddDoors(Shaft shaft, RoomFootprint footprint, ulong hash, SupportLampRule rule, List<SupportLamp> lamps, List<int> segments)
        {
            double lowest = double.MaxValue;
            for (int s = 0; s < shaft.Rooms.Count; s++)
            {
                PrismRoom room = shaft.Rooms[s];
                if (room.ExtraOpenings.Count == 0) continue;

                RoomOpening opening = room.ExtraOpenings[0];
                double y = StructureUnits.ToMeters(room.FloorY + opening.Sill);
                lowest = Math.Min(lowest, y);
                segments.Add(LandingAt(shaft, opening.Edge, y));
                Vec3 middle = (footprint.Inner[opening.Edge] + footprint.Inner[footprint.Next(opening.Edge)]) * 0.5;
                Vec3 along = footprint.Along(opening.Edge), inward = footprint.Normals[opening.Edge] * -1.0;
                double side = opening.Width / 200.0 + rule.DoorSide;
                ulong h = SiteRandom.Draw(hash, s);
                int dark = SiteRandom.Pick(h, 1, 100) < rule.DoorHalfDarkPercent ? SiteRandom.Pick(h, 2, 2) : -1;
                for (int k = 0; k < 2; k++)
                {
                    Vec3 at = middle + along * (k == 0 ? -side : side);
                    lamps.Add(new SupportLamp(SupportLampKind.Door, new Vec3(at.X, y + rule.DoorHeight, at.Z), Up, inward,
                        k == dark ? KitLampState.Dark : KitLampState.Lit, SiteRandom.Draw(h, 10 + k), s));
                }
            }

            return lowest;
        }

        private static int LandingAt(Shaft shaft, int edge, double y)
        {
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                RampSegment s = shaft.Segments[i];
                if (s.IsLanding && s.Edge == edge && Math.Abs(s.StartY - y) < 0.01) return i;
            }

            throw new InvalidOperationException($"Kapının sahanlığı yok: kenar {edge}, y {y}.");
        }

        private static void AddRamp(Shaft shaft, RoomFootprint footprint, ulong hash, SupportLampRule rule, List<SupportLamp> lamps, List<int> doors)
        {
            // starts[i]: dilimin başına kadar yürüyüş yolu.
            var starts = new double[shaft.Segments.Count + 1];
            for (int i = 0; i < shaft.Segments.Count; i++) starts[i + 1] = starts[i] + WalkLength(shaft, footprint, i);
            doors.Sort();
            int darkPercent = 100 - rule.RampLitPercent;
            for (int d = 0; d + 1 < doors.Count; d++)
            {
                double from = Middle(starts, doors[d]), to = Middle(starts, doors[d + 1]);
                int count = Math.Max(1, (int)Math.Ceiling((to - from) / (rule.RampSpacing - CornerMargin)));
                bool previousLit = true; // Kapının kendi lambaları.
                int segment = doors[d];
                for (int k = 1; k < count; k++)
                {
                    double walked = from + (to - from) * k / count;
                    while (segment + 1 < shaft.Segments.Count && starts[segment + 1] <= walked) segment++;
                    ulong h = SiteRandom.Draw(hash, d * 1000 + k);

                    // Uzun dönem oran: yanmayan = q / (1 + q) olsun diye q = d / (1 - d); ilk lamba doğrudan d.
                    bool lit = !previousLit || SiteRandom.Pick(h, 1, k == 1 ? 100 : rule.RampLitPercent) >= darkPercent;
                    KitLampState state = lit ? KitLampState.Lit
                        : SiteRandom.Pick(h, 2, darkPercent) < rule.RampFlickerPercent ? KitLampState.Flickering : KitLampState.Dark;
                    previousLit = lit;
                    lamps.Add(OnRampWall(shaft, footprint, segment, (walked - starts[segment]) / (starts[segment + 1] - starts[segment]), rule.RampHeight, state, h));
                }
            }
        }

        private static double Middle(double[] starts, int segment) => (starts[segment] + starts[segment + 1]) * 0.5;

        private static SupportLamp OnRampWall(Shaft shaft, RoomFootprint footprint, int segment, double t, double height, KitLampState state, ulong hash)
        {
            RampSegment s = shaft.Segments[segment];
            Shaft.GetPathLine(shaft.Spec, footprint, s.Edge, 0.0, out Vec3 a, out Vec3 b);
            Vec3 line = new Vec3(b.X - a.X, s.EndY - s.StartY, b.Z - a.Z);
            double length = Length(line), margin = CornerMargin / length;
            t = Math.Max(margin, Math.Min(1.0 - margin, t));
            var at = new Vec3(a.X + line.X * t, s.StartY + line.Y * t + height, a.Z + line.Z * t);
            return new SupportLamp(SupportLampKind.Ramp, at, line * (1.0 / length), footprint.Normals[s.Edge] * -1.0, state, hash);
        }

        private static void AddCatwalks(Shaft shaft, ShaftInterior interior, RoomFootprint footprint, ulong hash, SupportLampRule rule, List<SupportLamp> lamps)
        {
            double rail = StructureUnits.CentimetersToMeters(shaft.Spec.RailThicknessCentimeters);
            double inset = StructureUnits.ToMeters(shaft.Spec.RampWidth) - rail * 0.5;
            double top = StructureUnits.CentimetersToMeters(shaft.Spec.RailHeightCentimeters) + TubeLength * CatwalkScale * 0.5;
            for (int b = 0; b < interior.BandCount; b++)
            {
                InteriorBandSpec band = interior.GetBandSpec(b);
                if (!band.HasConnector) continue;

                ulong h = SiteRandom.Draw(hash, b);
                RampSegment s = shaft.Segments[band.ConnectorSegment];
                Shaft.GetPathLine(shaft.Spec, footprint, s.Edge, inset, out Vec3 from, out Vec3 to);
                Vec3 along = (to - from) * (1.0 / Length(to - from));
                double side = SiteRandom.Pick(h, 1, 2) == 0 ? 1.0 : -1.0;
                Vec3 at = (from + to) * 0.5 + along * (side * (Shaft.ConnectorWidthMeters * 0.5 + 0.12));
                lamps.Add(new SupportLamp(SupportLampKind.Catwalk, new Vec3(at.X, s.StartY + top, at.Z), Up, along * -side,
                    SiteRandom.Pick(h, 2, 100) < rule.CatwalkLitPercent ? KitLampState.Lit : KitLampState.Dark, h, scale: CatwalkScale));
            }
        }

        private static void AddCubes(ShaftInterior interior, ulong hash, SupportLampRule rule, double lowestDoor, List<SupportLamp> lamps)
        {
            for (int i = 0; i < interior.HangingSites.Count; i++)
            {
                ulong h = SiteRandom.Draw(hash, interior.HangingSites[i].Slot);
                if (SiteRandom.Pick(h, 1, 100) >= rule.CubePercent) continue;

                Aabb box = interior.HangingSolids[i].Bounds;
                if (box.Min.Y - rule.CubeReach < lowestDoor - rule.DarkBelow) continue;
                lamps.Add(new SupportLamp(SupportLampKind.Cube, new Vec3((box.Min.X + box.Max.X) * 0.5, box.Min.Y, (box.Min.Z + box.Max.Z) * 0.5),
                    East, Down, KitLampState.Lit, h));
            }
        }

        private static void AddUpper(Shaft shaft, RoomFootprint footprint, ulong hash, SupportLampRule rule, List<SupportLamp> lamps)
        {
            int height = 0;
            for (int i = 0; ; i++)
            {
                ulong h = SiteRandom.Draw(hash, i);
                height += rule.UpperGapMin + SiteRandom.Pick(h, 1, rule.UpperGapMax - rule.UpperGapMin + 1);
                double y = StructureUnits.ToMeters(shaft.Spec.TopLandingY) + height;
                if (height > rule.UpperLimit || y > StructureUnits.ToMeters(shaft.Spec.TopY) - 2.0) return;

                int edge = SiteRandom.Pick(h, 2, footprint.Count);
                Vec3 at = (footprint.Inner[edge] + footprint.Inner[footprint.Next(edge)]) * 0.5;
                lamps.Add(new SupportLamp(SupportLampKind.Upper, new Vec3(at.X, y, at.Z), Up, footprint.Normals[edge] * -1.0, KitLampState.Lit, h));
            }
        }

        private static double Length(Vec3 v) => Math.Sqrt(Vec3.Dot(v, v));
    }
}
