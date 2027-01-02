using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Koridoru baştan başa kapatan yıkıntı (DESIGN.md bölüm 23): ölçüler, alanın şansı ve yıkıntının yeri. Yıkıntı kayda
    /// ayrıca yazılmaz; parçanın iki baypas kapısının (DoorRole.Bypass) tam ortasındadır. Tamsayı, 1/16 m.
    /// </summary>
    public static class FacilityCollapse
    {
        /// <summary>Yığının koridor boyunca yarı boyu (2.9 m, dışa yuvarlanmış) ve kapalı uçtan en az uzaklığı.</summary>
        public const int Half = 47, FromEnd = 96;

        /// <summary>Yıkıntı konan koridor hücresinin en kısa boyu.</summary>
        public const int MinLength = 24 * 16;

        /// <summary>Baypas kapısının yığının ortasından uzaklığı.</summary>
        public const int DoorOffset = 76;

        /// <summary>Kapı ekseni yığından bu kadar uzak olmalı (yarım kapı ve pay).</summary>
        public const int DoorClear = Half + 15;

        /// <summary>Koridor başına şans (yüzde).</summary>
        public static int PercentOf(string areaId)
        {
            switch (areaId)
            {
                case FacilityCatalog.Personel: return 3;
                case FacilityCatalog.Lojistik: return 6;
                case FacilityCatalog.Gizli: return 10;
                case FacilityCatalog.EskiTesis: return 20;
                default: return 0;
            }
        }

        /// <summary>İç kesiti (1/16 m) bir yıkıntı modeline birebir uyuyor mu: 3 × 3, 4 × 3 ya da 5 × 4 m?</summary>
        public static bool Fits(int innerWidth, int innerHeight) =>
            innerHeight == 48 && (innerWidth == 48 || innerWidth == 64) || innerHeight == 64 && innerWidth == 80;

        /// <summary>Parçanın yıkıntısı: hangi hücrede ve ortası (koridorun ekseninde, metre). Yoksa false.</summary>
        public static bool TryFind(FacilityState state, Growth.GrowthPiece piece, out ulong cellId, out double x, out double z)
        {
            cellId = 0;
            x = z = 0.0;
            Growth.GrowthSocket first = default;
            bool hasFirst = false;
            foreach (Growth.GrowthSocket s in piece.Sockets)
            {
                if (piece.Entry != null && s.Id == piece.Entry.SocketId || !state.TryGetDoor(s.Id, out FacilityDoor door) || door.Role != DoorRole.Bypass) continue;
                if (!hasFirst)
                {
                    first = s;
                    hasFirst = true;
                    continue;
                }

                cellId = s.CellId;
                x = (first.X + s.X) * 0.5;
                z = (first.Z + s.Z) * 0.5;
                return true;
            }

            return false;
        }
    }
}
