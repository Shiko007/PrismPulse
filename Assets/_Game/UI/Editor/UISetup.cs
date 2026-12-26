using System.IO;
using System.Text;
using PrismPulse.Meta;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI.Editor
{
    /// <summary>Creates what can't be written by hand: chapter colours in USS, the PanelSettings and the GameUI prefab. Safe to run again.</summary>
    public static class UISetup
    {
        private const string Root = "Assets/_Game/UI/";
        public const string PanelPath = Root + "Layout/GamePanel.asset";
        public const string PrefabPath = Root + "Prefabs/GameUI.prefab";

        [MenuItem("Prism Pulse/UI/Build")]
        public static void Build()
        {
            WriteAccents();
            AssetDatabase.Refresh();
            // The layout remembers a missing style sheet, so read it again once the colours exist.
            AssetDatabase.ImportAsset(Root + "Layout/GameUI.uxml", ImportAssetOptions.ForceUpdate);

            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.themeStyleSheet = Load<ThemeStyleSheet>("Layout/Theme.tss");
            // GameUI computes the scale from the shape of the screen.
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.sortingOrder = 10;
            panel.clearColor = false;
            EditorUtility.SetDirty(panel);

            var holder = new GameObject("GameUI");
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = Load<VisualTreeAsset>("Layout/GameUI.uxml");
            var ui = new SerializedObject(holder.AddComponent<GameUI>());
            ui.FindProperty("_document").objectReferenceValue = document;
            ui.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(holder, PrefabPath);
            Object.DestroyImmediate(holder);
            AssetDatabase.SaveAssets();
            Debug.Log("UISetup: done");
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path);
            if (asset == null) throw new FileNotFoundException(Root + path);
            return asset;
        }

        private static void WriteAccents()
        {
            var text = new StringBuilder("/* Written by UISetup from ChapterCatalog. */\n");
            foreach (var chapter in ChapterCatalog.All)
                text.Append('.').Append(GameUI.AccentClass(chapter.Number)).Append(" { --accent: rgb(")
                    .Append(chapter.Accent >> 16).Append(", ").Append(chapter.Accent >> 8 & 255).Append(", ").Append(chapter.Accent & 255).Append("); }\n");
            string path = Root + "Layout/Accents.uss";
            if (!File.Exists(path) || File.ReadAllText(path) != text.ToString()) File.WriteAllText(path, text.ToString());
        }
    }
}
