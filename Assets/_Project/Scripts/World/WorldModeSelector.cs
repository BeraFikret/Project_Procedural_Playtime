using ProjectProceduralPlaytime.Core.Generation;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Oyun başlarken iki dünya hattından yalnızca birini açar. İki obje de sahnede kapalı kaydedilir;
    /// böylece seçilmeyen hattın Awake'i hiç çalışmaz.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class WorldModeSelector : MonoBehaviour
    {
        [Tooltip("Structures: yeni yapı hattı. LegacyGrid: eski ızgara, katlar ve hacimler.")]
        [SerializeField] private GeneratorMode generatorMode = WorldSettings.Default.GeneratorMode;
        [SerializeField] private GameObject legacyWorld;
        [SerializeField] private GameObject structureWorld;

        /// <summary>Referansları koddan verir (testler ve sahne kurulum script'i için).</summary>
        public void Configure(GeneratorMode generatorMode, GameObject legacyWorld, GameObject structureWorld)
        {
            this.generatorMode = generatorMode;
            this.legacyWorld = legacyWorld;
            this.structureWorld = structureWorld;
        }

        private void Awake()
        {
            if (legacyWorld == null || structureWorld == null)
            {
                Debug.LogError("WorldModeSelector: Legacy World ya da Structure World atanmamış.", this);
                return;
            }

            legacyWorld.SetActive(generatorMode == GeneratorMode.LegacyGrid);
            structureWorld.SetActive(generatorMode == GeneratorMode.Structures);
        }
    }
}
