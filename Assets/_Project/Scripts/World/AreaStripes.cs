using System;
using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Geometry;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// İki alanın birleştiği kapı eşiğindeki 0.1 m'lik beyaz çizgi (DESIGN.md bölüm 22). Yalnızca görünüm: görünen hücreler
    /// değişince yeniden toplanır, tek örneklenmiş çağrıyla çizilir.
    /// </summary>
    internal sealed class AreaStripes
    {
        private const float StripeWidth = 0.1f, Lift = 0.005f, Range = 60f;
        private const int MaxStripes = 500;

        private readonly FloorPalette floors;
        private readonly Material material;
        private readonly Mesh quad;
        private readonly HashSet<ulong> doors = new HashSet<ulong>();
        private Matrix4x4[] matrices = new Matrix4x4[32];
        private Bounds bounds;

        public AreaStripes(FloorPalette floors, Material source)
        {
            this.floors = floors;
            if (source != null)
            {
                material = new Material(source) { name = "Esik", hideFlags = HideFlags.DontSave, enableInstancing = true };
                material.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.82f));
                material.SetFloat("_Smoothness", 0.3f);
            }

            quad = new Mesh { name = "Esik", hideFlags = HideFlags.DontSave };
            quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
            quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            quad.uv = new Vector2[4];
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        }

        public int Count { get; private set; }

        public void Sync(List<StructureCell> rendered)
        {
            Count = 0;
            doors.Clear();
            for (int i = 0; i < rendered.Count && Count < MaxStripes; i++)
            {
                StructureCell cell = rendered[i];
                if (!floors.TryGetArea(cell.Id, out string own, out _)) continue;

                IReadOnlyList<CellPortal> portals = cell.Portals;
                for (int k = 0; k < portals.Count; k++)
                {
                    CellPortal portal = portals[k];
                    if (!portal.HasLink || !floors.TryGetArea(portal.LinkedCellId, out string other, out _) || other == own) continue;
                    if (portal.IsExtraOpening() && cell.Rooms[portal.RoomIndex].ExtraOpenings[portal.Socket.OpeningIndex].IsHorizontal) continue;
                    if (!doors.Add(portal.DoorId)) continue;

                    DoorPlacement.Get(cell, portal, out Vec3 origin, out Vec3 forward, out _, out double width, out _);
                    Vector3 at = KitCellView.ToVector(origin) + Vector3.up * Lift;
                    if (Count == matrices.Length) Array.Resize(ref matrices, matrices.Length * 2);
                    matrices[Count] = Matrix4x4.TRS(at, Quaternion.LookRotation(KitCellView.ToVector(forward)), new Vector3((float)width, 1f, StripeWidth));
                    if (Count++ == 0) bounds = new Bounds(at, Vector3.one * 4f);
                    else bounds.Encapsulate(new Bounds(at, Vector3.one * 4f));
                }
            }
        }

        public void Draw(Vector3 target)
        {
            if (Count == 0 || material == null || bounds.SqrDistance(target) > Range * Range) return;

            var p = new RenderParams(material) { worldBounds = bounds, receiveShadows = true, renderingLayerMask = uint.MaxValue };
            Graphics.RenderMeshInstanced(p, quad, 0, matrices, Count);
        }

        public void Destroy()
        {
            Object.Destroy(quad);
            if (material != null) Object.Destroy(material);
        }
    }
}
