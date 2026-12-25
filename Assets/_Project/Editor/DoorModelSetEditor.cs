using System.Collections.Generic;
using ProjectProceduralPlaytime.World;
using UnityEditor;
using UnityEngine;

namespace ProjectProceduralPlaytime.EditorTools
{
    /// <summary>DoorModelSet'in Inspector'ı: "Modelleri doğrula" düğmesi eksenleri ve ölçüleri standartla karşılaştırır.</summary>
    [CustomEditor(typeof(DoorModelSet))]
    public sealed class DoorModelSetEditor : Editor
    {
        private List<string> lastErrors;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (GUILayout.Button("Modelleri doğrula", GUILayout.Height(26)))
            {
                lastErrors = ((DoorModelSet)target).Validate();
                foreach (string error in lastErrors) Debug.LogError(error, target);
            }

            if (lastErrors == null) return;

            if (lastErrors.Count == 0) EditorGUILayout.HelpBox("Modeller standarda uyuyor (boş alanlar gri kutu olur).", MessageType.Info);
            else EditorGUILayout.HelpBox(string.Join("\n", lastErrors), MessageType.Error);
        }
    }
}
