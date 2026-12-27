using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Structures;

namespace ProjectProceduralPlaytime.Core.Facility
{
    /// <summary>
    /// Parça yerel çerçevesinden (giriş başta, batıya bakar; parça +X'e uzanır) kök çerçeveye (1/16 m) yerleşim:
    /// çeyrek tur ve öteleme. Değişmez.
    /// </summary>
    public readonly struct FacilityPlacement
    {
        public FacilityPlacement(int turns, int dx, int dy, int dz)
        {
            Turns = (turns % 4 + 4) % 4;
            Dx = dx;
            Dy = dy;
            Dz = dz;
        }

        public int Turns { get; }
        public int Dx { get; }
        public int Dy { get; }
        public int Dz { get; }

        /// <summary>Girişi bu kapıya bakan (parça kapının önüne uzanır) yerleşim.</summary>
        public static FacilityPlacement At(in GrowthSocket socket) => At(socket.LocalX, socket.LocalY, socket.LocalZ, socket.Facing);

        public static FacilityPlacement At(int x, int y, int z, SocketFacing facing)
        {
            // Giriş batıya bakar; döndükten sonra kapının tersine bakmalı: parça kapının yönüne uzanır.
            int turns = ((int)facing - (int)SocketFacing.East + 4) % 4;
            return new FacilityPlacement(turns, x, y, z);
        }

        public GridBox Map(in GridBox local) => local.Placed(Turns, Dx, Dy, Dz);

        public void MapPoint(int x, int z, out int wx, out int wz)
        {
            SocketPiece.Rotate(x, z, Turns, out wx, out wz);
            wx += Dx;
            wz += Dz;
        }

        public SocketFacing MapFacing(SocketFacing facing) => Socket.Rotate(facing, Turns);

        /// <summary>Kök çerçevedeki kutunun bu yerleşimin yerel çerçevesindeki hali.</summary>
        public GridBox Unmap(in GridBox world) =>
            new GridBox(world.MinX - Dx, world.MinY - Dy, world.MinZ - Dz, world.MaxX - Dx, world.MaxY - Dy, world.MaxZ - Dz)
                .Placed(4 - Turns, 0, 0, 0);

        /// <summary>Kök çerçevedeki noktanın (x, z) yerel hali.</summary>
        public void UnmapPoint(int x, int z, out int ux, out int uz) => SocketPiece.Rotate(x - Dx, z - Dz, 4 - Turns, out ux, out uz);

        /// <summary>Kök çerçevedeki yönün yerel hali.</summary>
        public SocketFacing UnmapFacing(SocketFacing facing) => Socket.Rotate(facing, 4 - Turns);

        public override string ToString() => $"x{Turns} ({Dx}, {Dy}, {Dz})";
    }
}
