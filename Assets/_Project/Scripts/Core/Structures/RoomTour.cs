using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;

namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>
    /// Hata ayıklama turu: çevredeki rastgele odaları, turun başladığı yere uzaklık sırasıyla birer birer verir.
    /// Liste bitince son durulan yerden yeni bir tur başlar. Zemini olmayan odalar listeye girmez.
    /// </summary>
    public sealed class RoomTour
    {
        private const double SearchRadiusMeters = 320.0;
        private const double VerticalSearchMeters = 1000.0;

        private readonly PlaceholderStructureSource source;
        private readonly int worldSeed;
        private readonly List<PrismRoom> rooms = new List<PrismRoom>();
        private int next;

        public RoomTour(PlaceholderStructureSource source, int worldSeed)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.worldSeed = worldSeed;
        }

        public bool TryGetNext(Vec3 position, out PrismRoom room)
        {
            if (next >= rooms.Count) Restart(position);

            room = next < rooms.Count ? rooms[next++] : default;
            return next > 0;
        }

        private void Restart(Vec3 position)
        {
            var reach = new Vec3(SearchRadiusMeters, VerticalSearchMeters, SearchRadiusMeters);
            source.Query(worldSeed, new Aabb(position - reach, position + reach), rooms);

            // Test kompleksi tura girmez; şu an içinde (ya da hemen üstünde/altında) durulan oda da atlanır.
            rooms.RemoveAll(r => !r.HasFloor || TestComplex.TryGetCell(r.Id, out _) || Contains(r.Bounds, position));
            rooms.Sort((a, b) =>
            {
                int byDistance = SquaredDistance(a, position).CompareTo(SquaredDistance(b, position));
                return byDistance != 0 ? byDistance : a.Id.CompareTo(b.Id);
            });
            next = 0;
        }

        private static bool Contains(Aabb box, Vec3 p) =>
            p.X >= box.Min.X && p.X <= box.Max.X && p.Y >= box.Min.Y && p.Y <= box.Max.Y &&
            p.Z >= box.Min.Z && p.Z <= box.Max.Z;

        private static double SquaredDistance(in PrismRoom room, Vec3 position)
        {
            var center = new Vec3(
                room.CenterXMeters, room.FloorYMeters, room.CenterZMeters);
            return Vec3.Dot(center - position, center - position);
        }
    }
}
