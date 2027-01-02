using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectProceduralPlaytime.Tests.EditMode
{
    /// <summary>
    /// SampleScene'in kurulumu: oyuncunun zemin maskesi Default + Ground (basılabilen her yüzey zemindir) ve
    /// bileşenlerin zorunlu referansları dolu. Setup menüsü değişince sahne de güncellenmeli; bu test onu yakalar.
    /// Bileşenler tür adıyla bulunur (oyuncu kodu Assembly-CSharp'tadır, test assembly'si onu göremez).
    /// </summary>
    public sealed class SceneSetupTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/SampleScene.unity";

        // Tür adı → dolu olması gereken referans alanları.
        private static readonly Dictionary<string, string[]> Required = new Dictionary<string, string[]>
        {
            { "ChunkStreamer3D", new[] { "target", "wallMaterial", "floorMaterial", "ceilingMaterial", "doorMaterial", "moduleLibrary", "kit" } },
            { "ChunkStreamer", new[] { "target", "wallMaterial", "floorMaterial", "ceilingMaterial", "topCeilingMaterial" } },
            { "DoorInteractor", new[] { "cameraTransform", "streamer" } },
            { "NoclipController", new[] { "view", "movement", "structureStreamer" } },
            { "WorldModeSelector", new[] { "legacyWorld", "structureWorld" } },
            { "WorldAtmosphere", new[] { "streamer", "sun", "targetCamera" } },
            { "Stalker", new[] { "settings", "streamer", "noclip", "fall", "power", "view" } },
            { "PlayerLook", new[] { "cameraTransform" } },
        };

        private Scene scene;

        [SetUp]
        public void OpenScene() => scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        [TearDown]
        public void CloseScene()
        {
            if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
        }

        [Test]
        public void GroundMask_IsDefaultAndGround()
        {
            List<MonoBehaviour> all = All("CharacterMovement");
            Assert.That(all.Count, Is.EqualTo(1), "sahnede tek CharacterMovement olmalı");
            MonoBehaviour movement = all[0];
            SerializedProperty mask = new SerializedObject(movement).FindProperty("groundMask");
            Assert.That(mask, Is.Not.Null, "groundMask alanı yok");
            int wanted = LayerMask.GetMask("Default", "Ground");
            Assert.That(LayerMask.NameToLayer("Ground"), Is.GreaterThanOrEqualTo(0), "Ground layer'ı yok");
            Assert.That(mask.intValue & wanted, Is.EqualTo(wanted), $"groundMask {mask.intValue}: Default + Ground olmalı");
        }

        [Test]
        public void RequiredReferences_AreAssigned()
        {
            var problems = new List<string>();
            foreach (KeyValuePair<string, string[]> pair in Required)
            {
                List<MonoBehaviour> components = All(pair.Key);
                if (components.Count == 0) problems.Add($"sahnede {pair.Key} yok");
                foreach (MonoBehaviour component in components)
                {
                    var serialized = new SerializedObject(component);
                    foreach (string field in pair.Value)
                    {
                        SerializedProperty property = serialized.FindProperty(field);
                        if (property == null) problems.Add($"{component.name}/{pair.Key}.{field}: alan yok");
                        else if (property.objectReferenceValue == null) problems.Add($"{component.name}/{pair.Key}.{field}: boş");
                    }
                }
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        private List<MonoBehaviour> All(string typeName)
        {
            var found = new List<MonoBehaviour>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null && behaviour.GetType().Name == typeName) found.Add(behaviour);
                }
            }

            return found;
        }
    }
}
