using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir hücrenin planı, çizime hazır: türe göre sıralı matrisler ve sahneye konmuş çarpışma kutuları.</summary>
    internal sealed class KitCellView
    {
        public KitCellView(ulong id, KitPlan plan, Bounds bounds, Matrix4x4[] matrices, int[] starts, int tint, int[] tubes, float[] phases, LampSlice[] slices, Mesh water, KitMover[] movers)
        {
            Movers = movers;
            Water = water;
            Id = id;
            Plan = plan;
            Bounds = bounds;
            Matrices = matrices;
            Starts = starts;
            Tint = tint;
            Tubes = tubes;
            Phases = phases;
            Slices = slices;
        }

        public ulong Id { get; }
        public KitPlan Plan { get; }
        public Bounds Bounds { get; }
        public Matrix4x4[] Matrices { get; }

        /// <summary>Tür k'nın matrisleri [Starts[k], Starts[k + 1]).</summary>
        public int[] Starts { get; }

        /// <summary>Alanın renk sırası (LampPalette).</summary>
        public int Tint { get; }

        /// <summary>Kırık olmayan lambaların durumu ve titreme fazı; Lamba_Floresan matrisleriyle aynı sırada.</summary>
        public int[] Tubes { get; }
        public float[] Phases { get; }

        /// <summary>Sallanan, dönen ya da olayda sönen parçalar; matrisleri her kare hesaplanır.</summary>
        public KitMover[] Movers { get; }

        /// <summary>Işık alacak lambalar, ~8 m'lik dilimlerle.</summary>
        public LampSlice[] Slices { get; }

        /// <summary>Zemindeki suyun mesh'i (yoksa null); hücreyle birlikte yok edilir.</summary>
        public Mesh Water { get; }

        /// <summary>Havuzdan alınmış collider'lar (çarpışma açıkken).</summary>
        public List<BoxCollider> Colliders { get; } = new List<BoxCollider>();

        public bool HasColliders => Colliders.Count == Plan.Colliders.Count;

        public static Vector3 ToVector(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
