using System;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>
    /// Alanın ikinci kit satırı (DESIGN.md bölüm 22): su, tutamak, havalandırma, ray, eşya kümeleri ve ışıklı parçalar.
    /// Hepsi yüzde; aralıklar metre (0: yok).
    /// </summary>
    public sealed class KitDecorRule
    {
        /// <summary>Hiçbir şey eklemeyen satır.</summary>
        public static readonly KitDecorRule None = new KitDecorRule();

        /// <summary>4 m'lik bölme başına su birikintisi.</summary>
        public int PuddlePercent { get; set; }

        /// <summary>Boyalı zeminin pürüzsüzlüğü (yüzde); alanın yıpranmasının üstündeki her puan bir azaltır.</summary>
        public int FloorGloss { get; set; }

        /// <summary>Raylı koridorun sensörlü olma payı: lambaları yalnızca oyuncu yaklaşınca yanar.</summary>
        public int SensorPercent { get; set; } = 50;

        public int HandrailPercent { get; set; }
        public int DuctPercent { get; set; }

        /// <summary>Lojistik kanalında ve galeride ray.</summary>
        public int TrackPercent { get; set; }

        /// <summary>Bölme başına eşya kümesi ve kümedeki parça ağırlıkları (KitClutter sırasıyla).</summary>
        public int ClusterPercent { get; set; }
        public int[] Weights { get; set; } = Array.Empty<int>();

        /// <summary>Tavan lambalarının hepsi çıplak ampul olan koridor ve odaların payı.</summary>
        public int BulbPercent { get; set; }

        /// <summary>Merdiven, şaft ve büyük kapıların önünde döner alarm (yalnızca elektrik olayında çalışır).</summary>
        public bool HasEmergency { get; set; }

        /// <summary>Projektörün ve fanın ortalama aralığı (metre).</summary>
        public int ProjectorMeters { get; set; }
        public int FanMeters { get; set; }

        /// <summary>Gri odaların takım payları (yüzde; KitRoomSet'in None'dan sonraki sırası). Toplamın kalanı boş oda.</summary>
        public int[] RoomSets { get; set; } = Array.Empty<int>();

        /// <summary>Başlangıç verisi.</summary>
        public static KitDecorRule DefaultOf(string areaId)
        {
            switch (areaId)
            {
                case FacilityCatalog.HalkaAcik:
                    return new KitDecorRule { HandrailPercent = 70, TrackPercent = 50, FloorGloss = 80 };
                case FacilityCatalog.UstDuzey:
                    return new KitDecorRule { RoomSets = new[] { 0, 0, 0, 50, 0, 0 }, FloorGloss = 80, HandrailPercent = 70, TrackPercent = 50, ClusterPercent = 2, Weights = new[] { 0, 0, 0, 4, 0, 0, 2, 0, 4, 0 } };
                case FacilityCatalog.Personel:
                    return new KitDecorRule { RoomSets = new[] { 0, 0, 0, 30, 15, 0 }, FloorGloss = 65, HandrailPercent = 40, DuctPercent = 30, TrackPercent = 50, ClusterPercent = 6, Weights = new[] { 0, 1, 0, 5, 1, 0, 2, 0, 4, 0 } };
                case FacilityCatalog.Lojistik:
                    return new KitDecorRule
                    {
                        RoomSets = new[] { 0, 0, 0, 0, 0, 40 }, FloorGloss = 50, PuddlePercent = 6, HandrailPercent = 15, DuctPercent = 60, TrackPercent = 50, ClusterPercent = 18,
                        Weights = new[] { 1, 1, 1, 7, 6, 7, 1, 0, 1, 0 }, ProjectorMeters = 150, FanMeters = 200,
                    };
                case FacilityCatalog.Gizli:
                    return new KitDecorRule
                    {
                        RoomSets = new[] { 20, 8, 12, 10, 0, 0 }, FloorGloss = 35, PuddlePercent = 15, HandrailPercent = 15, DuctPercent = 40, TrackPercent = 50, ClusterPercent = 15,
                        Weights = new[] { 2, 2, 2, 4, 2, 3, 3, 1, 4, 1 }, BulbPercent = 15, HasEmergency = true, ProjectorMeters = 150, FanMeters = 200,
                    };
                case FacilityCatalog.EskiTesis:
                    return new KitDecorRule
                    {
                        RoomSets = new[] { 15, 15, 10, 0, 0, 0 }, FloorGloss = 10, PuddlePercent = 40, HandrailPercent = 15, DuctPercent = 50, TrackPercent = 50, ClusterPercent = 35,
                        Weights = new[] { 8, 3, 4, 3, 1, 2, 2, 5, 3, 5 }, BulbPercent = 35, HasEmergency = true,
                    };
                default:
                    return None;
            }
        }
    }
}
