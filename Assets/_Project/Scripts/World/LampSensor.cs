using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Sensörlü koridorun lambaları (DESIGN.md bölüm 21): çok kısık bekler; oyuncunun 14 m önündeki 8 m'lik dilim kısa bir
    /// titremeyle yanar, arkasında kalan 8 sn sonra söner. Yalnızca görünüm; kayda ve plana etkisi yoktur.
    /// </summary>
    internal sealed class LampSensor
    {
        public const float AheadMeters = 14f, HoldSeconds = 8f, FlickerSeconds = 0.45f;
        private const float FlickerSlot = 0.06f, TurnMeters = 0.15f, Margin = 0.6f;

        private readonly Bounds cell;
        private readonly int axis;
        private readonly float size;
        private readonly float[] litAt, seenAt;
        private float turnFrom;
        private int heading;
        private bool isInside;

        public LampSensor(Bounds cell)
        {
            this.cell = cell;
            axis = cell.size.x >= cell.size.z ? 0 : 2;
            int count = Mathf.Max(1, Mathf.RoundToInt(cell.size[axis] / LampLightSet.SliceMeters));
            size = cell.size[axis] / count;
            litAt = new float[count];
            seenAt = new float[count];
            for (int i = 0; i < count; i++) seenAt[i] = float.NegativeInfinity;
        }

        public int SliceOf(Vector3 position) => Mathf.Clamp((int)((position[axis] - cell.min[axis]) / size), 0, litAt.Length - 1);

        public void Tick(Vector3 target, float time)
        {
            Bounds near = cell;
            near.Expand(2f * Margin);
            if (!near.Contains(target))
            {
                isInside = false;
                return;
            }

            // Yön: son 15 cm'lik hareket. Yeni girenin önü, koridorun uzun yanıdır.
            float at = target[axis];
            if (!isInside)
            {
                isInside = true;
                heading = at < cell.center[axis] ? 1 : -1;
                turnFrom = at;
            }
            else if (Mathf.Abs(at - turnFrom) > TurnMeters)
            {
                heading = at > turnFrom ? 1 : -1;
                turnFrom = at;
            }

            for (int i = 0; i < litAt.Length; i++)
            {
                float low = cell.min[axis] + i * size, ahead = heading > 0 ? low - at : at - low - size;
                if (ahead > AheadMeters || ahead < -size) continue;
                if (!IsLit(i, time)) litAt[i] = time;
                seenAt[i] = time;
            }
        }

        /// <summary>Başka biri geçti (takipçi): o dilim yanar. onlyDark: dilim zaten yanıyorsa dokunmaz, false döner.</summary>
        public bool Touch(Vector3 at, float time, bool onlyDark)
        {
            int slice = SliceOf(at);
            bool isLit = IsLit(slice, time);
            if (isLit && onlyDark) return false;
            if (!isLit) litAt[slice] = time;
            seenAt[slice] = time;
            return true;
        }

        public bool IsLit(int slice, float time) => time - seenAt[slice] <= HoldSeconds;

        /// <summary>Lambanın o anki kademesi (LampFlicker): sensör, lambanın kendi durumunu yalnızca kısabilir.</summary>
        public int Limit(int level, int slice, float phase, float time)
        {
            if (level == 0) return 0;
            if (!IsLit(slice, time)) return LampFlicker.Dim;

            float since = time - litAt[slice];
            if (since >= FlickerSeconds || LampFlicker.IsReduced || !LampFlicker.IsOn) return level;
            float pick = LampFlicker.Noise((uint)(phase * 65535f) + 5003u, Mathf.FloorToInt(time / FlickerSlot));
            return pick < 0.45f ? LampFlicker.Dim : pick < 0.65f ? 1 : level;
        }
    }
}
