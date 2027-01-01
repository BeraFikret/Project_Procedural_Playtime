using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Interiors;
using ProjectProceduralPlaytime.Core.Kit;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// Taşıyıcı ayağın lambaları (DESIGN.md bölüm 21): aynı seed = aynı lambalar; rampada 40 m güvencesi; en alt kapının
    /// 60 m altında ışık yok; kapı açıklığı ve rampada 2.2 m baş boşluğu açık; oranlar.
    /// </summary>
    public class SupportLampTests
    {
        private const double Guarantee = 40.0, Headroom = 2.2, TubeHalf = 0.6, TubeDepth = 0.08;
        private static readonly int[] Seeds = { 12345, 0, -7, 1, 2, 3, 99, 2024, -12345, 777 };

        [Test]
        public void TenSeeds_LampsAreDeterministic_GuaranteeHolds_DarkBelow_NothingBlocked()
        {
            var ramp = new int[4];
            int legs = 0, doors = 0, halfDark = 0, catwalks = 0, catwalksLit = 0, cubes = 0, sites = 0, upper = 0, blocked = 0, below = 0, violations = 0;
            double worstGap = 0.0;
            foreach (int seed in Seeds)
            {
                foreach (FacilitySupportSize size in FacilitySupportRule.Default.Sizes)
                {
                    foreach (int belowDoors in FacilitySupportRule.Default.BelowSteps)
                    {
                        int above = 1 + (legs & 3), turns = legs % 4;
                        Shaft shaft = Build(size, above, belowDoors, seed, turns, out ShaftInterior interior);
                        SupportLamp[] lamps = SupportLampPlanner.Plan(seed, shaft, interior);
                        legs++;

                        // Baştan kurulan aynı ayak, aynı lambalar.
                        Shaft again = Build(size, above, belowDoors, seed, turns, out ShaftInterior otherInterior);
                        SupportLamp[] other = SupportLampPlanner.Plan(seed, again, otherInterior);
                        Assert.That(Describe(other), Is.EqualTo(Describe(lamps)));

                        var footprint = new RoomFootprint();
                        footprint.Compute(shaft.Room);
                        double lowest = shaft.Segments[shaft.Segments.Count - 1].EndY;
                        foreach (SupportLamp lamp in lamps)
                        {
                            double reach = lamp.Kind == SupportLampKind.Cube ? SupportLampRule.Default.CubeReach : 0.0;
                            if (lamp.Position.Y - reach < lowest - 60.0) below++;
                            if (Blocks(shaft, footprint, lamp)) blocked++;
                        }

                        double gap = WorstGap(shaft, footprint, lamps);
                        worstGap = Math.Max(worstGap, gap);
                        if (gap > Guarantee) violations++;

                        sites += interior.HangingSites.Count;
                        var dark = new Dictionary<int, int>();
                        foreach (SupportLamp lamp in lamps)
                        {
                            switch (lamp.Kind)
                            {
                                case SupportLampKind.Door:
                                    dark.TryGetValue(lamp.Door, out int n);
                                    dark[lamp.Door] = n + (lamp.State == KitLampState.Dark ? 1 : 0);
                                    break;
                                case SupportLampKind.Ramp: ramp[(int)lamp.State]++; break;
                                case SupportLampKind.Catwalk:
                                    catwalks++;
                                    if (lamp.IsGlowing) catwalksLit++;
                                    break;
                                case SupportLampKind.Cube: cubes++; break;
                                default: upper++; break;
                            }
                        }

                        Assert.That(dark.Count, Is.EqualTo(shaft.Rooms.Count), "her kapının lambası olmalı");
                        foreach (int n in dark.Values)
                        {
                            Assert.That(n, Is.LessThan(2), "kapıda yanan lamba kalmamış");
                            halfDark += n;
                        }

                        doors += dark.Count;
                    }
                }
            }

            double all = ramp[0] + ramp[1] + ramp[2];
            TestContext.WriteLine($"{legs} ayak, {doors} kapı (bir lambası sönük %{100.0 * halfDark / doors:F1}); rampa {all:F0} lamba: yanan %{100 * ramp[0] / all:F1}, " +
                                  $"titreyen %{100 * ramp[1] / all:F1}, sönük %{100 * ramp[2] / all:F1}; ışıksız en uzun yol {worstGap:F1} m; köprü {catwalks} (yanan %{100.0 * catwalksLit / catwalks:F1}); " +
                                  $"küp lambası {cubes}/{sites}; yukarıda ayak başına {upper / (double)legs:F1}");
            Assert.That(violations, Is.Zero, "rampada 40 m'de yanan lamba yok");
            Assert.That(below, Is.Zero, "en alt kapının 60 m altında ışık");
            Assert.That(blocked, Is.Zero, "lamba kapı açıklığını ya da baş boşluğunu kapatıyor");
            Assert.That(100 * ramp[0] / all, Is.EqualTo(55.0).Within(3.0));
            Assert.That(100 * ramp[1] / all, Is.EqualTo(5.0).Within(1.5));
            Assert.That(100.0 * halfDark / doors, Is.EqualTo(10.0).Within(3.0));
            Assert.That(100.0 * catwalksLit / catwalks, Is.EqualTo(60.0).Within(5.0));
        }

        [Test]
        public void OtherSeed_OtherLamps()
        {
            FacilitySupportSize size = FacilitySupportRule.Default.Sizes[0];
            Shaft shaft = Build(size, 2, 14, 5, 0, out ShaftInterior interior);
            Assert.That(Describe(SupportLampPlanner.Plan(6, shaft, interior)), Is.Not.EqualTo(Describe(SupportLampPlanner.Plan(5, shaft, interior))));
        }

        private static Shaft Build(FacilitySupportSize size, int above, int below, int seed, int turns, out ShaftInterior interior)
        {
            FacilitySupportOpening open = FacilitySupportOpening.Default;
            var layout = new FacilitySupportLayout(size.DiameterMeters, size.Sides, size.IntervalMeters, above, below, seed, open.TopExtensionMeters, open.BottomExtensionMeters);
            var shape = new FacilitySupportShape(layout, HangingRule.Default);
            var frame = new GrowthFrame(100.0, 0, -50.0);
            interior = shape.InteriorOf(77, frame, turns, 32, 128, -16);
            return shape.ShaftOf(77, frame, turns, 32, 128, -16);
        }

        private static string Describe(SupportLamp[] lamps)
        {
            var lines = new List<string>();
            foreach (SupportLamp l in lamps) lines.Add($"{l.Kind} {l.State} {l.Hash:X} {l.Position.X:R} {l.Position.Y:R} {l.Position.Z:R} {l.Facing.X:R} {l.Along.Y:R} {l.Door}");
            return string.Join("\n", lines);
        }

        // Rampa boyunca yanan iki ışık (Yanıyor lambası ya da kapı) arasındaki en uzun yürüyüş; lambaların yolu konumlarından bulunur.
        private static double WorstGap(Shaft shaft, RoomFootprint footprint, SupportLamp[] lamps)
        {
            var marks = new List<double>();
            double walked = 0.0;
            for (int i = 0; i < shaft.Segments.Count; i++)
            {
                RampSegment s = shaft.Segments[i];
                Shaft.GetPathLine(shaft.Spec, footprint, s.Edge, 0.0, out Vec3 a, out Vec3 b);
                Vec3 flat = b - a;
                double length = SupportLampPlanner.WalkLength(shaft, footprint, i), size = Vec3.Dot(flat, flat);
                bool door = false;
                foreach (SupportLamp lamp in lamps)
                {
                    if (lamp.State != KitLampState.Lit || lamp.Kind != SupportLampKind.Ramp && lamp.Kind != SupportLampKind.Door) continue;

                    var offset = new Vec3(lamp.Position.X - a.X, 0.0, lamp.Position.Z - a.Z);
                    double t = Vec3.Dot(offset, flat) / size;
                    Vec3 away = offset - flat * t;
                    double above = lamp.Position.Y - (s.StartY + (s.EndY - s.StartY) * t);
                    if (t < 0.0 || t > 1.0 || Vec3.Dot(away, away) > 0.01 || above < 0.0 || above > 4.0) continue;
                    if (lamp.Kind == SupportLampKind.Door) door = true;
                    else marks.Add(walked + t * length);
                }

                if (door) marks.Add(walked + length * 0.5);
                walked += length;
            }

            marks.Sort();
            double worst = Math.Max(marks[0], walked - marks[marks.Count - 1]);
            for (int i = 1; i < marks.Count; i++) worst = Math.Max(worst, marks[i] - marks[i - 1]);
            return worst;
        }

        // Lambanın gövdesi (uzun ekseni boyunca noktalar, iki derinlikte) bir kapı açıklığının önünde ya da rampanın yürünen
        // şeridinin 2.2 m üstüne kadar olan hacimde mi?
        private static bool Blocks(Shaft shaft, RoomFootprint footprint, SupportLamp lamp)
        {
            for (int k = -4; k <= 4; k++)
            {
                for (int d = 0; d < 2; d++)
                {
                    Vec3 p = lamp.Position + lamp.Along * (k / 4.0 * TubeHalf * lamp.Scale) + lamp.Facing * (d * TubeDepth * lamp.Scale);
                    foreach (PrismRoom room in shaft.Rooms)
                    {
                        RoomOpening o = room.ExtraOpenings[0];
                        double sill = (room.FloorY + o.Sill) / 16.0;
                        if (p.Y < sill || p.Y > sill + o.Height / 100.0) continue;

                        Vec3 middle = (footprint.Inner[o.Edge] + footprint.Inner[footprint.Next(o.Edge)]) * 0.5;
                        var offset = new Vec3(p.X - middle.X, 0.0, p.Z - middle.Z);
                        if (Math.Abs(Vec3.Dot(offset, footprint.Along(o.Edge))) < o.Width / 200.0 && Math.Abs(Vec3.Dot(offset, footprint.Normals[o.Edge])) < 2.0) return true;
                    }

                    for (int i = 0; i < shaft.Segments.Count; i++)
                    {
                        RampSegment s = shaft.Segments[i];
                        if (p.Y < Math.Min(s.StartY, s.EndY) || p.Y > Math.Max(s.StartY, s.EndY) + Headroom) continue;

                        Shaft.GetPathLine(shaft.Spec, footprint, s.Edge, 0.0, out Vec3 a, out Vec3 b);
                        Vec3 flat = b - a;
                        var offset = new Vec3(p.X - a.X, 0.0, p.Z - a.Z);
                        double t = Vec3.Dot(offset, flat) / Vec3.Dot(flat, flat), inward = -Vec3.Dot(offset, footprint.Normals[s.Edge]);
                        double above = p.Y - (s.StartY + (s.EndY - s.StartY) * t);
                        double width = shaft.Spec.RampWidth / 16.0 - shaft.Spec.RailThicknessCentimeters / 100.0;
                        if (t > 0.0 && t < 1.0 && inward > -0.01 && inward < width && above > 0.0 && above < Headroom) return true;
                    }
                }
            }

            return false;
        }
    }
}
