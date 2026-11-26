using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // Runs one level: fixed-step RivetSim, visuals built from the Blender prop kit, the darkness lighting,
    // follow camera and a temporary IMGUI HUD. Drop this on an empty GameObject; everything else is built at runtime.
    public class RivetGame : MonoBehaviour, IEditorHost
    {
        const float W = 960, H = 540;

        [SerializeField] int levelIndex = 0;
        [Tooltip("Assets/Art/Models/Rivet.fbx: needs child meshes Rivet_Body (rolls) and Rivet_Core (stays facing the camera). Falls back to primitives if empty.")]
        [SerializeField] GameObject rivetModel;
        [Tooltip("Assets/Art/Models/Props.fbx from Tools/Blender/build_props.py. Missing props fall back to primitives.")]
        [SerializeField] GameObject propsModel;
        [Tooltip("Tileable concrete albedo (Assets/Art/Textures/Concrete.png).")]
        [SerializeField] Texture2D concreteTexture;
        [Tooltip("Display face: Assets/Art/Fonts/StardosStencil-Bold.ttf")]
        [SerializeField] Font displayFont;
        [Tooltip("Body face: Assets/Art/Fonts/SpecialElite-Regular.ttf")]
        [SerializeField] Font bodyFont;

        RivetSim sim;
        PropKit kit;
        float acc, prevX, prevY;
        float camX = -100, camY, shake, fade;

        Camera cam;
        Transform rivetRoot, rivetBody, rivetCore;
        Light rivetLight, exitLight;
        Material coreMat, exitFieldMat, exitEmitMat, antennaMat;

        // Rivet's eye and antenna light share one colour that shows his emotional state (design spec 2, "Eye color as
        // an emotional state indicator"): blue is the default (innocence, new beginnings); green is purpose and an
        // understanding of the mission (he turns green as he beams out through an exit); red is aggression, for the
        // physical enemies of the later Devastation street levels (not used in Act 1 yet). Add new states here.
        public static readonly Color EyeBlue = new(0.3f, 0.72f, 1f), EyeBeacon = new(0.12f, 1f, 0.35f), EyeRed = new(1f, 0.23f, 0.18f);
        // Red (aggression) through the Watcher's fight, from the descent's insert until it is destroyed (cutscene review)
        Color EyeColor() => EyeFor(watcherFx && watcherFx.Descending ? watcherFx.descentT : -1, sim.exiting > 0 || flareT > 0, Threatened() || sim.hurtT > 0);
        // descentT < 0 when the Watcher isn't coming down; threatened includes the Watcher's fight (Watcher.Fighting)
        public static Color EyeFor(float descentT, bool purpose, bool threatened) =>
            descentT >= 0 && descentT < WatcherVisuals.RedAt ? EyeBlue : purpose ? EyeBeacon : threatened ? EyeRed : EyeBlue;

        // red (aggression) while Scampers are on him or coming for him nearby, a sentry has seen him or The Watcher fights
        bool Threatened()
        {
            if (sim.Clinging > 0 || sim.SentrySeesRivet || (sim.watcher != null && sim.watcher.Fighting)) return true;
            foreach (var s in sim.scampers) if (s.Alert && Mathf.Abs(s.x - sim.x) < 420) return true;
            return false;
        }
        float flareT;                     // eye flares purpose-green for a moment when a power comes online
        int deathsSeen; Vector2 deathAt;  // where Rivet was lost (the sim respawns him in the same step)
        readonly HashSet<RivetSim.Catwalk> collapsedFx = new();
        readonly List<GameObject> orbObjs = new();
        readonly List<(Transform t, Vector3 offset)> orbGlows = new();   // each orb's light, kept upright beside it
        readonly List<(Material glass, Light light)> checkpointObjs = new();
        TMPro.TextMeshPro bayPlate;
        BayMeter bayMeter;
        GameObject levelRoot;

        Material concreteMat, rubbleMat, paintMat, crateMat, steelMat, darkSteelMat, orbMat, amberMat, amberOffMat;
        Material rustMat, catwalkMat, acidMat, beaconMat, beaconRedMat, barrelMat, chainMat, hookMat, magnetMat;

        readonly List<(Transform t, RivetSim.Catwalk cw)> catwalkObjs = new();
        readonly List<(Transform t, RivetSim.Lift lift, Renderer beacon, Light light, Transform cableL, Transform cableR)> liftObjs = new();
        LevelEffects fx;
        PowerVisuals powerFx;
        LoaderVisuals loaderFx;
        FlingerVisuals flingerFx;
        ScamperVisuals scamperFx;
        CityVisuals cityFx;
        DeepStorageVisuals vaultFx;
        SentryVisuals sentryFx;
        WatcherVisuals watcherFx;
        GameObject signsRoot;
        float liftRoofY;
        readonly List<(Transform pivot, RivetSim.Chain ch)> chainObjs = new();
        Transform magnetRing; Light magnetLight;

        static readonly Dictionary<string, Color> PowerColors = new()
        {
            ["jump"] = new Color(0.45f, 0.9f, 1f), ["magnet"] = new Color(0.65f, 0.5f, 1f), ["double"] = new Color(1f, 0.8f, 0.3f), ["glide"] = new Color(0.55f, 1f, 0.75f),
            ["slam"] = new Color(1f, 0.48f, 0.18f), ["hexagon"] = HexBayGreen, ["glide5"] = new Color(0.55f, 1f, 0.75f),
        };
        public static readonly Color HexBayGreen = new(0.3f, 1f, 0.45f);   // the HUD hexagons' green

        enum State { Title, Playing, Cleared, End, Cutscene, Editor, GameOver }
        int levelStartWallet;                         // what the wallet held when the level began (Restart level)
        readonly HashSet<RivetSim.Loader> wreckedLoaders = new();
        enum Mode { Story, Custom, Playtest, Sandbox }
        Mode mode = Mode.Story;
        int customIndex = -1;
        LevelStore store;
        LevelEditor editor;
        string levelLabel = "";
        State state;
        RivetUI ui;
        Cutscenes cutscenes;
        RivetAudio audioFx;
        public const string WalletKey = "rivet-orbs-v1", RooftopKey = "rivet-rooftop-seen";

        // `RIVET.exe -rivet-selftest-tutorial` (v0.13.4): plays Level 1 and Level 29 on an in-memory fresh profile, logs whether the power card opened in
        // this very build (Player.log), and quits. Used to check the pop-ups in a built player; it never runs without the argument.
        System.Collections.IEnumerator SelfTestTutorial()
        {
            NoSaveWrites = true;   // the self-test must never write a level start into the player's real progress
            yield return new WaitForSeconds(2);
            foreach (var (level, seen) in new[] { (0, ""), (28, "double,jump,magnet,move,slam") })
            {
                tutorial.UseMemoryOnly(seen);
                SelectLevel(level); Play();
                for (int k = 0; k < 6; k++)
                {
                    yield return new WaitForSeconds(0.5f);
                    Debug.Log($"RIVET selftest tick: level {levelIndex + 1} mode={mode} challenge={IsChallenge} on={TutorialsOn} queuedMove={tutorial.Queued("move")} seenMove={tutorial.Seen("move")} showing={tutorial.Showing} introRoll={introRollT:0.00} exiting={sim.exiting:0.00} infuse={sim.infuse:0.00} state={state} dt={Time.deltaTime:0.000}");
                }
                Debug.Log($"RIVET selftest tutorial: level {level + 1} seen [{seen}] -> showing={tutorial.Showing} open={tutorial.Open} timeScale={Time.timeScale} state={state}");
                tutorial.Close();
            }
            Application.Quit();
        }

        // `RIVET.exe -rivet-selftest-flow <folder>` (v0.13.5): the real first-run flow in a built, windowed player, driven through the game's own title
        // actions and a virtual keyboard: New Game, the intro (skipped with Esc), Level 1's Roll card (shot, then closed with Space), then each story
        // level from the title grid (Level 17 and Level 29) with the profile's own seen list. Screenshots and a log go to <folder>. It wipes the current
        // game (New Game does), so it only runs under a product name other than RIVET: an isolated profile (Builds/_Fresh is built as RIVETFresh).
        System.Collections.IEnumerator SelfTestFlow(string dir)
        {
            if (Application.productName == "RIVET") { Debug.LogError("RIVET selftest flow refused: it wipes the current game, and this is the real profile."); Application.Quit(); yield break; }
            System.IO.Directory.CreateDirectory(dir);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            System.Collections.IEnumerator Tap(UnityEngine.InputSystem.Key k)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(k));
                yield return null; yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;
            }
            System.Collections.IEnumerator Shot(string name)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                yield return null; yield return null;
            }
            System.Collections.IEnumerator WaitCard(string label, float limit)
            {
                float t = 0;
                while (!tutorial.Open && t < limit) { t += Time.unscaledDeltaTime; yield return null; }
                Debug.Log($"RIVET flow: {label}: card {(tutorial.Open ? tutorial.Showing : "NONE")} after {t:0.0} s (level {levelIndex + 1}, state {state}, timeScale {Time.timeScale})");
            }
            yield return new WaitForSeconds(2);
            Debug.Log($"RIVET flow: start; seen [{PlayerPrefs.GetString(PowerTutorial.PrefsKey, "")}] progress {PlayerPrefs.GetInt(SaveSlots.ProgressKey, -1)} product {Application.productName}");
            // 1. the title, New Game, the intro skipped, Level 1
            yield return Shot("1_title");
            NewGame();
            float w = 0; while (state != State.Cutscene && w < 5) { w += Time.unscaledDeltaTime; yield return null; }
            yield return new WaitForSeconds(3);
            yield return Shot("2_intro");
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            w = 0; while (state != State.Playing && w < 10) { w += Time.unscaledDeltaTime; yield return null; }
            Debug.Log($"RIVET flow: intro skipped, state {state}, level {levelIndex + 1}, queuedMove {tutorial.Queued("move")}");
            yield return WaitCard("New Game, Level 1", 6);
            yield return new WaitForSeconds(1);
            yield return Shot("3_level1_card");
            Debug.Log($"RIVET flow: card still open after a second: {tutorial.Open}");
            yield return Tap(UnityEngine.InputSystem.Key.Space);
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"RIVET flow: after Space the card is {(tutorial.Open ? "STILL OPEN" : "closed")}; seen [{PlayerPrefs.GetString(PowerTutorial.PrefsKey, "")}]");
            yield return Shot("4_level1_play");
            // 2. levels from the title's grid, with the stored seen list (the registry's, in this isolated profile)
            foreach (var lv in new[] { 16, 28 })
            {
                GoTitle(); yield return new WaitForSeconds(1);
                tutorial.UseMemoryOnly(lv == 16 ? "double,jump,magnet,move,slam" : "double,jump,magnet,move,slam");
                SelectLevel(lv); Play();
                int n = 0;
                while (n < 3)
                {
                    yield return WaitCard($"title grid, Level {lv + 1}", 4);
                    if (!tutorial.Open) break;
                    yield return new WaitForSeconds(1);
                    yield return Shot($"5_level{lv + 1}_card{n + 1}_{tutorial.Showing}");
                    yield return Tap(UnityEngine.InputSystem.Key.Space);
                    yield return new WaitForSeconds(0.3f);
                    n++;
                }
            }
            Debug.Log("RIVET flow: done");
            Application.Quit();
        }

        // `RIVET.exe -rivet-selftest-intro <folder>` (v0.13.7): plays the intro in the built player, jumps its clock to the close-up (15.6 s and 17.4 s), lets time crawl and
        // saves a screenshot of each, so the shot Matt sees can be checked in a build, not only in the Editor. Writes nothing to the save.
        System.Collections.IEnumerator SelfTestIntro(string dir)
        {
            NoSaveWrites = true;
            System.IO.Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(2);
            var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            PlayCutscene(Cutscenes.Scene.Intro, () => { });
            yield return new WaitForSeconds(1);
            foreach (var at in new[] { 15.6f, 17.4f })
            {
                typeof(Cutscenes).GetField("prevIntroT", f).SetValue(cutscenes, at - 0.02f);
                typeof(Cutscenes).GetField("introT", f).SetValue(cutscenes, at - 0.01f);
                Time.timeScale = 0.02f;
                yield return new WaitForSecondsRealtime(1.5f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"intro_{at:0.0}.png"));
                yield return new WaitForSecondsRealtime(0.5f);
                Debug.Log($"RIVET intro selftest: shot at {at:0.0} s, studs hidden: {cutscenes != null}");
            }
            Time.timeScale = 1;
            Application.Quit();
        }

        // A stray Time.timeScale (a capture script once saved 0 into the project's TimeManager and a build shipped with it: the sim, the fade and the card
        // timers never ran) can never stop the game again: it is set to 1 as the game starts and as every level starts.
        public static void ResetTimeScale() => Time.timeScale = 1f;

        // Capture and test scripts set this so starting a level in the Editor never overwrites the player's saved progress (it is the same registry key as the build's).
        public static bool NoSaveWrites;

        void Start()
        {
            ResetTimeScale();
            var args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-rivet-selftest-tutorial") >= 0) StartCoroutine(SelfTestTutorial());
            int introArg = System.Array.IndexOf(args, "-rivet-selftest-intro");
            if (introArg >= 0 && introArg + 1 < args.Length) StartCoroutine(SelfTestIntro(args[introArg + 1]));
            int flowArg = System.Array.IndexOf(args, "-rivet-selftest-flow");
            if (flowArg >= 0 && flowArg + 1 < args.Length) StartCoroutine(SelfTestFlow(args[flowArg + 1]));
            kit = new PropKit(propsModel);
            audioFx = RivetAudio.Create(transform);
            MakeMaterials();
            RivetUI.SetFonts(displayFont, bodyFont);
            ui = RivetUI.Create(transform, Levels.Count, i => Levels.Get(i).name);
            records = new ChallengeRecords();
            cui = ChallengeScreens.Create(transform);
            tutorial = PowerTutorial.Create(ui);
            cui.Audio = audioFx;
            cui.Pick += StartChallenge;
            cui.Back += GoTitle;
            cui.Retry += () => StartChallenge(challengeIndex);
            cui.ToList += ShowChallengeList;
            cui.ToTitle += GoTitle;
            cui.InitialsSaved += s => { records.AddToBoard(sim.level.id, s, pendingTime); cui.ShowBoard(records.Board(sim.level.id), s, pendingTime); };
            cui.InitialsSkipped += () => cui.ShowBoard(records.Board(sim.level.id), null, 0);
            ui.StartGame += NewGame;
            ui.ChallengeMode += ShowChallengeList;
            ui.Sandbox += PlaySandbox;
            store = new LevelStore();
            editor = LevelEditor.Create(transform, this, store);
            editor.PlayCustom += PlayCustomLevel;
            editor.Back += GoTitle;
            ui.EditMode += () => { state = State.Editor; ui.HideAll(); editor.ShowPicker(); };
            ui.CustomLevels += () => { state = State.Editor; ui.HideAll(); editor.ShowCustomList(); };
            ui.MuteClicked += ToggleMute;
            ui.SetMuted(audioFx.Muted);
            ui.Rooftop += () => PlayCutscene(Cutscenes.Scene.Rooftop, GoTitle);
            ui.SelectLevel += i => { SelectLevel(i); Play(); };
            ui.Next += AdvanceFromCleared;
            ui.Title += GoTitle;
            ui.ResumeCheckpoint += ResumeFromCheckpoint;
            ui.RestartLevel += RestartLevel;
            GoTitle();
        }

        // Title screen: Level 1 sits behind the menu as a backdrop, not simulated.
        void GoTitle()
        {
            SaveWalletIfPlaying();
            cui?.HideAll();
            mode = Mode.Story;
            if (editor && editor.Active) editor.Leave();
            ui.SetCustomAvailable(store != null && store.Custom.Count > 0);
            LoadLevel(0, SavedWallet());
            state = State.Title;
            ui.SetRooftopAvailable(PlayerPrefs.GetInt(RooftopKey, 0) == 1);
            WireSaveSlots();
            ui.ShowTitle();
        }

        // "Start the game" wipes the previous game (Matt, 2026-11-04: a clean save state: wallet, power cards seen,
        // RIVET's first sight of the eye, the rooftop unlock; the save slots stay), plays the intro, then begins Level 1.
        void NewGame()
        {
            SaveSlots.WipeCurrent();
            tutorial.Reload();
            ui.SetRooftopAvailable(false);
            SaveWallet(0);
            PlayCutscene(Cutscenes.Scene.Intro, () =>
            {
                LoadLevel(0, 0);
                // he starts where the intro left him, just past the dead cradle under the sparking cable, and the player
                // has control at once (Matt: no scripted roll); the letterbox slides away
                sim.x = IntroLandX; prevX = sim.x;
                Play();
                if (!cutscenes.Skipped) cutscenes.HoldBarsThenSlideOut(0.8f);
            });
        }

        // A cutscene's last beat played in the level: the letterbox stays up while he rolls right, then control passes over.
        void BeginScriptedRoll()
        {
            introRollT = TeleRollLength + RollAnticipation;
            ui.HideAll();
            cutscenes.HoldBarsThenSlideOut(TeleRollLength + RollAnticipation);
        }

        // before he rolls, 0.2 s of anticipation: his core leans right and his body rocks back 5 degrees (intro review)
        // The teleporter's hand-off into Level 6 rolls him right for TeleRollLength, then he coasts to a stop by the
        // RAMP, THEN JUMP sign (about x 670). It was 2.9 s (tuned for the old Level 1 roll-out), which carried him up the
        // Loading Floor's first ramp and into the trench before the player had control (v0.9.7 fix; ArrivalTests).
        const float IntroLandX = 250;
        public const float TeleRollLength = 1.4f, RollAnticipation = 0.2f;
        const float DropInHeight = 140, DropInSpeed = 340, DropInRoll = 0.9f;   // Level 17 after the rooftop (px, px/s, s)
        float introRollT;
        float Anticipation => introRollT > TeleRollLength ? Mathf.Sin((1 - (introRollT - TeleRollLength) / RollAnticipation) * Mathf.PI) : 0;

        void PlayCutscene(Cutscenes.Scene which, System.Action then)
        {
            if (!cutscenes) cutscenes = Cutscenes.Create(transform, cam, kit, rivetModel, audioFx);
            audioFx.SetHum(false, 0, false);
            state = State.Cutscene;
            ui.HideAll();
            foreach (Transform c in cam.transform) if (c.name == "Sky Gradient") Destroy(c.gameObject);   // the level's sky would cover the cutscene sets (every one: a level loaded the same frame leaves two)
            fade = 0; ui.Fade = 0;
            cutscenes.Play(which, then);
        }

        void Play()
        {
            ResetTimeScale();
            if (mode == Mode.Story && !IsChallenge && !NoSaveWrites) SaveSlots.SetProgress(levelIndex, levelStartWallet, levelStartHealth, sim.HexMax);   // where a saved game resumes
            state = State.Playing;
            fade = 1;
            ui.ShowGame();
            ui.Banner(sim.level.name.ToUpper(), levelLabel, 3f);
            descentPlayed = false;
            QueueLevelTutorials();
        }

        // Power tutorial pop-ups (PowerTutorial): only in the story. How to roll as play first begins in Level 1, and
        // at every level start each power he owns whose card hasn't shown (the Static Burst as Act Three begins: no bay
        // grants it; a bay's card he reached the exit before seeing). Each power from a bay is queued when the bay
        // finishes charging him (SkillUnlocked).
        PowerTutorial tutorial;
        bool TutorialsOn => mode == Mode.Story && !IsChallenge;

        void QueueLevelTutorials() => tutorial.QueueLevel(TutorialsOn, levelIndex, sim);

        // The Watcher's descent (Matt; cutscene production review): when Rivet reaches the first blast shield the game cuts
        // to an in-engine scene of it coming down out of the dark, then cuts back to play. The sim waits; Jump or Esc skips.
        //  0.0-0.4 close on Rivet at the shield: a sound from above and his face tilts up
        //  0.4-0.8 the camera rises from his eye line past chains and the winch gear to its lenses glinting far above
        //  0.8-2.6 low from the floor: it lowers on its cables, backlit, a silhouette before the detail comes up
        //  2.6-3.8 closer from below: the jolt and bounce; the tentacles uncoil, outer pair first, whipping out
        //  3.8-5.0 on the eye: the lenses snap on, the iris twitches twice, snaps open and locks onto him
        //  4.85-6.35 an insert of Rivet (Matt, 2026-11-04: his reaction): wide-eyed, he recoils and trembles as it looks at
        //          him; at 5.75 his lids narrow and his eye goes red, the antenna with it, and he leans in
        //  6.35-7.15 back in the play frame, one heavy shake; the fight begins (the boss theme)
        bool descentPlayed;
        float descentFov, descentPitch, descentLids;

        void StartDescent()
        {
            if (!watcherFx || descentPlayed) { if (watcherFx) watcherFx.hidden = false; return; }
            descentPlayed = true;
            watcherFx.descentT = 0; descentFov = cam.fieldOfView;
            ui.HideAll();
            audioFx.Play("descentRumble");
        }

        bool UpdateDescent(bool skip)
        {
            if (!watcherFx || !watcherFx.Descending) return false;
            float prev = watcherFx.descentT;
            float t = watcherFx.descentT += Time.deltaTime;
            bool At(float when) => prev < when && t >= when;
            var me = rivetRoot ? rivetRoot.position : RivetSpace.ToWorld(sim.x, sim.y);   // where he's drawn
            watcherFx.RivetWorld = me;
            if (skip || t >= WatcherVisuals.DescentLength)
            {
                watcherFx.descentT = -1; watcherFx.hidden = false;
                descentPitch = descentLids = 0;
                cam.fieldOfView = descentFov;
                ui.ShowGame();
                if (skip) UpdateCamera(10f);
                return false;
            }
            var w = sim.watcher;
            var eye = watcherFx.HomeWorld;   // where the eye hangs once it has come down
            var floor = RivetSpace.ToWorld(sim.x, w.def.y);
            Vector3 pos, look; float fov;
            // his face: tilts up at the sound from above; narrows in the insert as his eye goes red
            descentPitch = Mathf.Lerp(0, 16, Mathf.SmoothStep(0, 1, (t - 0.2f) / 0.2f));
            // in the insert: wide with fright as its eye opens on him, then narrowing as his own goes red (Matt, 2026-11-04)
            descentLids = t < WatcherVisuals.InsertAt ? 0 : t < WatcherVisuals.RedAt ? 10 * Mathf.SmoothStep(0, 1, (t - WatcherVisuals.InsertAt) / 0.08f)
                : Mathf.Lerp(10, -6, Mathf.SmoothStep(0, 1, (t - WatcherVisuals.RedAt) / 0.18f));
            if (t >= WatcherVisuals.InsertAt) descentPitch = t < WatcherVisuals.RedAt ? 22 : Mathf.Lerp(22, 10, Mathf.SmoothStep(0, 1, (t - WatcherVisuals.RedAt) / 0.3f));
            if (t < 0.4f)
            {
                pos = me + new Vector3(0.45f, 0.08f, -1.05f);
                look = me + new Vector3(0, 0.06f, 0);
                fov = 40;
            }
            else if (t < WatcherVisuals.LowerAt)
            {
                // rising from his eye line up past the chains toward the lenses far above
                float k = Mathf.SmoothStep(0, 1, (t - 0.4f) / 0.4f);
                pos = Vector3.Lerp(me + new Vector3(0.45f, 0.15f, -1.2f), me + new Vector3(0.6f, 4.2f, -2.6f), k);
                look = Vector3.Lerp(me + new Vector3(0, 1.5f, 0), eye + new Vector3(0, 4.4f, 0), k);
                fov = 46;
            }
            else if (t < WatcherVisuals.JoltAt)
            {
                float k = Mathf.SmoothStep(0, 1, (t - WatcherVisuals.LowerAt) / (WatcherVisuals.JoltAt - WatcherVisuals.LowerAt));
                pos = new Vector3(floor.x + 2.2f, floor.y + 0.3f, -5.5f);
                look = Vector3.Lerp(eye + new Vector3(0, 4.4f, 0), eye + new Vector3(0, 0.4f, 0), k);   // the tilt follows it down
                fov = 50;
            }
            else if (t < WatcherVisuals.LensesAt)
            {
                float k = (t - WatcherVisuals.JoltAt) / (WatcherVisuals.LensesAt - WatcherVisuals.JoltAt);
                pos = eye + new Vector3(-1.2f + 0.6f * k, -3.4f, -6.5f + 0.8f * k);
                look = eye + new Vector3(0, -1.2f, 0);
                fov = 50;
            }
            else if (t < WatcherVisuals.InsertAt)
            {
                // on the eye: a slow push in as it wakes
                float k = Mathf.SmoothStep(0, 1, (t - WatcherVisuals.LensesAt) / (WatcherVisuals.InsertAt - WatcherVisuals.LensesAt));
                pos = eye + new Vector3(0.3f, -0.5f, -4.6f + 0.7f * k);
                look = eye + new Vector3(0, -0.1f, 0);
                fov = 38;
            }
            else if (t < WatcherVisuals.BackAt)
            {
                // the insert: Rivet, close and a little low, looking up at it: he recoils and trembles, then his eye goes
                // red and he leans in; a slow push in across it
                float k = Mathf.SmoothStep(0, 1, (t - WatcherVisuals.InsertAt) / (WatcherVisuals.BackAt - WatcherVisuals.InsertAt));
                pos = me + new Vector3(-0.25f + 0.05f * k, 0.02f, -1.05f + 0.2f * k);
                look = me + new Vector3(0, 0.07f, 0);
                fov = 34;
            }
            else
            {
                cam.fieldOfView = descentFov;
                UpdateCamera(10f);
                pos = cam.transform.position; look = pos + cam.transform.forward; fov = descentFov;
            }
            if (At(WatcherVisuals.JoltAt)) shake = 6;            // the jolt
            if (At(WatcherVisuals.EyeOpensAt)) shake = 7;        // the eye snaps open
            if (At(WatcherVisuals.BackAt)) shake = 12;           // back in play on the shriek's peak: one heavy shake
            shake = Mathf.Max(0, shake - Time.deltaTime * 20);
            var jitter = (Vector3)(Random.insideUnitCircle * shake * 0.004f);
            cam.fieldOfView = fov;
            cam.transform.position = pos + jitter;
            cam.transform.rotation = Quaternion.LookRotation(look - pos);
            // sound: a sound from above, the rumble under the descent, cable groans, servo chirps for the lenses, the
            // shriek, and the boss theme on the cut back
            if (At(0.15f)) audioFx.Play("descentClank");
            if (At(WatcherVisuals.LowerAt)) audioFx.Play("cableGroan", 0.7f);
            if (At(WatcherVisuals.JoltAt)) audioFx.Play("cableGroan");
            for (int k = 0; k < 4; k++) if (At(WatcherVisuals.LensesAt + k * 0.06f)) audioFx.Play("lensChirp", 0.8f);
            if (At(4.15f) || At(4.33f)) audioFx.Play("irisTwitch");
            if (At(WatcherVisuals.EyeOpensAt)) audioFx.Play("watcherShriek");
            if (At(WatcherVisuals.InsertAt + 0.05f)) audioFx.Play("irisTwitch", 0.7f);   // his own lens, flinching
            if (At(WatcherVisuals.RedAt)) audioFx.Play("lensChirp", 1.3f);               // and setting
            if (At(WatcherVisuals.BackAt)) audioFx.Play("bossTheme");
            acc = 0;
            UpdateVisuals();
            return true;
        }

        // ---------------- editor host ----------------
        public RivetSim EditorSim => sim;
        public Camera EditorCamera => cam;

        public void EditorShow(LevelDef def)
        {
            state = State.Editor;
            BuildWorld(def, NewSimFor(def, 0, -1), "Editing: " + def.name);
            ui.HideAll();
            fade = 0; ui.Fade = 0;
            audioFx.SetHum(false, 0, false);
        }

        public void EditorCamera2D(float x, float y)
        {
            camX = x; camY = y;
            float dist = (H / 2 / RivetSpace.PxPerUnit) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            cam.transform.position = RivetSpace.ToWorld(camX + W / 2, camY + H / 2, -dist);
            cam.transform.rotation = Quaternion.identity;
        }

        public void EditorLighting(bool full) =>
            LevelLighting.SetAmbient(full ? new Color(1.1f, 1.1f, 1.12f) : new Color(0.03f, 0.032f, 0.036f));

        public void EditorPlaytest(LevelDef def)
        {
            mode = Mode.Playtest;
            var c = def.cubby;
            BuildWorld(def, NewSimFor(def, c != null ? c.cost : 0, -1), "Playtest: " + def.name);
            levelLabel = "PLAYTEST  -  ESC RETURNS TO THE EDITOR";
            Play();
        }

        public void EditorExit() => GoTitle();

        void BackToEditor()
        {
            mode = Mode.Story;
            state = State.Editor;
            audioFx.SetHum(false, 0, false);
            editor.ReturnFromPlaytest();
        }

        // Built-in levels take their powers from earlier bays; custom levels and challenges start with fixed ones.
        RivetSim NewSimFor(LevelDef def, int wallet, int builtinIndex)
        {
            if (def.fixedPowers || builtinIndex < 0) return Challenges.NewSim(def, wallet);
            return Levels.NewSim(builtinIndex, wallet, def);
        }

        void PlayCustomLevel(int k)
        {
            mode = Mode.Custom; customIndex = k;
            var def = store.Custom[k].ToLevel();
            int wallet = SavedWallet();
            if (def.cubby != null && wallet < def.cubby.cost) wallet = def.cubby.cost;
            challengeIndex = -1;
            BuildWorld(def, NewSimFor(def, wallet, -1), "Custom: " + def.name);
            levelLabel = "CUSTOM LEVEL";
            Play();
        }

        // Picking a level directly tops the wallet up to that level's bay cost, as the prototype does,
        // so no level can start unwinnable.
        void SelectLevel(int i)
        {
            int wallet = sim != null && mode != Mode.Sandbox ? sim.wallet : SavedWallet();
            var c = store.LevelFor(i).cubby;
            bool topped = c != null && wallet < c.cost;
            if (topped) wallet = c.cost;
            LoadLevel(i, wallet);
            if (topped) ui.WalletNote($"Wallet topped up to {wallet} for this level's charging bay", 4f);
        }

        void AdvanceFromCleared()
        {
            if (mode == Mode.Sandbox) { GoTitle(); return; }
            SaveWallet(sim.wallet);
            if (mode == Mode.Custom) { mode = Mode.Story; state = State.Editor; ui.HideAll(); editor.ShowCustomList(); return; }
            if (levelIndex + 1 == Levels.WarehouseStart)
            {
                // the end of Act One: The Watcher's destruction powers the teleporter, which sends Rivet up into the warehouse
                int wallet = sim.wallet; float carry = CarryHealthInto(Levels.WarehouseStart), carryMax = CarryMaxInto(Levels.WarehouseStart);
                PlayCutscene(Cutscenes.Scene.Teleporter, () =>
                {
                    LoadLevel(Levels.WarehouseStart, wallet, carry, carryMax); Play();
                    if (cutscenes.Skipped) { if (fx) fx.TeleportPop(RivetSpace.ToWorld(sim.x, sim.y)); return; }   // he materialises on the dead pad
                    // the cutscene already showed him arrive: the pad is only cooling, and he rolls off toward the dock light
                    arrivalT = 1.6f;
                    BeginScriptedRoll();
                });
            }
            else if (levelIndex + 1 == Levels.CityStart)
            {
                // the end of Act Two: the rooftop scene looks out over the ruined city, then Act Three begins in its streets
                int wallet = sim.wallet; float carry = CarryHealthInto(Levels.CityStart), carryMax = CarryMaxInto(Levels.CityStart);
                PlayCutscene(Cutscenes.Scene.Rooftop, () =>
                {
                    PlayerPrefs.SetInt(RooftopKey, 1); PlayerPrefs.Save();
                    ui.SetRooftopAvailable(true);
                    LoadLevel(Levels.CityStart, wallet, carry, carryMax); Play();
                    // no fade (cutscene review): the scene cuts on his drop off the roof, so Level 17 opens with him
                    // landing from above, still carrying his speed, under the letterbox for a moment
                    if (!cutscenes.Skipped)
                    {
                        sim.y -= DropInHeight; sim.vx = DropInSpeed; prevX = sim.x; prevY = sim.y;
                        introRollT = DropInRoll;
                        ui.HideAll();
                        cutscenes.HoldBarsThenSlideOut(DropInRoll);
                    }
                });
            }
            else if (levelIndex + 1 < Levels.Count) { LoadLevel(levelIndex + 1, sim.wallet, CarryHealthInto(levelIndex + 1), CarryMaxInto(levelIndex + 1)); Play(); }
            else
            {
                // after the last level (41, the Portal): he steps through and the story pauses on "To be continued"
                state = State.End; ui.ShowPortalEnding();
            }
        }

        // the save slots in the Options menu (OptionsMenu.SlotRow)
        void WireSaveSlots()
        {
            OptionsMenu.SlotText = n => SaveSlots.Describe(n, i => Levels.Get(i).name);
            OptionsMenu.CanSave = () => SaveSlots.InProgress;
            OptionsMenu.CanLoad = n => SaveSlots.Get(n) != null;
            OptionsMenu.SaveSlot = n => SaveSlots.SaveTo(n, System.DateTime.Now);
            OptionsMenu.LoadSlot = n =>
            {
                var s = SaveSlots.Get(n);
                if (s == null || s.level < 0 || s.level >= Levels.Count) return;
                SaveSlots.Restore(s);
                tutorial.Reload();
                ui.SetRooftopAvailable(s.rooftop != 0);
                ui.HideAll();
                LoadLevel(s.level, s.wallet, s.health, s.hexMax); Play();
            };
        }

        static int SavedWallet() => PlayerPrefs.GetInt(WalletKey, 0);
        static void SaveWallet(int w) { PlayerPrefs.SetInt(WalletKey, w); PlayerPrefs.Save(); }

        // health: the hexagons he carries in from the level before (Matt, 2026-11-04: health carries over, it isn't
        // reset); -1 starts the level full (a new game, a level picked from the title, a restart after a game over)
        void LoadLevel(int i, int wallet, float health = -1, float hexMax = -1)
        {
            var def = store != null ? store.LevelFor(i) : Levels.Get(i);   // saved editor edits replace the original
            levelIndex = i; challengeIndex = -1; mode = Mode.Story;
            levelLabel = $"LEVEL {i + 1}";
            BuildWorld(def, NewSimFor(def, wallet, i), $"Level {i + 1}: {def.name}");
            if (hexMax > 0) sim.HexMax = hexMax;   // a skipped fourth-hexagon bay stays skipped through Deep Storage
            if (health > 0) sim.health = sim.cpHealth = Mathf.Min(sim.HexMax, health);
            levelStartHealth = sim.health;
        }
        float levelStartHealth;

        // what he carries into the next story level: his hexagons (a new act adds one, filled) and his health now
        float CarryMaxInto(int next) => Levels.IsDeepStorage(next) ? sim.HexMax : Mathf.Max(sim.HexMax, Levels.HexagonsFor(next));
        float CarryHealthInto(int next) => sim.health + Mathf.Max(0, CarryMaxInto(next) - sim.HexMax);

        // The sandbox: a test level with every power (Sim/Sandbox.cs). It never touches the story wallet.
        void PlaySandbox()
        {
            mode = Mode.Sandbox; challengeIndex = -1; levelIndex = -1;
            var def = store != null ? store.LevelFor(LevelStore.SandboxSlot) : Sandbox.Level();   // the editor can change it too
            BuildWorld(def, Challenges.NewSim(def), "Sandbox");
            levelLabel = "SANDBOX";
            Play();
        }

        void LoadChallenge(int c)
        {
            var def = Challenges.Get(c);
            challengeIndex = c;
            BuildWorld(def, Challenges.NewSim(def), $"Time Trial: {def.name}");
        }

        void BuildWorld(LevelDef def, RivetSim newSim, string title)
        {
            if (levelRoot) Destroy(levelRoot);
            orbObjs.Clear(); orbGlows.Clear(); checkpointObjs.Clear(); catwalkObjs.Clear(); liftObjs.Clear(); chainObjs.Clear();
            fade = 1;
            ghost = null; ghostSamples = null;

            sim = newSim;
            prevX = sim.x; prevY = sim.y;
            deathsSeen = sim.deaths; flareT = 0; collapsedFx.Clear(); wreckedLoaders.Clear();
            levelStartWallet = sim.wallet;

            levelRoot = new GameObject("Level");
            // the old toxic barrels go where the warehouse kit has its own drums (Matt, 2026-11-05); the shaft levels keep theirs
            if (mode == Mode.Story && !IsChallenge && state != State.Editor && WarehouseVisuals.Enabled(levelIndex) && !def.vertical) def.barrels.Clear();
            bool city = def.backdrop == "city", vault = def.backdrop == "vault";
            // the city streets: darker, sootier concrete and no safety paint; Deep Storage: machined graphite plate, and
            // its crates are steel blast barriers
            LevelBuilder.Build(def, levelRoot.transform, city ? StreetMat() : vault ? VaultMat() : concreteMat, rubbleMat, vault ? BarrierMat() : crateMat, city || vault ? null : paintMat, buildCrates: vault || !kit.Has("Crate"));   // the vault has hazard edges (DeepStorageVisuals)
            // each built-in level has its own light signature (LevelLook); custom levels and challenges use the plain recipe
            look = LevelLook.For(mode == Mode.Story && !IsChallenge && state != State.Editor ? levelIndex : -1);
            BuildProps(def);
            if (mode == Mode.Story && !IsChallenge && state != State.Editor && WarehouseVisuals.Enabled(levelIndex)) WarehouseVisuals.Build(def, levelRoot.transform, kit, levelIndex);
            // the warehouse levels' ambient bed (WarehouseBeds) and the city's (CityBeds); Deep Storage plays none
            audioFx?.SetBed(mode == Mode.Story && !IsChallenge && state != State.Editor ? (levelIndex >= Levels.CityStart ? CityBeds.For(levelIndex, def) : WarehouseBeds.For(levelIndex, def)) : default);
            fx = LevelEffects.Build(def, levelRoot.transform, def.cubby != null && PowerColors.TryGetValue(def.cubby.grants, out var bc) ? bc : Color.white);
            BuildRivet();
            // the test powers and their threats (sandbox)
            powerFx = def.powerWallJump || def.powerGlide || def.powerShield || def.powerBurst || def.zappers.Count + def.turrets.Count + def.bots.Count > 0
                    || sim.canGlide || sim.canBurst || def.cubby?.grants == "glide"
                ? BuildPowerVisuals() : null;
            SetupCameraAndLights();
            vaultFx = vault ? DeepStorageVisuals.Build(def, levelRoot.transform, () => sim, fx, mode == Mode.Story ? levelIndex : -1, kit) : null;
            if (vaultFx != null) vaultFx.WatcherAppeared = () => audioFx.Play("watcherVoice", 0.9f);
            ArmEyeReaction(def);
            SurfaceMatte.Apply(levelRoot.transform, rivetRoot); // after the lighting and dressing: diffuse light on the level, no mirror-like highlights
            // Corrupted Robots (sandbox section 9); after SurfaceMatte, since they keep per-robot sensor materials
            loaderFx = def.loaders.Count > 0 ? LoaderVisuals.Build(levelRoot.transform, () => sim, fx) : null;
            flingerFx = def.flingers.Count > 0 ? FlingerVisuals.Build(levelRoot.transform, () => sim, fx) : null;
            // Act Two: the ruined city (wrecks, ruins, fires, tremor debris) and the Scampers
            CityVisuals.LevelIndex = levelIndex;
            cityFx = city ? CityVisuals.Build(def, levelRoot.transform, () => sim, fx, StreetMat(), v2: CoolStreets && CityAtmosphere.Enabled(levelIndex)) : null;
            if (CoolStreets && CityUnderground.Enabled(levelIndex)) CityUnderground.Build(def, levelRoot.transform);
            if (mode == Mode.Story && !IsChallenge && state != State.Editor && CityKeyLights.Kind(levelIndex) > 0) CityKeyLights.Build(def, levelRoot.transform, CityKeyLights.Kind(levelIndex), levelIndex);   // lighting plan v1 test levels
            scamperFx = def.scampers.Count > 0 ? ScamperVisuals.Build(levelRoot.transform, () => sim, fx) : null;
            // Deep Storage: the Watcher's sentries and the Watcher itself
            sentryFx = def.rollers.Count + def.sparkers.Count + def.docks.Count > 0 || def.watcher != null ? SentryVisuals.Build(levelRoot.transform, () => sim, fx) : null;
            watcherFx = def.watcher != null ? WatcherVisuals.Build(levelRoot.transform, () => sim, fx) : null;

            camX = def.vertical ? Mathf.Clamp(sim.x - W * 0.5f, -140, def.xMax - W) : Mathf.Clamp(sim.x - W * 0.42f, -140, def.xMax - W);
            camY = def.vertical ? Mathf.Clamp(sim.y - H * 0.58f, def.roof - 60, 40) : Mathf.Clamp(sim.y - 420, def.camMin, 300);

            var ticks = new List<float>();
            foreach (var c in sim.checkpoints) ticks.Add(HeightFraction(c.pos.y));
            ui?.SetLevel(title, def.vertical, ticks);
            ui?.ShowWallet(!def.challenge);
        }

        // ---------------- health: game over ----------------
        // Out of hexagons: the screen dims and the game-over menu offers the checkpoint, a restart or the main menu.
        void OnGameOver()
        {
            state = State.GameOver;
            audioFx.SetHum(false, 0, false);
            if (fx && sim.y < RivetSim.DEATH_Y) fx.Sparks(RivetSpace.ToWorld(sim.x, sim.y, -0.3f), 26, new Color(1f, 0.55f, 0.3f));
            // Deep Storage has no checkpoints (v0.10.3, Matt): out of energy, he starts the level again at full health
            bool deep = mode == Mode.Story && !IsChallenge && Levels.IsDeepStorage(levelIndex);
            ui.ShowGameOver(sim.cpHealth, canResume: !deep);
        }

        void ResumeFromCheckpoint()
        {
            if (state != State.GameOver) return;
            sim.ResumeFromCheckpoint();
            prevX = sim.x; prevY = sim.y; acc = 0;
            deathsSeen = sim.deaths; wreckedLoaders.Clear(); collapsedFx.Clear();
            fade = 1;
            state = State.Playing;
            ui.ShowGame();
        }

        void RestartLevel()
        {
            if (state != State.GameOver) return;
            switch (mode)
            {
                case Mode.Custom: PlayCustomLevel(customIndex); break;
                case Mode.Playtest: EditorPlaytest(sim.level); break;
                case Mode.Sandbox: PlaySandbox(); break;
                default: LoadLevel(levelIndex, levelStartWallet); Play(); break;
            }
        }

        // Rivet's hexagons (top left) and each Heavy Loader's red ones above its head.
        void UpdateHealthHud()
        {
            var h = ui.Health;
            h.Visible = sim.mortal;
            h.Set(sim.health, sim.HexMax, sim.Draining, Time.deltaTime);
            for (int k = 0; k < sim.loaders.Count; k++)
            {
                var l = sim.loaders[k];
                var over = cam.WorldToScreenPoint(RivetSpace.ToWorld(l.x, l.def.y - l.H - 30, 0));
                h.SetBoss(k, over, l.hp, l.hpMax, !l.destroyed && over.x > -40 && over.x < Screen.width + 40);
            }
            int bosses = sim.loaders.Count;
            if (sim.watcher != null)
            {
                // The Watcher's six red hexagons, one per tentacle, over the arena once the fight starts
                var wt = sim.watcher;
                var over = cam.WorldToScreenPoint(RivetSpace.ToWorld(Mathf.Clamp(sim.x, wt.def.x0 + 200, wt.def.x1 - 200), 60, 0));
                h.SetBoss(bosses++, over, wt.Health, RivetSim.WATCHER_HP, wt.state == RivetSim.WatcherState.Fight || wt.state == RivetSim.WatcherState.Dying);
            }
            h.HideBossesFrom(bosses);
        }

        // ---------------- challenge mode ----------------
        int challengeIndex = -1;
        ChallengeRecords records;
        ChallengeScreens cui;
        GhostRunner ghost;
        List<float> ghostSamples;
        float ghostNext;
        bool IsChallenge => challengeIndex >= 0;

        void ShowChallengeList()
        {
            SaveWalletIfPlaying();
            if (!IsChallenge && sim == null) LoadLevel(0, SavedWallet());
            state = State.Title;
            ui.HideAll();
            var list = new List<ChallengeScreens.ListEntry>();
            for (int c = 0; c < Challenges.Count; c++)
            {
                var d = Challenges.Get(c);
                list.Add(new ChallengeScreens.ListEntry { name = d.name, blurb = d.blurb, best = records.Best(d.id), ghostReady = records.GhostFor(d.id) != null });
            }
            cui.ShowList(list);
        }

        void SaveWalletIfPlaying() { if (sim != null && !IsChallenge && mode != Mode.Sandbox) SaveWallet(sim.wallet); } // the sandbox never touches the story wallet

        // Every attempt starts with a 3-2-1 countdown; Rivet is frozen and the clock reads 00:00.00 until "Go!".
        void StartChallenge(int c)
        {
            LoadChallenge(c);
            state = State.Playing;
            ui.ShowGame();
            var id = sim.level.id;
            cui.StartRun(records.Best(id));
            var g = records.GhostFor(id);
            if (g != null) ghost = GhostRunner.Create(levelRoot.transform, g, sim.chains, rivetModel);
            ghostSamples = new List<float>(); ghostNext = 0;
        }

        void ChallengeDone()
        {
            state = State.Cleared;
            var id = sim.level.id; float t = sim.runTime;
            var (best, prev) = records.Finish(id, t, ghostSamples);
            cui.ShowResults(sim.level.name, t, best, prev, sim.deaths, records.Board(id), records.Qualifies(id, t), records.LastInitials);
            pendingTime = t;
        }

        float pendingTime;

        // Shaft progress from the floor (y 460) to the exit.
        float HeightFraction(float y) => Mathf.Clamp01((460 - y) / (460 - sim.level.exit.y));

        // ---------------- materials ----------------
        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");

        static Material Mat(Color c, float metal = 0, float smooth = 0.3f, Color? emit = null)
        {
            var m = new Material(LitShader) { color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        // Act Two's toxic waste: murkier and yellower than the warehouse acid, glowing less
        Material wasteMat;
        Material WasteMat() => wasteMat ? wasteMat : wasteMat = Mat(new Color(0.2f, 0.24f, 0.04f), 0, 0.9f, new Color(0.55f, 0.75f, 0.1f) * 0.18f);

        // Deep Storage: dark machined plate (the concrete's grain under a cold graphite tint) and steel blast barriers
        Material vaultMat, barrierMat;
        Material VaultMat()
        {
            if (vaultMat) return vaultMat;
            vaultMat = new Material(concreteMat) { name = "Vault Plate", color = new Color(0.4f, 0.42f, 0.47f) };
            vaultMat.SetFloat("_Metallic", 0.3f);
            return vaultMat;
        }
        Material BarrierMat() => barrierMat ? barrierMat : barrierMat = Mat(new Color(0.24f, 0.25f, 0.28f), 0.6f, 0.35f);

        Material streetMat, streetMatCool;
        bool CoolStreets => mode == Mode.Story && !IsChallenge && state != State.Editor && (CityAtmosphere.Enabled(levelIndex) || CityUnderground.Enabled(levelIndex));
        Material StreetMat()
        {
            if (CoolStreets)
            {
                if (streetMatCool && streetMatCool.GetTexture("_BaseMap") == null) { Destroy(streetMatCool); streetMatCool = null; }
                if (streetMatCool) return streetMatCool;
                streetMatCool = new Material(StreetMatWarm());
                var cool = CityAtmosphere.CoolStreet(streetMatCool.GetTexture("_BaseMap") as Texture2D);
                if (cool) { streetMatCool.SetTexture("_BaseMap", cool); streetMatCool.color = new Color(0.9f, 0.92f, 0.96f); }
                else streetMatCool.color = new Color(0.34f, 0.36f, 0.4f);
                return streetMatCool;
            }
            return StreetMatWarm();
        }
        Material StreetMatWarm()
        {
            if (streetMat) return streetMat;
            streetMat = new Material(concreteMat) { color = new Color(0.42f, 0.4f, 0.38f) };
            // with the Destroyed Buildings and Debris Pack: its cracked dirt-and-asphalt ground
            var art = CityVisuals.PackArt;
            if (art && art.ground)
            {
                streetMat.SetTexture("_BaseMap", art.ground);
                streetMat.color = new Color(0.8f, 0.78f, 0.76f);
                if (art.groundNormal) { streetMat.SetTexture("_BumpMap", art.groundNormal); streetMat.EnableKeyword("_NORMALMAP"); }
            }
            return streetMat;
        }

        void MakeMaterials()
        {
            concreteMat = Mat(new Color(0.75f, 0.75f, 0.74f), 0, 0.12f);
            if (concreteTexture) concreteMat.SetTexture("_BaseMap", concreteTexture);
            ConcreteAlbedo = concreteTexture;
            DetailConcrete(concreteMat);
            rubbleMat = Mat(new Color(0.16f, 0.15f, 0.14f), 0, 0.05f);
            paintMat = Mat(new Color(0.62f, 0.5f, 0.14f), 0, 0.2f);
            crateMat = Mat(new Color(0.45f, 0.32f, 0.2f), 0, 0.2f);
            steelMat = Mat(new Color(0.72f, 0.74f, 0.78f), 0.9f, 0.75f);
            darkSteelMat = Mat(new Color(0.16f, 0.16f, 0.18f), 0.8f, 0.5f);
            orbMat = Mat(new Color(0.5f, 0.9f, 1f), 0, 0.8f, new Color(0.5f, 0.9f, 1f) * 1.1f); // gentle, so the cell's detail survives the bloom
            amberMat = Mat(new Color(1f, 0.75f, 0.43f), 0, 0.5f, new Color(1f, 0.6f, 0.25f) * 4f);
            amberOffMat = Mat(new Color(0.3f, 0.22f, 0.15f), 0, 0.5f);
            coreMat = Mat(EyeBlue, 0, 0.9f, EyeBlue);
            catwalkMat = Mat(new Color(0.4f, 0.42f, 0.45f), 0.8f, 0.4f);
            rustMat = Mat(new Color(0.45f, 0.2f, 0.1f), 0.5f, 0.2f);
            acidMat = Mat(new Color(0.04f, 0.12f, 0.03f), 0, 0.95f, new Color(0.3f, 1f, 0.15f) * 0.45f); // dimmed so chains and lifts read against it
            beaconMat = Mat(new Color(1f, 0.7f, 0.2f), 0, 0.6f, new Color(1f, 0.6f, 0.1f) * 4f);
            beaconRedMat = Mat(new Color(1f, 0.2f, 0.15f), 0, 0.6f, new Color(1f, 0.15f, 0.1f) * 4f);
            barrelMat = Mat(new Color(0.25f, 0.35f, 0.15f), 0.3f, 0.3f);
            chainMat = Mat(new Color(0.3f, 0.3f, 0.32f), 0.9f, 0.4f);
            hookMat = Mat(new Color(0.55f, 0.5f, 0.75f), 0.8f, 0.5f, new Color(0.5f, 0.45f, 1f) * 0.8f);
            // unlit, so Rivet's own core light can't wash the violet out to white
            magnetMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.62f, 0.45f, 1f) };
            // exit curtain: additive shimmer
            exitFieldMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            LevelLighting.SetAdditive(exitFieldMat);
            exitFieldMat.SetTexture("_BaseMap", LevelLighting.BeamTexture()); // feathered sides
            exitFieldMat.SetTextureScale("_BaseMap", new Vector2(1, 0.3f));
            exitFieldMat.SetTextureOffset("_BaseMap", new Vector2(0, 0.7f));
        }

        // Concrete surface detail (art review item 9): a normal map so pits and seams catch grazing light, and a
        // smoothness map so worn patches shine a little (Resources/RivetTextures, menu RIVET/Build Surface Textures).
        public static Texture2D ConcreteAlbedo { get; private set; }

        public static void DetailConcrete(Material m)
        {
            var n = Resources.Load<Texture2D>("RivetTextures/ConcreteNormal");
            if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
            var g = Resources.Load<Texture2D>("RivetTextures/ConcreteMask");
            if (g) { m.SetTexture("_MetallicGlossMap", g); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_Metallic", 0); }
        }

        // Signed horizontal offset (px) from the nearest vertical-ish terrain edge spanning p's height to p
        // (positive: p is to the right of the wall).
        static float NearestWallDx(LevelDef def, Vector2 p)
        {
            float best = float.MaxValue, dx = float.MaxValue;
            foreach (var poly in def.polys)
                for (int i = 0; i < poly.Length; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Length];
                    if (Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y) * 0.3f) continue;          // not a wall
                    if (p.y < Mathf.Min(a.y, b.y) - 20 || p.y > Mathf.Max(a.y, b.y) + 20) continue;
                    float d = p.x - (a.x + b.x) / 2;
                    if (Mathf.Abs(d) < best) { best = Mathf.Abs(d); dx = d; }
                }
            return dx;
        }

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static Light PointLight(string name, Transform parent, Vector3 localPos, Color color, float range, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.localPosition = localPos;
            l.type = LightType.Point; l.color = color; l.range = range; l.intensity = intensity;
            return l;
        }

        // A thin hanging rod or cable between two world points (x, y in game px), at depth z.
        void Rod(string name, Transform parent, float x, float yTop, float yBottom, float z, float thickness = 0.015f)
        {
            float len = (yBottom - yTop) / 100f;
            if (len <= 0) return;
            Prim(PrimitiveType.Cylinder, name, parent, RivetSpace.ToWorld(x, (yTop + yBottom) / 2, z), new Vector3(thickness, len / 2, thickness), darkSteelMat);
        }

        // ---------------- props ----------------
        void BuildProps(LevelDef def)
        {
            var props = new GameObject("Props").transform; props.SetParent(levelRoot.transform, false);
            float roofY = def.roof + 40; // where hangers attach on horizontal levels

            // orbs: hexagonal power cells with their own small glow
            foreach (var c in def.cells)
            {
                var o = kit.Spawn("Orb", props, RivetSpace.ToWorld(c));
                if (!o) { o = Prim(PrimitiveType.Cylinder, "Orb", props, RivetSpace.ToWorld(c), new Vector3(0.18f, 0.03f, 0.18f), orbMat); }
                // The glow sits inside the room (behind the terrain's front faces at z -0.8), so it lights the floor and
                // walls around the orb but can't spill onto the front of a wall it's standing beside. For orbs tucked
                // against a wall it sits out in the room and a little softer, so the wall gets a wash, not a hot spot.
                // It follows the orb's bob but not its spin (OrbGlowOffset), so it never swings toward the wall.
                float wallDx = NearestWallDx(def, c), away = Mathf.Abs(wallDx) < 70 ? (70 - Mathf.Abs(wallDx)) * Mathf.Sign(wallDx) : 0;
                float glow = 0.8f * (away != 0 ? 0.7f : 1f); // soft: a brighter pool behind the cell washed out its detail
                var gl = PointLight("Orb Glow", o.transform, Vector3.zero, new Color(0.5f, 0.9f, 1f), 1.9f, glow);
                orbGlows.Add((gl.transform, new Vector3(away / 100f, 0, 0.25f))); // just behind the cell, so it lights the room, not its own face
                orbObjs.Add(o);
            }

            // checkpoints: lantern posts that light amber when passed
            foreach (var c in def.checkpoints)
            {
                var post = kit.Spawn("Lantern", props, RivetSpace.ToWorld(c.x, c.y, 0.3f));
                Material glass;
                if (post) glass = PropKit.InstanceMaterial(post, "Lantern_Glass");
                else
                {
                    post = Prim(PrimitiveType.Cylinder, "Checkpoint", props, RivetSpace.ToWorld(c.x, c.y - 30, 0.3f), new Vector3(0.05f, 0.3f, 0.05f), darkSteelMat);
                    glass = new Material(amberOffMat);
                    Prim(PrimitiveType.Sphere, "Lantern", props, RivetSpace.ToWorld(c.x, c.y - 64, 0.3f), Vector3.one * 0.12f, glass);
                }
                // off to the side and further out, so Rivet respawning under it doesn't blow out to white (art pass v1, item 1)
                var l = PointLight("Lantern Light", props, RivetSpace.ToWorld(c.x - 40, c.y - 90, -1.6f), new Color(1f, 0.7f, 0.4f), 3.6f, 0);
                checkpointObjs.Add((glass, l));
            }

            BuildExit(def, props);
            if (def.cubby != null) BuildBay(def.cubby, props);
            arrivalPad = null;
            if (mode == Mode.Story && levelIndex == Levels.WarehouseStart && !IsChallenge) BuildArrivalPad(def, props);

            // the signs are grouped so the menus can hide them (they'd read through the title panel)
            // stencilled steel sign plates (SignPlates)
            signsRoot = SignPlates.Build(def.signs, props, def.vertical ? 770 : float.MaxValue);

            // crates (Deep Storage's are blast barriers, built with the terrain)
            if (kit.Has("Crate") && def.backdrop != "vault")
                for (int i = 0; i < def.crates.Count; i++)
                {
                    var c = def.crates[i];
                    // no stencilled words: the only text in the levels is the instructional signs
                    // two in three are the broken variants, rotating with the level so no two levels repeat (same bounds and full-width top, so the solid crate is unchanged)
                    int roll = (i + levelIndex) % 3;
                    string crateName = roll == 1 && kit.Has("CrateBroken1") ? "CrateBroken1" : roll == 2 && kit.Has("CrateBroken2") ? "CrateBroken2" : "Crate";
                    kit.Spawn(crateName, props, RivetSpace.ToWorld(c.x + c.width / 2, c.y + c.height / 2), new Vector3(c.width / 100f, c.height / 100f, 0.8f));
                }

            // fallen-panel ramps: a steel panel laid along the slope of each rubble wedge
            foreach (var r in def.ramps)
            {
                float lowX = r.dir > 0 ? r.x0 : r.x1, highX = r.dir > 0 ? r.x1 : r.x0;
                var a = RivetSpace.ToWorld(lowX, r.b); var b = RivetSpace.ToWorld(highX, r.b - r.h);
                var d = b - a;
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                // lifted a hair off the rubble's slope so the two surfaces never share a plane (that flickered)
                var lift = new Vector3(-Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad), 0) * 0.012f;
                if (!kit.Spawn("RampPanel", props, a + lift, new Vector3(d.magnitude, 1, 1), Quaternion.Euler(0, 0, ang)))
                    Prim(PrimitiveType.Cube, "Ramp Panel", props, (a + b) / 2, new Vector3(d.magnitude, 0.04f, 0.9f), steelMat).transform.localRotation = Quaternion.Euler(0, 0, ang);
            }

            BuildCatwalks(def, props, roofY);
            BuildLifts(def, props, roofY);

            foreach (var a in def.toxic)
            {
                float x0 = a.x, x1 = a.y, surf = a.z;
                var acid = Prim(PrimitiveType.Cube, "Acid", props, RivetSpace.ToWorld((x0 + x1) / 2, (surf + 700) / 2), new Vector3((x1 - x0) / 100f, (700 - surf) / 100f, LevelBuilder.Depth), def.backdrop == "city" ? WasteMat() : acidMat).GetComponent<Renderer>();
                acid.receiveShadows = false; acid.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                acid.renderingLayerMask = LevelLighting.AcidLayer;
            }

            BuildChains(def, props);

            foreach (var b in def.barrels)
                if (!kit.Spawn("Drum", props, RivetSpace.ToWorld(b.x, b.y, 0.45f), rot: Quaternion.Euler(0, b.x * 37 % 360, 0)))
                    Prim(PrimitiveType.Cylinder, "Barrel", props, RivetSpace.ToWorld(b.x, b.y - 26, 0.45f), new Vector3(0.36f, 0.26f, 0.36f), barrelMat);
        }

        public const float ExitZ = 0.36f; // depth of the transporter frame and its field: just behind Rivet (radius 0.18)

        void BuildExit(LevelDef def, Transform props)
        {
            float ex = def.exit.x, ey = def.exit.y;
            var exitRoot = new GameObject("Exit").transform; exitRoot.SetParent(props, false);
            // the whole transporter frame stands behind Rivet's plane (his radius is 0.18), so he always rolls in front of it
            var left = kit.Spawn("Pylon", exitRoot, RivetSpace.ToWorld(ex + 4, ey, ExitZ));
            var right = kit.Spawn("Pylon", exitRoot, RivetSpace.ToWorld(ex + RivetSim.EXIT_W - 4, ey, ExitZ));
            if (left && right)
            {
                exitEmitMat = PropKit.InstanceMaterial(left, "Pylon_Emitter");
                foreach (var r in right.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] && mats[i].name.StartsWith("Pylon_Emitter")) mats[i] = exitEmitMat;
                    r.sharedMaterials = mats;
                }
            }
            else
            {
                Prim(PrimitiveType.Cube, "Pylon L", exitRoot, RivetSpace.ToWorld(ex + 4, ey - RivetSim.EXIT_H / 2, ExitZ), new Vector3(0.08f, RivetSim.EXIT_H / 100f, 0.3f), darkSteelMat);
                Prim(PrimitiveType.Cube, "Pylon R", exitRoot, RivetSpace.ToWorld(ex + RivetSim.EXIT_W - 4, ey - RivetSim.EXIT_H / 2, ExitZ), new Vector3(0.08f, RivetSim.EXIT_H / 100f, 0.3f), darkSteelMat);
            }
            // the exit's energy curtain is drawn by LevelEffects
            exitLight = PointLight("Exit Light", exitRoot, RivetSpace.ToWorld(ex + RivetSim.EXIT_W / 2, ey - RivetSim.EXIT_H / 2, -1.2f), new Color(0.4f, 1f, 0.6f), 4f, 3.5f);
        }

        // Level 6: the long-dead teleporter pad in a dusty corner of the warehouse, where Rivet arrives from Deep Storage.
        // It flares green as the level starts, then settles back to dead.
        Material arrivalPad; Light arrivalLight; float arrivalT;
        void BuildArrivalPad(LevelDef def, Transform props)
        {
            var c = def.checkpoints[0];
            var root = new GameObject("Dead Teleporter Pad").transform; root.SetParent(props, false);
            root.localPosition = RivetSpace.ToWorld(c.x, c.y, 0.5f);
            arrivalPad = Mat(new Color(0.12f, 0.12f, 0.1f), 0.2f, 0.1f, Color.black);
            Prim(PrimitiveType.Cylinder, "Pad", root, new Vector3(0, 0.02f, 0), new Vector3(0.72f, 0.02f, 0.72f), arrivalPad);
            Prim(PrimitiveType.Cylinder, "Pad Rim", root, new Vector3(0, 0.01f, 0), new Vector3(0.84f, 0.015f, 0.84f), rustMat);
            foreach (float sx in new[] { -0.62f, 0.62f })
                if (!kit.Spawn("Pylon", root, new Vector3(sx, 0, 0.12f)))
                    Prim(PrimitiveType.Cube, "Pylon", root, new Vector3(sx, 0.56f, 0.12f), new Vector3(0.08f, 1.12f, 0.3f), rustMat);
            arrivalLight = PointLight("Pad Light", root, new Vector3(0, 0.5f, -1.6f), EyeBeacon, 4f, 0);
            arrivalT = 0;
        }

        void UpdateArrivalPad()
        {
            if (!arrivalPad) return;
            arrivalT += Time.deltaTime;
            float k = arrivalT < 0.15f ? 1 : Mathf.Clamp01(1 - (arrivalT - 0.15f) / 2.5f);
            arrivalPad.SetColor("_EmissionColor", EyeBeacon * 3.5f * k * (Random.value > 0.12f ? 1 : 0.3f));
            arrivalLight.intensity = 6 * k;
        }

        // The fourth-hexagon bay's own look: a big glowing hexagon outline over the opening, the HUD's green, breathing
        // until he takes it (Matt, 2026-11-04: called out, not just happening)
        Transform hexEmblem; Material hexEmblemMat; Light hexEmblemLight;
        void HexBayEmblem(Cubby cb, Transform props)
        {
            hexEmblem = new GameObject("Hexagon Bay Emblem").transform; hexEmblem.SetParent(props, false);
            hexEmblem.localPosition = RivetSpace.ToWorld((cb.x0 + cb.x1) / 2 - 20, cb.top - 90, -0.9f);
            hexEmblemMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Color.black };
            hexEmblemMat.EnableKeyword("_EMISSION"); hexEmblemMat.SetColor("_EmissionColor", HexBayGreen * 3f);
            const float r = 0.42f;
            for (int k = 0; k < 6; k++)
            {
                float a0 = (90 + k * 60) * Mathf.Deg2Rad, a1 = (90 + (k + 1) * 60) * Mathf.Deg2Rad;
                var p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0)) * r; var p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1)) * r;
                var edge = Prim(PrimitiveType.Cube, "Edge", hexEmblem, (p0 + p1) / 2, new Vector3(r, 0.06f, 0.06f), hexEmblemMat).transform;
                edge.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg);
            }
            var core = Prim(PrimitiveType.Cylinder, "Core", hexEmblem, Vector3.zero, new Vector3(0.36f, 0.01f, 0.36f), hexEmblemMat).transform;
            core.localRotation = Quaternion.Euler(90, 0, 30);
            hexEmblemLight = PointLight("Hexagon Bay Light", hexEmblem, new Vector3(0, 0, -0.6f), HexBayGreen, 3.5f, 4f);
        }

        void UpdateHexEmblem()
        {
            if (!hexEmblem) return;
            bool taken = sim.cubbyUsed;
            float k = taken ? 0.15f : 0.7f + 0.3f * Mathf.Sin(Time.time * 2.4f);
            hexEmblemMat.SetColor("_EmissionColor", HexBayGreen * 3.5f * k);
            hexEmblemLight.intensity = 4f * k;
        }

        void BuildBay(Cubby cb, Transform props)
        {
            var color = PowerColors.TryGetValue(cb.grants, out var c) ? c : Color.white;
            var frame = kit.Spawn("BayFrame", props, RivetSpace.ToWorld(cb.x0, cb.floor));
            var glow = bayGlow = PropKit.InstanceMaterial(frame, "Bay_Glow");
            if (glow) { glow.color = color; glow.SetColor("_EmissionColor", color * 0.05f); }   // dormant until the meter fills (UpdateBayLook)
            bayColor = color;

            // the cost, and below it the meter the orbs drain into (on the wall face above the opening)
            bayPlate = SignPlates.Text(props, $"{cb.cost}", RivetSpace.ToWorld(cb.x0 + 18, cb.top - 126, -0.86f), 0.2f, Color.white); // above the meter: bays sit at the right edge of the screen
            bayPlate.name = "Bay Plate";
            bayPlate.gameObject.SetActive(!RivetUI.NoText);
            bayMeter = BayMeter.Build(props, cb);
            if (cb.grants == "hexagon") HexBayEmblem(cb, props);
            bayLight = PointLight("Bay Light", props, RivetSpace.ToWorld((cb.x0 + cb.x1) / 2, (cb.top + cb.floor) / 2, -1.2f), color, 3f, 0);
        }

        Material bayGlow; Light bayLight; Color bayColor;

        // the bay's own glow and light follow how alive it is: dark when dormant, flickering up with the meter, full when it's ready
        void UpdateBayLook(float alive)
        {
            float k = Mathf.Clamp01(alive / 0.55f);
            if (bayGlow) bayGlow.SetColor("_EmissionColor", bayColor * (0.05f + 2.95f * k));
            if (bayLight) bayLight.intensity = 4.5f * k;
        }

        void BuildCatwalks(LevelDef def, Transform props, float roofY)
        {
            const float seg = 40f; // px per kit bay
            for (int k = 0; k < sim.catwalks.Count; k++)
            {
                var cw = sim.catwalks[k];
                // pivot at the catwalk's centre so collapse rotation looks right; deck top sits on cw.y
                var pivot = new GameObject(cw.rotting ? "Rotting Catwalk" : "Catwalk").transform;
                pivot.SetParent(props, false);
                pivot.localPosition = RivetSpace.ToWorld(cw.x + cw.w / 2, cw.y);
                int n = Mathf.Max(1, Mathf.RoundToInt(cw.w / seg));
                float stretch = cw.w / (n * seg);
                bool built = kit.Has("GantrySeg");
                for (int i = 0; i < n && built; i++)
                {
                    string part = cw.rotting ? ((i * 7 + k) % 3 == 0 ? "GantrySegRot2" : "GantrySegRot") : "GantrySeg";
                    kit.Spawn(part, pivot, new Vector3(-cw.w / 200f + i * seg * stretch / 100f, 0, 0), new Vector3(stretch, 1, 1));
                }
                if (!built)
                {
                    Prim(PrimitiveType.Cube, "Deck", pivot, new Vector3(0, -0.04f, 0), new Vector3(cw.w / 100f, 0.08f, 1.0f), cw.rotting ? rustMat : catwalkMat);
                    Prim(PrimitiveType.Cube, "Rail", pivot, new Vector3(0, 0.22f, 0.45f), new Vector3(cw.w / 100f, 0.03f, 0.03f), cw.rotting ? rustMat : catwalkMat);
                }
                // end post closing the railing (no hanger rods: only lifts hang from cables)
                if (built) Prim(PrimitiveType.Cube, "End Post", pivot, new Vector3(cw.w / 200f, 0.13f, 0.46f), new Vector3(0.03f, 0.26f, 0.03f), cw.rotting ? rustMat : darkSteelMat);
                // a rotten gantry gets a dim warm glow so it never reads like a solid catwalk in the dark (Matt, 2026-11-05)
                if (cw.rotting)
                {
                    var gl = new GameObject("Rot Glow").AddComponent<Light>();
                    gl.transform.SetParent(pivot, false); gl.transform.localPosition = new Vector3(0, -0.5f, -1.2f);
                    gl.type = LightType.Point; gl.color = new Color(1f, 0.5f, 0.22f); gl.intensity = 2.2f; gl.range = Mathf.Max(3f, cw.w / 100f * 1.6f); gl.shadows = LightShadows.None;
                }
                catwalkObjs.Add((pivot, cw));
            }
        }

        // Freight lifts are plain platforms hung from two cables that run from the roof truss down to the shackles
        // at each end of the deck (x +/-0.42 of its width) and stretch every frame as the platform moves.
        void BuildLifts(LevelDef def, Transform props, float roofY)
        {
            liftRoofY = def.vertical ? def.roof + 40 : roofY;
            foreach (var lift in sim.lifts)
            {
                var t = new GameObject("Freight Lift").transform;
                t.SetParent(props, false);
                if (!kit.Spawn("Lift", t, Vector3.zero, new Vector3(lift.w / 100f, 1, 1)))
                    Prim(PrimitiveType.Cube, "Deck", t, new Vector3(0, -0.06f, 0), new Vector3(lift.w / 100f, 0.12f, 1.1f), darkSteelMat);
                // warning beacon on the deck's front corner
                var beacon = Prim(PrimitiveType.Sphere, "Beacon", t, new Vector3(lift.w / 200f - 0.06f, 0.04f, -0.5f), new Vector3(0.07f, 0.05f, 0.07f), beaconMat).GetComponent<Renderer>();
                var bl = PointLight("Beacon Light", t, new Vector3(lift.w / 200f - 0.06f, 0.1f, -1.2f), new Color(1f, 0.6f, 0.2f), 2.4f * Mathf.Sqrt(look.beaconScale), 2.5f * look.beaconScale);
                var cl = Prim(PrimitiveType.Cylinder, "Cable", props, Vector3.zero, Vector3.one, darkSteelMat).transform;
                var cr = Prim(PrimitiveType.Cylinder, "Cable", props, Vector3.zero, Vector3.one, darkSteelMat).transform;
                liftObjs.Add((t, lift, beacon, bl, cl, cr));
            }
        }

        // Stretch a cable cylinder between the roof (px y) and a shackle point (world).
        void SetCable(Transform cable, float xPx, float roofPx, Vector3 shackle)
        {
            var top = RivetSpace.ToWorld(xPx, roofPx, shackle.z);
            float len = Mathf.Max(0.01f, top.y - shackle.y);
            cable.localPosition = new Vector3(shackle.x, (top.y + shackle.y) / 2, shackle.z);
            cable.localScale = new Vector3(0.018f, len / 2, 0.018f);
        }

        void BuildChains(LevelDef def, Transform props)
        {
            if (sim.chains.Count > 0 && !def.vertical)
            {
                // roof truss the chains hang from (Rivet bonks on it, see RivetSim roof clamp)
                Prim(PrimitiveType.Cube, "Roof Truss", props, RivetSpace.ToWorld(def.xMax / 2, def.roof + 30), new Vector3(def.xMax / 100f + 6, 0.2f, 0.5f), darkSteelMat);
            }
            // in shafts, chains hang mid-air: give each one a short beam unless a gantry already holds it
            if (def.vertical)
                foreach (var ch in sim.chains)
                {
                    bool underGantry = sim.catwalks.Exists(c => Mathf.Abs(c.y - ch.ay) < 30 && ch.x > c.x && ch.x < c.x + c.w);
                    if (!underGantry && ch.ay > def.roof + 60)
                        Prim(PrimitiveType.Cube, "Chain Beam", props, RivetSpace.ToWorld(ch.x, ch.ay - 12), new Vector3(0.92f, 0.12f, 0.5f), darkSteelMat);
                }

            const float linkStep = 0.055f;
            foreach (var ch in sim.chains)
            {
                var pivot = new GameObject("Chain").transform;
                pivot.SetParent(props, false);
                pivot.localPosition = RivetSpace.ToWorld(ch.x, ch.ay);
                float len = ch.len / 100f;
                if (kit.Has("ChainLink"))
                {
                    int n = Mathf.FloorToInt(len / linkStep);
                    for (int i = 0; i < n; i++)
                        kit.Spawn("ChainLink", pivot, new Vector3(0, -(i + 0.5f) * linkStep, 0), rot: Quaternion.Euler(0, i % 2 == 0 ? 0 : 90, 0));
                }
                else Prim(PrimitiveType.Cylinder, "Links", pivot, new Vector3(0, -len / 2, 0), new Vector3(0.025f, len / 2, 0.025f), chainMat);
                if (!kit.Spawn("Hook", pivot, new Vector3(0, -len, 0)))
                    Prim(PrimitiveType.Sphere, "Hook", pivot, new Vector3(0, -len, 0), Vector3.one * 0.12f, hookMat);
                PointLight("Hook Glow", pivot, new Vector3(0, -len - 0.1f, -1.0f), new Color(0.6f, 0.5f, 1f), 1.6f, 0.9f);
                chainObjs.Add((pivot, ch));
            }
        }

        void BuildRivet()
        {
            rivetRoot = new GameObject("Rivet").transform; rivetRoot.SetParent(levelRoot.transform, false);
            if (rivetModel && BuildRivetFromModel()) { AddCoreLight(); RivetDressing.Apply(rivetRoot, sim.level, () => sim); return; }
            rivetBody = Prim(PrimitiveType.Sphere, "Body", rivetRoot, Vector3.zero, Vector3.one * 0.36f, steelMat).transform;
            // eight rivets around the rim so the roll reads
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4;
                Prim(PrimitiveType.Sphere, "Rivet Head", rivetBody, new Vector3(Mathf.Cos(a) * 0.42f, Mathf.Sin(a) * 0.42f, -0.12f), Vector3.one * 0.08f, darkSteelMat);
            }
            // core stays facing the camera like an eye
            rivetCore = Prim(PrimitiveType.Sphere, "Core", rivetRoot, new Vector3(0, 0, -0.16f), Vector3.one * 0.12f, coreMat).transform;
            AddCoreLight();
            RivetDressing.Apply(rivetRoot, sim.level, () => sim);
        }

        // The model's body rolls with the sim; its core is re-parented to the root so the eye never turns.
        bool BuildRivetFromModel()
        {
            var model = Instantiate(rivetModel, rivetRoot, false);
            model.name = "Rivet Model";
            var body = model.transform.Find("Rivet_Body");
            var core = model.transform.Find("Rivet_Core");
            if (!body || !core) { Debug.LogWarning("RIVET: model is missing Rivet_Body or Rivet_Core; using primitives."); Destroy(model); return false; }

            rivetBody = body;
            rivetCore = core;
            core.SetParent(rivetRoot, true);
            coreBaseRot = core.localRotation;
            lidTop = core.Find("Rivet_LidTop"); lidBottom = core.Find("Rivet_LidBottom");
            if (lidTop) lidTopBase = lidTop.localRotation;
            if (lidBottom) lidBottomBase = lidBottom.localRotation;
            // instance the glowing core material so its emission can follow Rivet's power
            var mr = core.GetComponent<MeshRenderer>();
            var mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] && mats[i].name.StartsWith("Rivet_Core") && !mats[i].name.Contains("Rim"))
                {
                    coreMat = new Material(mats[i]);
                    coreMat.EnableKeyword("_EMISSION");
                    mats[i] = coreMat;
                }
                else if (mats[i] && mats[i].name.StartsWith("Rivet_Status"))
                {
                    // the antenna light matches the eye
                    antennaMat = new Material(mats[i]);
                    antennaMat.EnableKeyword("_EMISSION");
                    mats[i] = antennaMat;
                }
            mr.sharedMaterials = mats;
            // since model sheet v3.2 the antenna is its own object (Rivet_Antenna, sprung in the cutscenes)
            var ant = core.Find("Rivet_Antenna");
            if (ant && ant.TryGetComponent<MeshRenderer>(out var amr))
            {
                var am = amr.sharedMaterials;
                for (int i = 0; i < am.Length; i++)
                    if (am[i] && am[i].name.StartsWith("Rivet_Status")) { antennaMat = new Material(am[i]); antennaMat.EnableKeyword("_EMISSION"); am[i] = antennaMat; }
                amr.sharedMaterials = am;
            }
            bodyBaseScale = 1f;
            return true;
        }

        float bodyBaseScale = 0.36f;

        // ---- RIVET's reactions to the Watcher (Matt, 2026-11-04) ----
        // The first time he nears a monitor in Level 1 (Matt, 2026-11-04): it powers on as he approaches and the Watcher's
        // eye appears; he's held a moment, his face tilting up to see it, then control comes back (2.3 s; input held for
        // the first 2.0; once per save). In every other vault level he glances up warily the first time he passes each
        // monitor (no input held). In the Watcher's descent the insert of him is longer: he recoils and trembles as its
        // eye opens, then leans in as his own goes red (UpdateDescent, WatcherVisuals.InsertAt..BackAt).
        public const string EyeSeenKey = "rivet.eyeSeen.v1";
        public const float EyeReactLength = 2.3f, EyeReactHold = 2.0f, EyeReactSettle = 1.85f, EyeReactReach = 300;
        float eyeReactT = -1, glanceT, glanceAt; bool eyeReactArmed; Vector2 eyeReactAt;
        readonly List<bool> glanced = new();
        float DescentClock => watcherFx && watcherFx.Descending ? watcherFx.descentT : -1;

        void ArmEyeReaction(LevelDef def)
        {
            eyeReactT = -1; glanceT = 0; glanced.Clear();
            foreach (var _ in def.monitors) glanced.Add(false);
            eyeReactArmed = vaultFx && mode == Mode.Story && !IsChallenge && levelIndex == Levels.VaultLevel && def.monitors.Count > 0 && PlayerPrefs.GetInt(EyeSeenKey, 0) == 0;
            if (eyeReactArmed) { eyeReactAt = def.monitors[0]; vaultFx.SleepMonitor(0); glanced[0] = true; }
        }

        // true while the reaction holds Rivet still
        bool UpdateEyeReaction(float dt)
        {
            if (!vaultFx || state != State.Playing) return false;
            glanceT = Mathf.Max(0, glanceT - dt);
            if (eyeReactArmed && introRollT <= 0 && Mathf.Abs(sim.x - eyeReactAt.x) < EyeReactReach && sim.y > eyeReactAt.y)
            {
                eyeReactArmed = false; eyeReactT = 0;
                PlayerPrefs.SetInt(EyeSeenKey, 1); PlayerPrefs.Save();
                vaultFx.WakeMonitor(0);
                audioFx.Play("lensChirp", 0.9f);   // the screen clicking on
            }
            for (int i = 0; i < glanced.Count && sim.watcher == null; i++)
                if (!glanced[i] && Mathf.Abs(sim.x - sim.level.monitors[i].x) < 160 && sim.y > sim.level.monitors[i].y && sim.y - sim.level.monitors[i].y < 600)
                { glanced[i] = true; glanceT = 0.9f; glanceAt = sim.level.monitors[i].x; }
            if (eyeReactT < 0) return false;
            float was = eyeReactT;
            eyeReactT += dt;
            if (was < DeepStorageVisuals.MonitorPowerOn && eyeReactT >= DeepStorageVisuals.MonitorPowerOn) audioFx.Play("irisTwitch");   // the eye opening
            bool hold = eyeReactT < EyeReactHold;
            if (eyeReactT >= EyeReactLength) eyeReactT = -1;
            return hold;
        }

        // the hop back from the monitor's eye, and the recoil and lean in the descent insert (world units)
        Vector3 ReactionOffset()
        {
            var o = Vector3.zero;
            float d = DescentClock;
            if (d >= WatcherVisuals.InsertAt && d < WatcherVisuals.BackAt)
            {
                float back = Mathf.SmoothStep(0, 1, (d - WatcherVisuals.InsertAt) / 0.22f);              // recoils from it
                float lean = Mathf.SmoothStep(0, 1, (d - WatcherVisuals.RedAt) / 0.3f);                  // then plants and leans in
                o.x += -0.14f * back + 0.19f * lean;
                o.y += 0.05f * Mathf.Sin(Mathf.Clamp01((d - WatcherVisuals.InsertAt) / 0.3f) * Mathf.PI);   // a little jump of fright
                if (d < WatcherVisuals.RedAt) o.x += Random.Range(-0.004f, 0.004f);
            }
            return o;
        }

        // ---- face: eyelid shutters and gaze (model sheet expressions) ----
        Transform lidTop, lidBottom;
        Quaternion coreBaseRot = Quaternion.identity, lidTopBase, lidBottomBase;
        float lidTopOpen, lidBottomOpen, lidTilt, gazeYaw, gazePitch, facing = 1, happyT, blinkIn = 3, blinkT;

        // Lids rotate about the droid's X axis from their neutral pose: + opens either lid, - closes it.
        // Neutral (relaxed) when rolling; low power droops them when Rivet sits still; alarmed opens them wide on a
        // hard fall; determined lowers and angles the top lid while magnetized; happy lifts the lower lid into a
        // squint on a pickup or while charging; and Rivet blinks now and then. The face also turns toward where it rolls.
        void UpdateFace(float dt, float glow)
        {
            if (!rivetCore) return;
            if (Mathf.Abs(sim.vx) > 20) facing = Mathf.Sign(sim.vx);
            happyT = Mathf.Max(0, happyT - dt);
            float top = 0, bottom = 0, tilt = 0, pitch = 0;
            if (sim.infuse > 0 || happyT > 0) { top = 0; bottom = -8; }                        // happy squint
            else if (sim.MagnetOn) { top = -6; bottom = 1; tilt = 9 * facing; }                // determined
            else if (!sim.grounded && sim.vy > 420) { top = 9; bottom = 7; pitch = -8; }       // alarmed
            else if (!sim.grounded && sim.vy < -150) { top = 6; bottom = 2; pitch = 8; tilt = -6 * facing; } // curious
            else if (glow < 0.2f) { top = -6; bottom = -3; pitch = -4; }                       // low power
            float yawTo = 0, jitter = 0;
            if (eyeReactT >= 0)
            {
                // the screen flickering on catches his eye; his face tilts up to it, and widens as the Watcher's eye opens
                yawTo = -14 * Mathf.Sign(eyeReactAt.x - sim.x);
                float up = Mathf.SmoothStep(0, 1, (eyeReactT - 0.15f) / 0.5f);
                bool eyeOpen = eyeReactT > DeepStorageVisuals.MonitorPowerOn;
                if (eyeReactT < EyeReactSettle) { top = eyeOpen ? 10 : 4; bottom = eyeOpen ? 7 : 2; pitch = 20 * up; }
                else { top = -5; bottom = 1; pitch = 6; tilt = 8 * facing; }
            }
            else if (glanceT > 0) { top = 5; bottom = 3; pitch = 11; yawTo = -10 * Mathf.Sign(glanceAt - sim.x); }   // a wary look up at a monitor
            if (DescentClock >= WatcherVisuals.InsertAt && DescentClock < WatcherVisuals.RedAt) jitter = 2.6f;   // the descent insert: he trembles
            // blink
            blinkIn -= dt;
            if (blinkIn <= 0) { blinkT = 0.14f; blinkIn = Random.Range(2.5f, 6f); }
            if (blinkT > 0) { blinkT -= dt; top = -10f; bottom = -10f; }
            float k = 1 - Mathf.Exp(-dt * (blinkT > 0 ? 40 : 10));
            lidTopOpen = Mathf.Lerp(lidTopOpen, top, k); lidBottomOpen = Mathf.Lerp(lidBottomOpen, bottom, k);
            lidTilt = Mathf.Lerp(lidTilt, tilt, k);
            gazeYaw = Mathf.Lerp(gazeYaw, yawTo != 0 ? yawTo : -16 * facing * Mathf.Clamp01(Mathf.Abs(sim.vx) / 250f), 1 - Mathf.Exp(-dt * (yawTo != 0 ? 14 : 6)));
            gazePitch = Mathf.Lerp(gazePitch, pitch, 1 - Mathf.Exp(-dt * (yawTo != 0 ? 14 : 6)));
            var shiver = jitter > 0 ? new Vector3(Random.Range(-jitter, jitter), Random.Range(-jitter, jitter), 0) : Vector3.zero;
            rivetCore.localRotation = Quaternion.Euler(gazePitch + descentPitch + shiver.x, gazeYaw + shiver.y, -8 * Anticipation) * coreBaseRot;
            if (lidTop) lidTop.localRotation = lidTopBase * Quaternion.Euler(lidTopOpen + descentLids, 0, lidTilt);
            if (lidBottom) lidBottom.localRotation = lidBottomBase * Quaternion.Euler(-lidBottomOpen - descentLids * 0.6f, 0, 0);
        }

        void AddCoreLight()
        {
            magnetRing = new GameObject("Magnet Field").transform;
            magnetRing.SetParent(rivetRoot, false);
            magnetRing.localPosition = new Vector3(0, 0, -0.05f);
            magnetRing.gameObject.AddComponent<MeshFilter>().sharedMesh = RingMesh(0.22f, 0.26f, 48);
            magnetRing.gameObject.AddComponent<MeshRenderer>().sharedMaterial = magnetMat;
            magnetLight = PointLight("Magnet Light", rivetRoot, new Vector3(0, 0, -1.1f), new Color(0.65f, 0.55f, 1f), 2.6f, 2.2f);
            // Rivet's own light: the pool shrinks when it sits still and opens back up when it moves (spec section 2)
            rivetLight = PointLight("Core Light", rivetRoot, new Vector3(0, 0, -1.3f), new Color(1f, 0.7f, 0.4f), 3f, 3f);
        }

        // Flat annulus facing the camera (-Z).
        static Mesh RingMesh(float inner, float outer, int segments)
        {
            var verts = new Vector3[segments * 2]; var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                verts[i * 2] = dir * inner; verts[i * 2 + 1] = dir * outer;
                int n = (i + 1) % segments, t = i * 6;
                tris[t] = i * 2; tris[t + 1] = n * 2 + 1; tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2; tris[t + 4] = n * 2; tris[t + 5] = n * 2 + 1;
            }
            var m = new Mesh { name = "Ring", vertices = verts, triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        LevelLook look = new();

        PowerVisuals BuildPowerVisuals()
        {
            // lighting plan (Matt approved 2026-11-03): fields flash onto the floor and wall in Levels 2, 3 and the Well, where
            // the late fields flash softer and briefer so they don't fight the Watcher's magenta
            PowerVisuals.FieldFlashes = mode == Mode.Story && Levels.IsDeepStorage(levelIndex) && levelIndex != Levels.VaultLevel;   // every vault level with fields (approved in the Corridor, the Halls and the Well)
            PowerVisuals.SoftFlashes = mode == Mode.Story && levelIndex == Levels.WellLevel;
            return PowerVisuals.Build(levelRoot.transform, () => sim, rivetRoot, fx);
        }

        void SetupCameraAndLights()
        {
            cam = Camera.main;
            if (!cam) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            cam.orthographic = false; cam.fieldOfView = 30;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.008f, 0.009f, 0.011f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 100;
            var camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (!camData) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            LevelLighting.Build(sim.level, levelRoot.transform, kit.Get("Lamp"), look);
            // lit back wall for the lights to land on, and atmospheric haze (art review items 2 and 6)
            if (sim.level.backdrop != "city" && sim.level.backdrop != "vault")   // the city has its ruins (CityVisuals), Deep Storage its vault (DeepStorageVisuals)
                LevelDressing.Build(sim.level, levelRoot.transform, concreteTexture, Resources.Load<Texture2D>("RivetTextures/ConcreteNormal"));

            // parallax backdrop for the level's Background setting (warehouse, vats or tower)
            Backdrop.Build(sim.level, Levels.BackdropSeed(Mathf.Max(0, levelIndex)), levelRoot.transform, cam);
        }

        // ---------------- loop ----------------
        void Update()
        {
            if (audioFx) audioFx.BedOn = state == State.Playing || state == State.Cleared;
            var kb = Keyboard.current; var pad = Gamepad.current;
            int move = 0;
            bool left = (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed)) || (pad != null && (pad.dpad.left.isPressed || pad.leftStick.x.ReadValue() < -0.4f));
            bool right = (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed)) || (pad != null && (pad.dpad.right.isPressed || pad.leftStick.x.ReadValue() > 0.4f));
            if (right) move++; if (left) move--;
            bool upKey = kb != null && (kb.upArrowKey.isPressed || kb.wKey.isPressed);
            bool up = upKey || (pad != null && (pad.dpad.up.isPressed || pad.leftStick.y.ReadValue() > 0.5f));
            bool down = (kb != null && (kb.downArrowKey.isPressed || kb.sKey.isPressed)) || (pad != null && (pad.dpad.down.isPressed || pad.leftStick.y.ReadValue() < -0.5f));
            bool jumpKey = kb != null && (kb.spaceKey.isPressed || kb.zKey.isPressed);
            bool jumpKeyDown = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame);
            bool upKeyDown = kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame);
            bool padADown = pad != null && pad.buttonSouth.wasPressedThisFrame;
            bool magKey = kb != null && (kb.xKey.isPressed || kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            bool magDown = (kb != null && (kb.xKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame)) || (pad != null && pad.buttonWest.wasPressedThisFrame);
            bool jumpDown = jumpKeyDown || upKeyDown || padADown;
            // test powers (sandbox): Glide G / right trigger, Shield C / left trigger
            bool glideHeld = (kb != null && kb.gKey.isPressed) || (pad != null && pad.rightTrigger.ReadValue() > 0.5f);
            bool shieldHeld = (kb != null && kb.cKey.isPressed) || (pad != null && pad.leftTrigger.ReadValue() > 0.5f);
            // F / (Y): Ground Slam in mid-air (jump, then Y), Static Burst otherwise
            bool burstDown = (kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);

            fade = Mathf.Max(0, fade - Time.deltaTime * 2.2f);
            ui.Fade = fade;
            if (kb != null && kb.mKey.wasPressedThisFrame && state != State.Editor) ToggleMute();   // not while typing a level name in the editor

            if (state == State.Cutscene) return; // the cutscene owns the camera and input
            if (state == State.Editor) { UpdateVisuals(); return; } // the editor owns the camera and input
            // Shift + I + O on the title reveals the hidden Edit button (spec section 13)
            if (state == State.Title && kb != null && kb.shiftKey.isPressed && kb.iKey.isPressed && kb.oKey.isPressed) ui.SetEditUnlocked(true);
            // Shift + R + T on the title: every power tutorial card shows again (for testing; New Game keeps the seen list)
            if (state == State.Title && kb != null && kb.shiftKey.isPressed && kb.rKey.isPressed && kb.tKey.wasPressedThisFrame)
            {
                tutorial.ResetSeen();
                audioFx.Play("check");
                Debug.Log("Power tutorial cards reset: each shows again.");
            }
            if (signsRoot) signsRoot.SetActive(state != State.Title && !RivetUI.NoText);
            if (state != State.Playing)
            {
                audioFx.SetHum(false, 0, false);
                if (state == State.GameOver) UpdateHealthHud();
                // menus own the input; the level behind just animates
                UpdateCamera(Time.deltaTime);
                UpdateVisuals();
                return;
            }

            // a power tutorial card holds the game still until it's closed; it waits for scripted rolls to finish
            if (introRollT <= 0 && tutorial.Tick(Time.deltaTime, PowerTutorial.DismissPressed(), sim.exiting > 0 || sim.infuse > 0))
            {
                acc = 0;
                audioFx.SetHum(false, 0, false);
                UpdateHealthHud();
                UpdateCamera(Time.deltaTime);
                UpdateVisuals();
                return;
            }
            // quick level pick while playing (1-9, 0 = Level 10; later levels from the title grid)
            if (UpdateDescent(jumpDown || (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame))) return;
            if (introRollT > 0)
            {
                // the intro's roll-out: scripted until it hands over
                move = introRollT > TeleRollLength ? 0 : 1;
                introRollT -= Time.deltaTime; jumpKeyDown = upKeyDown = padADown = magDown = burstDown = jumpDown = false; jumpKey = upKey = magKey = false;
                if (introRollT <= 0) { ui.ShowGame(); ui.Banner(sim.level.name.ToUpper(), levelLabel, 3f); }
            }
            if (UpdateEyeReaction(Time.deltaTime)) { move = 0; jumpKeyDown = upKeyDown = padADown = magDown = burstDown = jumpDown = false; jumpKey = upKey = magKey = false; }
            if (kb != null)
                for (int n = 0; n < Mathf.Min(Levels.Count, 10); n++)
                    if (kb[Key.Digit1 + n].wasPressedThisFrame) { SelectLevel(n); Play(); return; }
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame))
            {
                if (mode == Mode.Playtest) BackToEditor(); else GoTitle();
                return;
            }
            if ((kb != null && kb.rKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame)) { sim.Restart(); fade = 1; }
            // challenge countdown: Rivet stays frozen until "Go!"; holding a direction is fine, early jumps are discarded
            if (IsChallenge && !cui.TickCountdown(Time.deltaTime))
            {
                acc = 0;
                ui.UpdateHud(sim.wallet, !sim.canJump, HeightFraction(sim.y), new List<bool>());
                UpdateCamera(Time.deltaTime);
                UpdateVisuals();
                ghost?.Show(0);
                return;
            }

            if (jumpKeyDown) sim.PressJump(JumpSource.Key);
            if (upKeyDown) sim.PressJump(JumpSource.Up);
            if (padADown) sim.PressJump(JumpSource.PadA);
            if (magDown) sim.PressMagnet();
            if (burstDown) sim.PressAction();

            acc = Mathf.Min(acc + Time.deltaTime, 0.25f);
            var inp = new SimInput
            {
                move = move, climb = (down ? 1 : 0) - (up ? 1 : 0),
                jumpHeld = jumpKey, upHeld = upKey, padAHeld = pad != null && pad.buttonSouth.isPressed,
                magKeyHeld = magKey, padXHeld = pad != null && pad.buttonWest.isPressed,
                glideHeld = glideHeld, shieldHeld = shieldHeld,
            };
            while (acc >= RivetSim.STEP)
            {
                prevX = sim.x; prevY = sim.y;
                sim.Step(RivetSim.STEP, inp);
                acc -= RivetSim.STEP;
                if (sim.deaths != deathsSeen) { deathsSeen = sim.deaths; deathAt = new Vector2(prevX, prevY); }
                // ghost recording, 30 times a second of run time, until Rivet touches the portal
                if (IsChallenge && ghostSamples != null && sim.exiting <= 0 && sim.runTime >= ghostNext)
                {
                    GhostRunner.Record(ghostSamples, sim);
                    ghostNext += 1f / ChallengeRecords.GhostHz;
                }
            }
            if (IsChallenge) { cui.SetClock(sim.runTime); ghost?.Show(sim.runTime); }
            HandleEvents();
            // rolling fast throws sparks off steel decks and dust off concrete
            if (fx && sim.grounded && !sim.gone) fx.Roll(RivetSpace.ToWorld(sim.x, sim.y + RivetSim.R), Mathf.Abs(sim.vx), sim.onElev != null || OnCatwalk());
            UpdateCamera(Time.deltaTime);
            UpdateVisuals();
            // magnetic hum while the field is on or Rivet hangs on a chain; it rises with swing speed
            audioFx.SetHum(sim.exiting <= 0 && (sim.chain != null || sim.MagnetOn),
                sim.chain != null ? Mathf.Min(1, Mathf.Abs(sim.chain.omega) / 2.5f) : 0, sim.MagnetOn);

            var active = new List<bool>(sim.checkpoints.Count);
            foreach (var c in sim.checkpoints) active.Add(c.active);
            ui.UpdateHud(sim.wallet, !sim.canJump, HeightFraction(sim.y), active);
            UpdateHealthHud();
        }

        bool OnCatwalk() => sim.catwalks.Exists(c => c.state != RivetSim.CatwalkState.Gone && sim.x > c.x && sim.x < c.x + c.w && Mathf.Abs(sim.y + RivetSim.R - (c.y + c.dy)) < 6);

        // Visual effects for gameplay moments (art review item 7); positions are taken before the sim's state moves on.
        void EventEffects(SimEvent e)
        {
            if (!fx) return;
            var bottom = RivetSpace.ToWorld(sim.x, sim.y + RivetSim.R);
            switch (e)
            {
                case SimEvent.Land: fx.Land(bottom, false); break;
                case SimEvent.HardLand: fx.Land(bottom, true); break;
                case SimEvent.DoubleJump: fx.DoubleJump(bottom); break;
                case SimEvent.Bonk: case SimEvent.ChainBonk: fx.Bonk(RivetSpace.ToWorld(sim.x, sim.y - RivetSim.R, -0.1f)); break;
                case SimEvent.Die: case SimEvent.AcidDeath: fx.Death(RivetSpace.ToWorld(deathAt), EyeColor(), e == SimEvent.AcidDeath); break;
                case SimEvent.Checkpoint: if (sim.cp != null) fx.Ignite(RivetSpace.ToWorld(sim.cp.pos.x, sim.cp.pos.y - 62)); break;
                case SimEvent.SkillUnlocked:
                    fx.PowerOnline(RivetSpace.ToWorld(sim.x, sim.y), PowerColors.TryGetValue(sim.skillName, out var pc) ? pc : Color.white);
                    flareT = 1f;
                    break;
                case SimEvent.CatwalkCollapse:
                    foreach (var c in sim.catwalks)
                        if (c.state == RivetSim.CatwalkState.Falling && collapsedFx.Add(c))
                            fx.Collapse(RivetSpace.ToWorld(c.x, c.y + c.dy), RivetSpace.ToWorld(c.x + c.w, c.y + c.dy));
                    break;
            }
        }

        void HandleEvents()
        {
            collapsedFx.RemoveWhere(c => c.state == RivetSim.CatwalkState.Ok); // catwalks reset on respawn
            foreach (var e in sim.events)
            {
                PlaySound(e);
                EventEffects(e);
                switch (e)
                {
                    case SimEvent.HardLand: shake = 6; break;
                    case SimEvent.CatwalkCollapse: shake = 5; break;
                    case SimEvent.ExitStart: shake = 5; break;
                    case SimEvent.ExitPop: shake = 4; if (fx) fx.TeleportPop(RivetSpace.ToWorld(sim.x, sim.y)); break;
                    case SimEvent.SkillUnlocked:
                        shake = 4; RevealAfterChargingSigns();
                        var (title, how) = sim.skillName switch
                        {
                            "jump" => ("JUMP ONLINE", "Space / Up / W / (A)  -  hold for higher"),
                            "magnet" => ("MAGNETISM ONLINE", "X / Shift / (X) in mid-air near a chain"),
                            "double" => ("DOUBLE JUMP ONLINE", "Jump again in mid-air"),
                            "glide" => ("GLIDE ONLINE", "After a jump, hold G / right trigger to glide"),
                            "slam" => ("SLAM ONLINE", "Jump, then F / (Y) in mid-air"),
                            "hexagon" => ("+1 HEXAGON", "Four hexagons from here on"),
                            "hexagon6" => ("+1 HEXAGON", "Six hexagons from here on"),
                            "glide5" => ("GLIDE EXTENDED", "Five seconds of glide from here on"),
                            _ => (sim.skillName.ToUpper() + " ONLINE", ""),
                        };
                        ui.Banner(title, how, 4.5f);
                        if (TutorialsOn) tutorial.Queue(sim.skillName, PowerTutorial.AfterUnlock);
                        break;
                    case SimEvent.InfuseStart: ui.Banner("CHARGING", "", 2.3f); break;
                    case SimEvent.BayDrain:
                        // an orb leaves Rivet and streams into the meter
                        if (fx && bayMeter) fx.OrbToMeter(RivetSpace.ToWorld(sim.x, sim.y), bayMeter.FillTop(sim.BayFill), sim.BayDrainInterval * 2.5f);
                        ui.PulseWallet();
                        break;
                    case SimEvent.BayOpen: shake = 3; if (fx) fx.BayOpened(); break;
                    case SimEvent.NotEnoughOrbs: ui.Banner("NOT ENOUGH ORBS", $"{sim.wallet} / {sim.level.cubby.cost}", 2.5f, new Color(1f, 0.38f, 0.32f)); break;
                    case SimEvent.Orb: break; // the wallet pulses when the orb's spark reaches it (UpdateVisuals)
                    case SimEvent.Die: case SimEvent.AcidDeath: if (!sim.defeated) fade = 1; prevX = sim.x; prevY = sim.y; break;
                    case SimEvent.Hurt:
                        shake = Mathf.Max(shake, 5);
                        if (fx) fx.Sparks(RivetSpace.ToWorld(sim.x, sim.y, -0.3f), 14, new Color(1f, 0.45f, 0.3f));
                        break;
                    case SimEvent.GameOver: OnGameOver(); break;
                    case SimEvent.SlamLand:
                        shake = Mathf.Max(shake, 7);
                        if (fx)
                        {
                            var feet = RivetSpace.ToWorld(sim.x, sim.y + RivetSim.R, -0.2f);
                            fx.Land(RivetSpace.ToWorld(sim.x, sim.y + RivetSim.R), true);
                            fx.Spray(feet, 26, new Color(0.62f, 0.58f, 0.52f), 0.8f, 3.2f, 0.9f);
                            fx.Sparks(feet, 12, new Color(0.6f, 0.85f, 1f));
                        }
                        break;
                    case SimEvent.ScamperDestroyed:
                        if (fx) foreach (var w in sim.wrecked) { var at = RivetSpace.ToWorld(w.x, w.y, -0.3f); fx.Sparks(at, 16, new Color(0.75f, 0.9f, 1f)); fx.Spray(at, 10, new Color(0.55f, 0.22f, 0.12f), 0.6f, 2.4f, 1.2f); }
                        sim.wrecked.Clear();
                        break;
                    case SimEvent.LoaderDestroyed:
                        shake = Mathf.Max(shake, 6);
                        foreach (var l in sim.loaders)
                            if (l.destroyed && wreckedLoaders.Add(l) && fx)
                            {
                                var at = RivetSpace.ToWorld(l.x, l.def.y - 90, -0.4f);
                                fx.Sparks(at, 40, new Color(0.75f, 0.9f, 1f));
                                fx.Spray(at, 30, new Color(0.55f, 0.4f, 0.15f), 0.6f, 2.8f, 1.2f);
                                fx.Spray(RivetSpace.ToWorld(l.x, l.def.y, -0.3f), 24, new Color(0.62f, 0.58f, 0.52f), 0.5f, 2.2f, 0.8f);
                            }
                        break;
                    case SimEvent.WallJump: if (fx) fx.Spray(RivetSpace.ToWorld(sim.x - sim.wallSide * RivetSim.R, sim.y, -0.1f), 10, new Color(1f, 0.75f, 0.4f)); break;
                    case SimEvent.Burst: if (powerFx) powerFx.OnBurst(RivetSpace.ToWorld(sim.x, sim.y)); break;
                    case SimEvent.ShieldBlock: if (powerFx) powerFx.OnShieldBlock(RivetSpace.ToWorld(sim.x, sim.y, -0.2f)); break;
                    case SimEvent.BotDown:
                        if (powerFx) foreach (var b in sim.bots) if (b.downT > RivetSim.BOT_DOWN_TIME - 0.02f) powerFx.OnBotDown(RivetSpace.ToWorld(b.pos));
                        break;
                    case SimEvent.LoaderSmash: shake = 6; if (loaderFx) loaderFx.OnSmash(sim); break;
                    case SimEvent.LoaderDown: if (loaderFx) loaderFx.OnDown(sim); break;
                    case SimEvent.MegaHit: shake = Mathf.Max(shake, 8); if (loaderFx) loaderFx.OnMegaHit(sim); break;
                    case SimEvent.MegaRecal: shake = Mathf.Max(shake, 5); break;
                    case SimEvent.FlingerThrow: if (flingerFx) flingerFx.OnThrow(sim); break;
                    case SimEvent.RubbleBurst: shake = Mathf.Max(shake, 3); if (flingerFx) flingerFx.OnBurst(sim); break;
                    case SimEvent.FlingerDestroyed: shake = Mathf.Max(shake, 5); if (flingerFx) flingerFx.OnDestroyed(sim); break;
                    case SimEvent.ScamperStomp: shake = 2; if (scamperFx) scamperFx.OnStomp(sim); break;
                    case SimEvent.ScamperShaken: if (scamperFx) scamperFx.OnShaken(sim); break;
                    case SimEvent.ScamperCling: shake = 2; break;
                    case SimEvent.Overwhelmed: shake = 6; break;
                    case SimEvent.DebrisCrash: shake = Mathf.Max(shake, 4); break;
                    case SimEvent.HatchBreak: shake = Mathf.Max(shake, 6); break;
                    case SimEvent.LashStrike: shake = Mathf.Max(shake, 5); break;
                    case SimEvent.TentacleHit: shake = Mathf.Max(shake, 4); break;
                    case SimEvent.TentacleSnap: shake = Mathf.Max(shake, 6); break;
                    case SimEvent.WatcherCrash: shake = Mathf.Max(shake, 4); break;   // the cables bottoming out (v0.13.5: it is yanked away, not crashed)
                    case SimEvent.WatcherWakes: StartDescent(); break;
                    case SimEvent.TeleporterOn: ui.Banner("THE TELEPORTER IS LIVE", "", 3f); break;
                    case SimEvent.TurretFire:
                        if (powerFx) for (int i = 0; i < sim.level.turrets.Count; i++) if (sim.bolts.Count > 0 && Mathf.Abs(sim.bolts[^1].pos.x - sim.level.turrets[i].x) < 30 && Mathf.Abs(sim.bolts[^1].pos.y - sim.level.turrets[i].y) < 1) powerFx.OnTurretFire(i);
                        break;
                    case SimEvent.LevelDone when IsChallenge:
                        ChallengeDone();
                        break;
                    case SimEvent.LevelDone when mode == Mode.Sandbox:
                        state = State.Cleared;
                        ui.ShowCleared("Sandbox", sim.runTime, sim.orbs.FindAll(o => o.got).Count, sim.orbs.Count, sim.wallet, sim.deaths, true);
                        break;
                    case SimEvent.LevelDone when mode == Mode.Playtest:
                        BackToEditor();
                        break;
                    case SimEvent.LevelDone:
                        state = State.Cleared;
                        if (mode == Mode.Story) SaveWallet(sim.wallet);
                        int got = sim.orbs.FindAll(o => o.got).Count;
                        string clearedTitle = mode == Mode.Custom ? $"Custom: {sim.level.name}" : $"Level {levelIndex + 1}: {sim.level.name}";
                        ui.ShowCleared(clearedTitle, sim.runTime, got, sim.orbs.Count, sim.wallet, sim.deaths, mode == Mode.Custom || levelIndex == Levels.Count - 1, mode == Mode.Story ? Levels.TargetSeconds(levelIndex) : 0);
                        break;
                }
            }
            sim.events.Clear();
        }

        void ToggleMute()
        {
            audioFx.ToggleMute();
            ui.SetMuted(audioFx.Muted);
        }

        // Sound and controller rumble for each simulation event (prototype sfx calls and rumble() sites).
        void PlaySound(SimEvent e)
        {
            switch (e)
            {
                case SimEvent.Jump: audioFx.Play("jump"); break;
                case SimEvent.DoubleJump: audioFx.Play("double"); audioFx.Rumble(0.2f, 0.5f, 90); break;
                case SimEvent.Land: audioFx.Land(sim.lastImpact); break;
                case SimEvent.HardLand: audioFx.Land(sim.lastImpact); audioFx.Rumble(0.5f, 0.3f, 120); break;
                case SimEvent.Bonk: case SimEvent.ChainBonk: audioFx.Play("bonk"); break;
                case SimEvent.Orb: audioFx.Play("cell"); break;
                case SimEvent.Checkpoint: audioFx.Play("check"); break;
                case SimEvent.Die: audioFx.Play("die"); audioFx.Rumble(0.8f, 0.6f, 280); break;
                case SimEvent.AcidDeath: audioFx.Play("sizzle"); audioFx.Rumble(0.8f, 0.6f, 280); break;
                case SimEvent.Dud: case SimEvent.NotEnoughOrbs: audioFx.Play("dud"); break;
                case SimEvent.InfuseStart: audioFx.Play("infuse"); break;
                case SimEvent.BayDrain: audioFx.Play("drain", 0.5f + 0.5f * sim.BayFill); break;
                case SimEvent.BayOpen: audioFx.Play("bayOpen"); break;
                case SimEvent.SkillUnlocked: audioFx.Play("skill"); audioFx.Rumble(0.6f, 1f, 500); break;
                case SimEvent.ExitLockedBuzz: audioFx.Play("exitLocked"); audioFx.Rumble(0.4f, 0.3f, 120); break;
                case SimEvent.ExitStart: audioFx.Play("exitZap"); audioFx.Rumble(0.5f, 0.9f, 350); break;
                case SimEvent.ExitPop: audioFx.Play("zapPop"); break;
                case SimEvent.LevelDone: audioFx.Play("win"); break;
                case SimEvent.CatwalkCreak: audioFx.Play("creak"); break;
                case SimEvent.CatwalkCollapse: audioFx.Play("collapse"); break;
                case SimEvent.LiftClank: audioFx.Play("clank"); break;
                case SimEvent.Magnetize: audioFx.Play("magnet"); break;
                case SimEvent.Latch: audioFx.Play("latch"); audioFx.Rumble(0.3f, 0.5f, 90); break;
                case SimEvent.Release: audioFx.Play("release"); break;
                case SimEvent.WallJump: audioFx.Play("wallJump"); audioFx.Rumble(0.25f, 0.4f, 70); break;
                case SimEvent.GlideStart: audioFx.Play("glide"); break;
                case SimEvent.ShieldOn: audioFx.Play("shieldOn"); break;
                case SimEvent.ShieldOff: audioFx.Play("shieldOff"); break;
                case SimEvent.ShieldBlock: audioFx.Play("shieldBlock"); audioFx.Rumble(0.4f, 0.4f, 90); break;
                case SimEvent.Burst: audioFx.Play("burst"); audioFx.Rumble(0.5f, 0.7f, 160); break;
                case SimEvent.BotDown: audioFx.Play("botDown"); break;
                case SimEvent.BotUp: audioFx.Play("botUp", 0.6f); break;
                case SimEvent.TurretFire: audioFx.Play("turret", 0.5f); break;
                case SimEvent.LoaderSense: audioFx.Play("loaderSense", 0.8f); break;
                case SimEvent.LoaderSmash: audioFx.Play("loaderSmash"); audioFx.Rumble(0.9f, 0.4f, 220); break;
                case SimEvent.LoaderDown: audioFx.Play("botDown"); break;
                case SimEvent.LoaderUp: audioFx.Play("botUp", 0.6f); break;
                case SimEvent.MegaSpinWind: audioFx.Play("megaSpin"); break;
                case SimEvent.MegaRecal: audioFx.Play("botDown"); audioFx.Play("loaderSmash", 0.5f); audioFx.Rumble(0.7f, 0.3f, 250); break;
                case SimEvent.MegaHit: audioFx.Play("slamLand"); audioFx.Play("wreck", 0.7f); audioFx.Rumble(0.9f, 0.4f, 260); break;
                case SimEvent.MegaDeflect: audioFx.Play("dud"); break;
                case SimEvent.FlingerSense: audioFx.Play("loaderSense", 0.7f); break;
                case SimEvent.FlingerWindup: audioFx.Play("flingerWind", 0.8f); break;
                case SimEvent.FlingerThrow: audioFx.Play("flingerThrow"); break;
                case SimEvent.RubbleBurst: audioFx.Play("debrisCrash", 0.8f); audioFx.Rumble(0.5f, 0.3f, 160); break;
                case SimEvent.FlingerDestroyed: audioFx.Play("wreck"); audioFx.Rumble(0.6f, 0.4f, 300); break;
                case SimEvent.OrbSmashed: audioFx.Play("orbSmash"); break;
                case SimEvent.ScamperWarn: audioFx.Play("scamperWarn", 0.55f); break;
                case SimEvent.LookoutLock: audioFx.Play("lookoutLock", 0.7f); break;
                case SimEvent.LookoutAlarm: audioFx.Play("lookoutAlarm", 0.8f); break;
                case SimEvent.ScamperSense: audioFx.Play("scamperSense", 0.6f); break;
                case SimEvent.ScamperLeap: audioFx.Play("scamperLeap", 0.7f); break;
                case SimEvent.ScamperCling: audioFx.Play("scamperGrab"); audioFx.Rumble(0.4f, 0.5f, 120); break;
                case SimEvent.ScamperShaken: audioFx.Play("scamperThrow"); break;
                case SimEvent.ScamperStomp: audioFx.Play("scamperStomp"); audioFx.Rumble(0.3f, 0.4f, 80); break;
                case SimEvent.Overwhelmed: audioFx.Play("overwhelmed"); break;
                case SimEvent.TremorStart: audioFx.Play("tremor"); audioFx.Rumble(0.5f, 0.1f, 2500); break;
                case SimEvent.DebrisLoose: audioFx.Play("debrisLoose", 0.6f); break;
                case SimEvent.DebrisCrash: audioFx.Play("debrisCrash"); audioFx.Rumble(0.6f, 0.3f, 160); break;
                case SimEvent.Hurt: audioFx.Play("hurt"); audioFx.Rumble(0.7f, 0.5f, 200); break;
                case SimEvent.GameOver: audioFx.Play("gameOver"); audioFx.Rumble(0.8f, 0.4f, 600); break;
                case SimEvent.Slam: audioFx.Play("slam", 0.7f); break;
                case SimEvent.SlamLand: audioFx.Play("slamLand"); audioFx.Rumble(0.9f, 0.6f, 220); break;
                case SimEvent.ScamperDestroyed: audioFx.Play("wreck", 0.7f); break;
                case SimEvent.LoaderDestroyed: audioFx.Play("wreck"); audioFx.Play("loaderSmash", 0.6f); audioFx.Rumble(0.9f, 0.5f, 400); break;
                case SimEvent.SentrySense: audioFx.Play("sentrySense", 0.7f); break;
                case SimEvent.RollerCharge: audioFx.Play("rollerCharge", 0.7f); break;
                case SimEvent.RollerFire: audioFx.Play("rollerFire", 0.8f); audioFx.Rumble(0.2f, 0.3f, 120); break;
                case SimEvent.SparkerLaunch: audioFx.Play("sparkerLaunch", 0.5f); break;
                case SimEvent.SparkerLock: audioFx.Play("sparkerLock", 0.6f); break;
                case SimEvent.SparkerDive: audioFx.Play("sparkerDive", 0.6f); break;
                case SimEvent.SparkerBurst: audioFx.Play("sparkerBurst", 0.8f); audioFx.Rumble(0.4f, 0.6f, 140); break;
                case SimEvent.SentryDestroyed: audioFx.Play("wreck", 0.8f); break;
                case SimEvent.HatchBreak: audioFx.Play("hatchBreak"); audioFx.Rumble(0.8f, 0.5f, 260); break;
                case SimEvent.WatcherWakes: audioFx.Play("watcherWakes"); audioFx.Rumble(0.4f, 0.1f, 1200); break;
                case SimEvent.LashRear: audioFx.Play("lashRear", 0.7f); break;
                case SimEvent.LashStrike: audioFx.Play("lashStrike"); audioFx.Rumble(0.8f, 0.4f, 220); break;
                case SimEvent.EyeBlastCharge: audioFx.Play("eyeCharge", 0.8f); break;
                case SimEvent.EyeBlastFire: audioFx.Play("eyeFire", 0.7f); break;
                case SimEvent.TentacleHit: audioFx.Play("tentacleHit"); audioFx.Rumble(0.7f, 0.5f, 200); break;
                case SimEvent.TentacleSnap: audioFx.Play("tentacleSnap"); audioFx.Rumble(0.9f, 0.6f, 300); break;
                case SimEvent.WatcherDestroyed: audioFx.Play("watcherOverload"); break;
                case SimEvent.WatcherCrash: audioFx.Play("watcherCrash"); audioFx.Rumble(1f, 0.4f, 900); break;
                case SimEvent.TeleporterOn: audioFx.Play("teleporterOn"); break;
                case SimEvent.GateSink: audioFx.Play("introServo", 0.7f); break;   // placeholders until the audio pass
                case SimEvent.GateRise: audioFx.Play("introServo", 0.8f); audioFx.Rumble(0.4f, 0.3f, 300); break;
            }
        }

        void RevealAfterChargingSigns()
        {
            foreach (Transform t in levelRoot.GetComponentsInChildren<Transform>(true))
                if (t.name == "Sign (after charging)") t.gameObject.SetActive(true);
        }

        void UpdateCamera(float dt)
        {
            var L = sim.level;
            float look = Mathf.Clamp(sim.vx * 0.35f, -140, 140);
            // vertical shafts centre Rivet and look ahead in the direction of falling, clamped roof to floor
            float tx = L.vertical ? Mathf.Clamp(sim.x - W * 0.5f, -140, L.xMax - W) : Mathf.Clamp(sim.x - W * 0.42f + look, -140, L.xMax - W);
            float ty = L.vertical ? Mathf.Clamp(sim.y - H * 0.58f + Mathf.Clamp(sim.vy * 0.12f, -60, 90), L.roof - 60, 40) : Mathf.Clamp(sim.y - 420, L.camMin, 300);
            camX = Mathf.Lerp(camX, tx, 1 - Mathf.Exp(-dt * 5));
            camY = Mathf.Lerp(camY, ty, 1 - Mathf.Exp(-dt * 4));
            // a charging bay is always wholly on screen once he's in it (Matt): the camera catches up as he nears it
            // instead of lagging behind, and never leaves its far wall cut off while he's inside
            var cb = L.cubby;
            if (cb != null && sim.y > cb.top - 150 && sim.y < cb.floor + 150 && sim.x > cb.x0 - 300)
            {
                float need = cb.x1 + 40 - W;
                if (sim.x > cb.x0 - RivetSim.R) camX = Mathf.Max(camX, need);
                else camX = Mathf.Max(camX, Mathf.Lerp(camX, need, 1 - Mathf.Exp(-dt * 10)));
            }
            shake = Mathf.Max(0, shake - dt * 20);
            if (state == State.Playing) shake = Mathf.Max(shake, 3.5f * sim.TremorStrength);   // tremors rattle the screen
            float sx = (Random.value - 0.5f) * shake * 2, sy = (Random.value - 0.5f) * shake * 2;
            float dist = (H / 2 / RivetSpace.PxPerUnit) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            // RIVET's first sight of the eye: the camera eases in on him and the monitor, then back out (no letterbox)
            float push = eyeReactT < 0 ? 0 : 0.75f * Mathf.SmoothStep(0, 1, eyeReactT / 0.6f) * (1 - Mathf.SmoothStep(0, 1, (eyeReactT - (EyeReactLength - 0.45f)) / 0.45f));
            float cxp = camX + W / 2, cyp = camY + H / 2;
            if (push > 0)
            {
                cxp = Mathf.Lerp(cxp, (sim.x + eyeReactAt.x) / 2, push * 0.8f);
                cyp = Mathf.Lerp(cyp, (sim.y + eyeReactAt.y) / 2 - 10, push * 0.8f);
                dist *= 1 - 0.3f * push;
            }
            cam.transform.position = RivetSpace.ToWorld(cxp + sx, cyp + sy, -dist);
            cam.transform.rotation = Quaternion.identity;
        }

        void UpdateVisuals()
        {
            float t = acc / RivetSim.STEP;
            float x = Mathf.Lerp(prevX, sim.x, t), y = Mathf.Lerp(prevY, sim.y, t);
            // just hit: Rivet blinks through his moment of grace
            bool blinkOff = sim.hurtT > 0 && state == State.Playing && (int)(sim.hurtT * 14) % 2 == 1;
            rivetRoot.gameObject.SetActive(!sim.gone && !blinkOff);
            rivetRoot.localPosition = RivetSpace.ToWorld(x, y);
            // teleporting out: Rivet shrinks into the beam, then blinks out at the halfway pop
            float tk = sim.exiting > 0 ? 1 - sim.exiting / RivetSim.EXIT_T : 0;
            rivetRoot.localScale = Vector3.one * (tk <= 0 ? 1 : tk < 0.5f ? Mathf.Lerp(1f, 0.6f, tk * 2) : 0.0001f);
            rivetRoot.localPosition += ReactionOffset();
            UpdateHexEmblem();
            if (fx) fx.UpdateTeleport(sim.exiting > 0, tk, RivetSpace.ToWorld(x, y));
            float sq = sim.squash * 0.18f;
            rivetBody.localScale = new Vector3(bodyBaseScale * (1 + sq), bodyBaseScale * (1 - sq), bodyBaseScale);
            rivetBody.localRotation = Quaternion.Euler(0, 0, -sim.angle * Mathf.Rad2Deg + 5 * Anticipation);

            // the eye lens: a dim ember when Rivet sits still, brightening as it rolls (power 0.3 still .. 1+ moving)
            float pw = sim.power;
            float glow = Mathf.InverseLerp(0.3f, 1.1f, pw);
            UpdateFace(Time.deltaTime, glow);
            flareT = Mathf.Max(0, flareT - Time.deltaTime);
            var coreCol = EyeColor();
            coreMat.SetColor("_EmissionColor", coreCol * Mathf.Lerp(0.12f, 7f, glow * glow + Mathf.Max(0, pw - 1.1f)));
            if (antennaMat) antennaMat.SetColor("_EmissionColor", coreCol * Mathf.Lerp(1.2f, 3.5f, glow));
            rivetLight.color = Color.Lerp(coreCol, Color.white, 0.25f);
            rivetLight.intensity = Mathf.Lerp(0.8f, 8f, glow) + Mathf.Max(0, pw - 1.1f) * 6f;
            rivetLight.range = Mathf.Lerp(1.4f, 4.6f, glow);

            for (int i = 0; i < orbObjs.Count; i++)
            {
                bool got = sim.orbs[i].got || sim.orbs[i].smashed;
                if (sim.orbs[i].smashed && orbObjs[i].activeSelf)
                {
                    // a Corrupted Robot smashed it: it bursts, and nothing goes to the wallet
                    if (loaderFx) loaderFx.OnOrbSmashed(orbObjs[i].transform.position);
                }
                else if (got && orbObjs[i].activeSelf)
                {
                    // sparkle as it's picked up, Rivet squints happily, and a spark flies to the wallet on the HUD
                    if (fx) fx.OrbCollected(orbObjs[i].transform.position);
                    happyT = 0.6f;
                    ui.FlyToWallet(cam.WorldToScreenPoint(orbObjs[i].transform.position));
                }
                if (orbObjs[i].activeSelf == got) orbObjs[i].SetActive(!got);
                if (!got)
                {
                    // slow bob (+/-4 px over 2 s) and spin, phases staggered so a row of orbs doesn't move in lockstep
                    var p = sim.orbs[i].pos;
                    orbObjs[i].transform.localPosition = RivetSpace.ToWorld(p.x, p.y + 4 * Mathf.Sin(Time.time * Mathf.PI + i * 1.3f));
                    orbObjs[i].transform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 1.6f + i) * 35, Time.time * 25 + i * 30);
                    var (glowT, glowOff) = orbGlows[i];
                    glowT.position = orbObjs[i].transform.position + glowOff;
                }
            }
            for (int i = 0; i < checkpointObjs.Count; i++)
            {
                bool on = sim.checkpoints[i].active;
                var glass = checkpointObjs[i].glass;
                // the lantern ramps up over about 0.3 s when it catches, rather than snapping on
                var lantern = checkpointObjs[i].light;
                lantern.intensity = Mathf.MoveTowards(lantern.intensity, on ? 1.8f : 0f, Time.deltaTime * 6f);
                float lit = lantern.intensity / 1.8f;
                if (glass) { glass.EnableKeyword("_EMISSION"); glass.SetColor("_EmissionColor", Color.Lerp(new Color(0.1f, 0.06f, 0.02f), new Color(1f, 0.5f, 0.15f) * 2.2f, lit)); }
            }
            foreach (var (pivot, ch) in chainObjs)
                pivot.localRotation = Quaternion.Euler(0, 0, ch.theta * Mathf.Rad2Deg);

            bool magnetized = sim.MagnetOn || sim.chain != null;
            magnetRing.gameObject.SetActive(magnetized);
            magnetLight.enabled = magnetized;
            if (magnetized) magnetRing.localScale = Vector3.one * (1 + 0.06f * Mathf.Sin(Time.time * 20));

            foreach (var (cwT, cw) in catwalkObjs)
            {
                bool visible = cw.state != RivetSim.CatwalkState.Gone;
                if (cwT.gameObject.activeSelf != visible) cwT.gameObject.SetActive(visible);
                float shakeX = cw.state == RivetSim.CatwalkState.Shaking ? Mathf.Sin(Time.time * 70) * 1.5f : 0;
                cwT.localPosition = RivetSpace.ToWorld(cw.x + cw.w / 2 + shakeX, cw.y + cw.dy);
                cwT.localRotation = Quaternion.Euler(0, 0, -cw.rot * Mathf.Rad2Deg);
            }
            int liftIdx = 0;
            foreach (var (liftT, lift, beacon, light, cableL, cableR) in liftObjs)
            {
                float ly = Mathf.Lerp(lift.prevY, lift.y, t);
                liftT.localPosition = RivetSpace.ToWorld(lift.x + lift.w / 2, ly);
                // cables follow the deck down to its shackles
                float half = lift.w * 0.42f;
                SetCable(cableL, lift.x + lift.w / 2 - half, liftRoofY, RivetSpace.ToWorld(lift.x + lift.w / 2 - half, ly - 9, 0));
                SetCable(cableR, lift.x + lift.w / 2 + half, liftRoofY, RivetSpace.ToWorld(lift.x + lift.w / 2 + half, ly - 9, 0));
                // sinking lifts strobe red while descending; others blink amber
                bool sinkingDown = lift.Dips && lift.dy > 0;
                // acid runs off the deck for a few seconds after it rises back out
                if (fx) fx.UpdateLiftDrip(liftIdx, ly > RivetSim.TOX, RivetSpace.ToWorld(lift.x + lift.w / 2, ly + 14, 0), lift.w / 100f);
                liftIdx++;
                // splash as a sinking lift goes under, if it's on screen
                if (state == State.Playing && lift.prevY < RivetSim.TOX && lift.y >= RivetSim.TOX && lift.x + lift.w > camX - 50 && lift.x < camX + W + 50)
                    audioFx.Play("splash");
                bool on = sinkingDown ? (Time.time * 8 % 1) < 0.5f : (Time.time * 1.5f % 1) < 0.6f;
                beacon.sharedMaterial = sinkingDown ? beaconRedMat : beaconMat;
                beacon.enabled = on;
                light.enabled = on;
                light.color = sinkingDown ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.6f, 0.2f);
            }
            if (bayPlate && sim.level.cubby != null)
                bayPlate.color = sim.cubbyUsed ? new Color(1f, 0.7f, 0.3f) : sim.wallet >= sim.level.cubby.cost ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f);

            // locked exits glow red; The Watcher's teleporter is simply dark until it's destroyed
            var exitCol = sim.ExitLocked ? (sim.level.requires == "watcher" ? new Color(0.03f, 0.04f, 0.035f) : new Color(1f, 0.3f, 0.25f)) : new Color(0.4f, 1f, 0.6f);
            if (fx)
            {
                fx.UpdateExit(exitCol);
                var cb = sim.level.cubby;
                bool inBay = cb != null && sim.x > cb.x0 && sim.x < cb.x1 && sim.y > cb.top && !sim.gone;
                // spent: he charged here, or already had this power (open without a drain)
                bool spent = cb != null && (sim.cubbyUsed || (sim.bayOpen && sim.bayDrained < cb.cost));
                float alive = fx.UpdateBay(inBay, sim.infuse > 0, spent, sim.bayOpen ? 1 : sim.BayFill, RivetSpace.ToWorld(x, y));
                if (cb != null) UpdateBayLook(spent && sim.infuse <= 0 ? 0.3f : alive);
                if (bayMeter) bayMeter.Set(sim.BayFill, sim.bayDraining);
            }
            if (exitLight) exitLight.color = exitCol;
            UpdateArrivalPad();
            if (exitEmitMat) { exitEmitMat.color = exitCol; exitEmitMat.SetColor("_EmissionColor", exitCol * 4f); }
        }

    }
}
