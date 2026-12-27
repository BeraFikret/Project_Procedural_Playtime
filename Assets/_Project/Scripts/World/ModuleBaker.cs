using System.Collections.Generic;
using ProjectProceduralPlaytime.Core.Facility;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Modül prefab'ını doğrular ve ModuleAsset'e yazar. Hatalar Türkçedir; hata varsa asset değişmez. Editor'daki
    /// "Bake Module" düğmesi ve testler bunu çağırır (çalışma zamanında da çalışır, AssetDatabase kullanmaz).
    /// </summary>
    public static class ModuleBaker
    {
        // Konum 1/16 m'ye bu kadar yakınsa ızgarada sayılır (1 mm).
        private const float Tolerance = 0.001f;
        private const float AxisDot = 0.9998f;

        /// <summary>
        /// Bake uyarısı (hata değil): modül bir alan klasöründe (Prefabs/Alanlar/<Alan>/) değilse alanı yoktur ve
        /// kapı arkasında büyümez. areaId: klasörün alanı (Editor bulur) ya da null. Uyarı metni ya da null.
        /// </summary>
        public static string AreaWarning(ModuleAuthoring authoring, string areaId)
        {
            if (authoring == null || !string.IsNullOrEmpty(areaId)) return null;

            foreach (string tag in authoring.Tags)
            {
                if (tag != null && tag.StartsWith(FacilityModules.AreaPrefix)) return null;
            }

            string who = string.IsNullOrEmpty(authoring.ModuleId) ? authoring.name : authoring.ModuleId;
            return $"{who}: alan klasöründe değil (Assets/_Project/Prefabs/Alanlar/<Alan>/). Bu modül kapı arkasında büyümez.";
        }

        /// <summary>Modülün etiketleri: kendi etiketleri, alan (alan:<id>), alt bölüm (bolum:<id>) ve rol (rol:<ad>).</summary>
        public static string[] TagsOf(ModuleAuthoring authoring, string areaId, string subSectionId = null)
        {
            var list = new List<string>();
            foreach (string tag in authoring.Tags)
            {
                if (string.IsNullOrEmpty(tag) || tag.StartsWith(FacilityModules.RolePrefix)) continue;
                if (!string.IsNullOrEmpty(areaId) && (tag.StartsWith(FacilityModules.AreaPrefix) || tag.StartsWith(FacilityModules.SubSectionPrefix))) continue;

                list.Add(tag);
            }

            if (!string.IsNullOrEmpty(areaId)) list.Add(FacilityModules.AreaPrefix + areaId);
            if (!string.IsNullOrEmpty(areaId) && !string.IsNullOrEmpty(subSectionId)) list.Add(FacilityModules.SubSectionPrefix + subSectionId);
            list.Add(FacilityModules.RolePrefix + FacilityModules.Roles[(int)authoring.Role]);
            return list.ToArray();
        }

        /// <param name="prefab">Asset'in göstereceği prefab; null ise authoring'in kendi nesnesi.</param>
        /// <param name="areaId">Alan klasörünün alanı (Editor bulur); null ise etiketlerdeki alan:… kalır.</param>
        /// <param name="subSectionId">Alt bölüm klasörünün alt bölümü (Editor bulur) ya da null.</param>
        public static List<string> Bake(ModuleAuthoring authoring, ModuleAsset target, GameObject prefab = null, string areaId = null,
            string subSectionId = null)
        {
            var errors = new List<string>();
            if (authoring == null)
            {
                errors.Add("ModuleAuthoring yok.");
                return errors;
            }

            if (target == null)
            {
                errors.Add("Hedef ModuleAsset yok.");
                return errors;
            }

            Transform root = authoring.transform;
            string who = string.IsNullOrEmpty(authoring.ModuleId) ? authoring.name : authoring.ModuleId;
            if ((root.localScale - Vector3.one).sqrMagnitude > 1e-6f)
            {
                errors.Add($"{who}: kök nesnenin ölçeği (Scale) 1, 1, 1 olmalı; şimdi {root.localScale}.");
            }

            var boxes = new List<GridBox>();
            for (int i = 0; i < authoring.Boxes.Count; i++) AddBox(who, i, authoring.Boxes[i], boxes, errors);

            var sockets = new List<ModuleSocketData>();
            foreach (ModuleSocket socket in authoring.GetComponentsInChildren<ModuleSocket>(true))
            {
                AddSocket(who, root, socket, sockets, errors);
            }

            ModuleAiNode[] nodeComponents = authoring.GetComponentsInChildren<ModuleAiNode>(true);
            var nodes = new List<ModuleAiNodeData>();
            var links = new List<Vector2Int>();
            for (int i = 0; i < nodeComponents.Length; i++)
            {
                ModuleAiNode node = nodeComponents[i];
                if (!TryUnits(root.InverseTransformPoint(node.transform.position), out Vector3Int at))
                {
                    errors.Add($"{who}: '{node.name}' yapay zekâ düğümü 1/16 m'ye oturmuyor.");
                }

                nodes.Add(new ModuleAiNodeData { name = node.name, kind = node.Kind, position = at });
                foreach (ModuleAiNode other in node.Links)
                {
                    int j = System.Array.IndexOf(nodeComponents, other);
                    if (j < 0)
                    {
                        errors.Add($"{who}: '{node.name}' düğümünün bağı bu modülün dışında ya da boş.");
                        continue;
                    }

                    var pair = new Vector2Int(Mathf.Min(i, j), Mathf.Max(i, j));
                    if (i != j && !links.Contains(pair)) links.Add(pair);
                }
            }

            var furniture = new List<ModuleFurnitureData>();
            foreach (ModuleFurnitureSlot slot in authoring.GetComponentsInChildren<ModuleFurnitureSlot>(true))
            {
                Vector3 bottom = root.InverseTransformPoint(slot.transform.position);
                Vector3 half = new Vector3(slot.Size.x, 0f, slot.Size.z) * 0.5f;
                furniture.Add(new ModuleFurnitureData
                {
                    name = slot.SlotName,
                    min = Vector3Int.RoundToInt((bottom - half) * StructureUnits.PerMeter),
                    max = Vector3Int.RoundToInt((bottom + half + Vector3.up * slot.Size.y) * StructureUnits.PerMeter),
                });
            }

            if (errors.Count > 0) return errors;

            // Core denetimi geçici bir kopyada; hata yoksa hedefe yazılır.
            var curve = new List<ModuleDepthKey>(authoring.DepthCurve);
            string[] tags = TagsOf(authoring, areaId, subSectionId);
            ModuleAsset probe = ScriptableObject.CreateInstance<ModuleAsset>();
            try
            {
                probe.Store(authoring.ModuleId, prefab, boxes, sockets, tags, curve, authoring.MaxPerSite, nodes, links, furniture);
                for (int i = 1; i < curve.Count; i++)
                {
                    if (curve[i].depthMeters <= curve[i - 1].depthMeters) errors.Add($"{who}: derinlik eğrisinin noktaları artan derinlikte olmalı.");
                    if (curve[i].weight < 0) errors.Add($"{who}: derinlik eğrisinde negatif ağırlık.");
                }

                if (errors.Count == 0) errors.AddRange(probe.ToDefinition().Validate());
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }

            if (errors.Count == 0)
            {
                target.Store(authoring.ModuleId, prefab != null ? prefab : authoring.gameObject, boxes, sockets, tags, curve,
                    authoring.MaxPerSite, nodes, links, furniture);
            }

            return errors;
        }

        // İç hacim (metre) -> dış kutu (1/16 m): duvar 0.25, döşeme 0.5, tavan 0.25.
        private static void AddBox(string who, int index, ModuleBoxAuthoring box, List<GridBox> boxes, List<string> errors)
        {
            Vector3 min = box.center - box.size * 0.5f, max = box.center + box.size * 0.5f;
            if (box.size.x <= 0f || box.size.y <= 0f || box.size.z <= 0f)
            {
                errors.Add($"{who}: {index}. kutunun ölçüsü pozitif olmalı.");
                return;
            }

            if (Mathf.Abs(min.y) > Tolerance)
            {
                errors.Add($"{who}: {index}. kutunun zemini y = {min.y:F3} m; zemin pivotta (y = 0) olmalı (center.y = size.y / 2).");
                return;
            }

            const float Wall = ModuleDefinition.WallUnits / 16f, Floor = ModuleDefinition.FloorUnits / 16f, Ceiling = ModuleDefinition.CeilingUnits / 16f;
            if (!TryUnits(new Vector3(min.x - Wall, -Floor, min.z - Wall), out Vector3Int a) ||
                !TryUnits(new Vector3(max.x + Wall, max.y + Ceiling, max.z + Wall), out Vector3Int b))
            {
                errors.Add($"{who}: {index}. kutunun yüzleri 1/16 m'ye oturmuyor; ölçüleri 0.25 m'nin katı seç.");
                return;
            }

            boxes.Add(new GridBox(a.x, a.y, a.z, b.x, b.y, b.z));
        }

        private static void AddSocket(string who, Transform root, ModuleSocket socket, List<ModuleSocketData> sockets, List<string> errors)
        {
            Vector3 local = root.InverseTransformPoint(socket.transform.position);
            Vector3 forward = root.InverseTransformDirection(socket.transform.forward);
            Vector3 up = root.InverseTransformDirection(socket.transform.up);
            SocketFacing facing = FacingOf(forward);
            Vector3 outward = Vector3.zero;
            switch (facing)
            {
                case SocketFacing.East: outward = new Vector3(0.25f, 0f, 0f); break;
                case SocketFacing.West: outward = new Vector3(-0.25f, 0f, 0f); break;
                case SocketFacing.North: outward = new Vector3(0f, 0f, 0.25f); break;
                case SocketFacing.South: outward = new Vector3(0f, 0f, -0.25f); break;
                case SocketFacing.Up: outward = new Vector3(0f, 0.25f, 0f); break;
                case SocketFacing.Down: outward = new Vector3(0f, -0.5f, 0f); break;
            }

            bool wall = facing <= SocketFacing.South;
            if (wall && up.y < AxisDot)
            {
                errors.Add($"{who}: '{socket.name}' soketi yan yatmış; duvar soketinin yukarısı (yeşil ok) +Y olmalı.");
            }

            if (!TryUnits(local + outward, out Vector3Int at))
            {
                errors.Add($"{who}: '{socket.name}' soketi ızgarada değil (konum {local.x:F3}, {local.y:F3}, {local.z:F3} m); 0.25 m'nin katlarına koy.");
            }

            socket.GetSize(SocketTypeCatalog.Default, out int width, out int height);
            sockets.Add(new ModuleSocketData
            {
                name = socket.name,
                type = socket.SocketType,
                position = at,
                facing = (int)facing,
                widthCm = width,
                heightCm = height,
                tags = ToArray(socket.Tags),
            });
        }

        private static SocketFacing FacingOf(Vector3 d)
        {
            if (d.x > AxisDot) return SocketFacing.East;
            if (d.x < -AxisDot) return SocketFacing.West;
            if (d.z > AxisDot) return SocketFacing.North;
            if (d.z < -AxisDot) return SocketFacing.South;
            if (d.y > AxisDot) return SocketFacing.Up;
            if (d.y < -AxisDot) return SocketFacing.Down;
            return SocketFacing.Angled;
        }

        private static bool TryUnits(Vector3 meters, out Vector3Int units)
        {
            Vector3 scaled = meters * StructureUnits.PerMeter;
            units = Vector3Int.RoundToInt(scaled);
            return (scaled - units).sqrMagnitude <= Tolerance * StructureUnits.PerMeter * Tolerance * StructureUnits.PerMeter * 3f;
        }

        private static string[] ToArray(IReadOnlyList<string> list)
        {
            var array = new string[list?.Count ?? 0];
            for (int i = 0; i < array.Length; i++) array[i] = list[i];
            return array;
        }
    }
}
