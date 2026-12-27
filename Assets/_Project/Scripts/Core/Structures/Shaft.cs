using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// ShaftSpec'ten üretilen yapı: boru odası, rampa dilimleri ve korkuluk. Aynı duvar kenarında iki kapı
    /// varsa boru üst üste bölümlere (ayrı odalara) ayrılır; her bölümde bir kenarda en çok bir kapı olur.
    /// Dikdörtgende köşeler kare sahanlıktır; korkuluk yalnızca kolların iç kenarındadır.
    /// <para>
    /// Şaft içi dolgunun bağlandığı sahanlıklarda (openRails) korkuluğun ortasında ConnectorWidthMeters'lık
    /// açıklık bırakılır; köprü tam oraya, sahanlığın iç kenarına dayanır.
    /// </para>
    /// </summary>
    public sealed class Shaft
    {
        /// <summary>Şaft içi dolgunun duvar sahanlığına bağlandığı köprünün genişliği (metre).</summary>
        public const double ConnectorWidthMeters = 3.0;

        // Bölüm sınırı kapının üst kenarından en az bu kadar yukarıdadır (2.4 m, 1/16 m'ye yukarı yuvarlanmış).
        private const int DoorClearance = 39;

        private readonly RampSegment[] segments;
        private readonly ConvexSolid[] solids;
        private readonly PrismRoom[] rooms;
        private readonly int[] portalSlots;
        private readonly ICollection<int> openRails;

        public ShaftSpec Spec { get; }

        /// <summary>En üst bölüm; bölünmemiş şaftta borunun tamamı.</summary>
        public PrismRoom Room => rooms[0];

        /// <summary>Yukarıdan aşağıya bölümler. Hepsinin ayak izi aynıdır.</summary>
        public IReadOnlyList<PrismRoom> Rooms => rooms;

        /// <summary>Portal kurucusunda: istenen her kapının hücredeki numarası (CellPortal.Slot), aynı sırayla.</summary>
        public IReadOnlyList<int> PortalSlots => portalSlots;

        /// <summary>Yukarıdan aşağıya rampa dilimleri.</summary>
        public IReadOnlyList<RampSegment> Segments => segments;

        /// <summary>
        /// Önce dilimler (Segments ile aynı sırada), sonra aynı sırada korkulukları, en son uç korkuluğu (tabansız
        /// şaftta bir de alt uç korkuluğu: rampa en alttaki sahanlıkta biter).
        /// </summary>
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
                room = room.WithRaisedDoor(spec.RoomEdgeOfPathEdge(LandingOf(level).Edge), sill);
            }

            rooms = new[] { room };
            portalSlots = new int[0];
            solids = CreateSolids();
        }

        /// <summary>
        /// İstenen kapılarla şaft: RampPlanner her kapıya bir iniş platformu koyar. Talep karşılanamıyorsa
        /// ArgumentException atar.
        /// </summary>
        /// <param name="openRails">İç kenarındaki korkuluğun ortası açık kalan sahanlıklar (Segments sırası).</param>
        public Shaft(ShaftSpec spec, double centerX, double centerZ, IReadOnlyList<RampPortal> doors,
            ICollection<int> openRails = null)
            : this(spec, centerX, centerZ, doors, RampPlanner.Plan(spec, doors), openRails)
        {
        }

        /// <summary>Hazır planla (aynı spec ve kapılarla RampPlanner'dan gelmiş olmalı).</summary>
        public Shaft(ShaftSpec spec, double centerX, double centerZ, IReadOnlyList<RampPortal> doors,
            IReadOnlyList<RampSegment> plan, ICollection<int> openRails = null)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (doors == null) throw new ArgumentNullException(nameof(doors));
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            segments = new RampSegment[plan.Count];
            for (int i = 0; i < segments.Length; i++) segments[i] = plan[i];
            this.openRails = openRails;
            rooms = spec.SectionHeight > 0
                ? CreateFixedSections(spec, doors, centerX, centerZ, out portalSlots)
                : CreateSections(spec, doors, centerX, centerZ, out portalSlots);
            solids = CreateSolids();
        }

        /// <summary>
        /// Büyük kapılı şaft (taşıyıcı ayak): her kapı kendi bölümündedir, bölüm sınırı ardışık iki kapının arasındadır
        /// (alttakinin üst kenarı ile üsttekinin eşiğinin ortası, 0.25 m adımlı). Kapı, bölümün o kenarında ortalanmış ek
        /// açıklıktır (verilen tür ve ölçüde). Bölümler kapıların yüksekliğine göre yukarıdan aşağıya sıralıdır; s.
        /// bölümün kapısının portal numarası CellPortal.ExtraSlotOf(s, 0). Talep karşılanamıyorsa ArgumentException.
        /// </summary>
        public Shaft(ShaftSpec spec, double centerX, double centerZ, IReadOnlyList<RampPortal> doors,
            IReadOnlyList<RampSegment> plan, ICollection<int> openRails, string doorType, int doorWidthCentimeters,
            int doorHeightCentimeters)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (doors == null) throw new ArgumentNullException(nameof(doors));
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            segments = new RampSegment[plan.Count];
            for (int i = 0; i < segments.Length; i++) segments[i] = plan[i];
            this.openRails = openRails;
            rooms = CreateDoorSections(spec, doors, centerX, centerZ, doorType, doorWidthCentimeters, doorHeightCentimeters,
                out portalSlots);
            solids = CreateSolids();
        }

        public StructureCell ToCell(PortalLink[] links = null, ICellInterior interior = null) =>
            new StructureCell(Spec.Id, CellKind.Shaft, rooms, solids, links, interior);

        // Kapı başına bir bölüm; sınırlar ardışık kapıların arasında. Kapı bölümün kenarında ek açıklıktır.
        private static PrismRoom[] CreateDoorSections(ShaftSpec spec, IReadOnlyList<RampPortal> doors, double centerX, double centerZ,
            string type, int widthCm, int heightCm, out int[] slots)
        {
            if (doors.Count == 0) throw new ArgumentException("En az bir kapı gerekir.", nameof(doors));

            var order = new int[doors.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => doors[a].Y != doors[b].Y ? doors[b].Y.CompareTo(doors[a].Y) : doors[a].Edge.CompareTo(doors[b].Edge));

            int doorUnits = (heightCm * StructureUnits.PerMeter + 99) / 100;
            var bounds = new int[order.Length + 1];
            bounds[0] = spec.TopY;
            bounds[order.Length] = spec.FloorY;
            for (int s = 1; s < order.Length; s++)
            {
                int upper = doors[order[s - 1]].Y, lower = doors[order[s]].Y;
                int split = Coordinates.WorldMath.FloorDiv(upper + lower + doorUnits, 2 * PrismRoom.VerticalStep) * PrismRoom.VerticalStep;
                if (split - lower - doorUnits < PrismRoom.VerticalStep || upper - split < PrismRoom.VerticalStep)
                {
                    throw new ArgumentException($"{doors[order[s]]}: iki kapı arası bölümlere ayrılamıyor.", nameof(doors));
                }

                bounds[s] = split;
            }

            var result = new PrismRoom[order.Length];
            slots = new int[doors.Count];
            for (int s = 0; s < order.Length; s++)
            {
                RampPortal door = doors[order[s]];
                PrismRoom room = CreateSection(spec, bounds[s + 1], bounds[s], centerX, centerZ);
                // Eşik platformun hizasındadır; duvar kalınlığındaki eşik yürünen döşemedir.
                result[s] = room.WithOpening(RoomOpening.InWall(type, door.Edge, 0, door.Y - room.FloorY, widthCm, heightCm).AsLanding());
                slots[order[s]] = CellPortal.ExtraSlotOf(s, 0);
            }

            return result;
        }

        private static PrismRoom CreateSection(ShaftSpec spec, int bottom, int top, double centerX, double centerZ)
        {
            bool isLowest = bottom == spec.FloorY && spec.HasFloor;
            bool isHighest = top == spec.TopY;
            PrismRoom room = spec.Form == ShaftForm.Rectangle
                ? PrismRoom.CreateRectangleShaft(spec.Id, 0, 0, spec.HalfWidth, spec.HalfDepth, spec.WallCentimeters,
                    bottom, top - bottom, isLowest, isHighest && spec.HasCeiling)
                : PrismRoom.CreateShaft(spec.Id, 0, 0, spec.Radius, spec.Sides, spec.WallCentimeters, bottom, top - bottom,
                    isLowest, isHighest && spec.HasCeiling);
            return room.MovedToExact(centerX, centerZ);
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
            double half = StructureUnits.ToMeters(Spec.RampWidth) * 0.5;
            GetLine(footprint, landing.Edge, half, out Vec3 a, out Vec3 b);
            return At((a + b) * 0.5, landing.StartY);
        }

        /// <summary>
        /// Dilimin duvara paralel çizgisi: duvardan distance (metre) içeride, dilimin başı (a) ve sonu (b), XZ.
        /// Dikdörtgenin kolunda çizgi iki köşe sahanlığının arasındadır.
        /// </summary>
        public void GetSegmentLine(int segmentIndex, double distance, out Vec3 start, out Vec3 end)
        {
            var footprint = new RoomFootprint();
            footprint.Compute(Room);
            GetLine(footprint, segments[segmentIndex].Edge, distance, out start, out end);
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
                result.Add(Spec.IsCornerPathEdge(segments[i].Edge)
                    ? CreateCorner(footprint, i, width, thickness)
                    : CreateStrip(footprint, i, 0.0, width, -thickness, thickness, true, 0.0, 1.0));
            }

            // Korkuluklar dilimlerle aynı sırada; köşe sahanlığının korkuluğu yoktur (iki yanı kola bitişik).
            for (int i = 0; i < segments.Length; i++)
            {
                if (Spec.IsCornerPathEdge(segments[i].Edge)) continue;

                if (openRails == null || !openRails.Contains(i))
                {
                    result.Add(CreateStrip(footprint, i, width - railThickness, width, 0.0, railHeight, false, 0.0, 1.0));
                    continue;
                }

                // Bağlantı açıklığı: korkuluk iki parça, ortada ConnectorWidthMeters boşluk.
                GetLine(footprint, segments[i].Edge, width, out Vec3 a, out Vec3 b);
                Vec3 line = b - a;
                double gap = ConnectorWidthMeters * 0.5 / Math.Sqrt(Vec3.Dot(line, line));
                result.Add(CreateStrip(footprint, i, width - railThickness, width, 0.0, railHeight, false, 0.0, 0.5 - gap));
                result.Add(CreateStrip(footprint, i, width - railThickness, width, 0.0, railHeight, false, 0.5 + gap, 1.0));
            }

            result.Add(CreateEndRail(footprint, width - railThickness, railThickness, railHeight));
            if (!Spec.HasFloor) result.Add(CreateBottomRail(footprint, width - railThickness, railThickness, railHeight));
            return result.ToArray();
        }

        // Dilim boyunca giden şerit: duvardan from-to uzaklığı arasında, yüzeyden offset kadar yukarıda başlar;
        // dilimin [t0, t1] kesri kadarı (korkuluk açıklığı için).
        private ConvexSolid CreateStrip(
            RoomFootprint footprint, int index, double from, double to, double offset, double height, bool isWalkable,
            double t0, double t1)
        {
            RampSegment segment = segments[index];
            GetLine(footprint, segment.Edge, from, out Vec3 outerA, out Vec3 outerB);
            GetLine(footprint, segment.Edge, to, out Vec3 innerA, out Vec3 innerB);
            double y0 = segment.StartY + (segment.EndY - segment.StartY) * t0 + offset;
            double y1 = segment.StartY + (segment.EndY - segment.StartY) * t1 + offset;
            return ConvexSolid.CreateSlab(
                At(Lerp(outerA, outerB, t0), y0), At(Lerp(innerA, innerB, t0), y0),
                At(Lerp(outerA, outerB, t1), y1), At(Lerp(innerA, innerB, t1), y1),
                height, isWalkable, index == 0 || t0 > 0.0, index == segments.Length - 1 || t1 < 1.0);
        }

        // Dikdörtgenin köşesindeki kare sahanlık: iki duvara yaslanır, iki yanı kollara bitişiktir.
        private ConvexSolid CreateCorner(RoomFootprint footprint, int index, double width, double thickness)
        {
            RampSegment segment = segments[index];
            int corner = segment.Edge / 2;
            Vec3 p = footprint.Inner[corner];
            Vec3 along = footprint.Along(corner) * width;
            Vec3 inward = footprint.Normals[corner] * -width; // k. kenardan içeri: k-1. kenara paralel.
            double y = segment.StartY - thickness;
            return ConvexSolid.CreateSlab(At(p, y), At(p + inward, y), At(p + along, y), At(p + along + inward, y),
                thickness, true, index == 0, index == segments.Length - 1);
        }

        // En üst platformun açıkta kalan başını kapatır.
        private ConvexSolid CreateEndRail(RoomFootprint footprint, double width, double thickness, double height)
        {
            RampSegment top = segments[0];
            GetLine(footprint, top.Edge, 0.0, out Vec3 outer, out Vec3 outerEnd);
            GetLine(footprint, top.Edge, width, out Vec3 inner, out _);
            Vec3 along = outerEnd - outer;
            Vec3 shift = along * (thickness / Math.Sqrt(Vec3.Dot(along, along)));
            return ConvexSolid.CreateSlab(At(outer, top.StartY), At(inner, top.StartY),
                At(outer + shift, top.StartY), At(inner + shift, top.StartY), height, false);
        }

        // Tabansız şaft: rampanın en alttaki sahanlıkta biten ucunu kapatır (duvardan korkuluğun iç yüzüne kadar).
        private ConvexSolid CreateBottomRail(RoomFootprint footprint, double width, double thickness, double height)
        {
            RampSegment last = segments[segments.Length - 1];
            GetLine(footprint, last.Edge, 0.0, out Vec3 outerStart, out Vec3 outer);
            GetLine(footprint, last.Edge, width, out _, out Vec3 inner);
            Vec3 along = outer - outerStart;
            Vec3 shift = along * (thickness / Math.Sqrt(Vec3.Dot(along, along)));
            return ConvexSolid.CreateSlab(At(outer - shift, last.EndY), At(inner - shift, last.EndY),
                At(outer, last.EndY), At(inner, last.EndY), height, false);
        }

        private void GetLine(RoomFootprint footprint, int pathEdge, double distance, out Vec3 start, out Vec3 end) =>
            GetPathLine(Spec, footprint, pathEdge, distance, out start, out end);

        /// <summary>Kapısız, tek bölümlü boru (BareRoom); dış hatlar ve rampa çizgileri için.</summary>
        public static PrismRoom BareRoom(ShaftSpec spec, double centerX, double centerZ)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            return CreateSection(spec, spec.FloorY, spec.TopY, centerX, centerZ);
        }

        /// <summary>
        /// Yol kenarının duvardan distance (metre) içerideki çizgisi, iniş yönünde (baş → son). footprint
        /// BareRoom'dan (ya da aynı ölçülü bir bölümden) hesaplanmış olmalı.
        /// </summary>
        public static void GetPathLine(
            ShaftSpec spec, RoomFootprint footprint, int pathEdge, double distance, out Vec3 start, out Vec3 end)
        {
            if (spec.Form == ShaftForm.Polygon)
            {
                start = footprint.InsetCorner(pathEdge, distance);
                end = footprint.InsetCorner(footprint.Next(pathEdge), distance);
            }
            else
            {
                // Kol: köşe sahanlıklarının arası (her uçtan rampa genişliği kadar içeride).
                int edge = spec.RoomEdgeOfPathEdge(pathEdge);
                double width = StructureUnits.ToMeters(spec.RampWidth);
                Vec3 along = footprint.Along(edge);
                Vec3 inward = footprint.Normals[edge] * -distance;
                start = footprint.Inner[edge] + along * width + inward;
                end = footprint.Inner[footprint.Next(edge)] - along * width + inward;
            }

            if (!spec.TurnsCounterClockwise) (start, end) = (end, start);
        }

        private static Vec3 Lerp(Vec3 a, Vec3 b, double t) => t <= 0.0 ? a : t >= 1.0 ? b : a + (b - a) * t;

        private static Vec3 At(Vec3 corner, double y) => new Vec3(corner.X, y, corner.Z);
    }
}
