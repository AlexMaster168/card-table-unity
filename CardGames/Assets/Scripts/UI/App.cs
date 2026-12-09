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
    public enum GameKind { DurakPodkidnoy, DurakPerevodnoy, Rainbow, Eights, Elevens }

    public class GameSettings
    {
        public GameKind Kind = GameKind.DurakPodkidnoy;
        public int Bots = 2;
        public int LevelIndex = 1; // 0 лёгкий, 1 средний, 2 сложный, 3 микс
        /// <summary>Проездные в переводном дураке.</summary>
        public bool Proezdnye = true;

        public BotLevel LevelFor(int botIndex) =>
            LevelIndex == 3 ? (BotLevel)(botIndex % 3) : (BotLevel)LevelIndex;
    }

    /// <summary>Точка входа: строит Canvas, меню и запускает столы. Работает в любой сцене.</summary>
    public class App : MonoBehaviour
    {
        public static App Instance { get; private set; }
        /// <summary>Только для автоскриншотов: за человека ходит бот.</summary>
        public static bool DebugAutoHuman;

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
            UIKit.TextAt(r, "дурак подкидной и переводной · радуга · восьмёрки · пасьянс «Одиннадцать»", 30,
                new Color(0.85f, 0.95f, 0.9f), new Vector2(0, 310), new Vector2(1400, 50));

            UIKit.Box(r, new Vector2(0, -10), new Vector2(1320, 560), new Color(0, 0, 0, 0.3f));

            Row(r, "Игра", 205, new[] { "Подкидной", "Переводной", "Радуга", "Восьмёрки", "Одиннадцать" }, (int)Settings.Kind,
                i => Settings.Kind = (GameKind)i);
            if (Settings.Kind == GameKind.Elevens)
            {
                UIKit.TextAt(r, "Пасьянс — без соперников, играете сами с колодой", 30, new Color(0.85f, 0.95f, 0.9f),
                    new Vector2(0, 40), new Vector2(1200, 60));
            }
            else
            {
                Row(r, "Соперники", 95, new[] { "1 бот", "2 бота", "3 бота" }, Settings.Bots - 1,
                    i => Settings.Bots = i + 1);
                Row(r, "Сложность", -15, new[] { "Лёгкий", "Средний", "Сложный", "Микс" }, Settings.LevelIndex,
                    i => Settings.LevelIndex = i);
            }
            bool perevod = Settings.Kind == GameKind.DurakPerevodnoy;
            if (perevod)
                Row(r, "Проездные", -125, new[] { "Без проездных", "С проездными" }, Settings.Proezdnye ? 1 : 0,
                    i => Settings.Proezdnye = i == 1);

            UIKit.TextAt(r, Description(Settings.Kind, Settings.Proezdnye), 24, new Color(0.9f, 0.93f, 0.95f),
                new Vector2(0, perevod ? -228 : -175), new Vector2(1220, perevod ? 120 : 150));

            UIKit.TextAt(r, ScoreBook.StatsLine(Settings.Kind), 24, new Color(0.75f, 0.85f, 0.8f),
                new Vector2(-60, -480), new Vector2(1000, 40));
            if (ScoreBook.Stats(Settings.Kind).played > 0)
                UIKit.Button(r, "сбросить", new Vector2(540, -480), new Vector2(150, 44), UIKit.BtnGray, () =>
                {
                    ScoreBook.ResetStats(Settings.Kind);
                    ScoreBook.ResetMatch();
                    ShowMenu();
                }, 20);

            UIKit.Button(r, "Играть", new Vector2(0, -385), new Vector2(380, 100), UIKit.BtnGreen, StartGame, 44);
        }

        void Row(Transform r, string label, float y, string[] options, int selected, Action<int> set)
        {
            // панель 1320 (x от -660 до 660): подпись слева, кнопки в зоне [-300; 620]
            const float left = -300f, right = 620f, gap = 14f;
            UIKit.TextAt(r, label, 34, Color.white, new Vector2(-470, y), new Vector2(300, 70), TextAnchor.MiddleRight, FontStyle.Bold);
            float width = (right - left - gap * (options.Length - 1)) / options.Length;
            int font = options.Length >= 5 ? 24 : 30;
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
                    }, font);
            }
        }

        static string Description(GameKind k, bool proezdnye)
        {
            switch (k)
            {
                case GameKind.DurakPodkidnoy:
                    return "Колода 36 карт, по 6 на руки. Отбивайся старшей картой той же масти или козырем. " +
                           "Подкидывать можно карты тех же рангов, что уже на столе. Кто остался с картами — дурак. " +
                           "Вышел последним ходом на шестёрке — дураку погоны (+1 к счёту за погон).";
                case GameKind.DurakPerevodnoy:
                    return "Как подкидной, но защищающийся может перевести атаку дальше, положив карту того же ранга, " +
                           "пока ни одна карта не отбита. Переводить можно, если у следующего хватает карт. Шестёрка последней — погоны." +
                           (proezdnye ? " Проездной: козырь того же ранга можно просто показать — перевод, а карта остаётся у вас." : "");
                case GameKind.Rainbow:
                    return "Своя цветная колода: 5 цветов, числа 1–9, Пропуск, Разворот, +2 (копится), Дубль (ходишь ещё раз), " +
                           "джокеры «Радуга» (заказ цвета) и «Буря» (всем соперникам по карте). Клади тот же цвет или значение. " +
                           "Осталось две карты — не забудь нажать «Последняя!», иначе штраф +2. " +
                           "Играем до последнего: вышедшие занимают места, очки по местам.";
                case GameKind.Elevens:
                    return "Пасьянс на 52 карты. На столе 9 открытых карт: убирайте пары с суммой 11 " +
                           "(туз = 1: Т+10, 2+9, 3+8, 4+7, 5+6) и тройки валет + дама + король. " +
                           "Пустые места закрываются картами из колоды. Убрали все 52 — пасьянс сошёлся.";
                default:
                    return "Сбрасывалка на 52 карты, по 7 на руки. Клади карту той же масти или ранга. " +
                           "8 — заказ масти, 2 — следующий берёт две (двойки складываются), Т — пропуск хода, " +
                           "Д — смена направления. Кто первый избавился от карт — победил.";
            }
        }

        void LoadSettings()
        {
            Settings.Kind = (GameKind)Mathf.Clamp(PlayerPrefs.GetInt("kind", 0), 0, 4);
            Settings.Bots = Mathf.Clamp(PlayerPrefs.GetInt("bots", 2), 1, 3);
            Settings.LevelIndex = Mathf.Clamp(PlayerPrefs.GetInt("level", 1), 0, 3);
            Settings.Proezdnye = PlayerPrefs.GetInt("proezd", 1) == 1;
        }

        void SaveSettings()
        {
            PlayerPrefs.SetInt("kind", (int)Settings.Kind);
            PlayerPrefs.SetInt("bots", Settings.Bots);
            PlayerPrefs.SetInt("level", Settings.LevelIndex);
            PlayerPrefs.SetInt("proezd", Settings.Proezdnye ? 1 : 0);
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
                case GameKind.Elevens:
                    currentTable.AddComponent<ElevensTable>().Init(this, Settings, screenRoot);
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
            Settings.Kind = GameKind.DurakPerevodnoy; Settings.Proezdnye = true;
            ShowMenu();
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

            Settings.Kind = GameKind.Elevens;
            StartGame();
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "9_elevens.png"));
            yield return new WaitForSeconds(0.5f);

            // целые партии: за человека играет бот, время ускорено — проверяем конец игры и счёт
            DebugAutoHuman = true;
            Time.timeScale = 12f;
            Settings.Kind = GameKind.Rainbow; Settings.Bots = 3;
            for (int round = 0; round < 2; round++)
            {
                StartGame();
                yield return WaitGameOver();
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "7_rainbow_result.png"));
            yield return new WaitForSecondsRealtime(0.5f);

            Settings.Kind = GameKind.DurakPerevodnoy; Settings.Bots = 2;
            StartGame();
            yield return WaitGameOver();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "8_durak_result.png"));
            yield return new WaitForSecondsRealtime(0.5f);
            Time.timeScale = 1f;
            DebugAutoHuman = false;

            Settings.Kind = GameKind.Rainbow;
            ShowMenu();
            yield return new WaitForSeconds(0.5f);
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, "6_menu_rainbow.png"));
            yield return new WaitForSeconds(1f);
            Application.Quit();
        }

        /// <summary>Ждём оверлей конца игры (максимум 3 минуты реального времени).</summary>
        IEnumerator WaitGameOver()
        {
            yield return null; // старый стол уничтожается в конце кадра
            yield return null;
            float until = Time.realtimeSinceStartup + 180f;
            while (Time.realtimeSinceStartup < until && GameObject.Find("GameOverVeil") == null)
                yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
        }
    }
}
