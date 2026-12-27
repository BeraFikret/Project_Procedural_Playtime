using System.Collections.Generic;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// İniş kuralı (veri satırı): şartlar alan (boş = hepsi), sektördeki oda sayısı ve kat; sonuç iniş türü. Satırlar
    /// sırayla denenir, ilk tutan kazanır. Kodda alan adıyla karar yoktur. Değişmez.
    /// </summary>
    public sealed class LandingRule
    {
        private readonly string[] areas;

        public LandingRule(string id, IReadOnlyList<string> areas, int minRooms, int maxRooms, LandingKind kind, string reason,
            int minFloor = 0, int maxFloor = int.MaxValue)
        {
            Id = id ?? string.Empty;
            this.areas = areas != null ? new List<string>(areas).ToArray() : new string[0];
            MinRooms = minRooms;
            MaxRooms = maxRooms;
            Kind = kind;
            Reason = reason ?? string.Empty;
            MinFloor = minFloor;
            MaxFloor = maxFloor;
        }

        public string Id { get; }
        public IReadOnlyList<string> Areas => areas;
        public int MinRooms { get; }
        public int MaxRooms { get; }
        public int MinFloor { get; }
        public int MaxFloor { get; }
        public LandingKind Kind { get; }
        public string Reason { get; }

        public bool Matches(string areaId, int rooms, int floor) =>
            (areas.Length == 0 || System.Array.IndexOf(areas, areaId) >= 0) && rooms >= MinRooms && rooms <= MaxRooms &&
            floor >= MinFloor && floor <= MaxFloor;

        public override string ToString() => $"{Id}: {Kind} ({Reason})";
    }
}
