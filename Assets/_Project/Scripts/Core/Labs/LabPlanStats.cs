namespace ProjectProceduralPlaytime.Core.Labs
{
    /// <summary>Bir sitenin blok yerleştirme sayıları (tanılama; saf fonksiyonun parçası).</summary>
    public sealed class LabPlanStats
    {
        /// <summary>Yoğunluk zarını geçen bölümler (blok istenen).</summary>
        public int Wanted { get; set; }
        public int Placed { get; set; }

        /// <summary>Denemeler: kapı yuvası dolu / yükseklik sınırı / çarpışma / rampaya sığmadı.</summary>
        public int SlotFailures { get; set; }
        public int HeightFailures { get; set; }
        public int CollisionFailures { get; set; }
        public int RampFailures { get; set; }

        /// <summary>Çarpışmasız yeri bulunup girişi (rampa) tutmadığı için atlanan bölümler.</summary>
        public int SkippedForEntrance { get; set; }

        /// <summary>RampPlanner.TryPlan çağrı sayısı.</summary>
        public int RampPlanCalls { get; set; }
    }
}
