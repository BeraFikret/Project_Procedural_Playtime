namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Şaft borusunun biçimi.</summary>
    public enum ShaftForm
    {
        /// <summary>Düzgün çokgen (12-64 kenar); rampa her kenarda bir dilimdir.</summary>
        Polygon = 0,

        /// <summary>Kare ya da dikdörtgen; rampa köşelerde düz sahanlıkla döner.</summary>
        Rectangle = 1,
    }
}
