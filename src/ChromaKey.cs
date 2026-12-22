using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace MegaChromeMod
{
    // Preset 5 only: a rainbow key under one of the beds. It can be taken only while hiding under that bed.
    class Bed
    {
        public GameObject Cam;
        public System.Func<bool> Hiding;
        public System.Action<bool> SetHiding;
        public string Name;
    }

    static class ChromaKey
    {
        const KeyCode TakeKey = KeyCode.F;

        static startNewDay day;
        static Bed bed;
        static GameObject root;
        static Light glow;
        static readonly List<Material> mats = new List<Material>();
        static readonly List<Transform> sparks = new List<Transform>();
        static float nextTry, ready, burstAt;
        static Vector3 basePos;

        public static bool Has { get; private set; }
        public static bool Active { get; private set; }
        public static Bed Bed => bed;
        public static GameObject Root => root;

        public static void Reset()
        {
            day = null; bed = null; root = null; glow = null; mats.Clear(); sparks.Clear();
            Has = false; Active = false; ready = Time.time + 2f; nextTry = 0;
        }

        public static bool AllowDoorEscape()
        {
            bool ok = !Active || Has;
            Util.Trace("door escape: active=" + Active + " has=" + Has + " -> " + (ok ? "open" : "blocked"));
            if (!ok) Ui.Toast("Chroma key", 2f);   // only the front door ever gets here
            return ok;
        }

        public static void Tick()
        {
            if (!Active) { TryStart(); return; }
            if (root == null) return;
            Animate();
            if (Has) { if (Time.time > burstAt + 0.8f) Object.Destroy(root); return; }
            bool here = bed != null && bed.Hiding();
            Ui.Prompt(here ? "Chroma key [" + TakeKey + "]" : null);
            if (here && Input.GetKeyDown(TakeKey)) Take();
        }

        public static bool Take()
        {
            if (Has || bed == null || !bed.Hiding()) return false;
            Has = true;
            burstAt = Time.time;
            Ui.Prompt(null);
            var pr = Util.Find<PickUp>();
            if (pr != null && pr.plockaUppNyckel != null) AudioSource.PlayClipAtPoint(pr.plockaUppNyckel, root.transform.position);
            Util.Trace("chroma key taken");
            return true;
        }

        static void TryStart()
        {
            if (Time.time < ready || Time.unscaledTime < nextTry) return;
            nextTry = Time.unscaledTime + 1f;
            if (day == null) day = Util.Find<startNewDay>();
            if (day == null || day.OP5 == null || !day.OP5.activeInHierarchy) return;   // item layouts go 1-2-3-4-5 in a circle, OP5 is the fifth
            var beds = new List<Bed>();
            var b1 = Util.Find<bedButton>(); var b2 = Util.Find<bedButton2>(); var b3 = Util.Find<bedButton3>();
            if (b1 != null && b1.underBedCam != null) beds.Add(new Bed { Name = "1", Cam = b1.underBedCam, Hiding = () => b1.PlayerHiding, SetHiding = v => b1.PlayerHiding = v });
            if (b2 != null && b2.underBedCam != null) beds.Add(new Bed { Name = "2", Cam = b2.underBedCam, Hiding = () => b2.PlayerHiding, SetHiding = v => b2.PlayerHiding = v });
            if (b3 != null && b3.underBedCam != null) beds.Add(new Bed { Name = "3", Cam = b3.underBedCam, Hiding = () => b3.PlayerHiding, SetHiding = v => b3.PlayerHiding = v });
            if (beds.Count == 0) return;
            bed = beds[Random.Range(0, beds.Count)];
            var cam = bed.Cam.GetComponentInChildren(Il2CppType.Of<Camera>(), true).TryCast<Camera>().transform;
            var dir = cam.forward; dir.y = 0; dir.Normalize();
            basePos = cam.position + dir * 0.75f;
            if (Physics.Raycast(cam.position, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                basePos.y = Mathf.Max(hit.point.y + 0.12f, cam.position.y - 0.18f);
            Build();
            root.transform.rotation = Quaternion.LookRotation(dir);
            Active = true;
            Util.Trace($"chroma key placed: bed {bed.Name} of {beds.Count}, pos {basePos}, cam {cam.position}");
        }

        // ---------- look ----------
        static void Build()
        {
            root = new GameObject("ChromaKey");
            root.transform.position = basePos;
            var turn = new GameObject("Spin").transform;
            turn.SetParent(root.transform, false);
            var spin = new GameObject("Upright").transform;
            spin.SetParent(turn, false);
            spin.localRotation = Quaternion.Euler(90, 0, 0);
            // The game's own padlock key: only its shape is reused, so it cannot be picked up as the real one.
            var inv = Util.Find<InventoryController>();
            var src = inv.newhanglockKey;
            foreach (var o in src.GetComponentsInChildren(Il2CppType.Of<MeshFilter>(), true))
            {
                var mf = o.TryCast<MeshFilter>();
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                var g = new GameObject("KeyPart");
                g.transform.SetParent(spin, false);
                g.transform.localPosition = mf.transform.position - src.position;
                g.transform.localRotation = mf.transform.rotation;
                g.transform.localScale = mf.transform.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = g.AddComponent<MeshRenderer>();
                var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = RainbowTexture() };   // unlit, so it shines in the dark
                r.sharedMaterial = m;
                for (int s = 1; s < mf.sharedMesh.subMeshCount; s++) r.sharedMaterials = Repeat(m, mf.sharedMesh.subMeshCount);
                Util.Trace("key model " + mf.sharedMesh.name + " size " + r.bounds.size + " shader " + m.shader.name);
            }
            for (int i = 0; i < 14; i++) sparks.Add(Part(PrimitiveType.Sphere, root.transform, Vector3.zero, Vector3.one * 0.012f, i / 14f));
            var lg = new GameObject("Glow");
            lg.transform.SetParent(root.transform, false);
            glow = lg.AddComponent<Light>();
            glow.type = LightType.Point; glow.range = 2.5f; glow.intensity = 1.6f; glow.shadows = LightShadows.None;
        }

        static Texture2D rainbow;
        static Texture2D RainbowTexture()
        {
            if (rainbow == null) rainbow = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontUnloadUnusedAsset };
            return rainbow;
        }

        static void FlowRainbow()
        {
            for (int d = 0; d < 32; d++)
            {
                var c = Util.Rainbow(d / 32f, 0.6f);
                for (int x = 0; x < 32; x++) rainbow.SetPixel(x, (d - x + 32) % 32, c);
            }
            rainbow.Apply();
        }

        static Material[] Repeat(Material m, int n) { var a = new Material[n]; for (int i = 0; i < n; i++) a[i] = m; return a; }

        static readonly Dictionary<int, float> hue = new Dictionary<int, float>();
        static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, float h)
        {
            var g = GameObject.CreatePrimitive(type);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = scale;
            var sh = Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            var m = new Material(sh);
            var r = g.GetComponent<Renderer>();
            r.material = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (mats.Count == 0) { hue.Clear(); Util.Trace("key shader " + sh.name); }
            hue[mats.Count] = h;
            mats.Add(m);
            return g.transform;
        }

        static void Animate()
        {
            float t = Time.time, burst = Has ? (t - burstAt) / 0.8f : 0f;
            root.transform.position = basePos + Vector3.up * (Mathf.Sin(t * 2.2f) * 0.015f);
            FlowRainbow();
            var spin = root.transform.GetChild(0);
            spin.localRotation = Quaternion.Euler(0, t * 90f, 0);
            spin.localScale = Vector3.one * Mathf.Max(0f, 1f - burst);
            for (int i = 0; i < mats.Count; i++) mats[i].color = Util.Rainbow(hue[i], 0.6f);
            for (int i = 0; i < sparks.Count; i++)
            {
                float a = t * (1.6f + (i % 3) * 0.5f) + i * 0.9f, rad = 0.17f + 0.05f * Mathf.Sin(t * 3f + i) + burst * 1.2f;
                sparks[i].localPosition = new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a * 1.7f + i) * 0.08f, Mathf.Sin(a) * rad);
                sparks[i].localScale = Vector3.one * (0.012f * (1f - burst) * (0.6f + 0.4f * Mathf.Sin(t * 9f + i * 2)));
            }
            glow.color = Util.Rainbow(0f, 0.6f);
            glow.intensity = 1.6f + 0.5f * Mathf.Sin(t * 5f) + burst * 3f;
        }
    }

    static class Ui
    {
        static GameObject canvas;
        static Text toast, prompt;
        static string toastText, promptText;
        static float toastUntil;

        public static string LastToast => toastText;
        public static void Toast(string s, float seconds) { toastText = s; toastUntil = Time.unscaledTime + seconds; }
        public static void Prompt(string s) { promptText = s; }

        public static void Tick()
        {
            if (canvas == null) Build();
            Set(toast, Time.unscaledTime < toastUntil ? toastText : null);
            Set(prompt, ChromaKey.Active ? promptText : null);
        }

        static void Set(Text t, string s)
        {
            t.gameObject.SetActive(s != null);
            if (s != null) t.text = Util.RainbowText(s);
        }

        static void Build()
        {
            canvas = new GameObject("MegaChromeUi");
            Object.DontDestroyOnLoad(canvas);
            var c = canvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 900;
            var sc = canvas.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            toast = Label(new Vector2(0.5f, 1f), new Vector2(0, -130), 34, TextAnchor.MiddleCenter);
            prompt = Label(new Vector2(0.5f, 0f), new Vector2(0, 230), 34, TextAnchor.MiddleCenter);
        }

        static Text Label(Vector2 anchor, Vector2 pos, int size, TextAnchor align)
        {
            var g = new GameObject("Label");
            g.transform.SetParent(canvas.transform, false);
            var t = g.AddComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size; t.fontStyle = FontStyle.Bold; t.alignment = align; t.raycastTarget = false; t.supportRichText = true;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(1400, 80);
            var o = g.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = Color.black; o.effectDistance = new Vector2(2, -2);
            return t;
        }
    }
}
