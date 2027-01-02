namespace ProjectProceduralPlaytime.Core.Nav
{
    /// <summary>Yol ağı düğümünün türü.</summary>
    public enum NavNodeKind
    {
        /// <summary>Hücrenin içinde yürünebilir nokta.</summary>
        Point = 0,

        /// <summary>Kapının hemen içi (kapı çözülmemiş olabilir; nokta hücrenin içindedir).</summary>
        DoorFront = 1,

        /// <summary>Çözülmüş ve açılabilen kapının eşiği: iki hücreyi yalnızca bu bağlar.</summary>
        Door = 2,

        /// <summary>Hazır modülün yapay zekâ düğümü.</summary>
        Module = 3,

        /// <summary>Parçanın iki kutusu arasındaki iç açıklığın eşiği (kapısız).</summary>
        Opening = 4,
    }
}
