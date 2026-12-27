using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Growth;
using ProjectProceduralPlaytime.Core.Modules;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// Yeni oda yalnızca prefab (bileşenler) + Bake + kütüphane ile dünyaya girer; motorun C#'ına dokunulmaz. M8'de
    /// modül bir büyüme şablonudur: kapı açılınca arkasında büyüyebilir. Oda burada koddan kurulur, Editor'da elle
    /// kurmakla aynı bileşenler.
    /// </summary>
    public sealed class ModuleBakeTests : StructureTestBase
    {
        private const string NewRoomId = "test_new_room";

        private readonly List<Object> created = new List<Object>();

        [UnityTearDown]
        public IEnumerator CleanUp()
        {
            foreach (Object item in created) Object.Destroy(item);
            created.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator NewRoom_FromPrefabBakeAndLibrary_GrowsBehindADoor()
        {
            GameObject room = NewRoom(new Vector3(0f, 0f, -2.25f));
            var asset = ScriptableObject.CreateInstance<ModuleAsset>();
            var library = ScriptableObject.CreateInstance<ModuleLibrary>();
            created.Add(asset);
            created.Add(library);
            List<string> errors = ModuleBaker.Bake(room.GetComponent<ModuleAuthoring>(), asset);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            library.SetModules(new[] { asset });

            CreateStreamer(modules: library);
            yield return WaitUntilIdle();
            Assert.That(streamer.Growth.Catalog.TryGet(NewRoomId, out IGrowthTemplate template), "modül büyüme şablonu olmadı");
            Assert.That(template.Tag, Is.EqualTo(GrowthTemplates.ModuleTag));

            GrowthPiece piece = GrowUntil(p => p.ModulePlacement != null && p.ModulePlacement.Module.Id == NewRoomId, out int openings);
            ModulePlacement placement = piece.ModulePlacement;
            TestContext.WriteLine($"modül {openings}. açılışta büyüdü: {piece}");

            // Odanın içine git: kabuk (zemin) motordan, içerik (Marker) prefab'dan gelir.
            Vector3 pivot = ToVector(placement.PivotMeters);
            streamer.TeleportTarget(pivot + Vector3.up);
            yield return WaitUntilIdle();
            for (int i = 0; i < 5; i++) yield return null;

            Assert.That(streamer.TryGetModuleInstance(placement, out GameObject instance), "prefab içeriği sahnede yok");
            Assert.That(instance.activeInHierarchy);
            Assert.That(instance.transform.Find("Marker"), Is.Not.Null);
            Assert.That(Physics.Raycast(pivot + Vector3.up * 1.5f, Vector3.down, out RaycastHit floor, 3f), "zemin yok");
            Assert.That(floor.point.y, Is.EqualTo(pivot.y).Within(0.01f));
        }

        [Test]
        public void Bake_RejectsAnOffGridSocket_AndLeavesTheAssetAlone()
        {
            GameObject room = NewRoom(new Vector3(0.1f, 0f, -2.25f));
            var asset = ScriptableObject.CreateInstance<ModuleAsset>();
            created.Add(asset);
            List<string> errors = ModuleBaker.Bake(room.GetComponent<ModuleAuthoring>(), asset);
            Assert.That(string.Join("\n", errors), Does.Contain("ızgarada değil"));
            Assert.That(asset.ModuleId, Is.Null.Or.Empty, "hatalı bake asset'e yazdı");
        }

        // 4.5 x 3 x 4.5 m iç; güney duvarında kapı; içinde gri bir kutu (Marker).
        private GameObject NewRoom(Vector3 door)
        {
            var root = new GameObject(NewRoomId);
            root.SetActive(false);
            created.Add(root);
            // Bölge etiketi (docs/LORE.md): etiketsiz modül büyümeye girmez. Kök sitenin çevresi "yasal" katmandır.
            root.AddComponent<ModuleAuthoring>().Configure(
                NewRoomId, new[] { new ModuleBoxAuthoring(new Vector3(0f, 1.5f, 0f), new Vector3(4.5f, 3f, 4.5f)) }, new[] { "yasal" });

            var socket = new GameObject("Door_S");
            socket.transform.SetParent(root.transform, false);
            socket.transform.localPosition = door;
            socket.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            socket.AddComponent<ModuleSocket>().Configure(SocketTypeCatalog.Door);

            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "Marker";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localPosition = new Vector3(1.2f, 0.5f, 1.2f);
            return root;
        }

    }
}
