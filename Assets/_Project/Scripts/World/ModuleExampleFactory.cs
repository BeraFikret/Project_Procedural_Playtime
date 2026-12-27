using ProjectProceduralPlaytime.Core.Structures;
using UnityEngine;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>
    /// Üç gri örnek modülün sahne hiyerarşisi (yalnızca sistemi kanıtlamak için): düz koridor, köşe oda (kapı +
    /// vent), zemin kapaklı oda. Editor menüsü bunları prefab yapar ve bake eder.
    /// </summary>
    public static class ModuleExampleFactory
    {
        public const string Tag = "module-test";

        // Alanları (docs/LORE.md): yalnızca o alanın sektörlerinde büyürler. Örnekler alan klasöründe değil (ModuleTest),
        // bu yüzden alan etiketi elle yazılır. Koridor rolü henüz büyümez (gri koridor gelir).
        public const string CorridorArea = Core.Facility.FacilityCatalog.HalkaAcik;
        public const string CornerRoomArea = Core.Facility.FacilityCatalog.Laboratuvar;
        public const string HatchRoomArea = Core.Facility.FacilityCatalog.EskiTesis;
        public const string CorridorId = "test_corridor_straight";
        public const string CornerRoomId = "test_corner_room";
        public const string HatchRoomId = "test_hatch_room";

        /// <summary>3.5 x 3 x 7.5 m koridor; kuzey ve güney ucunda kapı.</summary>
        public static GameObject CreateCorridor()
        {
            GameObject root = Root(CorridorId, new Vector3(3.5f, 3f, 7.5f), 2, CorridorArea, ModuleRole.Koridor);
            Socket(root, "Door_S", SocketTypeCatalog.Door, new Vector3(0f, 0f, -3.75f), Quaternion.Euler(0f, 180f, 0f));
            Socket(root, "Door_N", SocketTypeCatalog.Door, new Vector3(0f, 0f, 3.75f), Quaternion.identity);
            Prop(root, "Bench", new Vector3(1.3f, 0f, 0f), new Vector3(0.4f, 0.45f, 1.6f));
            ModuleAiNode a = Node(root, "Patrol_S", new Vector3(0f, 0f, -2.5f));
            ModuleAiNode b = Node(root, "Patrol_N", new Vector3(0f, 0f, 2.5f), a);
            a.Configure("patrol", b);
            return root;
        }

        /// <summary>5.5 x 3 x 5.5 m oda; güneyde kapı, doğu duvarında 1 m yükseklikte vent, köşede masa yuvası.</summary>
        public static GameObject CreateCornerRoom()
        {
            GameObject root = Root(CornerRoomId, new Vector3(5.5f, 3f, 5.5f), 1, CornerRoomArea, ModuleRole.Oda);
            Socket(root, "Door_S", SocketTypeCatalog.Door, new Vector3(0f, 0f, -2.75f), Quaternion.Euler(0f, 180f, 0f));
            Socket(root, "Vent_E", SocketTypeCatalog.Vent, new Vector3(2.75f, 1f, 1f), Quaternion.Euler(0f, 90f, 0f));
            Prop(root, "Desk", new Vector3(-1.75f, 0f, 1.75f), new Vector3(1.4f, 0.75f, 0.7f));
            Prop(root, "Shelf", new Vector3(-2.4f, 0f, -0.5f), new Vector3(0.5f, 2.2f, 1.8f));
            Slot(root, "Desk_Office", new Vector3(-1.75f, 0f, 1.75f), new Vector3(1.4f, 0.75f, 0.7f));
            ModuleAiNode door = Node(root, "Door", new Vector3(0f, 0f, -1.75f));
            ModuleAiNode corner = Node(root, "Hide", new Vector3(1.5f, 0f, 1.5f), door);
            door.Configure("patrol", corner);
            corner.Configure("hide", door);
            return root;
        }

        /// <summary>5.5 x 3 x 5.5 m oda; güneyde kapı, zeminde 1 x 1 m kapak.</summary>
        public static GameObject CreateHatchRoom()
        {
            GameObject root = Root(HatchRoomId, new Vector3(5.5f, 3f, 5.5f), 1, HatchRoomArea, ModuleRole.Oda);
            Socket(root, "Door_S", SocketTypeCatalog.Door, new Vector3(0f, 0f, -2.75f), Quaternion.Euler(0f, 180f, 0f));
            Socket(root, "Hatch_Floor", SocketTypeCatalog.Hatch, new Vector3(1f, 0f, 1f), Quaternion.Euler(90f, 0f, 0f));
            Prop(root, "Crate", new Vector3(-1.5f, 0f, 1.5f), new Vector3(1f, 1f, 1f));
            Node(root, "Center", new Vector3(-1f, 0f, -1f)).Configure("patrol");
            return root;
        }

        private static GameObject Root(string id, Vector3 interior, int perSite, string area, ModuleRole role)
        {
            var root = new GameObject(id);
            root.AddComponent<ModuleAuthoring>().Configure(
                id, new[] { new ModuleBoxAuthoring(new Vector3(0f, interior.y * 0.5f, 0f), interior) }, new[] { Tag, Core.Facility.FacilityModules.AreaPrefix + area }, perSite, null, role);
            return root;
        }

        private static void Socket(GameObject root, string name, string type, Vector3 position, Quaternion rotation)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = position;
            child.transform.localRotation = rotation;
            child.AddComponent<ModuleSocket>().Configure(type);
        }

        private static ModuleAiNode Node(GameObject root, string name, Vector3 position, params ModuleAiNode[] links)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = position;
            ModuleAiNode node = child.AddComponent<ModuleAiNode>();
            node.Configure("patrol", links);
            return node;
        }

        private static void Slot(GameObject root, string name, Vector3 position, Vector3 size)
        {
            var child = new GameObject("Slot_" + name);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = position;
            child.AddComponent<ModuleFurnitureSlot>().Configure(name, size);
        }

        // Gri kutu (Unity küpü, kendi BoxCollider'ı ile); pivotu tabanının ortası.
        private static void Prop(GameObject root, string name, Vector3 bottom, Vector3 size)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(root.transform, false);
            cube.transform.localPosition = bottom + Vector3.up * (size.y * 0.5f);
            cube.transform.localScale = size;
        }
    }
}
