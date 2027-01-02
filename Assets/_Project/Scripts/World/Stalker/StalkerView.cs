using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Takipçinin o kare oyuncu hakkında bildiği.</summary>
    internal struct StalkerView
    {
        public Vector3 Position;
        public Vector3 Forward;
        public ulong Cell;

        /// <summary>Elektrik olayı sürüyor ve bu alanda ona yaklaşılır.</summary>
        public bool IsEvent;

        /// <summary>İz bırakma zamanı geldi: oyuncunun görebileceği bir yerden geçmeye çalışır.</summary>
        public bool IsTraceDue;

        /// <summary>Noclip, sonsuz düşüş ya da taşıyıcı ayak: takipçi bekler.</summary>
        public bool IsPaused;
    }
}
