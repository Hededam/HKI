// Play starter altid fra TheBackgroundScene, uanset hvilken scene der er aaben. Spilleren og
// pointsystemet (Gamestuff) ligger kun der, saa de andre scener giver en byge af fejl alene.
// Unity aabner selv den gamle scene igen, naar Play stoppes, ogsaa med ugemte aendringer.
// Gaelder kun scenerne i Build Settings. Himlen har sin egen spiller og starter som foer.
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HKI.Setup
{
    [InitializeOnLoad]
    static class PlayFraStart
    {
        const string MenuPath = "Tools/AI/Spiller/Play starter altid fra TheBackgroundScene";
        const string Pref = "HKI.PlayFraStart";
        const string StartPath = "Assets/Scenes/TheBackgroundScene.unity";

        static bool On
        {
            get { return EditorPrefs.GetBool(Pref, true); }
            set { EditorPrefs.SetBool(Pref, value); }
        }

        static PlayFraStart()
        {
            EditorApplication.delayCall += Refresh;
            EditorSceneManager.sceneOpened += (scene, mode) => Refresh();
            EditorSceneManager.activeSceneChangedInEditMode += (from, to) => Refresh();
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.ExitingEditMode) Refresh();
            };
        }

        static void Refresh()
        {
            if (EditorApplication.isPlaying) return;
            var path = SceneManager.GetActiveScene().path;
            EditorSceneManager.playModeStartScene = On && NeedsStart(path)
                ? AssetDatabase.LoadAssetAtPath<SceneAsset>(StartPath) : null;
        }

        static bool NeedsStart(string path)
        {
            if (string.IsNullOrEmpty(path) || path.EndsWith("/Himlen.unity", StringComparison.Ordinal)) return false;
            foreach (var s in EditorBuildSettings.scenes)
                if (s.path == path) return true;
            return false;
        }

        [MenuItem(MenuPath, false, 90)]
        static void Toggle()
        {
            On = !On;
            Refresh();
            Debug.Log("[Play] Starter " + (On ? "altid fra TheBackgroundScene." : "fra den scene, der er aaben."));
        }

        [MenuItem(MenuPath, true, 90)]
        static bool ToggleCheck()
        {
            Menu.SetChecked(MenuPath, On);
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }
    }
}
