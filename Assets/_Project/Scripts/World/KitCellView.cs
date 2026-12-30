using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir hücrenin planı, çizime hazır: türe göre sıralı matrisler ve sahneye konmuş çarpışma kutuları.</summary>
    internal sealed class KitCellView
    {
        public KitCellView(ulong id, KitPlan plan, Bounds bounds, Matrix4x4[] matrices, int[] starts)
        {
            Id = id;
            Plan = plan;
            Bounds = bounds;
            Matrices = matrices;
            Starts = starts;
        }

        public ulong Id { get; }
        public KitPlan Plan { get; }
        public Bounds Bounds { get; }
        public Matrix4x4[] Matrices { get; }

        /// <summary>Tür k'nın matrisleri [Starts[k], Starts[k + 1]).</summary>
        public int[] Starts { get; }

        /// <summary>Havuzdan alınmış collider'lar (çarpışma açıkken).</summary>
        public List<BoxCollider> Colliders { get; } = new List<BoxCollider>();

        public bool HasColliders => Colliders.Count == Plan.Colliders.Count;

        public static Vector3 ToVector(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
