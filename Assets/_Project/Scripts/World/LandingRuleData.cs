using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// LoreAsset'te bir iniş kuralı satırı (Inspector): alan, sektördeki oda sayısı ve kat → iniş türü. İlk tutan satır
    /// geçer. Core karşılığı LandingRule.
    /// </summary>
    [Serializable]
    public sealed class LandingRuleData
    {
        public string id;
        [UnityEngine.Tooltip("Boşsa bütün alanlar.")]
        public string[] areas = new string[0];
        public int minRooms;
        [UnityEngine.Tooltip("0 = üst sınır yok.")]
        public int maxRooms;
        public LandingKind kind;
        public int minFloor;
        [UnityEngine.Tooltip("-1 = üst sınır yok.")]
        public int maxFloor = -1;
        public string reason;

        public LandingRule ToRule() =>
            new LandingRule(id, new List<string>(areas ?? new string[0]), minRooms, maxRooms > 0 ? maxRooms : int.MaxValue, kind, reason,
                minFloor, maxFloor >= 0 ? maxFloor : int.MaxValue);

        public static LandingRuleData From(LandingRule r) => new LandingRuleData
        {
            id = r.Id, areas = new List<string>(r.Areas).ToArray(), minRooms = r.MinRooms,
            maxRooms = r.MaxRooms == int.MaxValue ? 0 : r.MaxRooms, kind = r.Kind, minFloor = r.MinFloor,
            maxFloor = r.MaxFloor == int.MaxValue ? -1 : r.MaxFloor, reason = r.Reason,
        };
    }
}
