using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Taşıyıcı ayakların büyük kapıları (planlı ayakta yalnızca giriş) ve önlerindeki galeride kapıya uzaklık. Liste
    /// yalnızca kayıt büyüyünce yenilenir; sorgu bellek ayırmaz.
    /// </summary>
    internal sealed class SupportMouths
    {
        // Galerinin ağzı 12.5 m geniş, 7.25 m yüksektir: bu kadar yanda ya da yukarıdaki nokta galeride değildir.
        private const float HalfWidth = 6.5f, MaxHeight = 7.5f;

        private readonly WorldLedger ledger;
        private readonly List<(Vector3 Sill, Vector3 Outward)> doors = new List<(Vector3, Vector3)>();
        private int knownPieces = -1;

        public SupportMouths(WorldLedger ledger)
        {
            this.ledger = ledger;
        }

        /// <summary>Nokta bir büyük kapının önündeki (ayağın dışındaki) şeritteyse kapının eşiğine uzaklık; değilse false.</summary>
        public bool TryGetDistance(Vector3 point, float range, out float distance)
        {
            Refresh();
            distance = float.MaxValue;
            for (int i = 0; i < doors.Count; i++)
            {
                Vector3 offset = point - doors[i].Sill, outward = doors[i].Outward;
                if (offset.y < -1f || offset.y > MaxHeight) continue;

                float along = offset.x * outward.x + offset.z * outward.z;
                float side = offset.x * outward.z - offset.z * outward.x;
                if (along < -2f || along > range || Mathf.Abs(side) > HalfWidth) continue;
                distance = Mathf.Min(distance, Mathf.Max(0f, along));
            }

            return distance < float.MaxValue;
        }

        private void Refresh()
        {
            if (ledger.Facility == null || ledger.Pieces.Count == knownPieces) return;

            knownPieces = ledger.Pieces.Count;
            doors.Clear();
            foreach (FacilitySupport support in ledger.Facility.Supports)
            {
                if (support.IsBuilt)
                {
                    foreach (GrowthSocket socket in ledger.Pieces[support.PieceIndex].Sockets) Add(socket, 1f);
                }
                else if (ledger.TryGetExit(support.EntryDoor, out GrowthSocket entry))
                {
                    Add(entry, -1f); // Galerinin soketi: ayağa bakar.
                }
            }
        }

        private void Add(in GrowthSocket socket, float sign) =>
            doors.Add((new Vector3((float)socket.X, socket.Y / 16f, (float)socket.Z), OutwardOf(socket.Facing) * sign));

        private static Vector3 OutwardOf(SocketFacing facing)
        {
            switch (facing)
            {
                case SocketFacing.East: return Vector3.right;
                case SocketFacing.North: return Vector3.forward;
                case SocketFacing.West: return Vector3.left;
                default: return Vector3.back;
            }
        }
    }
}
