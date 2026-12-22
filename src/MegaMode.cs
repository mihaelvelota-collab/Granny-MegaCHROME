using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MegaChromeMod
{
    // MegaCHROME: a new entry in the difficulty list. The round itself is an Extreme round, made much worse.
    static class MegaMode
    {
        // Metres per second. The game's own fastest run is 8.5; much above 30 she crosses the house in a few frames and looks like a teleport.
        const float RocketRun = 30f, RunFrom = 4f;
        const float TrapEvery = 4f;
        const int StartTraps = 18, MaxTraps = 40;
        const string OptionName = "MegaCHROME";

        // Kept in a file, not in the saved settings: those are shared with the Steam copy of the game.
        static readonly string FlagFile = Path.Combine(Paths.BepInExRootPath, "megachrome_on.txt");
        static bool? on;
        public static bool On
        {
            get { on ??= File.Exists(FlagFile); return on.Value; }
            set
            {
                if (On == value) return;
                on = value;
                if (value) File.WriteAllText(FlagFile, "1"); else File.Delete(FlagFile);
                Util.Trace("MegaCHROME " + value);
            }
        }

        static dropDownOptions options;
        static Dropdown list;
        static int megaIndex, extremeIndex;
        static float nextTry, mySpeed;
        static readonly List<GameObject> traps = new List<GameObject>();
        static EnemyAIGranny granny;

        public static float BaseSpeed { get; private set; }
        public static EnemyAIGranny Granny => granny;
        public static int MegaIndex => megaIndex;
        public static bool MenuReady => list != null;

        public static void Reset()
        {
            options = null; list = null; granny = null; traps.Clear(); BaseSpeed = mySpeed = 0; nextTry = 0; startAt = 0;
        }

        // ---------- menu ----------
        public static void MenuTick()
        {
            if (list == null)
            {
                if (Time.unscaledTime < nextTry) return;
                nextTry = Time.unscaledTime + 0.5f;
                options = Util.Find<dropDownOptions>();
                if (options == null || options.dropdownOptions == null || options.dropdownOptions.options.Count == 0) return;
                var d = options.dropdownOptions;
                var names = new List<string>();
                extremeIndex = 3;
                for (int i = 0; i < d.options.Count; i++)
                {
                    names.Add(d.options[i].text);
                    if (d.options[i].text.ToUpperInvariant().Contains("EXTREME")) extremeIndex = i;
                }
                Util.Trace("difficulties: " + string.Join(", ", names) + "; now " + d.value + ", extreme is " + extremeIndex);
                megaIndex = d.options.Count;
                d.options.Add(new Dropdown.OptionData(OptionName));
                d.onValueChanged = new Dropdown.DropdownEvent();
                d.onValueChanged.AddListener((UnityAction<int>)new Action<int>(_ => OnDiff()));
                list = d;
                if (On) { d.SetValueWithoutNotify(megaIndex); OnDiff(); }
            }
            if (On && list.captionText != null)
            {
                list.captionText.supportRichText = true;
                list.captionText.text = Util.RainbowText(OptionName);
            }
        }

        public static void Select(int i) { list.value = i; OnDiff(); }

        static void OnDiff()
        {
            int i = list.value;
            On = i == megaIndex;
            if (On) list.SetValueWithoutNotify(extremeIndex);
            options.diffOptions();                       // the game's own handler
            if (On) list.SetValueWithoutNotify(megaIndex);
            list.RefreshShownValue();
            Util.Trace($"difficulty index {i} mega={On} DiffData={PlayerPrefs.GetInt("DiffData", -1)}");
        }

        // ---------- round ----------
        static float startAt, nextTrap;

        public static void GameTick()
        {
            if (granny == null || Time.timeScale == 0f) return;
            if (TrapCount() == 0 && Time.time > startAt)   // first day, and again after the game clears them for a new day
            {
                startAt = Time.time + 5f;
                for (int i = 0; i < StartTraps; i++) SpawnTrap();
                Util.Trace("traps at start: " + TrapCount());
            }
            if (Time.time < nextTrap) return;
            nextTrap = Time.time + TrapEvery;
            if (TrapCount() < MaxTraps) SpawnTrap();
        }

        public static int TrapCount()
        {
            traps.RemoveAll((Predicate<GameObject>)(t => t == null));
            return traps.Count;
        }

        // A copy of Granny's own trap, on the floor she walks on, never right under the player.
        static void SpawnTrap()
        {
            var points = new[] { granny.nav1, granny.nav2, granny.nav3, granny.nav4, granny.nav5, granny.nav6, granny.nav7, granny.nav8,
                                 granny.nav9, granny.nav10, granny.nav11, granny.nav12, granny.nav13, granny.nav14, granny.nav15, granny.nav16 };
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var n = points[UnityEngine.Random.Range(0, points.Length)];
                if (n == null) continue;
                var off = UnityEngine.Random.insideUnitCircle * 4f;
                if (!NavMesh.SamplePosition(n.position + new Vector3(off.x, 0, off.y), out var hit, 1.5f, NavMesh.AllAreas)) continue;
                if (granny.player != null && Vector3.Distance(hit.position, granny.player.position) < 3.5f) continue;
                bool near = false;
                foreach (var t in traps) if (t != null && Vector3.Distance(t.transform.position, hit.position) < 1.2f) { near = true; break; }
                if (near) continue;
                var go = UnityEngine.Object.Instantiate(granny.bearTrap, hit.position + Vector3.up * 0.05f, Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0));
                go.SetActive(true);
                traps.Add(go);
                return;
            }
        }

        public static void AfterGrannyAI(EnemyAIGranny g)
        {
            if (!On) return;
            var a = g.navComponent;
            if (granny == null)
            {
                granny = g;
                Util.Trace($"granny found: agent speed={a?.speed} walk={g.walkSpeed} follow={g.grannysFollowSpeed} var={g.grannysVarSpeed} waitAtDoor={g.seeClosedDoorTimer}");
            }
            if (a == null) return;
            float cur = a.speed;
            if (Mathf.Abs(cur - mySpeed) > 0.01f) BaseSpeed = cur;   // the game has just written its own speed
            bool alerted = g.grannyHearPlayer || g.grannyHearObject || g.huntPlayer || g.grannyIsFollow || g.seePlayer;
            // Standing (0) and plain walking stay as the game made them; any noise or chase becomes the rocket run.
            float want = BaseSpeed <= 0f ? 0f : BaseSpeed >= RunFrom || alerted ? RocketRun : BaseSpeed;
            if (want == RocketRun && mySpeed != RocketRun) { a.acceleration = 150f; a.angularSpeed = 2000f; }
            mySpeed = want;
            if (cur != want) a.speed = want;
            // She still stops and opens every door, only quicker.
            if (g.grannySeeDoor) g.seeClosedDoorTimer += Time.fixedDeltaTime * 5f;
        }
    }
}
