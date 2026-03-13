using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using GorillaLocomotion;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace SuperCoolMod
{
    [BepInPlugin("com.supercool.gorillatag", "SuperCool", "2.0.0")]
    [BepInProcess("Gorilla Tag.exe")]
    public class SuperCoolPlugin : BaseUnityPlugin
    {
        public static SuperCoolPlugin Instance;
        internal static ManualLogSource Log;
        private Harmony _harmony;

        // ── MENU STATE ──────────────────────────────────────────────────────
        private GameObject _menuCanvas;
        private GameObject _watermarkCanvas;
        private bool _menuOpen  = false;
        private bool _menuBuilt = false;
        private int  _activePage = 0;
        private readonly string[] _pageNames = { "CINEMATIC", "PARKOUR", "EDIT TOOLS", "REACTIONS" };
        private Text _pageLabel;
        private readonly List<GameObject> _pageButtons = new List<GameObject>();

        // ── SAVED ORIGINALS ─────────────────────────────────────────────────
        private float _origSpeed;
        private float _origJump;
        private float _origFriction;

        // ── FEATURE FLAGS ───────────────────────────────────────────────────
        // Cinematic
        public static bool FreeCamEnabled      = false;
        public static bool SlowMotionEnabled   = false;
        public static bool CinematicFOVEnabled = false;
        public static bool HideUIEnabled       = false;
        public static bool SmoothFollowEnabled = false;
        public static bool DOFEnabled          = false;

        // Parkour
        public static bool SuperSpeedEnabled   = false;
        public static bool HighJumpEnabled     = false;
        public static bool WallRunEnabled      = false;
        public static bool BhopEnabled         = false;
        public static bool TeleportEnabled     = false;
        public static bool BouncyEnabled       = false;

        // Edit Tools
        public static bool RainbowEnabled      = false;
        public static bool TrailsEnabled       = false;
        public static bool FreezeEnabled       = false;
        public static bool SizeEnabled         = false;
        public static bool LongArmsEnabled     = false;

        // Reactions / Trolling
        public static bool BigHeadEnabled      = false;
        public static bool InvisibleEnabled    = false;
        public static bool MirrorEnabled       = false;
        public static bool FlingEnabled        = false;

        // ── OBJECT REFS ─────────────────────────────────────────────────────
        private TrailRenderer _leftTrail, _rightTrail;
        private GameObject    _freeCamObj;
        private GameObject    _followCamObj;
        private float         _fcYaw, _fcPitch;
        private bool          _isGiant = false;
        private VRRig         _mirrorTarget;

        // ════════════════════════════════════════════════════════════════════
        void Awake()
        {
            Instance = this;
            Log      = Logger;
            _harmony = new Harmony("com.supercool.gorillatag");
            _harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.LogInfo("SuperCool v2 loaded!  F1 / Right Stick = Menu");
        }

        void Start()
        {
            StartCoroutine(WaitForPlayer());
            BuildWatermark();
        }

        // ════════════════════════════════════════════════════════════════════
        //  WATERMARK
        // ════════════════════════════════════════════════════════════════════
        void BuildWatermark()
        {
            _watermarkCanvas = new GameObject("SC_Watermark");
            DontDestroyOnLoad(_watermarkCanvas);
            var cv = _watermarkCanvas.AddComponent<Canvas>();
            cv.renderMode   = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 9999;
            _watermarkCanvas.AddComponent<CanvasScaler>();
            _watermarkCanvas.AddComponent<GraphicRaycaster>();

            // Top strip
            var strip = new GameObject("Strip"); strip.transform.SetParent(_watermarkCanvas.transform, false);
            var si    = strip.AddComponent<Image>(); si.color = new Color(0,0,0,0.6f);
            var srt   = strip.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0,1); srt.anchorMax = new Vector2(1,1);
            srt.pivot     = new Vector2(0.5f,1f); srt.sizeDelta = new Vector2(0,28);

            var st = new GameObject("StripText"); st.transform.SetParent(strip.transform, false);
            var stx = st.AddComponent<Text>();
            stx.text      = "⚡  SuperCool v2.0 FREE — YouTuber Edition  |  supercoolmod.gg  ⚡";
            stx.font      = Resources.GetBuiltinResource<Font>("Arial.ttf");
            stx.fontSize  = 13; stx.color = new Color(1f,0.85f,0f,1f);
            stx.alignment = TextAnchor.MiddleCenter;
            var strt = st.GetComponent<RectTransform>();
            strt.anchorMin=Vector2.zero; strt.anchorMax=Vector2.one;
            strt.offsetMin=Vector2.zero; strt.offsetMax=Vector2.zero;

            // Diagonal stamp
            var stamp = new GameObject("Stamp"); stamp.transform.SetParent(_watermarkCanvas.transform, false);
            var stmp  = stamp.AddComponent<Text>();
            stmp.text      = "SuperCool FREE";
            stmp.font      = Resources.GetBuiltinResource<Font>("Arial.ttf");
            stmp.fontSize  = 58; stmp.color = new Color(1,1,1,0.06f);
            stmp.alignment = TextAnchor.MiddleCenter;
            var srt2 = stamp.GetComponent<RectTransform>();
            srt2.anchorMin=new Vector2(0.5f,0.5f); srt2.anchorMax=new Vector2(0.5f,0.5f);
            srt2.pivot=new Vector2(0.5f,0.5f); srt2.sizeDelta=new Vector2(700,200);
            stamp.transform.localRotation = Quaternion.Euler(0,0,-28f);
        }

        // ════════════════════════════════════════════════════════════════════
        //  INIT
        // ════════════════════════════════════════════════════════════════════
        IEnumerator WaitForPlayer()
        {
            while (Player.Instance == null) yield return new WaitForSeconds(0.5f);
            _origSpeed    = Player.Instance.maxJumpSpeed;
            _origJump     = Player.Instance.jumpMultiplier;
            _origFriction = Player.Instance.slideFactor;
            BuildMenu();
            _menuBuilt = true;
        }

        // ════════════════════════════════════════════════════════════════════
        //  MENU
        // ════════════════════════════════════════════════════════════════════
        void BuildMenu()
        {
            _menuCanvas = new GameObject("SC_Menu");
            DontDestroyOnLoad(_menuCanvas);
            _menuCanvas.SetActive(false);

            var cv = _menuCanvas.AddComponent<Canvas>();
            cv.renderMode   = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 200;
            _menuCanvas.AddComponent<CanvasScaler>();
            _menuCanvas.AddComponent<GraphicRaycaster>();

            var panel = MakePanel(_menuCanvas.transform, new Vector2(360,580),
                                  new Vector2(190,0), new Vector2(0,0.5f));

            // Title
            MakeCentreText(panel.transform, "SUPER COOL", 26,
                           new Color(0f,1f,0.6f), new Vector2(0,265), new Vector2(340,38));
            MakeCentreText(panel.transform, "YouTuber Edition  v2.0  |  FREE", 12,
                           new Color(1f,0.8f,0f), new Vector2(0,242), new Vector2(340,22));

            // Tabs
            string[] tabs = { "🎬 Cinematic","🏃 Parkour","✂️ Edit","😂 Reactions" };
            float tx = -130f;
            foreach (var tab in tabs)
            {
                var name = tab;
                int idx  = System.Array.IndexOf(tabs, name);
                var tb = MakeBtn(panel.transform, name, new Vector2(tx,215), new Vector2(84,28),
                                 new Color(0.05f,0.2f,0.08f,0.9f));
                tb.onClick.AddListener(() => SwitchPage(idx));
                tx += 88f;
            }

            _pageLabel = MakeCentreText(panel.transform, _pageNames[0], 15,
                                        new Color(0.4f,1f,0.7f), new Vector2(0,193), new Vector2(340,24));

            PopulatePage(panel.transform);
        }

        void SwitchPage(int idx)
        {
            _activePage = idx;
            if (_pageLabel) _pageLabel.text = _pageNames[idx];
            foreach (var b in _pageButtons) if (b) Destroy(b);
            _pageButtons.Clear();
            var panel = _menuCanvas.transform.GetChild(0).GetChild(0); // canvas > panel
            PopulatePage(panel);
        }

        void PopulatePage(Transform panel)
        {
            float y = 165f, step = 43f;

            switch (_activePage)
            {
                // ── CINEMATIC ────────────────────────────────────────────────
                case 0:
                    Btn(panel, "🎥  Free Cam  (WASD + RMB)",    y, step, ToggleFreeCam);      y-=step;
                    Btn(panel, "🐌  Slow Motion  0.3×",          y, step, ToggleSlowMo);       y-=step;
                    Btn(panel, "👁️  Wide Cinematic FOV  110°",  y, step, ToggleFOV);          y-=step;
                    Btn(panel, "📷  Smooth Follow Cam",          y, step, ToggleSmoothFollow); y-=step;
                    Btn(panel, "🔲  Hide All HUD / UI",          y, step, ToggleHideUI);       y-=step;
                    Btn(panel, "🌅  Depth-of-Field Blur",        y, step, ToggleDOF);          y-=step;
                    Info(panel, "💡 Hide HUD before hitting Record!", y-8);
                    break;

                // ── PARKOUR ──────────────────────────────────────────────────
                case 1:
                    Btn(panel, "💨  Super Speed  3×",            y, step, ToggleSpeed);        y-=step;
                    Btn(panel, "🦘  Mega Jump  4×",              y, step, ToggleJump);         y-=step;
                    Btn(panel, "🧱  Wall Run  (near any wall)",  y, step, ToggleWallRun);      y-=step;
                    Btn(panel, "🏎️  Bunny Hop  (air strafing)",  y, step, ToggleBhop);         y-=step;
                    Btn(panel, "🌀  Point & Teleport",           y, step, ToggleTeleport);     y-=step;
                    Btn(panel, "🎾  Bouncy Hands  (no friction)", y, step, ToggleBouncy);     y-=step;
                    Info(panel, "💡 Speed + Wall Run = insane parkour clips!", y-8);
                    break;

                // ── EDIT TOOLS ───────────────────────────────────────────────
                case 2:
                    Btn(panel, "🌈  Rainbow Body  (cycle hue)",  y, step, ToggleRainbow);     y-=step;
                    Btn(panel, "✨  Cyan/Pink Hand Trails",       y, step, ToggleTrails);      y-=step;
                    Btn(panel, "⏸️  Freeze Frame  (pose shot)",  y, step, ToggleFreeze);      y-=step;
                    Btn(panel, "🐜 Tiny  ↔  🦣 Giant  Toggle",  y, step, ToggleSize);        y-=step;
                    Btn(panel, "🦾  Long Arms  3×  reach",       y, step, ToggleLongArms);    y-=step;
                    Btn(panel, "🎨  Random Neon Color",          y, step, SetRandomColor);    y-=step;
                    Info(panel, "💡 Trails + Rainbow = perfect thumbnail shot!", y-8);
                    break;

                // ── REACTIONS ────────────────────────────────────────────────
                case 3:
                    Btn(panel, "🗿  Big Head Mode",              y, step, ToggleBigHead);     y-=step;
                    Btn(panel, "👻  Invisible Body",              y, step, ToggleInvisible);   y-=step;
                    Btn(panel, "🪞  Mirror Nearest Player",       y, step, ToggleMirror);      y-=step;
                    Btn(panel, "💥  Fling on Contact",            y, step, ToggleFling);       y-=step;
                    y -= step;
                    Info(panel, "💡 Invisible + Fling = priceless reactions!", y-8);
                    break;
            }

            // Close always at bottom
            var close = MakeBtn(panel, "✕  CLOSE", new Vector2(0,-238), new Vector2(200,34),
                                new Color(0.55f,0.05f,0.05f,0.9f));
            close.onClick.AddListener(ToggleMenu);
            _pageButtons.Add(close.gameObject);
        }

        void Btn(Transform p, string label, float y, float step, System.Action action)
        {
            var b = MakeBtn(p, label, new Vector2(0,y), new Vector2(314,37),
                            new Color(0.06f,0.18f,0.07f,0.92f));
            b.onClick.AddListener(() => action());
            _pageButtons.Add(b.gameObject);
        }

        void Info(Transform p, string msg, float y)
        {
            var t = MakeCentreText(p, msg, 11, new Color(0.45f,0.9f,0.45f,0.8f),
                                   new Vector2(0,y), new Vector2(330,22));
            _pageButtons.Add(t.gameObject);
        }

        // ════════════════════════════════════════════════════════════════════
        //  UPDATE
        // ════════════════════════════════════════════════════════════════════
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1) ||
                OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick))
                ToggleMenu();

            if (!_menuBuilt || Player.Instance == null) return;

            HandleFreeCam();
            HandleWallRun();
            HandleBhop();
            HandleTeleport();
            HandleMirror();
            HandleFling();

            if (RainbowEnabled)
                ApplyColor(Color.HSVToRGB(Mathf.Repeat(Time.time * 0.5f, 1f), 1f, 1f));
        }

        void ToggleMenu()
        {
            _menuOpen = !_menuOpen;
            if (_menuCanvas) _menuCanvas.SetActive(_menuOpen);
        }

        // ════════════════════════════════════════════════════════════════════
        //  CINEMATIC
        // ════════════════════════════════════════════════════════════════════
        void ToggleFreeCam()
        {
            FreeCamEnabled = !FreeCamEnabled;
            if (FreeCamEnabled)
            {
                _freeCamObj = new GameObject("SC_FreeCam");
                var cam = _freeCamObj.AddComponent<Camera>();
                cam.fieldOfView = 90f;
                _freeCamObj.transform.position = Camera.main?.transform.position ?? Vector3.up * 2f;
                _freeCamObj.transform.rotation = Camera.main?.transform.rotation ?? Quaternion.identity;
                _fcYaw   = _freeCamObj.transform.eulerAngles.y;
                _fcPitch = _freeCamObj.transform.eulerAngles.x;
                if (Camera.main) Camera.main.enabled = false;
            }
            else
            {
                if (Camera.main) Camera.main.enabled = true;
                if (_freeCamObj) Destroy(_freeCamObj);
            }
        }

        void HandleFreeCam()
        {
            if (!FreeCamEnabled || _freeCamObj == null) return;
            float spd = (Input.GetKey(KeyCode.LeftShift) ? 14f : 6f) * Time.deltaTime;
            if (Input.GetKey(KeyCode.W)) _freeCamObj.transform.Translate(Vector3.forward * spd, Space.Self);
            if (Input.GetKey(KeyCode.S)) _freeCamObj.transform.Translate(Vector3.back    * spd, Space.Self);
            if (Input.GetKey(KeyCode.A)) _freeCamObj.transform.Translate(Vector3.left    * spd, Space.Self);
            if (Input.GetKey(KeyCode.D)) _freeCamObj.transform.Translate(Vector3.right   * spd, Space.Self);
            if (Input.GetKey(KeyCode.E)) _freeCamObj.transform.Translate(Vector3.up      * spd, Space.Self);
            if (Input.GetKey(KeyCode.Q)) _freeCamObj.transform.Translate(Vector3.down    * spd, Space.Self);
            if (Input.GetMouseButton(1))
            {
                _fcYaw   += Input.GetAxis("Mouse X") * 3f;
                _fcPitch -= Input.GetAxis("Mouse Y") * 3f;
                _fcPitch  = Mathf.Clamp(_fcPitch, -80f, 80f);
                _freeCamObj.transform.rotation = Quaternion.Euler(_fcPitch, _fcYaw, 0);
            }
        }

        void ToggleSlowMo()
        {
            SlowMotionEnabled = !SlowMotionEnabled;
            Time.timeScale      = SlowMotionEnabled ? 0.3f : 1f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
        }

        void ToggleFOV()
        {
            CinematicFOVEnabled = !CinematicFOVEnabled;
            if (Camera.main) Camera.main.fieldOfView = CinematicFOVEnabled ? 110f : 60f;
        }

        void ToggleSmoothFollow()
        {
            SmoothFollowEnabled = !SmoothFollowEnabled;
            if (SmoothFollowEnabled)
            {
                _followCamObj = new GameObject("SC_FollowCam");
                var cam = _followCamObj.AddComponent<Camera>(); cam.fieldOfView = 80f;
                _followCamObj.AddComponent<SmoothFollowCam>().Target = Player.Instance.transform;
                if (Camera.main) Camera.main.enabled = false;
            }
            else
            {
                if (Camera.main) Camera.main.enabled = true;
                if (_followCamObj) Destroy(_followCamObj);
            }
        }

        void ToggleHideUI()
        {
            HideUIEnabled = !HideUIEnabled;
            foreach (var c in FindObjectsOfType<Canvas>())
            {
                if (c.gameObject == _menuCanvas || c.gameObject == _watermarkCanvas) continue;
                c.enabled = !HideUIEnabled;
            }
        }

        void ToggleDOF()
        {
            DOFEnabled = !DOFEnabled;
            if (Camera.main)
            {
                var dof = Camera.main.GetComponent<SimpleDOF>()
                          ?? Camera.main.gameObject.AddComponent<SimpleDOF>();
                dof.enabled = DOFEnabled;
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  PARKOUR
        // ════════════════════════════════════════════════════════════════════
        void ToggleSpeed()
        {
            SuperSpeedEnabled = !SuperSpeedEnabled;
            Player.Instance.maxJumpSpeed = SuperSpeedEnabled ? _origSpeed * 3f : _origSpeed;
        }

        void ToggleJump()
        {
            HighJumpEnabled = !HighJumpEnabled;
            Player.Instance.jumpMultiplier = HighJumpEnabled ? _origJump * 4f : _origJump;
        }

        void ToggleWallRun()
        {
            WallRunEnabled = !WallRunEnabled;
        }

        void HandleWallRun()
        {
            if (!WallRunEnabled || Player.Instance == null) return;
            bool nearWall = Physics.Raycast(Player.Instance.transform.position, Vector3.right,  0.5f) ||
                            Physics.Raycast(Player.Instance.transform.position, Vector3.left,   0.5f) ||
                            Physics.Raycast(Player.Instance.transform.position, Vector3.forward,0.5f) ||
                            Physics.Raycast(Player.Instance.transform.position, Vector3.back,   0.5f);
            if (nearWall)
            {
                var rb = Player.Instance.GetComponent<Rigidbody>();
                if (rb != null && rb.velocity.y < 0)
                    rb.AddForce(Vector3.up * 14f, ForceMode.Acceleration);
            }
        }

        void ToggleBhop()
        {
            BhopEnabled = !BhopEnabled;
        }

        void HandleBhop()
        {
            if (!BhopEnabled || Player.Instance == null) return;
            var rb = Player.Instance.GetComponent<Rigidbody>();
            if (rb == null) return;
            if (rb.velocity.magnitude > 14f)
                rb.velocity = rb.velocity.normalized * 14f;
        }

        void ToggleTeleport()
        {
            TeleportEnabled = !TeleportEnabled;
        }

        void HandleTeleport()
        {
            if (!TeleportEnabled) return;
            bool pressed = Input.GetKeyDown(KeyCode.T) ||
                           OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger);
            if (!pressed) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 30f))
                Player.Instance.transform.position = hit.point + Vector3.up * 0.6f;
        }

        void ToggleBouncy()
        {
            BouncyEnabled = !BouncyEnabled;
            Player.Instance.slideFactor = BouncyEnabled ? 2f : _origFriction;
        }

        // ════════════════════════════════════════════════════════════════════
        //  EDIT TOOLS
        // ════════════════════════════════════════════════════════════════════
        void ToggleRainbow()
        {
            RainbowEnabled = !RainbowEnabled;
            if (!RainbowEnabled) ApplyColor(Color.white);
        }

        void ToggleTrails()
        {
            TrailsEnabled = !TrailsEnabled;
            if (TrailsEnabled) SpawnTrails();
            else
            {
                if (_leftTrail)  Destroy(_leftTrail);
                if (_rightTrail) Destroy(_rightTrail);
            }
        }

        void SpawnTrails()
        {
            Transform lh = Player.Instance.transform.Find("LeftHand")  ?? Player.Instance.transform;
            Transform rh = Player.Instance.transform.Find("RightHand") ?? Player.Instance.transform;
            _leftTrail  = AddTrail(lh.gameObject,  Color.cyan,    Color.blue);
            _rightTrail = AddTrail(rh.gameObject,  Color.magenta, Color.red);
        }

        TrailRenderer AddTrail(GameObject go, Color start, Color end)
        {
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.7f; tr.startWidth = 0.09f; tr.endWidth = 0f;
            var g = new Gradient();
            g.SetKeys(
                new[]{ new GradientColorKey(start,0f), new GradientColorKey(end,1f) },
                new[]{ new GradientAlphaKey(1f,0f),    new GradientAlphaKey(0f,1f) }
            );
            tr.colorGradient = g;
            tr.material = new Material(Shader.Find("Sprites/Default"));
            return tr;
        }

        void ToggleFreeze()
        {
            FreezeEnabled = !FreezeEnabled;
            Time.timeScale      = FreezeEnabled ? 0.00001f : 1f;
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
        }

        void ToggleSize()
        {
            SizeEnabled = !SizeEnabled;
            _isGiant    = !_isGiant;
            float s = !SizeEnabled ? 1f : (_isGiant ? 3f : 0.25f);
            Player.Instance.transform.localScale = new Vector3(s, s, s);
        }

        void ToggleLongArms()
        {
            LongArmsEnabled = !LongArmsEnabled;
            foreach (var n in new[]{"LeftArm","RightArm","LeftHand","RightHand"})
            {
                var t = Player.Instance.transform.Find(n);
                if (t) t.localScale = LongArmsEnabled ? new Vector3(1f,1f,3f) : Vector3.one;
            }
        }

        void SetRandomColor()
        {
            ApplyColor(Random.ColorHSV(0f, 1f, 0.9f, 1f, 0.9f, 1f));
        }

        // ════════════════════════════════════════════════════════════════════
        //  REACTIONS
        // ════════════════════════════════════════════════════════════════════
        void ToggleBigHead()
        {
            BigHeadEnabled = !BigHeadEnabled;
            var head = Player.Instance.transform.Find("Head") ??
                       Player.Instance.transform.Find("gorilla/gorilla_mesh");
            if (head) head.localScale = BigHeadEnabled ? new Vector3(3f,3f,3f) : Vector3.one;
        }

        void ToggleInvisible()
        {
            InvisibleEnabled = !InvisibleEnabled;
            foreach (var r in Player.Instance.GetComponentsInChildren<Renderer>())
            {
                var c = r.material.color; c.a = InvisibleEnabled ? 0f : 1f; r.material.color = c;
            }
        }

        void ToggleMirror()
        {
            MirrorEnabled = !MirrorEnabled;
            _mirrorTarget = null;
        }

        void HandleMirror()
        {
            if (!MirrorEnabled) return;
            if (_mirrorTarget == null)
                foreach (var r in FindObjectsOfType<VRRig>())
                    if (!r.isLocal) { _mirrorTarget = r; break; }
            if (_mirrorTarget)
                Player.Instance.transform.position = _mirrorTarget.transform.position + Vector3.right * 1.6f;
        }

        void ToggleFling()
        {
            FlingEnabled = !FlingEnabled;
        }

        void HandleFling()
        {
            if (!FlingEnabled) return;
            foreach (var r in FindObjectsOfType<VRRig>())
            {
                if (r.isLocal) continue;
                if (Vector3.Distance(Player.Instance.transform.position, r.transform.position) < 1.5f)
                {
                    var rb = r.GetComponent<Rigidbody>();
                    if (rb)
                    {
                        var dir = (r.transform.position - Player.Instance.transform.position).normalized;
                        rb.AddForce((dir + Vector3.up * 0.7f) * 24f, ForceMode.VelocityChange);
                    }
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  HELPERS
        // ════════════════════════════════════════════════════════════════════
        void ApplyColor(Color col)
        {
            if (!Player.Instance) return;
            foreach (var r in Player.Instance.GetComponentsInChildren<Renderer>())
                r.material.color = col;
        }

        void OnDestroy()
        {
            _harmony?.UnpatchSelf();
            Time.timeScale = 1f; Time.fixedDeltaTime = 0.02f;
            if (_menuCanvas)      Destroy(_menuCanvas);
            if (_watermarkCanvas) Destroy(_watermarkCanvas);
            if (_freeCamObj)      Destroy(_freeCamObj);
            if (_followCamObj)    Destroy(_followCamObj);
        }

        // ════════════════════════════════════════════════════════════════════
        //  UI HELPERS
        // ════════════════════════════════════════════════════════════════════
        static Font F => Resources.GetBuiltinResource<Font>("Arial.ttf");

        static GameObject MakePanel(Transform parent, Vector2 size, Vector2 pos, Vector2 anchor)
        {
            var go = new GameObject("Panel"); go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>(); img.color = new Color(0.03f,0.05f,0.03f,0.94f);
            var rt  = go.GetComponent<RectTransform>();
            rt.anchorMin=anchor; rt.anchorMax=anchor; rt.pivot=anchor;
            rt.sizeDelta=size; rt.anchoredPosition=pos;
            var b = new GameObject("Bdr"); b.transform.SetParent(go.transform,false);
            var bi = b.AddComponent<Image>(); bi.color=new Color(0,1f,0.5f,0.45f);
            var br = b.GetComponent<RectTransform>();
            br.anchorMin=Vector2.zero; br.anchorMax=Vector2.one;
            br.offsetMin=new Vector2(-2,-2); br.offsetMax=new Vector2(2,2);
            b.transform.SetAsFirstSibling();
            return go;
        }

        static Text MakeCentreText(Transform p, string txt, int size, Color col, Vector2 pos, Vector2 sz)
        {
            var go = new GameObject("T"); go.transform.SetParent(p,false);
            var t  = go.AddComponent<Text>();
            t.text=txt; t.font=F; t.fontSize=size; t.color=col;
            t.alignment=TextAnchor.MiddleCenter; t.fontStyle=FontStyle.Bold;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin=new Vector2(0.5f,0.5f); rt.anchorMax=new Vector2(0.5f,0.5f);
            rt.pivot=new Vector2(0.5f,0.5f); rt.sizeDelta=sz; rt.anchoredPosition=pos;
            return t;
        }

        static Button MakeBtn(Transform p, string label, Vector2 pos, Vector2 size, Color bg)
        {
            var go  = new GameObject("B_"+label); go.transform.SetParent(p,false);
            var img = go.AddComponent<Image>(); img.color=bg;
            var btn = go.AddComponent<Button>(); btn.targetGraphic=img;
            var c   = btn.colors;
            c.highlightedColor=bg*1.5f; c.pressedColor=bg*0.6f; btn.colors=c;
            var rt  = go.GetComponent<RectTransform>();
            rt.anchorMin=new Vector2(0.5f,0.5f); rt.anchorMax=new Vector2(0.5f,0.5f);
            rt.pivot=new Vector2(0.5f,0.5f); rt.sizeDelta=size; rt.anchoredPosition=pos;
            var tgo = new GameObject("T"); tgo.transform.SetParent(go.transform,false);
            var t   = tgo.AddComponent<Text>();
            t.text=label; t.font=F; t.fontSize=13; t.color=Color.white;
            t.alignment=TextAnchor.MiddleCenter;
            var trt = tgo.GetComponent<RectTransform>();
            trt.anchorMin=Vector2.zero; trt.anchorMax=Vector2.one;
            trt.offsetMin=Vector2.zero; trt.offsetMax=Vector2.zero;
            return btn;
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  SMOOTH FOLLOW CAM
    // ════════════════════════════════════════════════════════════════════════
    public class SmoothFollowCam : MonoBehaviour
    {
        public Transform Target;
        private Vector3 _vel;
        void LateUpdate()
        {
            if (!Target) return;
            var desired = Target.position + Vector3.up * 1.2f - Target.forward * 3f;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _vel, 0.18f);
            transform.LookAt(Target.position + Vector3.up * 0.8f);
        }
    }

    // ════════════════════════════════════════════════════════════════════════
    //  SIMPLE DOF  (screen-space blur on non-focused areas)
    // ════════════════════════════════════════════════════════════════════════
    [RequireComponent(typeof(Camera))]
    public class SimpleDOF : MonoBehaviour
    {
        private Material _mat;
        void Awake()
        {
            var sh = Shader.Find("Hidden/BlurEffectConeTap");
            if (sh) _mat = new Material(sh);
        }
        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!_mat) { Graphics.Blit(src, dst); return; }
            var tmp = RenderTexture.GetTemporary(src.width/2, src.height/2);
            Graphics.Blit(src, tmp, _mat);
            Graphics.Blit(tmp, dst, _mat);
            RenderTexture.ReleaseTemporary(tmp);
        }
    }
}
