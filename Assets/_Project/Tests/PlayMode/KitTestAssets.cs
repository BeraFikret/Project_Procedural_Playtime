using ProjectProceduralPlaytime.World;

namespace ProjectProceduralPlaytime.Tests.PlayMode
{
    /// <summary>Kit testlerinin varlıkları: sahnenin kiti ve modül kütüphanesi.</summary>
    internal static class KitTestAssets
    {
        private const string KitPath = "Assets/_Project/Models/Kit/Koridor_Kiti.asset";
        private const string LibraryPath = "Assets/_Project/Prefabs/ModuleTest/ModuleTestLibrary.asset";

        public static KitSet LoadKit() => Load<KitSet>(KitPath);

        public static ModuleLibrary LoadLibrary() => Load<ModuleLibrary>(LibraryPath);

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            return null;
#endif
        }
    }
}
