using System.Linq;
using RaidPartyManager.Content;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class PrototypeSceneMenu : MonoBehaviour
    {
        [SerializeField] private bool showDestinations;
        [SerializeField] private bool showEventSelection;
        [SerializeField] private Texture2D menuBackdrop;
        [SerializeField] private EncounterAsset menuEncounter;

        private static AsyncOperation loadingScene;
        internal static bool Loading => loadingScene != null && !loadingScene.isDone;
        private VisualElement root;
        private Font localFont;
        private FontAsset localFontAsset;
        private Font noticeFont;
        private FontAsset noticeFontAsset;

        internal static Button ReturnButton() =>
            PrototypeStyle.Button("返回主菜单", "return-main-menu", () => OpenStandalone("MainMenu"));

        internal static void OpenScene(string destination)
        {
            if (!Loading)
                loadingScene = SceneManager.LoadSceneAsync(destination);
        }

        internal static void AfterSceneLoad(System.Action callback)
        {
            if (Loading)
                loadingScene.completed += _ => callback();
            else
                callback();
        }

        internal static void OpenStandalone(string destination)
        {
            AdventureFlow.ClearSceneContext();
            OpenScene(destination);
        }

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            PrototypeStyle.ApplySystemFont(root, out localFont, out localFontAsset);

            if (showDestinations)
            {
                string serif = Application.platform == RuntimePlatform.WebGLPlayer ? null : System.Array.Find(Font.GetOSInstalledFontNames(), name => name == "Songti SC" ||
                    name == "STSong" || name == "SimSun" || name == "Noto Serif CJK SC" || name == "Source Han Serif SC");
                noticeFont = serif == null ? null : Font.CreateDynamicFontFromOSFont(serif, 32);
                noticeFontAsset = noticeFont == null ? null : FontAsset.CreateFontAsset(noticeFont);
                ShowMainMenu();
            }
            else
                ShowReturnButton();
        }

        private void OnDisable()
        {
            PrototypeStyle.ClearDocument(root, localFont, localFontAsset);
            if (noticeFontAsset != null) Destroy(noticeFontAsset);
            if (noticeFont != null) Destroy(noticeFont);
            noticeFont = null;
            noticeFontAsset = null;
        }

        private void ShowMainMenu()
        {
            root.style.backgroundColor = PrototypeStyle.Background;
            var content = menuEncounter != null ? menuEncounter.ForPlay() : null;
            var company = AdventureFlow.MenuCompany();
            CharacterCodexProgress.RecordIds(company.Members);
            var cast = company.Members?.Length > 0 ? company.Members :
                content?.Party.OrderBy(unit => unit.Position).Take(2).Select(unit => unit.Character.Id).ToArray();
            root.Add(new MainMenuMarch(menuBackdrop, content, cast ?? System.Array.Empty<string>(), company.Super));

            root.Add(MenuVignette());

            var title = new MainMenuLogo();
            root.Add(title);

            string detail = null;
            if (company.Day > 0)
            {
                string region = ((company.Floor - 1) % 4) switch
                {
                    1 => "低语墓园", 2 => "机巧遗都", 3 => "血月猎场", _ => "弥雾码头"
                };
                detail = $"{region} · 第 {company.Day} 天";
            }

            var panel = new MainMenuBoard();
            if (noticeFontAsset != null)
                panel.style.unityFontDefinition = FontDefinition.FromSDFFont(noticeFontAsset);
            bool resuming = AdventureFlow.HasSave || company.Day > 0;
            // Read the save's rule set before EventSelect builds its character and item catalogues.
            bool? savedRetro = company.Mode switch
            {
                CampaignMode.Retro => true,
                CampaignMode.Normal => false,
                _ => null
            };
            string RouteCaption() => !resuming ? "开始讨伐"
                : !savedRetro.HasValue || savedRetro == RetroMode.Enabled ? "继续讨伐"
                : savedRetro.Value ? "继续复古讨伐" : "继续正常讨伐";
            // Never resume a normal campaign with the retro item and event tables.
            // Keep the existing replace-save confirmation available in that case.
            var routeButton = RetroMode.Locked && savedRetro == false ? null :
                panel.AddOption(RouteCaption(), "open-route", "Ship", () =>
            {
                if (savedRetro.HasValue) RetroMode.ChooseFromMenu(savedRetro.Value);
                AdventureFlow.OpenRoute();
            }, detail);
            Button newRouteButton = null;
            if (resuming)
                newRouteButton = panel.AddOption("开始新讨伐", "new-route", "Map", ConfirmNewRoute);
            if (showEventSelection)
                panel.AddOption("事件选择", "open-events", "Scroll", AdventureFlow.OpenHub);
            var codexButton = panel.AddOption("图鉴", "open-codex", "Book");
            codexButton.clicked += () =>
            {
                panel.SetEnabled(false);
                CharacterCodexView.Open(root, () =>
                {
                    panel.SetEnabled(true);
                    codexButton.Focus();
                });
            };
            if (!RetroMode.Locked)
            {
                string ModeCaption() => RetroMode.Enabled ? "切换到正常模式" : "切换到复古模式";
                var switcher = panel.AddOption(ModeCaption(), "menu-switch-mode", "Scroll");
                switcher.clicked += () =>
                {
                    if (!panel.enabledInHierarchy || Loading) return;
                    RetroMode.ChooseFromMenu(!RetroMode.Enabled);
                    if (menuEncounter != null) menuEncounter.ForPlay();
                    UpdateCaption(switcher, ModeCaption());
                    UpdateCaption(routeButton, RouteCaption());
                };
            }
            var settingsButton = panel.AddOption("设置", "open-settings", "Cog");
            settingsButton.clicked += OpenSettings;
            var quitButton = panel.AddOption("退出游戏", "quit-game", "Compass");
            quitButton.clicked += () => ConfirmQuit(panel, quitButton);
            root.Add(panel);
            root.RegisterCallback<GeometryChangedEvent>(FitMenu);
            panel.RegisterCallback<DetachFromPanelEvent>(_ => root.UnregisterCallback<GeometryChangedEvent>(FitMenu));

            static void UpdateCaption(Button button, string caption)
            {
                button.text = caption;
                button.Q<Label>(button.name + "-caption").text = caption;
            }

            void FitMenu(GeometryChangedEvent evt)
            {
                float width = evt.newRect.width, height = evt.newRect.height;
                panel.Fit(width, height);
                float logoWidth = Mathf.Min(width * .79f, height * .96f);
                title.Fit(logoWidth);
                title.style.left = (width - logoWidth) / 2;
                title.style.top = height * (width < height ? .013f : .036f);
            }

            void OpenSettings()
            {
                panel.SetEnabled(false);
                new SettingsPanel(() =>
                {
                    panel.SetEnabled(true);
                    settingsButton.Focus();
                }).Show(root);
            }

            void ConfirmNewRoute()
            {
                panel.SetEnabled(false);
                VisualElement confirmation = null;
                confirmation = ContractPanel.Sheet("开始新讨伐", out var paper, CloseConfirmation);
                confirmation.name = "new-route-confirmation";
                paper.Add(ContractPanel.Text("开始新讨伐将替换当前讨伐进度，并重新选择两名初始队员。", 16));
                var error = ContractPanel.Text("", 14);
                error.name = "new-route-error";
                paper.Add(error);
                paper.Add(PrototypeStyle.Button("开始新讨伐", "confirm-new-route", () =>
                {
                    error.text = AdventureFlow.OpenNewRoute() ?? "";
                }, true));
                paper.Add(PrototypeStyle.Button("取消", "cancel-new-route", CloseConfirmation));
                root.Add(confirmation);
                confirmation.Q<Button>("cancel-new-route").Focus();

                void CloseConfirmation()
                {
                    confirmation.RemoveFromHierarchy();
                    panel.SetEnabled(true);
                    newRouteButton.Focus();
                }
            }
        }

        internal static void ConfirmQuit(VisualElement menu, Button source, PartyRun party = null)
        {
            if (menu.parent is not { } host || !menu.enabledInHierarchy) return;
            var progress = AdventureFlow.ProgressForQuit(party);
            var confirmation = ContractPanel.Sheet("退出游戏", out var paper);
            confirmation.name = "quit-game-confirmation";
            string message = progress == null ? "确定退出游戏吗？" : progress.HasTavernWager
                ? "退出前会保存本次进城进度和牌局。" : "退出后可从最近完成的节点继续讨伐。";
            var notice = ContractPanel.Text(message, 16);
            notice.name = "quit-game-notice";
            paper.Add(notice);
            var cancel = PrototypeStyle.Button("取消", "cancel-quit-game", Cancel);
            paper.Add(cancel);
            paper.Add(PrototypeStyle.Button(progress == null ? "确定退出" : "保存并退出游戏", "confirm-quit-game", Quit, true));
            confirmation.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                evt.StopPropagation();
                Cancel();
            });
            menu.SetEnabled(false);
            host.Add(confirmation);
            cancel.Focus();

            void Cancel()
            {
                confirmation.RemoveFromHierarchy();
                menu.SetEnabled(true);
                source.Focus();
            }

            void Quit()
            {
                if (progress != null && AdventureFlow.SaveForExit(progress) is { } error)
                {
                    notice.text = error;
                    return;
                }
                GameAudio.SaveVolumes();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.ExitPlaymode();
#else
                Application.Quit();
#endif
            }
        }

        private static Vertex ShadeVertex(float x, float y, Color32 tint) =>
            new() { position = new Vector3(x, y, Vertex.nearZ), tint = tint };

        private static VisualElement MenuVignette()
        {
            var vignette = new VisualElement { name = "main-menu-vignette", pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(vignette);
            vignette.generateVisualContent += context =>
            {
                float width = vignette.layout.width, height = vignette.layout.height;
                var clear = new Color32(6, 9, 15, 0);
                var mesh = context.Allocate(8, 12);
                mesh.SetAllVertices(new[]
                {
                    ShadeVertex(0, 0, new Color32(6, 9, 15, 150)), ShadeVertex(width, 0, new Color32(6, 9, 15, 150)),
                    ShadeVertex(0, height * .2f, clear), ShadeVertex(width, height * .2f, clear),
                    ShadeVertex(0, height * .86f, clear), ShadeVertex(width, height * .86f, clear),
                    ShadeVertex(0, height, new Color32(6, 9, 15, 175)), ShadeVertex(width, height, new Color32(6, 9, 15, 175))
                });
                mesh.SetAllIndices(new ushort[] { 0, 1, 2, 1, 3, 2, 4, 5, 6, 5, 7, 6 });
            };
            return vignette;
        }

        private void ShowReturnButton()
        {
            root.pickingMode = PickingMode.Ignore;

            var button = ReturnButton();
            button.style.position = Position.Absolute;
            button.style.top = 16;
            button.style.right = 22;
            button.style.width = 120;
            button.style.minHeight = 36;
            root.Add(button);
        }
    }
}
