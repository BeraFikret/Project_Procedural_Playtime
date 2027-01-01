using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Yerinden oynayabilen tek eşya: duruşu (kit eksenlerinde), fiziğe geçip geçmediği. Oturum boyunca yaşar; üretimi ve
    /// kaydı etkilemez.
    /// </summary>
    internal sealed class KitProp
    {
        private Matrix4x4[] matrices;
        private int index;
        private Vector3 lampLocal, lampFacing = Vector3.back;

        public KitProp(ulong id, KitPart part, ulong cellId, Matrix4x4 pose)
        {
            Id = id;
            Part = part;
            CellId = cellId;
            Pose = pose;
        }

        public ulong Id { get; }
        public KitPart Part { get; }
        public ulong CellId { get; }

        /// <summary>Planın yerleşim sırası.</summary>
        public int Placement { get; private set; } = -1;
        public Matrix4x4 Pose { get; set; }
        public Vector3 Position => Pose.GetColumn(3);

        /// <summary>Rigidbody'si var ve çizimini fizik kümesi yapıyor mu (uyanık)?</summary>
        public bool IsLive { get; set; }

        /// <summary>İlk yaklaşmanın küçük itişi verildi mi?</summary>
        public bool IsNudged { get; set; }

        /// <summary>Boşluğa düştü: bir daha yoktur.</summary>
        public bool IsGone { get; set; }

        public Vector3 LampPosition => Pose.MultiplyPoint3x4(lampLocal);
        public Vector3 LampDirection => Pose.MultiplyVector(lampFacing).normalized;

        /// <summary>Hücrenin matris dizisindeki yerine bağlar (plan yeniden yapılınca yeniden).</summary>
        public void Bind(int placement, Matrix4x4[] into, int at)
        {
            Placement = placement;
            matrices = into;
            index = at;
        }

        // Projektör biraz yukarı bakar; yönü modelle birlikte döner.
        private const float LampUp = 0.1f;
        private Vector3 lampAt;

        /// <summary>start: planın duruşu (ışığın yeri ona göre verilmiştir).</summary>
        public void SetLamp(in KitLamp lamp, Matrix4x4 start)
        {
            Matrix4x4 inverse = start.inverse;
            lampAt = KitCellView.ToVector(lamp.Position);
            lampLocal = inverse.MultiplyPoint3x4(lampAt);
            lampFacing = (inverse.MultiplyVector(KitCellView.ToVector(lamp.Facing)).normalized + Vector3.up * LampUp).normalized;
        }

        public bool IsLampOf(in KitLamp lamp) => Part == KitPart.Projektor && lampAt == KitCellView.ToVector(lamp.Position);

        /// <summary>Toplu çizimin matrisini günceller: fizikteyken ya da yokken çizilmez.</summary>
        public void WriteMatrix(Matrix4x4 modelTurn)
        {
            if (matrices != null) matrices[index] = IsLive || IsGone ? Matrix4x4.zero : Pose * modelTurn;
        }
    }
}
