using System;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Keep the run, simulation and commands alive. Only the indexed framebuffer
    // goes to the display. There is no camera capture or colour grading pass.
    [DefaultExecutionOrder(32000)]
    internal sealed class RetroMode : MonoBehaviour
    {
        private const string Preference = "Art.RetroMode";
        internal static event Action Changed;
        private static RetroMode instance;
        private readonly ImmersiveDesk commands = new() { LocalScreen = true };
        private readonly RetroScreen screen = new();
        private readonly RetroTransition transition = new();
        private string paintedPlace;
        private int paintedFloor;
        private StageTurn nextTurn;
        private VisualElement host, overlay;
        private Image display;
        private BattlePrototype battle;
        private Camera cameraSource;
        private PanelSettings panelSettings;
        private int mask;
        private bool aa, hdr;
        private Texture2D buffer;
        private NesCanvas canvas;
        private string scene;
        private double pollAt;
        private bool pending;
        private DeskState state;
        private double lastKey;
        private int lastInputFrame;

        internal static void SetTurn(StageTurn turn)
        {
            if (instance != null) instance.nextTurn = turn;
        }

        internal static bool Enabled
        {
            get => PlayerPrefs.GetInt(Preference, 0) == 1;
            set
            {
                if (Enabled == value) return;
                PlayerPrefs.SetInt(Preference, value ? 1 : 0);
                PlayerPrefs.Save();
                if (value) StartConsole();
                else if (instance != null)
                {
                    // OnDisable clears the singleton synchronously. Keep the
                    // outgoing object so switching styles cannot lose its handle.
                    var previous = instance;
                    previous.enabled = false;
                    Destroy(previous.gameObject);
                }
                Changed?.Invoke();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartConsole()
        {
            if (!Enabled || instance != null) return;
            var machine = new GameObject("Retro 2D");
            DontDestroyOnLoad(machine);
            instance = machine.AddComponent<RetroMode>();
        }

        private void OnEnable()
        {
            canvas = new NesCanvas();
            buffer = new Texture2D(NesCanvas.W, NesCanvas.H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "FC 256x240"
            };
            overlay = new VisualElement { name = "retro-screen", focusable = true, tabIndex = 0 };
            PrototypeStyle.Fill(overlay);
            overlay.style.backgroundColor = Color.black;
            display = new Image { image = buffer, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore };
            display.style.position = Position.Absolute;
            overlay.Add(display);
            overlay.RegisterCallback<PointerDownEvent>(Pointer);
            overlay.RegisterCallback<WheelEvent>(e => { Key(e.delta.y < 0 ? KeyCode.UpArrow : KeyCode.DownArrow); e.StopPropagation(); });
            overlay.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.F8) Enabled = false;
                else if (e.keyCode != KeyCode.None || e.character != 0) Key(e.keyCode, e.character);
                e.StopImmediatePropagation();
            });
            overlay.RegisterCallback<NavigationMoveEvent>(e =>
            {
                var key = e.direction switch
                {
                    NavigationMoveEvent.Direction.Up => KeyCode.UpArrow,
                    NavigationMoveEvent.Direction.Down => KeyCode.DownArrow,
                    NavigationMoveEvent.Direction.Left => KeyCode.LeftArrow,
                    NavigationMoveEvent.Direction.Right => KeyCode.RightArrow,
                    _ => KeyCode.None
                };
                if (key != KeyCode.None) Navigate(key);
                e.StopImmediatePropagation();
            });
            overlay.RegisterCallback<NavigationSubmitEvent>(e => { Navigate(KeyCode.Return); e.StopImmediatePropagation(); });
            overlay.RegisterCallback<NavigationCancelEvent>(e => { Navigate(KeyCode.Escape); e.StopImmediatePropagation(); });
            SceneManager.activeSceneChanged += SceneChanged;
            SceneChanged(default, SceneManager.GetActiveScene());
        }

        private void SceneChanged(Scene previous, Scene next)
        {
            RestoreCamera();
            host = null;
            battle = null;
            state = null;
            scene = next.name;
            pending = true;
            screen.Scene(scene);
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            overlay?.RemoveFromHierarchy();
            RestoreCamera();
            if (buffer != null) Destroy(buffer);
            if (instance == this) instance = null;
        }

        private void RestoreCamera()
        {
            if (cameraSource == null) return;
            cameraSource.cullingMask = mask;
            cameraSource.allowMSAA = aa;
            cameraSource.allowHDR = hdr;
            cameraSource = null;
        }

        private void Pointer(PointerDownEvent evt)
        {
            evt.StopImmediatePropagation();
            if (state == null || PrototypeSceneMenu.Loading) return;
            if (evt.button == 1) { Key(KeyCode.X); return; }
            var b = display.worldBound;
            if (evt.button != 0 || !b.Contains(evt.position)) return;
            transition.Finish();
            screen.Click((int)((evt.position.x - b.x) * NesCanvas.W / b.width),
                         (int)((evt.position.y - b.y) * NesCanvas.H / b.height));
            pending = true;
        }

        private void Navigate(KeyCode key)
        {
            // UI Toolkit may deliver both a key press and its navigation event.
            if (lastInputFrame != Time.frameCount && Time.unscaledTimeAsDouble - lastKey > .065) Key(key);
        }

        private void Key(KeyCode key, char typed = '\0')
        {
            if (state == null || PrototypeSceneMenu.Loading) return;
            transition.Finish();
            lastInputFrame = Time.frameCount;
            lastKey = Time.unscaledTimeAsDouble;
            screen.Input(key, typed);
            pending = true;
        }

        private void LateUpdate()
        {
            if (host?.panel == null)
            {
                foreach (var doc in FindObjectsByType<UIDocument>())
                {
                    if (!doc.isActiveAndEnabled || doc.gameObject.scene != SceneManager.GetActiveScene() ||
                        doc.rootVisualElement?.panel == null) continue;
                    host = doc.rootVisualElement.panel.visualTree;
                    panelSettings = doc.panelSettings;
                    if (overlay.parent != host) host.Add(overlay);
                    battle = FindAnyObjectByType<BattlePrototype>();
                    pending = true;
                    break;
                }
                if (host?.panel == null) return;
            }
            if (cameraSource == null && Camera.main is {} active)
            {
                cameraSource = active;
                mask = active.cullingMask;
                aa = active.allowMSAA;
                hdr = active.allowHDR;
            }
            if (cameraSource != null)
            {
                cameraSource.cullingMask = 0;
                cameraSource.allowMSAA = cameraSource.allowHDR = false;
            }
            if (host[host.childCount - 1] != overlay) overlay.BringToFront();
            if (host.focusController?.focusedElement != overlay) overlay.Focus();
            Fit();
            // A restored save can pass through an empty EventSelect on its way to
            // the real destination. Keep the last frame through that hand-off.
            if (paintedPlace != null && PrototypeSceneMenu.Loading) return;
            double now = Time.unscaledTimeAsDouble;
            if (pending || now >= pollAt)
            {
                // Re-read once after UI Toolkit has resolved the new layout. A counter
                // opened this frame should not have to wait for the idle polling timer.
                pollAt = pending ? now : now + .1;
                pending = false;
                if (battle == null && host.Q("battlefield") != null) battle = FindAnyObjectByType<BattlePrototype>();
                bool first = state == null;
                state = commands.Read(host, battle, null, scene);
                screen.Sync(state, commands, host, battle);
                UpdatePlace(first);
            }
            screen.Draw(canvas, (float)now);
            canvas.Apply(transition, Time.timeScale == 1 ? Time.deltaTime : Time.unscaledDeltaTime);
            canvas.Present(buffer);
            display.MarkDirtyRepaint();
        }

        private void UpdatePlace(bool first)
        {
            var run = AdventureFlow.Active;
            int floor = run?.Floor ?? 1;
            // Event battles and the starter draft share the route's Unity scene.
            // Conversely, consecutive encounters can reload the very same scene.
            string place = scene;
            if (scene == "EventSelect")
            {
                if (battle != null && battle.isActiveAndEnabled) place = "EventBattle";
                else if (run == null) place = "Draft";
            }
            if (!first && place == paintedPlace && floor == paintedFloor) return;
            if (paintedPlace != null)
                transition.Begin(canvas, paintedPlace, place, floor != paintedFloor,
                    run?.Current?.Kind == NodeKind.Boss, nextTurn);
            nextTurn = StageTurn.Automatic;
            paintedPlace = place;
            paintedFloor = floor;
        }

        private void Fit()
        {
            int width = Screen.width, height = Screen.height;
            var target = panelSettings != null ? panelSettings.targetTexture : null;
            if (target != null)
            {
                width = target.width;
                height = target.height;
            }
            if (width < 1 || height < 1) return;
            int scale = Math.Max(1, Math.Min(width / NesCanvas.W, height / NesCanvas.H));
            float x = host.layout.width / width, y = host.layout.height / height;
            display.style.width = NesCanvas.W * scale * x;
            display.style.height = NesCanvas.H * scale * y;
            display.style.left = ((width - NesCanvas.W * scale) / 2) * x;
            display.style.top = ((height - NesCanvas.H * scale) / 2) * y;
        }
    }
}
