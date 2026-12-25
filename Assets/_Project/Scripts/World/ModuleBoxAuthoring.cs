using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Modülün bir odasının İÇ hacmi (metre, prefab köküne göre): zemin y = 0'da; yüzler 0.25 m ızgarasında.</summary>
    [Serializable]
    public struct ModuleBoxAuthoring
    {
        [Tooltip("İç hacmin ortası; y = yükseklik / 2 (zemin y = 0).")]
        public Vector3 center;

        [Tooltip("İç ölçü (genişlik X, yükseklik Y, derinlik Z). Örn. 5.5 x 3 x 5.5.")]
        public Vector3 size;

        public ModuleBoxAuthoring(Vector3 center, Vector3 size)
        {
            this.center = center;
            this.size = size;
        }
    }
}
