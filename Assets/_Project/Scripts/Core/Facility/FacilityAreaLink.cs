namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>Komşuluk tablosunun bir satırı: hedef alan, yön (yan, aşağı, yukarı) ve ağırlık. Değişmez.</summary>
    public readonly struct FacilityAreaLink
    {
        public FacilityAreaLink(string areaId, FacilityDirection direction, int weight)
        {
            AreaId = areaId ?? string.Empty;
            Direction = direction;
            Weight = weight;
        }

        public string AreaId { get; }
        public FacilityDirection Direction { get; }
        public int Weight { get; }

        public override string ToString() => $"{AreaId} {(char)Direction} x{Weight}";
    }
}
