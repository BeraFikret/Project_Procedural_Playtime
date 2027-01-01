using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir hücrenin planı, çizime hazır: türe göre sıralı matrisler ve sahneye konmuş çarpışma kutuları.</summary>
    internal sealed class KitCellView
    {
        public KitCellView(ulong id, KitPlan plan, Bounds bounds, Matrix4x4[] matrices, int[] starts, int tint, int[] tubes, float[] phases, LampSlice[] slices, WaterView[] waters, KitMover[] movers, KitAlarm[] alarms, LampSensor sensor, KitProp[] props)
        {
            Props = props;
            Alarms = alarms;
            Sensor = sensor;
            Movers = movers;
            Waters = waters;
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

        /// <summary>Zemindeki su şekilleri; mesh'leri hücreyle birlikte yok edilir.</summary>
        public WaterView[] Waters { get; }

        public KitAlarm[] Alarms { get; }

        /// <summary>Oyuncu yaklaşınca fiziğe geçen eşya.</summary>
        public KitProp[] Props { get; }

        /// <summary>Sensörlü koridorun lamba dilimleri (yoksa null).</summary>
        public LampSensor Sensor { get; }

        /// <summary>Havuzdan alınmış collider'lar (çarpışma açıkken).</summary>
        public List<BoxCollider> Colliders { get; } = new List<BoxCollider>();

        public bool HasColliders => Colliders.Count == Plan.Colliders.Count;

        public static Vector3 ToVector(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
    }
}
