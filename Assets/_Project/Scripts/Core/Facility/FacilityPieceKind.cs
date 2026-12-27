namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Tesis parçasının türü (harita, HUD, ölçümler). Kayıtta tek harfle yazılır.</summary>
    public enum FacilityPieceKind
    {
        Unknown = 0,
        MainCorridor = 'A',
        SideCorridor = 'B',
        Room = 'O',
        Support = 'P',
        Hub = 'C',
        Hall = 'H',
        Stair = 'Y',
        Link = 'K',
        Loop = 'L',

        /// <summary>Kısa koridor (bağlantı ya da ana koridor kapısının yedeği).</summary>
        Stub = 'S',

        /// <summary>Niş: en küçük yedek parça.</summary>
        Alcove = 'N',
    }
}
