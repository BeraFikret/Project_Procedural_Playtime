using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Oyuncunun hücresinden başlayıp portallardan geçerek görünen hücreleri bulur (enine arama).
    /// Open ve Window görüşü geçirir; Door yalnızca açılıyor ya da açıkken geçirir. Tamponlarını
    /// yeniden kullanır; thread-safe değildir.
    /// </summary>
    public sealed class CellVisibility
    {
        /// <summary>
        /// Varsayılan portal sınırı. 4'ten 8'e çıkarıldı (gri perde düzeltmesi): büyümüş odalardan 5+ oda derinliğe
        /// açılan kapıların arkası çizilsin. Ölçülen maliyet farkı ihmal edilebilir (DESIGN.md, bölüm 16).
        /// </summary>
        public const int DefaultMaxPortalHops = 8;

        private readonly IStructureSource source;
        private readonly int worldSeed;
        private readonly List<int> hops = new List<int>();
        private readonly List<StructureCell> behindDoors = new List<StructureCell>();
        private readonly HashSet<ulong> visited = new HashSet<ulong>();
        private readonly List<CappedPortal> capping = new List<CappedPortal>();

        /// <summary>Başlangıçtan en çok bu kadar portal ötesi görünür.</summary>
        public int MaxPortalHops { get; }

        /// <summary>Kutusu göze bundan uzak olan hücre görünmez (metre).</summary>
        public double MaxVisibleDistance { get; }

        public CellVisibility(
            IStructureSource source, int worldSeed, double maxVisibleDistance, int maxPortalHops = DefaultMaxPortalHops)
        {
            if (!(maxVisibleDistance > 0.0))
            {
                throw new ArgumentOutOfRangeException(nameof(maxVisibleDistance), maxVisibleDistance, "Pozitif olmalı.");
            }

            if (maxPortalHops < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPortalHops), maxPortalHops, "Negatif olamaz.");
            }

            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.worldSeed = worldSeed;
            MaxVisibleDistance = maxVisibleDistance;
            MaxPortalHops = maxPortalHops;
        }

        /// <summary>
        /// Listeleri temizleyip doldurur. Sıra deterministiktir: önce az portal ötedekiler, sonra kenar sırası.
        /// </summary>
        /// <param name="start">Oyuncunun hücresi; null ise (boşlukta) iki liste de boş kalır.</param>
        /// <param name="rendered">Görünen hücreler; ilki start'tır.</param>
        /// <param name="prepared">Görünen hücrelerin kapalı kapılarının hemen arkasındakiler.</param>
        public void Compute(
            StructureCell start, Vec3 eye, DoorStateStore doors,
            List<StructureCell> rendered, List<StructureCell> prepared) =>
            Compute(start, eye, doors, rendered, prepared, null);

        /// <param name="capped">
        /// Görünen hücrelerin, arkası sınır (MaxPortalHops) ya da mesafe yüzünden çizilmeyen portalları (kapalı
        /// kapılar dahil); null ise toplanmaz. Arkası başka bir yoldan görünüyorsa listede yoktur.
        /// </param>
        public void Compute(
            StructureCell start, Vec3 eye, DoorStateStore doors,
            List<StructureCell> rendered, List<StructureCell> prepared, List<CappedPortal> capped)
        {
            if (doors == null) throw new ArgumentNullException(nameof(doors));
            if (rendered == null) throw new ArgumentNullException(nameof(rendered));
            if (prepared == null) throw new ArgumentNullException(nameof(prepared));

            rendered.Clear();
            prepared.Clear();
            capped?.Clear();
            hops.Clear();
            behindDoors.Clear();
            visited.Clear();
            capping.Clear();
            start = source.Current(worldSeed, start);
            if (start == null) return;

            rendered.Add(start);
            hops.Add(0);
            visited.Add(start.Id);

            // rendered aynı zamanda arama kuyruğudur: sonuna eklenir, baştan okunur.
            for (int i = 0; i < rendered.Count; i++)
            {
                StructureCell cell = rendered[i];
                bool atLimit = hops[i] >= MaxPortalHops;
                if (atLimit && capped == null) continue;

                for (int p = 0; p < cell.Portals.Count; p++)
                {
                    // Kilitli kapı hiç açılmaz: arkası ne görünür ne de hazırlanır.
                    if (cell.Portals[p].IsLockedDoor()) continue;
                    if (!source.TryGetLinkedCell(worldSeed, cell, p, out StructureCell next)) continue;

                    // Sınırda ya da uzakta: arkası çizilmez; açıklık kapatılsın diye not edilir.
                    if (atLimit || next.Bounds.SquaredDistanceTo(eye) > MaxVisibleDistance * MaxVisibleDistance)
                    {
                        if (capped != null) capping.Add(new CappedPortal(cell, p, next.Id));
                        continue;
                    }

                    if (!LetsViewThrough(cell.Portals[p], doors))
                    {
                        behindDoors.Add(next);
                    }
                    else if (visited.Add(next.Id))
                    {
                        rendered.Add(next);
                        hops.Add(hops[i] + 1);
                    }
                }
            }

            // Arkası başka bir yoldan görünen açıklık sınırda sayılmaz (visited şu an yalnızca görünenlerdir).
            for (int i = 0; i < capping.Count; i++)
            {
                if (!visited.Contains(capping[i].BehindId)) capped.Add(capping[i]);
            }

            // Kapının arkasındaki hücre başka bir yoldan görünüyorsa zaten rendered'dadır.
            for (int i = 0; i < behindDoors.Count; i++)
            {
                if (visited.Add(behindDoors[i].Id)) prepared.Add(behindDoors[i]);
            }
        }

        private static bool LetsViewThrough(in CellPortal portal, DoorStateStore doors) =>
            portal.Kind != EdgeState.Door || doors.Get(portal) != DoorState.Closed;
    }
}
