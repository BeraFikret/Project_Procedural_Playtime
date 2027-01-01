using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Havanın bütün sayıları (DESIGN.md bölüm 22). "Atmosfer Kur" menüsü varlığı üretir ve sahneye bağlar; var olan
    /// değerler ezilmez.
    /// </summary>
    [CreateAssetMenu(fileName = "Atmosfer", menuName = "ProjectProceduralPlaytime/Atmosphere Settings")]
    public sealed class AtmosphereSettings : ScriptableObject
    {
        [SerializeField] private FlashlightData flashlight = new FlashlightData();
        [SerializeField] private PowerEventData powerEvent = new PowerEventData();
        [Tooltip("Toz parçacıklarının shader'ı (Shaders/LampHalo); menü doldurur.")]
        [SerializeField] private Shader haloShader;

        public FlashlightData Flashlight => flashlight;
        public PowerEventData PowerEvent => powerEvent;
        public Shader HaloShader => haloShader;

        /// <summary>Menü için.</summary>
        public void UseShaders(Shader halo) => haloShader = halo;
    }
}
