using System;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>KitSet'in satırı: FBX'teki parça adı, mesh'i ve alt mesh sırasıyla malzemeleri.</summary>
    [Serializable]
    public sealed class KitPartData
    {
        [SerializeField] private string name;
        [SerializeField] private Mesh mesh;
        [SerializeField] private Material[] materials;

        public KitPartData(string name, Mesh mesh, Material[] materials)
        {
            this.name = name;
            this.mesh = mesh;
            this.materials = materials;
        }

        public string Name => name;
        public Mesh Mesh => mesh;
        public Material[] Materials => materials;
    }
}
