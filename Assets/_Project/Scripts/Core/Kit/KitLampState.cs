namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Lambanın durumu. Broken modelle belirlenir (kırık lamba parçası); diğerlerinin modeli aynıdır.</summary>
    public enum KitLampState
    {
        Lit = 0,
        Flickering = 1,
        Dark = 2,
        Broken = 3,
    }
}
