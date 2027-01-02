using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Odaya eklenen dışbükey katı parça (rampa dilimi, korkuluk, köprü, basamak). Değişmez. Role, katının
    /// görüntüye mi çarpışmaya mı (ya da ikisine) girdiğini söyler; IsDetail olanlar uzak görünümde (LOD) atlanır.
    /// </summary>
    public sealed class ConvexSolid
    {
        // Dört köşe bundan az sapıyorsa düzlemsel sayılır (metreküp cinsinden hacim).
        private const double FlatTolerance = 1e-9;

        // Yüzler önce burada toplanır: katı başına geçici liste çöpü, arka plandaki bant üretiminde GC'yi tetikliyordu.
        [ThreadStatic] private static List<ConvexFace> scratch;

        private readonly ConvexFace[] faces;

        public IReadOnlyList<ConvexFace> Faces => faces;
        public Aabb Bounds { get; }

        /// <summary>Üstünde yürünür mü? Öyleyse üst yüzü "Ground" layer'ına gider.</summary>
        public bool IsWalkable { get; }

        public SolidRole Role { get; }

        /// <summary>Uzak görünümde (LOD) atlanabilir ayrıntı mı (korkuluk, basamak)?</summary>
        public bool IsDetail { get; }

        /// <summary>Korkuluk mu? Merdiven boşluğunda kit açıkken yalnızca çarpışır, yerine kit korkuluğu çizilir.</summary>
        public bool IsRail { get; }

        /// <summary>Yumuşak normalli yüzler: [SmoothFrom, SmoothFrom + SmoothCount); eksen SmoothCenter'dan SmoothAxis yönünde.</summary>
        public int SmoothFrom { get; private set; }
        public int SmoothCount { get; private set; }
        public Vec3 SmoothCenter { get; private set; }
        public Vec3 SmoothAxis { get; private set; }

        public bool IsSmooth(int face) => face >= SmoothFrom && face < SmoothFrom + SmoothCount;

        /// <summary>
        /// Dışbükey kesitin (düzlemsel, köşeler sırayla) bir vektör boyunca uzatılmışı. Yüzler: kesitin kenarları sırayla
        /// (i: köşe i'den i+1'e), sonra iki uç. smoothFrom/Count: normali eksenden hesaplanan (yay) kenarlar.
        /// </summary>
        public static ConvexSolid CreatePrism(Vec3[] section, Vec3 along, SolidRole role = SolidRole.Both, bool isDetail = false,
            int smoothFrom = 0, int smoothCount = 0, Vec3 smoothCenter = default)
        {
            Vec3 inside = default;
            foreach (Vec3 p in section) inside += p;
            inside = inside * (1.0 / section.Length) + along * 0.5;
            List<ConvexFace> list = Scratch();
            var bounds = new Aabb(section[0], section[0]);
            for (int i = 0; i < section.Length; i++)
            {
                Vec3 a = section[i], b = section[(i + 1) % section.Length];
                list.Add(new ConvexFace(a, b, b + along, a + along, inside));
                bounds = Aabb.Union(bounds, Around(a, a + along));
            }

            for (int end = 0; end < 2; end++)
            {
                Vec3 shift = end == 0 ? default : along;
                if (section.Length == 4) list.Add(new ConvexFace(section[0] + shift, section[1] + shift, section[2] + shift, section[3] + shift, inside));
                else for (int i = 2; i < section.Length; i++) list.Add(new ConvexFace(section[0] + shift, section[i - 1] + shift, section[i] + shift, inside));
            }

            return new ConvexSolid(list.ToArray(), bounds, false, role, isDetail)
            {
                SmoothFrom = smoothFrom, SmoothCount = smoothCount, SmoothCenter = smoothCenter,
                SmoothAxis = along * (1.0 / Math.Sqrt(Vec3.Dot(along, along))),
            };
        }

        private ConvexSolid(ConvexFace[] faces, Aabb bounds, bool isWalkable, SolidRole role, bool isDetail, bool isRail = false)
        {
            if (role == SolidRole.Collision && !isWalkable)
            {
                throw new ArgumentException("Yalnızca çarpışan katı yürünebilir olmalı.", nameof(role));
            }

            this.faces = faces;
            Bounds = bounds;
            IsWalkable = isWalkable;
            Role = role;
            IsDetail = isDetail;
            IsRail = isRail;
        }

        /// <summary>Aynı katı, korkuluk olarak işaretli.</summary>
        internal ConvexSolid AsRail() => new ConvexSolid(faces, Bounds, IsWalkable, Role, IsDetail, true);

        /// <summary>
        /// Başlangıç kesiti (startOuter, startInner) ile bitiş kesiti (endOuter, endInner) arasındaki dilim.
        /// Verilen Y'ler alt yüzündür; kalınlık dikey ölçülür.
        /// <para>
        /// Kesitler paralel değilken yükseklikleri farklıysa dört köşe aynı düzleme oturmaz. O zaman üst
        /// ve alt yüz, katı dışbükey kalacak köşegenden ikişer üçgene bölünür.
        /// </para>
        /// </summary>
        /// <param name="hasStartFace">Kesit yüzü çizilsin mi? Bitişik dilim varsa içeride kalır, gerekmez.</param>
        public static ConvexSolid CreateSlab(
            Vec3 startOuter, Vec3 startInner, Vec3 endOuter, Vec3 endInner, double thickness, bool isWalkable,
            bool hasStartFace = true, bool hasEndFace = true, SolidRole role = SolidRole.Both, bool isDetail = false)
        {
            if (!(thickness > 0.0)) throw new ArgumentOutOfRangeException(nameof(thickness), thickness, "Pozitif olmalı.");

            var up = new Vec3(0.0, thickness, 0.0);
            Vec3 inside = (startOuter + startInner + endOuter + endInner) * 0.25 + up * 0.5;
            List<ConvexFace> list = Scratch();
            AddCap(list, startOuter + up, startInner + up, endInner + up, endOuter + up, inside, true);
            AddCap(list, startOuter, startInner, endInner, endOuter, inside, false);
            list.Add(new ConvexFace(startOuter, endOuter, endOuter + up, startOuter + up, inside));
            list.Add(new ConvexFace(startInner, endInner, endInner + up, startInner + up, inside));
            if (hasStartFace) list.Add(new ConvexFace(startOuter, startInner, startInner + up, startOuter + up, inside));
            if (hasEndFace) list.Add(new ConvexFace(endOuter, endInner, endInner + up, endOuter + up, inside));

            Aabb start = Around(startOuter, startInner);
            Aabb end = Around(endOuter, endInner);
            Aabb bottom = Aabb.Union(start, end);
            return new ConvexSolid(list.ToArray(), new Aabb(bottom.Min, bottom.Max + up), isWalkable, role, isDetail);
        }

        /// <summary>
        /// Düz tabanlı kama: taban dörtgeni (başlangıç kesiti startOuter-startInner, bitiş kesiti endOuter-endInner,
        /// hepsi aynı y'de, kesitler paralel), üst yüz başlangıçta startHeight, bitişte endHeight yukarıda (metre).
        /// Yüksekliklerden biri 0 olabilir; o uçta yüz yoktur, yan yüzler üçgendir.
        /// </summary>
        public static ConvexSolid CreateWedge(
            Vec3 startOuter, Vec3 startInner, Vec3 endOuter, Vec3 endInner, double startHeight, double endHeight,
            bool isWalkable, SolidRole role = SolidRole.Both, bool isDetail = false)
        {
            if (startHeight < 0.0 || endHeight < 0.0 || !(Math.Max(startHeight, endHeight) > 0.0))
            {
                throw new ArgumentOutOfRangeException(nameof(startHeight), "Yükseklikler negatif olamaz, biri pozitif olmalı.");
            }

            var hs = new Vec3(0.0, startHeight, 0.0);
            var he = new Vec3(0.0, endHeight, 0.0);
            Vec3 inside = (startOuter + startInner + endOuter + endInner) * 0.25 + (hs + he) * 0.25;
            List<ConvexFace> list = Scratch();
            list.Add(new ConvexFace(startOuter + hs, startInner + hs, endInner + he, endOuter + he, inside));
            list.Add(new ConvexFace(startOuter, startInner, endInner, endOuter, inside));
            AddSide(list, startOuter, endOuter, startHeight, endHeight, hs, he, inside);
            AddSide(list, startInner, endInner, startHeight, endHeight, hs, he, inside);
            if (startHeight > 0.0) list.Add(new ConvexFace(startOuter, startInner, startInner + hs, startOuter + hs, inside));
            if (endHeight > 0.0) list.Add(new ConvexFace(endOuter, endInner, endInner + he, endOuter + he, inside));

            Aabb bottom = Aabb.Union(Around(startOuter, startInner), Around(endOuter, endInner));
            var top = new Vec3(0.0, Math.Max(startHeight, endHeight), 0.0);
            return new ConvexSolid(list.ToArray(), new Aabb(bottom.Min, bottom.Max + top), isWalkable, role, isDetail);
        }

        // Kamanın yan yüzü: yamuk, bir uçta yükseklik 0 ise üçgen.
        private static void AddSide(
            List<ConvexFace> list, Vec3 start, Vec3 end, double startHeight, double endHeight, Vec3 hs, Vec3 he, Vec3 inside)
        {
            if (startHeight <= 0.0) list.Add(new ConvexFace(start, end, end + he, inside));
            else if (endHeight <= 0.0) list.Add(new ConvexFace(start, end, start + hs, inside));
            else list.Add(new ConvexFace(start, end, end + he, start + hs, inside));
        }

        private static List<ConvexFace> Scratch()
        {
            if (scratch == null) scratch = new List<ConvexFace>(8);
            scratch.Clear();
            return scratch;
        }

        private static Aabb Around(Vec3 a, Vec3 b) => Aabb.Union(new Aabb(a, a), new Aabb(b, b));

        private static void AddCap(List<ConvexFace> list, Vec3 a, Vec3 b, Vec3 c, Vec3 d, Vec3 inside, bool isTop)
        {
            // d köşesi (a, b, c) düzleminin üstünde mi, altında mı?
            Vec3 normal = Vec3.Cross(b - a, c - a);
            double above = Vec3.Dot(d - a, normal) * Math.Sign(normal.Y);
            if (Math.Abs(above) < FlatTolerance)
            {
                list.Add(new ConvexFace(a, b, c, d, inside));
            }
            else if ((above < 0.0) == isTop)
            {
                list.Add(new ConvexFace(a, b, c, inside));
                list.Add(new ConvexFace(a, c, d, inside));
            }
            else
            {
                list.Add(new ConvexFace(a, b, d, inside));
                list.Add(new ConvexFace(b, c, d, inside));
            }
        }
    }
}
