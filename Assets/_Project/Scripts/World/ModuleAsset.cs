using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;
using CoreAiNode = ProjectProceduralPlaytime.Core.Modules.ModuleAiNode;
using CoreFurnitureSlot = ProjectProceduralPlaytime.Core.Modules.ModuleFurnitureSlot;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Bake edilmiş modül (ModuleBaker üretir; elle düzenleme). Motorun okuduğu veri ve sahnede gösterilecek
    /// prefab. Birimler 1/16 m, kutular dış sınırdır (duvar, döşeme, tavan dahil).
    /// </summary>
    [CreateAssetMenu(fileName = "Module", menuName = "ProjectProceduralPlaytime/Module Asset")]
    public sealed class ModuleAsset : ScriptableObject
    {
        [SerializeField] private string moduleId;
        [SerializeField] private GameObject prefab;
        [SerializeField] private List<Vector3Int> boxMin = new List<Vector3Int>();
        [SerializeField] private List<Vector3Int> boxMax = new List<Vector3Int>();
        [SerializeField] private List<ModuleSocketData> sockets = new List<ModuleSocketData>();
        [SerializeField] private string[] tags = new string[0];
        [SerializeField] private List<ModuleDepthKey> depthCurve = new List<ModuleDepthKey>();
        [SerializeField] private int maxPerSite = 1;
        [SerializeField] private List<ModuleAiNodeData> aiNodes = new List<ModuleAiNodeData>();
        [SerializeField] private List<Vector2Int> aiLinks = new List<Vector2Int>();
        [SerializeField] private List<ModuleFurnitureData> furniture = new List<ModuleFurnitureData>();

        public string ModuleId => moduleId;

        /// <summary>Sahnede motorun kabuğunun içine konan içerik (mobilya, dekor).</summary>
        public GameObject Prefab => prefab;

        public int SocketCount => sockets.Count;
        public int BoxCount => boxMin.Count;

        internal void Store(
            string id, GameObject source, List<GridBox> boxes, List<ModuleSocketData> socketData, string[] moduleTags,
            List<ModuleDepthKey> curve, int perSite, List<ModuleAiNodeData> nodes, List<Vector2Int> links,
            List<ModuleFurnitureData> slots)
        {
            moduleId = id;
            prefab = source;
            boxMin = new List<Vector3Int>();
            boxMax = new List<Vector3Int>();
            foreach (GridBox box in boxes)
            {
                boxMin.Add(new Vector3Int(box.MinX, box.MinY, box.MinZ));
                boxMax.Add(new Vector3Int(box.MaxX, box.MaxY, box.MaxZ));
            }

            sockets = new List<ModuleSocketData>(socketData);
            tags = moduleTags ?? new string[0];
            depthCurve = new List<ModuleDepthKey>(curve);
            maxPerSite = perSite;
            aiNodes = new List<ModuleAiNodeData>(nodes);
            aiLinks = new List<Vector2Int>(links);
            furniture = new List<ModuleFurnitureData>(slots);
        }

        /// <summary>Core verisine çevirir (doğrulama ModuleCatalog'da).</summary>
        public ModuleDefinition ToDefinition()
        {
            var boxes = new List<GridBox>();
            for (int i = 0; i < boxMin.Count && i < boxMax.Count; i++)
            {
                Vector3Int a = boxMin[i], b = boxMax[i];
                if (b.x > a.x && b.y > a.y && b.z > a.z) boxes.Add(new GridBox(a.x, a.y, a.z, b.x, b.y, b.z));
            }

            var socketList = new List<Socket>();
            var names = new List<string>();
            foreach (ModuleSocketData s in sockets)
            {
                socketList.Add(new Socket(0, s.type ?? string.Empty, s.position.x, s.position.y, s.position.z, (SocketFacing)s.facing,
                    s.widthCm, s.heightCm, s.tags));
                names.Add(s.name);
            }

            var points = new List<ModuleDepthPoint>();
            foreach (ModuleDepthKey key in depthCurve) points.Add(new ModuleDepthPoint(key.depthMeters, key.weight));

            var nodes = new List<CoreAiNode>();
            foreach (ModuleAiNodeData node in aiNodes) nodes.Add(new CoreAiNode(node.name, node.kind, node.position.x, node.position.y, node.position.z));

            var links = new List<ModuleAiLink>();
            foreach (Vector2Int link in aiLinks) links.Add(new ModuleAiLink(link.x, link.y));

            var slots = new List<CoreFurnitureSlot>();
            foreach (ModuleFurnitureData slot in furniture)
            {
                if (slot.max.x > slot.min.x && slot.max.y > slot.min.y && slot.max.z > slot.min.z)
                {
                    slots.Add(new CoreFurnitureSlot(slot.name, new GridBox(slot.min.x, slot.min.y, slot.min.z, slot.max.x, slot.max.y, slot.max.z)));
                }
            }

            ModuleDepthCurve depth;
            try
            {
                depth = new ModuleDepthCurve(points);
            }
            catch (System.ArgumentException)
            {
                // Bozuk eğri: ağırlık 0, modül hiç seçilmez (bake bunu zaten reddeder).
                depth = new ModuleDepthCurve(new[] { new ModuleDepthPoint(0, 0) });
            }

            return new ModuleDefinition(moduleId, boxes, socketList, names, tags, depth, maxPerSite, nodes, links, slots);
        }
    }
}
