using System;
using System.Collections.Generic;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal static class PlayContent
    {
        // All four regions, including the title's encounter, carry the same item set.
        // Retain the definitions only. Loading the whole codex to read a line of
        // text pulls the other regions' portraits, animations and scenery into RAM.
        private static readonly Dictionary<string, EquipmentDefinition> reference = new(StringComparer.Ordinal);
        internal static EquipmentDefinition FindItem(string id) => reference.GetValueOrDefault(id);

        internal static EncounterData ForPlay(this AdventureContentAsset assets) => assets.EncounterAsset.ForPlay();
        internal static EncounterData ForPlay(this EncounterAsset asset)
        {
            var data = asset.ToData(RetroMode.Enabled);
            reference.Clear();
            if (data.Retro)
            {
                foreach (var item in data.StartingEquipment) reference[item.Id] = item;
                foreach (var book in data.SkillBooks) reference[book.Id] = book;
                if (data.VictoryReward is { } loot) reference[loot.Id] = loot;
            }
            return data;
        }
    }

    // Keep the run, simulation and commands alive. Only the indexed framebuffer
    // goes to the display. There is no camera capture or colour grading pass.
    [DefaultExecutionOrder(32000)]
    internal sealed class RetroMode : MonoBehaviour
    {
        private const string Preference = "Art.RetroMode";
        // Retro is the only public mode, including installations with a saved
        // normal-mode preference. The editor's dual-renderer tests can opt out.
#if UNITY_EDITOR && !RPM_RETRO_ONLY
        internal static bool Locked { get; private set; } = true;
#else
        internal static bool Locked => true;
#endif
        internal static event Action Changed;
        private static RetroMode instance;
        private readonly RetroCommands commands = new();
        private readonly RetroScreen screen = new();
        private readonly RetroTransition transition = new();
        private string paintedPlace;
        private int paintedFloor;
        private StageTurn nextTurn;
        private VisualElement host, overlay, frame;
        private Image display, leftGuide, rightGuide;
        private BattlePrototype battle;
        private Camera cameraSource;
        private PanelSettings panelSettings;
        private int mask;
        private bool aa, hdr;
        private Texture2D buffer, guideBuffer;
        private NesCanvas canvas, guides;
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

        internal static void ChooseFromMenu(bool retro)
        {
            if (PrototypeSceneMenu.Loading || SceneManager.GetActiveScene().name != "MainMenu") return;
            Enabled = retro;
        }

        internal static bool Enabled
        {
            get => Locked || PlayerPrefs.GetInt(Preference, 0) == 1;
            private set
            {
                if (Locked || Enabled == value) return;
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
            guides = new NesCanvas();
            buffer = Surface("FC 256x240");
            guideBuffer = Surface("FC Controls");
            static Texture2D Surface(string title) => new(NesCanvas.W, NesCanvas.H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = title
            };
            overlay = new VisualElement { name = "retro-screen", focusable = true, tabIndex = 0 };
            PrototypeStyle.Fill(overlay);
            overlay.style.backgroundColor = Color.black;
            frame = new VisualElement { name = "retro-wide-frame", pickingMode = PickingMode.Ignore };
            frame.style.position = Position.Absolute;
            overlay.Add(frame);
            display = Picture("retro-game", buffer, 0, NesCanvas.W);
            leftGuide = Picture("retro-keys", guideBuffer, 0, RetroScreen.Wing);
            rightGuide = Picture("retro-shortcuts", guideBuffer, RetroScreen.Wing, RetroScreen.Wing);

            Image Picture(string id, Texture2D source, int x, int width)
            {
                var image = new Image
                {
                    name = id, image = source, scaleMode = ScaleMode.StretchToFill,
                    uv = new Rect((float)x / NesCanvas.W, 0, (float)width / NesCanvas.W, 1),
                    pickingMode = PickingMode.Ignore
                };
                image.style.position = Position.Absolute;
                image.style.top = image.style.bottom = 0;
                frame.Add(image);
                return image;
            }
            overlay.RegisterCallback<PointerDownEvent>(Pointer);
            overlay.RegisterCallback<WheelEvent>(e => { Key(e.delta.y < 0 ? KeyCode.W : KeyCode.S); e.StopPropagation(); });
            overlay.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.None || e.character != 0) Key(e.keyCode, e.character);
                e.StopImmediatePropagation();
            });
            overlay.RegisterCallback<NavigationMoveEvent>(e =>
            {
                // Physical arrows arrive via KeyDown. Keep generic navigation on the menu.
                var key = e.direction switch
                {
                    NavigationMoveEvent.Direction.Up => KeyCode.W,
                    NavigationMoveEvent.Direction.Down => KeyCode.S,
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
            screen?.CloseHandbook();
            SceneManager.activeSceneChanged -= SceneChanged;
            overlay?.RemoveFromHierarchy();
            RestoreCamera();
            if (buffer != null) Destroy(buffer);
            if (guideBuffer != null) Destroy(guideBuffer);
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
            if (evt.button != 0) return;
            var guide = leftGuide.worldBound.Contains(evt.position) ? leftGuide :
                rightGuide.worldBound.Contains(evt.position) ? rightGuide : null;
            if (guide != null)
            {
                var box = guide.worldBound;
                var key = screen.GuideKey((guide == rightGuide ? RetroScreen.Wing : 0) +
                    (int)((evt.position.x - box.x) * RetroScreen.Wing / box.width),
                    (int)((evt.position.y - box.y) * NesCanvas.H / box.height));
                if (key != KeyCode.None) Key(key);
                return;
            }
            var b = display.worldBound;
            if (!b.Contains(evt.position)) return;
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
            bool refresh = pending || now >= pollAt;
            if (refresh)
            {
                // Re-read once after UI Toolkit has resolved the new layout. A counter
                // opened this frame should not have to wait for the idle polling timer.
                pollAt = pending ? now : now + .1;
                pending = false;
                if (battle == null && host.Q("battlefield") != null) battle = FindAnyObjectByType<BattlePrototype>();
                bool first = state == null;
                state = commands.Read(host, battle, scene);
                screen.Sync(state, commands, host, battle);
                UpdatePlace(first);
            }
            bool dealing = screen.Dealing;
            screen.Draw(canvas, (float)now);
            // Only the playfield participates in scene wipes. The two wings share one texture.
            if (refresh || dealing != screen.Dealing)
            {
                screen.DrawGuides(guides);
                guides.Present(guideBuffer);
                leftGuide.MarkDirtyRepaint();
                rightGuide.MarkDirtyRepaint();
            }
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
            float fit = Mathf.Min(height, width * (9f / 16)) / NesCanvas.H;
            float scale = fit >= 1 ? Mathf.Floor(fit) : fit;
            float h = NesCanvas.H * scale, w = h * (16f / 9);
            float centre = NesCanvas.W * scale, wing = (w - centre) / 2;
            float x = host.layout.width / width, y = host.layout.height / height;
            frame.style.width = w * x;
            frame.style.height = h * y;
            frame.style.left = (width - w) * .5f * x;
            frame.style.top = (height - h) * .5f * y;
            display.style.width = centre * x;
            display.style.left = wing * x;
            float guideWidth = RetroScreen.Wing * scale;
            leftGuide.style.left = rightGuide.style.right = (wing - guideWidth) * x;
            leftGuide.style.width = rightGuide.style.width = guideWidth * x;
        }
    }
}
