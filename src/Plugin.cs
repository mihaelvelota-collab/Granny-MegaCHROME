using System;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MegaChromeMod
{
    [BepInPlugin("mod.megachrome", "MegaCHROME", "1.0.0")]
    public class Plugin : BasePlugin
    {
        public static Plugin Instance;

        public override void Load()
        {
            Instance = this;
            ClassInjector.RegisterTypeInIl2Cpp<ChromeBehaviour>();
            var go = new GameObject("MegaChromeMod") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<ChromeBehaviour>();
            var h = new Harmony("mod.megachrome");
            h.PatchAll(typeof(GrannySpeedPatch));
            h.PatchAll(typeof(EscapeDoorPatch));
            Log.LogInfo("MegaCHROME loaded");
        }
    }

    // The game sets Granny's speed in FixedUpdate, so ours is written right after it.
    [HarmonyPatch(typeof(EnemyAIGranny), nameof(EnemyAIGranny.FixedUpdate))]
    static class GrannySpeedPatch
    {
        static void Postfix(EnemyAIGranny __instance)
        {
            try { MegaMode.AfterGrannyAI(__instance); } catch (Exception e) { Util.Trace("speed: " + e.Message); }
        }
    }

    // On preset 5 the front door does not let you out without the Chroma key.
    [HarmonyPatch(typeof(CheckExitDoor._openExitdoor_d__46), nameof(CheckExitDoor._openExitdoor_d__46.MoveNext))]
    static class EscapeDoorPatch
    {
        static bool Prefix(CheckExitDoor._openExitdoor_d__46 __instance, ref bool __result)
        {
            try
            {
                if (__instance.__1__state != 0 || ChromaKey.AllowDoorEscape()) return true;
                __result = false; // the opening sequence ends before it starts
                return false;
            }
            catch (Exception e) { Util.Trace("door: " + e); return true; }
        }
    }

    public class ChromeBehaviour : MonoBehaviour
    {
        public ChromeBehaviour(IntPtr p) : base(p) { }

        int handle = -1;

        void Update()
        {
            var s = SceneManager.GetActiveScene();
            if (s.handle != handle)
            {
                handle = s.handle;
                Util.Trace("scene " + s.name + " mega=" + MegaMode.On);
                MegaMode.Reset(); ChromaKey.Reset();
            }
            Run("menu", s.name == "Menu", MegaMode.MenuTick);
            Run("mega", s.name == "Scene" && MegaMode.On, MegaMode.GameTick);
            Run("key", s.name == "Scene", ChromaKey.Tick);
            Run("ui", true, Ui.Tick);
            if (SelfTest.Enabled) Run("test", true, SelfTest.Tick);
        }

        static void Run(string what, bool when, Action a)
        {
            if (!when) return;
            try { a(); } catch (Exception e) { Util.Trace(what + ": " + e); }
        }
    }

    static class Util
    {
        static int lines;
        public static void Trace(string s)
        {
            if (lines++ > 3000) return;
            try { File.AppendAllText(Path.Combine(Paths.BepInExRootPath, "megachrome_log.txt"), DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine); } catch { }
        }

        public static T Find<T>(string name = null) where T : Component
        {
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppType.Of<T>()))
            {
                var c = o == null ? null : o.TryCast<T>();
                if (c != null && c.gameObject.scene.IsValid() && (name == null || c.name == name)) return c;
            }
            return null;
        }

        static readonly System.Collections.Generic.Dictionary<Type, Component> cache = new System.Collections.Generic.Dictionary<Type, Component>();
        public static T FindCached<T>() where T : Component
        {
            if (cache.TryGetValue(typeof(T), out var c) && c != null) return (T)c;
            var f = Find<T>(); cache[typeof(T)] = f; return f;
        }

        public static Color Rainbow(float offset, float speed = 0.45f) =>
            Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * speed + offset, 1f), 0.9f, 1f);

        public static string RainbowText(string s)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                Color32 c = Rainbow(-i * 0.07f);
                sb.Append($"<color=#{c.r:x2}{c.g:x2}{c.b:x2}>{s[i]}</color>");
            }
            return sb.ToString();
        }
    }
}
