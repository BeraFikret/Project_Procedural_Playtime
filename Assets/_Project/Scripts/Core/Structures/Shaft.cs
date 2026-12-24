using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// ShaftSpec'ten üretilen yapı: boru odası, rampa dilimleri ve korkuluk. Aynı duvar kenarında iki kapı
    /// varsa boru üst üste bölümlere (ayrı odalara) ayrılır; her bölümde bir kenarda en çok bir kapı olur.
    /// </summary>
    public sealed class Shaft
    {
        // Bölüm sınırı kapının üst kenarından en az bu kadar yukarıdadır (2.4 m, 1/16 m'ye yukarı yuvarlanmış).
        private const int DoorClearance = 39;

        private readonly RampSegment[] segments;
        private readonly ConvexSolid[] solids;
        private readonly PrismRoom[] rooms;
        private readonly int[] portalSlots;

        public ShaftSpec Spec { get; }

        /// <summary>En üst bölüm; bölünmemiş şaftta borunun tamamı.</summary>
        public PrismRoom Room => rooms[0];

        /// <summary>Yukarıdan aşağıya bölümler. Hepsinin ayak izi aynıdır.</summary>
        public IReadOnlyList<PrismRoom> Rooms => rooms;

        /// <summary>Portal kurucusunda: istenen her kapının hücredeki numarası (CellPortal.Slot), aynı sırayla.</summary>
        public IReadOnlyList<int> PortalSlots => portalSlots;

        /// <summary>Yukarıdan aşağıya rampa dilimleri.</summary>
        public IReadOnlyList<RampSegment> Segments => segments;

        /// <summary>Önce dilimler (Segments ile aynı sırada), sonra aynı sırada korkulukları, en son uç korkuluğu.</summary>
        public IReadOnlyList<ConvexSolid> Solids => solids;

        /// <param name="centerX">Merkez (metre); en yakın 1/65536 m'ye oturtulur.</param>
        /// <param name="doorLevels">Kapısı olacak katlar (0 = en üst platform). Diğer platformların duvarı doludur.</param>
        public Shaft(ShaftSpec spec, double centerX, double centerZ, params int[] doorLevels)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));

            // M4b rampası: tek portal (başlangıç kenarı, en üst platform), sonra kat ritmi.
            segments = RampPlanner.Plan(spec, new[] { new RampPortal(spec.StartEdge, spec.TopLandingY) });

            PrismRoom room = CreateSection(spec, spec.FloorY, spec.TopY, centerX, centerZ);
            foreach (int level in doorLevels)
            {
                // Eşik platformun yüzeyiyle aynı hizadadır.
                int sill = spec.TopLandingY - level * spec.LevelRise - spec.FloorY;
                room = room.WithRaisedDoor(LandingOf(level).Edge, sill);
            }

            rooms = new[] { room };
            portalSlots = new int[0];
            solids = CreateSolids();
        }

        /// <summary>
        /// İstenen kapılarla şaft: RampPlanner her kapıya bir iniş platformu koyar. Talep karşılanamıyorsa
        /// ArgumentException atar.
        /// </summary>
        public Shaft(ShaftSpec spec, double centerX, double centerZ, IReadOnlyList<RampPortal> doors)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (doors == null) throw new ArgumentNullException(nameof(doors));

            segments = RampPlanner.Plan(spec, doors);
            rooms = spec.SectionHeight > 0
                ? CreateFixedSections(spec, doors, centerX, centerZ, out portalSlots)
                : CreateSections(spec, doors, centerX, centerZ, out portalSlots);
            solids = CreateSolids();
        }

        public StructureCell ToCell(PortalLink[] links = null) =>
            new StructureCell(Spec.Id, CellKind.Shaft, rooms, solids, links);

        private static PrismRoom CreateSection(ShaftSpec spec, int bottom, int top, double centerX, double centerZ)
        {
            bool isLowest = bottom == spec.FloorY;
            bool isHighest = top == spec.TopY;
            return PrismRoom.CreateShaft(
                    spec.Id, 0, 0, spec.Radius, spec.Sides, spec.WallCentimeters, bottom, top - bottom,
                    isLowest, isHighest && spec.HasCeiling)
                .MovedToExact(centerX, centerZ);
        }

        // Kapıları yukarıdan aşağıya bölümlere dağıtır; bir kenar ikinci kez görülünce yeni bölüm başlar.
        private static PrismRoom[] CreateSections(
            ShaftSpec spec, IReadOnlyList<RampPortal> doors, double centerX, double centerZ, out int[] slots)
        {
            var order = new int[doors.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => doors[a].Y != doors[b].Y
                ? doors[b].Y.CompareTo(doors[a].Y)
                : doors[a].Edge.CompareTo(doors[b].Edge));

            var splits = new List<int>();
            var sectionOf = new int[doors.Count];
            var edgesInSection = new HashSet<int>();
            int lowestInSection = int.MaxValue;
            foreach (int index in order)
            {
                RampPortal door = doors[index];
                if (!edgesInSection.Add(door.Edge))
                {
                    // Sınır, bu kapının üst kenarıyla bölümün en alçak kapısının eşiği arasında, 0.25 m adımlı.
                    int low = door.Y + DoorClearance;
                    int split = Coordinates.WorldMath.FloorDiv((low + lowestInSection) / 2, PrismRoom.VerticalStep)
                                * PrismRoom.VerticalStep;
                    if (split < low) split += PrismRoom.VerticalStep;
                    if (split > lowestInSection || split - spec.FloorY < PrismRoom.MinHeight)
                    {
                        throw new ArgumentException($"{door}: aynı kenardaki iki kapı bölümlere ayrılamıyor.", nameof(doors));
                    }

                    splits.Add(split);
                    edgesInSection.Clear();
                    edgesInSection.Add(door.Edge);
                }

                sectionOf[index] = splits.Count;
                lowestInSection = door.Y;
            }

            var result = new PrismRoom[splits.Count + 1];
            for (int s = 0; s < result.Length; s++)
            {
                int top = s == 0 ? spec.TopY : splits[s - 1];
                int bottom = s == splits.Count ? spec.FloorY : splits[s];
                result[s] = CreateSection(spec, bottom, top, centerX, centerZ);
            }

            slots = new int[doors.Count];
            for (int i = 0; i < doors.Count; i++)
            {
                int s = sectionOf[i];
                result[s] = result[s].WithRaisedDoor(doors[i].Edge, doors[i].Y - result[s].FloorY);
                slots[i] = CellPortal.SlotOf(s, doors[i].Edge);
            }

            return result;
        }

        // Sınırlar ShaftSpec'ten gelir; bir bölümde bir kenarda en çok bir kapı olabilir.
        private static PrismRoom[] CreateFixedSections(
            ShaftSpec spec, IReadOnlyList<RampPortal> doors, double centerX, double centerZ, out int[] slots)
        {
            var result = new PrismRoom[spec.SectionCount];
            for (int s = 0; s < result.Length; s++)
            {
                result[s] = CreateSection(spec, spec.SectionBottom(s), spec.SectionTop(s), centerX, centerZ);
            }

            slots = new int[doors.Count];
            var used = new HashSet<int>();
            for (int i = 0; i < doors.Count; i++)
            {
                RampPortal door = doors[i];
                int s = spec.SectionOf(door.Y);
                slots[i] = CellPortal.SlotOf(s, door.Edge);
                if (!used.Add(slots[i]))
                {
                    throw new ArgumentException($"{door}: bölüm {s}'de bu kenarda zaten kapı var.", nameof(doors));
                }

                if (door.Y + DoorClearance > spec.SectionTop(s) || door.Y < spec.SectionBottom(s))
                {
                    throw new ArgumentException($"{door}: kapı bölüm {s}'nin sınırına taşıyor.", nameof(doors));
                }

                result[s] = result[s].WithRaisedDoor(door.Edge, door.Y - result[s].FloorY);
            }

            return result;
        }

        /// <summary>Katın iniş platformu; 0 en üsttekidir.</summary>
        public RampSegment LandingOf(int level)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level), level, "Negatif olamaz.");

            int seen = 0;
            foreach (RampSegment segment in segments)
            {
                if (segment.IsLanding && seen++ == level) return segment;
            }

            throw new ArgumentOutOfRangeException(nameof(level), level, "Böyle bir kat yok.");
        }

        /// <summary>Kat platformunun yürünen yüzeyinin ortası.</summary>
        public Vec3 GetLandingCenter(int level)
        {
            RampSegment landing = LandingOf(level);
            var footprint = new RoomFootprint();
            footprint.Compute(Room);
            Vec3 wall = (footprint.Inner[landing.Edge] + footprint.Inner[footprint.Next(landing.Edge)]) * 0.5;
            Vec3 center = wall - footprint.Normals[landing.Edge] * (StructureUnits.ToMeters(Spec.RampWidth) * 0.5);
            return At(center, landing.StartY);
        }

        private ConvexSolid[] CreateSolids()
        {
            var footprint = new RoomFootprint();
            footprint.Compute(Room);
            double width = StructureUnits.ToMeters(Spec.RampWidth);
            double thickness = StructureUnits.CentimetersToMeters(Spec.RampThicknessCentimeters);
            double railHeight = StructureUnits.CentimetersToMeters(Spec.RailHeightCentimeters);
            double railThickness = StructureUnits.CentimetersToMeters(Spec.RailThicknessCentimeters);

            var result = new List<ConvexSolid>(segments.Length * 2 + 1);
            for (int i = 0; i < segments.Length; i++)
            {
                result.Add(CreateStrip(footprint, i, 0.0, width, -thickness, thickness, true));
            }

            for (int i = 0; i < segments.Length; i++)
            {
                result.Add(CreateStrip(footprint, i, width - railThickness, width, 0.0, railHeight, false));
            }

            result.Add(CreateEndRail(footprint, width - railThickness, railThickness, railHeight));
            return result.ToArray();
        }

        // Dilim boyunca giden şerit: duvardan from-to uzaklığı arasında, yüzeyden offset kadar yukarıda başlar.
        private ConvexSolid CreateStrip(
            RoomFootprint footprint, int index, double from, double to, double offset, double height, bool isWalkable)
        {
            RampSegment segment = segments[index];
            GetCorners(footprint, segment.Edge, out int start, out int end);
            return ConvexSolid.CreateSlab(
                At(footprint.InsetCorner(start, from), segment.StartY + offset),
                At(footprint.InsetCorner(start, to), segment.StartY + offset),
                At(footprint.InsetCorner(end, from), segment.EndY + offset),
                At(footprint.InsetCorner(end, to), segment.EndY + offset),
                height, isWalkable, index == 0, index == segments.Length - 1);
        }

        // En üst platformun açıkta kalan başını kapatır.
        private ConvexSolid CreateEndRail(RoomFootprint footprint, double width, double thickness, double height)
        {
            RampSegment top = segments[0];
            GetCorners(footprint, top.Edge, out int start, out int end);
            Vec3 outer = At(footprint.InsetCorner(start, 0.0), top.StartY);
            Vec3 inner = At(footprint.InsetCorner(start, width), top.StartY);
            Vec3 along = footprint.Inner[end] - footprint.Inner[start];
            Vec3 shift = along * (thickness / Math.Sqrt(Vec3.Dot(along, along)));
            return ConvexSolid.CreateSlab(outer, inner, outer + shift, inner + shift, height, false);
        }

        private void GetCorners(RoomFootprint footprint, int edge, out int start, out int end)
        {
            start = edge;
            end = footprint.Next(edge);
            if (!Spec.TurnsCounterClockwise) (start, end) = (end, start);
        }

        private static Vec3 At(Vec3 corner, double y) => new Vec3(corner.X, y, corner.Z);
    }
}
