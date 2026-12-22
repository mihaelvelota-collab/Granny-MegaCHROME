using System;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MegaChromeMod
{
    // Only runs when BepInEx\megachrome_test.txt exists: "<mega 0/1> <preset>".
    static class SelfTest
    {
        static readonly string Flag = Path.Combine(Paths.BepInExRootPath, "megachrome_test.txt");
        public static readonly bool Enabled = File.Exists(Flag);
        static readonly string[] cfg = Enabled ? File.ReadAllText(Flag).Trim().Split(' ') : new[] { "0", "0" };
        static int step; static float at; static bool inRound;
        static float maxSpeed, travelled, noiseAt, doorAt; static Vector3 last; static bool arrived;

        static int rounds;
        static void Shot(string n) => Util.Trace("SHOT " + n);
        static bool Wait(float s) { if (Time.unscaledTime < at) return true; at = Time.unscaledTime + s; step++; return false; }

        public static void Tick()
        {
            Application.runInBackground = true;
            var scene = SceneManager.GetActiveScene().name;
            if (scene == "Menu" && MegaMode.MenuReady) MenuSteps();
            else if (scene == "ForestScene") { if (!Wait(2f)) SceneManager.LoadScene("Scene"); }
            else if (scene == "Scene") RoundSteps();
            else if (scene == "EndScene") { if (!Wait(3f)) { Shot("escape"); Util.Trace("TEST reached the end scene"); Application.Quit(); } }
        }

        static void MenuSteps()
        {
            if (Wait(1.5f)) return;
            if (step == 1)
            {
                var play = Util.Find<ClickPlayButton>();
                play.TaskOnClick();
            }
            if (step == 3) MegaMode.Select(cfg[0] == "1" ? MegaMode.MegaIndex : 1);
            if (step == 4) Shot("menu");
            if (step == 5) { Util.Trace("TEST start round"); if (cfg[1] != "0") PlayerPrefs.SetInt("randomNR", int.Parse(cfg[1]) - 1); SceneManager.LoadScene("Scene"); }
        }

        static void RoundSteps()
        {
            var day = Util.FindCached<startNewDay>();
            if (!inRound) { inRound = true; step = 100; at = Time.unscaledTime + (cfg[1] == "0" ? 3f : 9f); }
            var g = Util.FindCached<EnemyAIGranny>();
            if (g != null)
            {
                var p = g.transform.position;
                if (last != Vector3.zero) { float d = Vector3.Distance(p, last); travelled += d; if (Time.deltaTime > 0) maxSpeed = Mathf.Max(maxSpeed, d / Time.deltaTime); }
                last = p;
                if (g.grannySeeDoor && doorAt == 0) doorAt = Time.time;
                if (!g.grannySeeDoor && doorAt > 0) { Util.Trace($"TEST granny dealt with a door in {Time.time - doorAt:F2}s"); doorAt = 0; }
                if (noiseAt > 0 && !arrived && Vector3.Distance(p, g.player.position) < 3f) { arrived = true; Util.Trace($"TEST granny arrived {Time.time - noiseAt:F2}s after the noise"); }
            }
            if (noiseAt > 0 && !arrived && g != null && Time.time >= nextTrack) { nextTrack = Time.time + 0.2f; Util.Trace($"TEST run t={Time.time - noiseAt:F1} pos={g.transform.position} speed={g.navComponent.speed:F0} door={g.grannySeeDoor}"); }
            if (Wait(3f)) return;
            if (cfg[1] == "0")
            {
                if (Time.timeSinceLevelLoad < 5f) return;
                string act = "";
                foreach (var p in typeof(startNewDay).GetProperties())
                    if (p.Name.StartsWith("OP") && p.PropertyType == typeof(GameObject)) { var o = (GameObject)p.GetValue(day); if (o != null && o.activeInHierarchy) act += p.Name + " "; }
                Util.Trace($"TEST natural round {rounds}: place={day.RandomPlaceObjects} nr={day.RandomNR} pref={PlayerPrefs.GetInt("randomNR", -9)} key={ChromaKey.Active} active={act}");
                if (++rounds >= 6) Application.Quit(); else { inRound = false; SceneManager.LoadScene("Scene"); }
                return;
            }
            Util.Trace($"TEST step {step} DiffData={PlayerPrefs.GetInt("DiffData", -1)} preset5={day?.OP5.activeInHierarchy} heard={g?.grannyHearPlayer}/{g?.grannyHearObject} traps={MegaMode.TrapCount()} base={MegaMode.BaseSpeed} speed={g?.navComponent.speed} max={maxSpeed:F0} m/s path={travelled:F0} m granny={g?.transform.position} active={g?.gameObject.activeInHierarchy} player={g?.player.position} fps={1f / Time.smoothDeltaTime:F0}");
            maxSpeed = 0; travelled = 0;
            if (step == 102) Shot("round");
            if (step == 103) { Door(); Util.Trace("TEST door without key: toast='" + Ui.LastToast + "', taking it from outside the bed=" + ChromaKey.Take()); Shot("door"); }
            if (step == 104 && ChromaKey.Active) { ChromaKey.Bed.SetHiding(true); ChromaKey.Bed.Cam.SetActive(true); }
            if (step == 105 && ChromaKey.Active) { foreach (var o in ChromaKey.Bed.Cam.GetComponentsInChildren(Il2CppInterop.Runtime.Il2CppType.Of<Camera>(), true)) { var c = o.TryCast<Camera>(); Util.Trace("TEST bedcam " + c.name + " " + c.transform.position + " fwd " + c.transform.forward + " fov " + c.fieldOfView); } Shot("key"); }
            if (step == 106 && ChromaKey.Active) { Util.Trace("TEST take it under the bed=" + ChromaKey.Take()); ChromaKey.Bed.SetHiding(false); ChromaKey.Bed.Cam.SetActive(false); }
            if (step == 107)
            {
                var h = Util.Find<GrannyHear>();
                noiseAt = Time.time; arrived = false;
                Util.Trace($"TEST creak at the player, granny is {Vector3.Distance(g.transform.position, g.player.position):F1} m away");
                UnityEngine.Object.Instantiate(h.spawnObject, g.player.position, Quaternion.identity);
            }
            if (step == 109) Shot("after_noise");
            if (step == 110) { Util.Trace("TEST door with key=" + ChromaKey.Has); Door(); }
            if (step == 113) { Util.Trace("TEST done"); Application.Quit(); }
        }

        static float nextTrack;
        static string On(GameObject o) => o == null ? "-" : o.activeSelf ? "1" : "0";

        static void Door()
        {
            var c = Util.Find<CheckExitDoor>();
            c.lampa1ok = c.lampa2ok = c.planka1Bort = c.planka2Bort = c.hangLockBort = c.DpadlockBort = c.batteryLockOk = c.extremeLockOk = c.extraLockOK = true;
            c.StartCoroutine(c.openExitdoor());
        }
    }
}
