namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Komşu alan ve ağırlığı (yeni sektörün alanı bunlardan çekilir). Değişmez.</summary>
    public readonly struct FacilityAreaLink
    {
        public FacilityAreaLink(string areaId, int weight)
        {
            AreaId = areaId ?? string.Empty;
            Weight = weight;
        }

        public string AreaId { get; }
        public int Weight { get; }

        public override string ToString() => $"{AreaId} x{Weight}";
    }
}
