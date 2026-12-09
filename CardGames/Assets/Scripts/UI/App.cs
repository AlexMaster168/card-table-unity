using System;
using System.Collections;
using System.IO;
using CardGames.Audio;
using CardGames.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CardGames.UI
{
    // порядок = порядок кнопок в меню
    public enum GameKind { DurakPodkidnoy, DurakPerevodnoy, Rainbow, Eights }

    public class GameSettings
    {
        public GameKind Kind = GameKind.DurakPodkidnoy;
        public int Bots = 2;
        public int LevelIndex = 1; // 0 лёгкий, 1 средний, 2 сложный, 3 микс

        public BotLevel LevelFor(int botIndex) =>
            LevelIndex == 3 ? (BotLevel)(botIndex % 3) : (BotLevel)LevelIndex;
    }

    /// <summary>Точка входа: строит Canvas, меню и запускает столы. Работает в любой сцене.</summary>
    public class App : MonoBehaviour
    {
        public static App Instance { get; private set; }

        public readonly GameSettings Settings = new GameSettings();
        RectTransform screenRoot, topBar;
        GameObject currentTable;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<App>() == null)
                new GameObject("CardGamesApp").AddComponent<App>();
        }

        void Awake()
        {
            if (Instance && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            Application.targetFrameRate = 60;
            LoadSettings();
            EnsureCamera();
            EnsureEventSystem();
            BuildCanvas();
            SoundManager.Create(gameObject);
            ShowMenu();

            string shotDir = GetArg("-autoshot");
            if (shotDir != null) StartCoroutine(AutoShots(shotDir));
        }

        // ---------- инфраструктура ----------

        static void EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            else if (!FindAnyObjectByType<AudioListener>())
            {
                cam.gameObject.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.2f, 0.13f);
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>()) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        void BuildCanvas()
        {
            var cgo = new GameObject("Canvas", typeof(RectTransform));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            // Expand: вся область 1920x1080 всегда помещается в окно при любом соотношении сторон
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            cgo.AddComponent<GraphicRaycaster>();

            var bg = UIKit.Image(cgo.transform, "Felt", Color.white, false);
            bg.sprite = UIKit.RadialGradient(new Color(0.11f, 0.45f, 0.28f), new Color(0.03f, 0.17f, 0.11f));
            UIKit.Stretch(bg.rectTransform);
            bg.raycastTarget = false;

            screenRoot = UIKit.NewRect("Screen", cgo.transform);
            UIKit.Stretch(screenRoot);
            topBar = UIKit.NewRect("TopBar", cgo.transform);
            UIKit.Stretch(topBar);
            DrawTopBar();
        }

        void DrawTopBar()
        {
            UIKit.Clear(topBar);
            UIKit.Button(topBar, SoundManager.MusicOn ? "♪ Музыка" : "♪ выкл", new Vector2(675, 505), new Vector2(190, 54),
                SoundManager.MusicOn ? UIKit.Btn : UIKit.BtnGray, () =>
                {
                    SoundManager.MusicOn = !SoundManager.MusicOn;
                    DrawTopBar();
                }, 24);
            UIKit.Button(topBar, SoundManager.SfxOn ? "Звуки" : "Звуки выкл", new Vector2(870, 505), new Vector2(150, 54),
                SoundManager.SfxOn ? UIKit.Btn : UIKit.BtnGray, () =>
                {
                    SoundManager.SfxOn = !SoundManager.SfxOn;
                    DrawTopBar();
                }, 22);
        }

        void ClearScreen()
        {
            if (currentTable) Destroy(currentTable);
            currentTable = null;
            UIKit.Clear(screenRoot);
        }

        // ---------- меню ----------

        public void ShowMenu()
        {
            ClearScreen();
            SoundManager.PlayMusic(false);
            var r = screenRoot;

            UIKit.TextAt(r, "Карточный стол", 92, UIKit.Gold, new Vector2(0, 390), new Vector2(1400, 120),
                TextAnchor.MiddleCenter, FontStyle.Bold).gameObject.AddComponent<Shadow>().effectDistance = new Vector2(3, -4);
            UIKit.TextAt(r, "дурак подкидной и переводной · радуга · восьмёрки · игра против ботов", 30,
                new Color(0.85f, 0.95f, 0.9f), new Vector2(0, 310), new Vector2(1400, 50));

            UIKit.Box(r, new Vector2(0, -10), new Vector2(1320, 560), new Color(0, 0, 0, 0.3f));

            Row(r, "Игра", 190, new[] { "Подкидной", "Переводной", "Радуга", "Восьмёрки" }, (int)Settings.Kind,
                i => Settings.Kind = (GameKind)i);
            Row(r, "Соперники", 70, new[] { "1 бот", "2 бота", "3 бота" }, Settings.Bots - 1,
                i => Settings.Bots = i + 1);
            Row(r, "Сложность", -50, new[] { "Лёгкий", "Средний", "Сложный", "Микс" }, Settings.LevelIndex,
                i => Settings.LevelIndex = i);

            UIKit.TextAt(r, Description(Settings.Kind), 25, new Color(0.9f, 0.93f, 0.95f),
                new Vector2(0, -185), new Vector2(1200, 120));

            UIKit.Button(r, "Играть", new Vector2(0, -385), new Vector2(380, 100), UIKit.BtnGreen, StartGame, 44);
        }

        void Row(Transform r, string label, float y, string[] options, int selected, Action<int> set)
        {
            // панель 1320 (x от -660 до 660): подпись слева, кнопки в зоне [-300; 620]
            const float left = -300f, right = 620f, gap = 14f;
            UIKit.TextAt(r, label, 34, Color.white, new Vector2(-470, y), new Vector2(300, 70), TextAnchor.MiddleRight, FontStyle.Bold);
            float width = (right - left - gap * (options.Length - 1)) / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                bool sel = i == selected;
                UIKit.Button(r, options[i], new Vector2(left + width / 2f + i * (width + gap), y), new Vector2(width, 78),
                    sel ? new Color(0.85f, 0.6f, 0.15f) : UIKit.BtnGray, () =>
                    {
                        set(idx);
                        SaveSettings();
                        ShowMenu();
                    }, 30);
            }
        }

        static string Description(GameKind k)
        {
            switch (k)
            {
                case GameKind.DurakPodkidnoy:
                    return "Колода 36 карт, по 6 на руки. Отбивайся старшей картой той же масти или козырем. " +
                           "Подкидывать можно карты тех же рангов, что уже на столе. Кто остался с картами — дурак.";
                case GameKind.DurakPerevodnoy:
                    return "Как подкидной, но защищающийся может перевести атаку дальше, положив карту того же ранга, " +
                           "пока ни одна карта не отбита. Переводить можно, если у следующего хватает карт.";
                case GameKind.Rainbow:
                    return "Своя цветная колода: 5 цветов, числа 1–9, Пропуск, Разворот, +2 (копится), Дубль (ходишь ещё раз), " +
                           "джокеры «Радуга» (заказ цвета) и «Буря» (всем соперникам по карте). Клади тот же цвет или значение. " +
                           "Осталось две карты — не забудь нажать «Последняя!», иначе штраф +2.";
                default:
                    return "Сбрасывалка на 52 карты, по 7 на руки. Клади карту той же масти или ранга. " +
                           "8 — заказ масти, 2 — следующий берёт две (двойки складываются), Т — пропуск хода, " +
                           "Д — смена направления. Кто первый избавился от карт — победил.";
            }
        }

        void LoadSettings()
        {
            Settings.Kind = (GameKind)Mathf.Clamp(PlayerPrefs.GetInt("kind", 0), 0, 3);
            Settings.Bots = Mathf.Clamp(PlayerPrefs.GetInt("bots", 2), 1, 3);
            Settings.LevelIndex = Mathf.Clamp(PlayerPrefs.GetInt("level", 1), 0, 3);
        }

        void SaveSettings()
        {
            PlayerPrefs.SetInt("kind", (int)Settings.Kind);
            PlayerPrefs.SetInt("bots", Settings.Bots);
            PlayerPrefs.SetInt("level", Settings.LevelIndex);
        }

        // ---------- запуск игры ----------

        public void StartGame()
        {
            ClearScreen();
            SoundManager.PlayMusic(true);
            currentTable = new GameObject(Settings.Kind + "Table");
            currentTable.transform.SetParent(transform, false);
            switch (Settings.Kind)
            {
                case GameKind.Eights:
                    currentTable.AddComponent<EightsTable>().Init(this, Settings, screenRoot);
                    break;
                case GameKind.Rainbow:
                    currentTable.AddComponent<RainbowTable>().Init(this, Settings, screenRoot);
                    break;
                default:
                    currentTable.AddComponent<DurakTable>().Init(this, Settings, screenRoot);
                    break;
            }
        }

        // ---------- автоскриншоты для проверки сборки: CardGames.exe -autoshot <папка> ----------

        static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        IEnumerator AutoShots(string dir)
        {
            Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "1_menu.png"));
            yield return new WaitForSeconds(0.5f);

            Settings.Kind = GameKind.DurakPerevodnoy; Settings.Bots = 3; Settings.LevelIndex = 3;
            StartGame();
            yield return new WaitForSeconds(6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "2_durak.png"));
            yield return new WaitForSeconds(0.5f);

            Settings.Kind = GameKind.Eights; Settings.Bots = 3;
            StartGame();
            yield return new WaitForSeconds(6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "3_eights.png"));
            yield return new WaitForSeconds(0.5f);

            Settings.Kind = GameKind.Rainbow; Settings.Bots = 3;
            StartGame();
            yield return new WaitForSeconds(6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "4_rainbow.png"));
            yield return new WaitForSeconds(0.5f);

            // выбор цвета для джокера (если он есть на руке)
            var rt = currentTable ? currentTable.GetComponent<RainbowTable>() : null;
            if (rt != null && rt.DebugOpenColorPicker())
            {
                yield return new WaitForSeconds(0.5f);
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "5_rainbow_picker.png"));
                yield return new WaitForSeconds(0.5f);
            }

            ShowMenu();
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "6_menu_rainbow.png"));
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }
    }
}
