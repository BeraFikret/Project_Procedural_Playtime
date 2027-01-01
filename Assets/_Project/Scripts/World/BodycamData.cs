using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Gövde kamerası görünümünün şiddetleri (AtmosphereSettings'te düzenlenir; DESIGN.md bölüm 22). 0: kapalı.</summary>
    [Serializable]
    public sealed class BodycamData
    {
        [SerializeField] private bool onAtStart = true;
        [Tooltip("Balıkgözü.")]
        [Range(0f, 0.6f)] [SerializeField] private float fisheye = 0.2f;
        [Tooltip("Köşelerin kararması.")]
        [Range(0f, 0.6f)] [SerializeField] private float vignette = 0.27f;
        [Tooltip("Kumlanma; karanlıkta grainInDark kadar artar.")]
        [Range(0f, 1f)] [SerializeField] private float grain = 0.16f;
        [Range(0f, 1f)] [SerializeField] private float grainInDark = 0.3f;
        [Tooltip("Kenarda renk kayması.")]
        [Range(0f, 0.5f)] [SerializeField] private float colorShift = 0.07f;
        [Tooltip("Parlak lambanın taşması.")]
        [Range(0f, 1f)] [SerializeField] private float bloom = 0.22f;

        [Tooltip("Göz alışması: karanlıkta en çok bu kadar açılır, aydınlıkta bu kadar kısılır (EV). İkisi 0: kapalı.")]
        [Range(0f, 2f)] [SerializeField] private float brighten = 0.6f;
        [Range(0f, 2f)] [SerializeField] private float darken = 0.45f;
        [Tooltip("Pozlamanın değişmediği ortalama parlaklık (LINEAR).")]
        [Range(0.01f, 0.5f)] [SerializeField] private float middle = 0.1f;
        [Tooltip("Karanlığa ve aydınlığa alışma süresi (saniye).")]
        [Range(0.1f, 10f)] [SerializeField] private float toDark = 3f;
        [Range(0.1f, 10f)] [SerializeField] private float toBright = 0.7f;

        [Tooltip("Yürürken sallanma (0: kapalı) ve gecikmesi (saniye). Yalnızca görüntüdedir; nişan ve kapı ışını etkilenmez.")]
        [Range(0f, 2f)] [SerializeField] private float sway = 1f;
        [Range(0.01f, 0.5f)] [SerializeField] private float swayLag = 0.12f;

        public bool OnAtStart => onAtStart;
        public float Fisheye => fisheye;
        public float Vignette => vignette;
        public float Grain => grain;
        public float GrainInDark => grainInDark;
        public float ColorShift => colorShift;
        public float Bloom => bloom;
        public float Brighten => brighten;
        public float Darken => darken;
        public float Middle => middle;
        public float ToDark => toDark;
        public float ToBright => toBright;
        public float Sway => sway;
        public float SwayLag => swayLag;
    }
}
