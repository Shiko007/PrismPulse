using PrismPulse.Audio;
using PrismPulse.Board;
using PrismPulse.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace PrismPulse.App.Editor
{
    /// <summary>Puts the finished prefabs together into the one scene of the game.</summary>
    public static class SceneSetup
    {
        public const string ScenePath = "Assets/_Game/Scenes/Game.unity";

        [MenuItem("Prism Pulse/Assemble game scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var rig = Spawn("Assets/_Game/Board/Prefabs/BoardRig.prefab");
            var ui = Spawn("Assets/_Game/UI/Prefabs/GameUI.prefab");

            var audio = new GameObject("Audio").AddComponent<AudioDirector>();
            Assign(audio, "library", AssetDatabase.LoadMainAssetAtPath("Assets/_Game/Audio/AudioLibrary.asset"));
            if (Object.FindAnyObjectByType<AudioListener>() == null) rig.GetComponentInChildren<Camera>().gameObject.AddComponent<AudioListener>();
            if (Object.FindAnyObjectByType<EventSystem>() == null) new GameObject("Events", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var director = new GameObject("Game").AddComponent<GameDirector>();
            Assign(director, "_board", rig.GetComponentInChildren<BoardView>(true));
            Assign(director, "_monument", rig.GetComponentInChildren<MonumentView>(true));
            Assign(director, "_ui", ui.GetComponentInChildren<GameUI>(true));
            Assign(director, "_audio", audio);

            System.IO.Directory.CreateDirectory("Assets/_Game/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Icon/AppIcon.png");
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(UnityEditor.Build.NamedBuildTarget.iOS))
            {
                var icons = PlayerSettings.GetPlatformIcons(UnityEditor.Build.NamedBuildTarget.iOS, kind);
                foreach (var i in icons) i.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(UnityEditor.Build.NamedBuildTarget.iOS, kind, icons);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Scene assembled");
        }

        private static GameObject Spawn(string path) =>
            (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));

        private static void Assign(Object target, string field, Object value)
        {
            if (value == null) throw new System.InvalidOperationException($"Nothing to assign to {target.name}.{field}");
            var so = new SerializedObject(target);
            var property = so.FindProperty(field) ?? throw new System.InvalidOperationException($"No field {field} on {target.name}");
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
