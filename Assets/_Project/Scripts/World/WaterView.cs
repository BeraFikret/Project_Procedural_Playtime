using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Bir su şeklinin mesh'i, oturumdaki kimliği, büyüme süresi ve damla noktası.</summary>
    internal sealed class WaterView
    {
        /// <summary>İlk görüldüğü andaki boyu (son boyunun payı).</summary>
        public const float FirstSize = 0.35f;

        public WaterView(ulong key, Mesh mesh, Vector4 drip)
        {
            Key = key;
            Mesh = mesh;
            Drip = drip;
            Seconds = Mathf.Lerp(60f, 180f, (key & 0xFFFF) / 65535f);
        }

        public ulong Key { get; }
        public Mesh Mesh { get; }

        /// <summary>Büyümenin süresi (60-180 sn).</summary>
        public float Seconds { get; }

        /// <summary>Damlanın yeri ve aralığı (w, saniye; 0: damla yok).</summary>
        public Vector4 Drip { get; }

        /// <summary>İlk görülmeden bu kadar sonra boyu (0.35-1): yavaşlayarak büyür ve durur.</summary>
        public float Growth(float since)
        {
            float left = 1f - Mathf.Clamp01(since / Seconds);
            return 1f - (1f - FirstSize) * left * left;
        }
    }
}
