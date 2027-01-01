using ProjectProceduralPlaytime.Core.Kit;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Her kare yeniden hesaplanan kit parçası: sallanan ampul, dönen pervane, olayda sönen projektör, dönen alarm kafası.</summary>
    internal readonly struct KitMover
    {
        // Ampul: 0.6 m'lik sarkaç; pervane: saniyede 0.2 tur.
        private const float SwayDegrees = 3.5f, SwaySpeed = 4.05f, FanDegrees = 72f;

        public KitMover(KitPart part, Matrix4x4 matrix, int tint, KitLampState state, float phase, LampSensor sensor = null, KitProp prop = null)
        {
            Prop = prop;
            matrixAtStart = matrix;
            turn = prop != null ? prop.Pose.inverse * matrix : Matrix4x4.identity;
            Sensor = sensor;
            Part = part;
            Tint = tint;
            State = state;
            Phase = phase;
        }

        public KitPart Part { get; }
        public Matrix4x4 Matrix => Prop != null ? Prop.Pose * turn : matrixAtStart;

        /// <summary>Devrilebilen parça (projektör); duruşu fizikten gelir.</summary>
        public KitProp Prop { get; }

        private readonly Matrix4x4 matrixAtStart, turn;
        public int Tint { get; }
        public KitLampState State { get; }
        public float Phase { get; }

        /// <summary>Hücrenin sensörü (yoksa null).</summary>
        public LampSensor Sensor { get; }

        /// <summary>Ampulün askı noktası çevresindeki eğimi (dünya eksenlerinde); modeli ve ışığı aynı açıyı kullanır.</summary>
        public static Quaternion Sway(float phase, float time)
        {
            float t = time * SwaySpeed + phase * 40f, slow = 0.65f + 0.35f * Mathf.Sin(time * 0.31f + phase * 17f);
            return Quaternion.Euler(Mathf.Sin(t) * SwayDegrees * slow, 0f, Mathf.Cos(t * 0.93f) * 0.6f * SwayDegrees * slow);
        }

        /// <param name="alarmDegrees">Alarm kafalarının o anki dönüşü (LampOutage.AlarmDegrees).</param>
        public Matrix4x4 At(float time, float alarmDegrees)
        {
            if (Part == KitPart.Alarm_Kafa) return Matrix * Matrix4x4.Rotate(Quaternion.Euler(0f, Phase * 360f + alarmDegrees, 0f));
            if (Part == KitPart.Fan_Pervane) return Matrix * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, (time * FanDegrees + Phase * 360f) % 360f));
            if (Part != KitPart.Ampul_Ciplak) return Matrix;

            // Askı noktası (modelin merkezi) yerinde kalır.
            Matrix4x4 turned = Matrix4x4.Rotate(Sway(Phase, time)) * Matrix;
            turned.SetColumn(3, Matrix.GetColumn(3));
            return turned;
        }
    }
}
