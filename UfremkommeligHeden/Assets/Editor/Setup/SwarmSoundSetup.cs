// Finder lydene i de asset-pakker der allerede ligger i projektet, og saetter dem
// paa Swarm. Roerer ikke resten af scenerne, saa egne aendringer bliver bevaret.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HKI.Setup
{
    public static class SwarmSoundSetup
    {
        const string Spider = "Assets/InfinityPBR/_InfinityPBR - Spiders/Sound Effects/";
        const string Blaze = "Assets/Blaze AI/Assets/Audios/";
        const string Bng = "Assets/BNG Framework/Sounds/";
        const string Mine = "Assets/Audio/Sounds/";
        const string Gaia = "Assets/Procedural Worlds/Gaia/Asset Samples/Procedural Worlds/Content Resources/Audio/";
        const string Steps = "Assets/Procedural Worlds/Gaia/Asset Samples/Standard Assets/Characters/FirstPersonCharacter/Audio/";

        [MenuItem("Tools/AI/Swarm/Saet lyde paa", false, 323)]
        public static void Menu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Swarm", "Stop Play foerst.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var log = new StringBuilder("Lyde  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\n");
            try
            {
                Grenade(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Swarm/Granat.prefab"), log);

                var arena = EditorSceneManager.OpenScene("Assets/Scenes/SwarmRuntime.unity", OpenSceneMode.Single);
                var game = UnityEngine.Object.FindAnyObjectByType<SwarmGame>();
                if (game == null) throw new Exception("Fandt ikke banen. Koer 'Byg lobby og bane' foerst.");
                Arena(game, log);
                EditorSceneManager.MarkSceneDirty(arena);
                EditorSceneManager.SaveScene(arena);

                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Swarm.unity", OpenSceneMode.Single);
                var lobby = UnityEngine.Object.FindAnyObjectByType<SwarmLobby>();
                if (lobby == null) throw new Exception("Fandt ikke lobbyen. Koer 'Byg lobby og bane' foerst.");
                Lobby(lobby, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                log.AppendLine("FAERDIG - lydene er sat paa.");
                Debug.Log("[Swarm] Lydene er sat paa. Koer Tools -> AI -> Swarm -> Proev Swarm nu.");
            }
            catch (Exception e)
            {
                log.AppendLine("FEJL: " + e);
                Debug.LogException(e);
            }
            finally
            {
                File.AppendAllText(HKI.AiBridge.AiBridge.PathFor("swarm.txt"), log.ToString());
            }
        }

        // Styrkerne er sat efter hvor kraftige filerne selv er (maalt), saa mikset er jaevnt

        public static void Arena(SwarmGame game, StringBuilder log)
        {
            foreach (var k in game.kinds)
            {
                if (k.template == null) continue;
                k.voice = Voice(k.template.name, log);
            }
            var s = game.GetComponent<SwarmSounds>();
            if (s == null) s = game.gameObject.AddComponent<SwarmSounds>();
            s.wave = Synth("horn", 0.45f, 1f);
            s.win = One(Mine + "success-fanfare-trumpets-6185.mp3", 0.9f, 1f, log);
            s.cheer = One(Mine + "crowd-cheer-ii-6263.mp3", 0.35f, 1f, log);
            s.lose = One(Mine + "fail-jingle-stereo-mix-88784.mp3", 0.5f, 1f, log);
            s.playerHurt = One(Blaze + "Hit Audio.wav", 0.35f, 0.85f, log);
            s.gift = One(Mine + "level-up-bonus-sequence-2-186891.mp3", 0.35f, 1f, log);
            s.day = Clip(Gaia + "Gaia Ambient Audio Day.mp3", log);
            s.night = Clip(Gaia + "Gaia Ambient Audio Night.mp3", log);
            EditorUtility.SetDirty(s);
            EditorUtility.SetDirty(game);
        }

        static SwarmVoice Voice(string kind, StringBuilder log)
        {
            var v = new SwarmVoice();
            switch (kind)
            {
                case "Edderkop":
                    SpiderVoice(v, "Small", 1.15f, 1f, log);
                    v.stepEvery = 0.16f;
                    break;
                case "Kampedderkop":
                    SpiderVoice(v, "Large", 0.85f, 1f, log);
                    v.stepEvery = 0.2f;
                    break;
                case "Edderkoppedronningen":
                    SpiderVoice(v, "Large", 0.55f, 1f, log);
                    v.call = Folder(Spider + "Spider_Scream", 0.9f, 0.6f, log);
                    v.death = Folder(Spider + "Spider_Scream", 1f, 0.45f, log);
                    v.shoot = One(Bng + "launch.wav", 0.5f, 0.6f, log);
                    v.stepEvery = 0.3f;
                    break;
                case "Ugle":
                    v.call = Synth("hoot", 0.6f, 1f);
                    v.shoot = One(Bng + "launch.wav", 0.35f, 1.3f, log);
                    v.hurt = One(Blaze + "Hit2.wav", 0.35f, 1.3f, log);
                    v.death = Synth("hoot", 0.9f, 1.7f);
                    break;
                case "Hjerne-aeg":
                    v.call = Synth("egg", 0.45f, 1f);
                    v.shoot = One(Bng + "launch.wav", 0.35f, 0.9f, log);
                    v.hurt = One(Blaze + "Hit2.wav", 0.35f, 0.8f, log);
                    v.death = Synth("egg", 0.9f, 0.5f);
                    break;
                case "Dino":
                    v.step = One(Steps + "Land.wav", 0.3f, 0.75f, log);
                    v.call = Synth("roar", 0.4f, 1.25f);
                    v.attack = Synth("grunt", 0.5f, 1.1f);
                    v.hurt = Synth("grunt", 0.4f, 1.5f);
                    v.death = Synth("roar", 0.55f, 1.6f);
                    break;
                case "Flodhjoerningen":
                    v.step = One(Steps + "Land.wav", 0.7f, 0.45f, log);
                    v.call = Synth("roar", 0.85f, 0.8f);
                    v.attack = Synth("grunt", 0.8f, 0.75f);
                    v.hurt = Synth("grunt", 0.6f, 0.9f);
                    v.death = Synth("roar", 1f, 0.65f);
                    break;
                default:
                    log.AppendLine("  ingen lyde til " + kind);
                    break;
            }
            return v;
        }

        static void SpiderVoice(SwarmVoice v, string size, float pitch, float loud, StringBuilder log)
        {
            v.step = Folder(Spider + "spider_footsteps/" + size, (size == "Small" ? 0.75f : 0.6f) * loud, pitch, log);
            v.call = Folder(Spider + "Spider_Crackle", 0.9f * loud, pitch, log);
            v.attack = Folder(Spider + "Spider_Bite", 0.7f * loud, pitch, log);
            v.hurt = Folder(Spider + "Spider_GotHit", 0.4f * loud, pitch, log);
            v.death = Folder(Spider + "Spider_DeathScream", 0.65f * loud, pitch, log);
        }

        public static void Lobby(SwarmLobby lobby, StringBuilder log)
        {
            lobby.ambienceClip = Clip(Gaia + "Gaia Ambient Audio Day.mp3", log);
            lobby.targetClip = Clip(Bng + "tang.wav", log);
            var click = Clip(Bng + "click2.wav", log);
            foreach (var b in lobby.GetComponentsInChildren<SwarmButton>(true))
            {
                b.clickClip = click;
                EditorUtility.SetDirty(b);
            }
            EditorUtility.SetDirty(lobby);
        }

        public static void Grenade(GameObject prefab, StringBuilder log)
        {
            var g = prefab != null ? prefab.GetComponent<SwarmGrenade>() : null;
            if (g == null) { log.AppendLine("  MANGLER granaten"); return; }
            g.boomClip = Clip(Bng + "explosion.wav", log);
            EditorUtility.SetDirty(g);
            PrefabUtility.SavePrefabAsset(prefab);
        }

        // ---------------------------------------------------------------

        static AudioClip Clip(string path, StringBuilder log)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (c == null) log.AppendLine("  MANGLER lyd " + path);
            return c;
        }

        static SwarmSound One(string path, float volume, float pitch, StringBuilder log)
        {
            var c = Clip(path, log);
            return new SwarmSound { clips = c != null ? new[] { c } : new AudioClip[0], volume = volume, pitch = pitch };
        }

        static SwarmSound Synth(string name, float volume, float pitch)
        {
            return new SwarmSound { synth = name, volume = volume, pitch = pitch };
        }

        static SwarmSound Folder(string path, float volume, float pitch, StringBuilder log)
        {
            var list = new List<AudioClip>();
            if (AssetDatabase.IsValidFolder(path))
                foreach (var id in AssetDatabase.FindAssets("t:AudioClip", new[] { path }))
                {
                    var c = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(id));
                    if (c != null) list.Add(c);
                }
            if (list.Count == 0) log.AppendLine("  MANGLER lyde i " + path);
            return new SwarmSound { clips = list.ToArray(), volume = volume, pitch = pitch };
        }
    }
}
