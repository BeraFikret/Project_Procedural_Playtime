using System.Collections;
using NUnit.Framework;
using ProjectProceduralPlaytime.Core.Sites;
using ProjectProceduralPlaytime.Core.Streaming;
using ProjectProceduralPlaytime.Core.Structures;
using ProjectProceduralPlaytime.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>
    /// M7 aşama 2: bir duvarda birden çok kapı, zeminde kapak, kilitli kapı/vent/kapak. Görünürlük, çarpışma,
    /// kapı durumu ve "Kilitli" ipucu sahnede sınanır (SocketTestLayer).
    /// </summary>
    public class SocketDoorTests : StructureTestBase
    {
        private const float Floor = SocketTestLayer.FloorY / 16f;

        private GameObject cameraObject;
        private GameObject interactorObject;

        [UnityTearDown]
        public IEnumerator DestroyExtras()
        {
            Object.Destroy(cameraObject);
            Object.Destroy(interactorObject);
            yield return null;
        }

        private static bool Hit(Vector3 from, Vector3 direction, out RaycastHit hit) =>
            Physics.Raycast(from, direction, out hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        [UnityTest]
        public IEnumerator EkKapilar_KapakVeKilit_SahnedeCalisir()
        {
            CreateStreamer(definition: WorldDefinition.Default.With(new SocketTestLayer()));
            targetObject.transform.position = new Vector3(-1.5f, Floor + Eye, 0f);
            yield return WaitUntilIdle();

            Site root = RootSite;
            Assert.IsTrue(root.TryGetCell(SocketTestLayer.IdA, out StructureCell a));
            Assert.IsTrue(root.TryGetCell(SocketTestLayer.IdB, out StructureCell b));
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(a.Id));
            Assert.AreEqual(CellTier.Prepared, streamer.GetTier(b.Id), "kapalı ek kapının arkası hazır bekler");

            DoorView linked = DoorAtSlot(a, CellPortal.ExtraSlotOf(0, 0));
            DoorView spare = DoorAtSlot(a, CellPortal.ExtraSlotOf(0, 1));
            DoorView vent = DoorAtSlot(a, CellPortal.ExtraSlotOf(0, 2));
            DoorView hatch = DoorAtSlot(a, CellPortal.ExtraSlotOf(0, 3));
            Assert.IsFalse(linked.IsLocked);
            foreach (DoorView locked in new[] { spare, vent, hatch })
            {
                Assert.IsTrue(locked.IsLocked, locked.Portal.Socket.ToString());
                Assert.IsFalse(streamer.TryToggleDoor(locked), "kilitli kapı açıldı");
                Assert.AreEqual(DoorState.Closed, locked.State);
            }

            // Kapılar arasındaki duvar parçası çarpışır; kilitli kapının kanatları da (kapı standardı: iki kanat).
            Assert.IsTrue(Hit(new Vector3(2f, Floor + 1f, 0.25f), Vector3.right, out RaycastHit wall));
            Assert.Less(wall.point.x, 4.05f, "iki kapı arasındaki duvar yok");
            Assert.IsTrue(Hit(new Vector3(2f, Floor + 1f, 1.5f), Vector3.right, out RaycastHit leaf));
            Assert.That(leaf.collider == spare.LeafCollider || leaf.collider == spare.SecondLeafCollider, "kilitli kapının kanadı yok");

            // Zemindeki delik: aşağı bakan ışın kapağa (döşemenin altına) değer, yanında döşemeye.
            Assert.IsTrue(Hit(new Vector3(-2f, Floor + 1f, 0f), Vector3.down, out RaycastHit cover));
            Assert.AreEqual(hatch.LeafCollider, cover.collider);
            Assert.Less(cover.point.y, Floor - 0.3f);
            Assert.IsTrue(Hit(new Vector3(0f, Floor + 1f, 0f), Vector3.down, out RaycastHit floor));
            Assert.AreEqual(Floor, floor.point.y, 0.01f);

            // Bağlı ek kapı açılınca B aynı karede görünür, ışın B'nin uzak duvarına kadar gider.
            yield return SetDoor(linked, true);
            Assert.AreEqual(CellTier.Rendered, streamer.GetTier(b.Id));
            yield return WaitUntilIdle();
            Assert.IsTrue(Hit(new Vector3(2f, Floor + 1f, -1f), Vector3.right, out RaycastHit through));
            Assert.Greater(through.point.x, 8f, "açık kapıdan geçilemiyor");

            // Bakılan kilitli kapı: ipucu "Kilitli", E bir şey yapmaz.
            cameraObject = new GameObject("Camera");
            cameraObject.transform.SetPositionAndRotation(new Vector3(2.5f, Floor + 1.2f, 1.5f), Quaternion.LookRotation(Vector3.right));
            interactorObject = new GameObject("Interactor");
            interactorObject.SetActive(false);
            var interactor = interactorObject.AddComponent<DoorInteractor>();
            interactor.Configure(cameraObject.transform, streamer);
            interactorObject.SetActive(true);
            yield return null;
            yield return null;
            Assert.AreEqual(spare, interactor.LookedDoor);
            Assert.IsTrue(interactor.LookedDoor.IsLocked);
            Assert.IsFalse(interactor.TryInteract());
            Assert.AreEqual(DoorState.Closed, spare.State);
        }
    }
}
