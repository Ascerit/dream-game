using System;
using System.IO;
using DreamGame;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DreamGameEditor
{
    public static class ThirdWarSetup
    {
        private const string RootPath = "Assets/third-war";
        private const string ScenePath = RootPath + "/white-ford.unity";
        private const string PanelPath = RootPath + "/council-panel.asset";

        [MenuItem("Tools/Dream Game/Open White Ford")]
        private static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                EditorSceneManager.OpenScene(ScenePath);
            else
                Create();
        }

        public static void Create()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                throw new InvalidOperationException($"Scene already exists at {ScenePath}.");
            var style = AssetDatabase.LoadAssetAtPath<StyleSheet>(RootPath + "/thirdwar.uss");
            if (style == null) throw new InvalidOperationException("The council stylesheet was not imported.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(25, 32, 31, 255);
            cameraObject.tag = "MainCamera";
            cameraObject.AddComponent<AudioListener>();

            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1440, 900);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(RootPath + "/council-theme.tss");
            if (panel.themeStyleSheet == null)
                throw new InvalidOperationException("The council theme was not imported.");
            AssetDatabase.CreateAsset(panel, PanelPath);
            var screenObject = new GameObject("White Ford Council", typeof(UIDocument), typeof(ThirdWarScreen));
            screenObject.GetComponent<UIDocument>().panelSettings = panel;
            var screen = new SerializedObject(screenObject.GetComponent<ThirdWarScreen>());
            screen.FindProperty("theme").objectReferenceValue = style;
            screen.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException($"Could not save {ScenePath}.");

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }
    }
}
