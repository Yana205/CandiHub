using System.Collections.Generic;
using PanDulce.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PanDulce.Runtime
{
    /// <summary>
    /// Composition root. Creates the Core objects, ticks them, and mirrors them onto views.
    /// Nothing else owns sim state.
    ///
    /// Domain reload is OFF in this project, so statics survive between play sessions —
    /// Current is explicitly reset via RuntimeInitializeOnLoadMethod, and every event is
    /// unsubscribed in OnDisable. Missing either produces a second run that behaves subtly
    /// differently from the first (handoff §2, trap 1).
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public static GameRoot Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        [Header("Config")]
        [SerializeField] TuningConfig tuning;
        [SerializeField] PastryDatabase database;

        [Header("Scene wiring")]
        [SerializeField] Camera cam;
        [SerializeField] Transform playRoot;
        [SerializeField] ClothShaker clothShakeRoot;
        [SerializeField] PastryViewPool bodies;
        [SerializeField] FloatingTextPool floats;
        [SerializeField] AimGuideView aim;
        [SerializeField] DangerLineView dangerLine;
        [SerializeField] FoldView fold;
        [SerializeField] TopBarView topBar;
        [SerializeField] BoostBarView boostBar;
        [SerializeField] OrderBubbleView bubble;
        [SerializeField] SignView sign;
        [SerializeField] DisplayCaseView displayCase;
        [SerializeField] CustomerView customer;
        [SerializeField] ServeFlightView serveFlight;
        [SerializeField] GameOverCard gameOverCard;
        [SerializeField] EffectsView effects;
        [SerializeField] NextPlaqueView nextPlaque;
        [SerializeField] PointerInput pointer;
        [SerializeField] SfxPlayer sfx;

        // --- Player help (hint, box warning, helpers, sale effects) ---
        // Built in Awake rather than authored, so none of it touches Main.unity.
        FirstHintView hintView;
        BoxWarningView warningView;
        HelperView helperView;
        SellEffectsView sellFx;
        Transform stageRoot;
        public FirstHint Hint { get; private set; }
        public BoxWarning Warning { get; private set; }
        public SaleStreak Streak { get; private set; }
        public CoinTicker Coins { get; private set; }

        // --- Core state ---
        public MergeSim Sim { get; private set; }
        public ShopDirector Shop { get; private set; }
        public BoostMeter Boost { get; private set; }
        public DayCycle Day { get; private set; }
        public ScoreKeeper Score { get; private set; }
        public CoinPurse Purse { get; private set; }
        public TopOutWatch TopOut { get; private set; }

        /// <summary>Day-old clearance pops tiers 0..this (spec 2026-08-04).</summary>
        public const int ClearanceMaxTier = 1;

        public TuningConfig Tuning => tuning;
        public bool GameOver { get; private set; }
        public float PhysicsMs { get; private set; }

        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        readonly List<(Vector2 pos, int tier)> clearedBuffer = new List<(Vector2, int)>(32);
        Body hovered;
        float serveTimeout = -1f;
        int flyingTier;
        int pendingBubbleTier = -1;     // bubble waits for the walk-in to finish
        float pendingBubbleAt;
        float clockHoldUntil;           // countdown parks (real time) while the bear fades out
        bool heldShown;                 // last frame's aim-guide visibility, for the spawn cue
        float runClock;                 // real seconds since run start — feeds the opening calm
        bool wasBoostReady;             // last frame's Boost.Ready, for the READY! sparkle edge

        // The last dropped body, watched until it lands (vy flips on the bounce) so the
        // tap that placed it gets a visible plop. Cleared on landing, death, and Restart.
        Body watchedDrop;

        // Camera shake — real-time stamps, composing off the camera home read at Awake.
        // Merges thump harder with tier and combo; the boost shake gets its own kick.
        Vector3 camHome;
        float camShakeAt = -1f;
        float camShakeAmp;
        const float CamShakeSec = 0.3f;

        // Hold-to-serve (Yana, 2026-08-08): a press on the wanted dessert swells it for
        // HoldServeSec, then it flies. Release early = cancel; and any press that BEGAN on
        // the dessert never falls through to a drop, so a mistimed tap can neither serve
        // nor dump a pastry onto the pile.
        const float HoldServeSec = 0.3f;
        Body holdTarget;
        float holdT;
        bool pressOnDessert;
        bool wasPointerDown;

        // ---------------------------------------------------------------- lifecycle

        void Awake()
        {
            Current = this;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;

            if (tuning == null) tuning = ScriptableObject.CreateInstance<TuningConfig>();
            camHome = cam != null ? cam.transform.localPosition : Vector3.zero;

            Sim = new MergeSim(tuning);
            Shop = new ShopDirector();
            // Orders only ever ask for desserts the pile can produce right now.
            Shop.Orderable = t => Sim.IsDiscovered(t);
            // A roll cake can't merge further — while one clogs the box, the next
            // customer wants exactly that (and the top of the chain pays double).
            Shop.Craving = () => Sim.HasBodyOfTier(TierTable.Max) ? TierTable.Max : -1;
            // Which color tracks exist, and which tiers each has art for, is the painted
            // sprites' call — the sim just asks. Reaching the donut opens the color rolls.
            Sim.SkinTrackCount = database != null ? database.SkinCount : 1;
            Sim.SkinHasArt = (tier, track) => database != null && database.HasVariant(tier, track);
            Boost = new BoostMeter();
            Day = new DayCycle();
            Score = new ScoreKeeper();
            Purse = new CoinPurse();
            TopOut = new TopOutWatch();

            Shop.Reset(tuning);
            BuildPlayerHelp();
        }

        void BuildPlayerHelp()
        {
            Hint = new FirstHint();
            Warning = new BoxWarning();
            Streak = new SaleStreak();
            Coins = new CoinTicker();

            var fitter = playRoot != null ? playRoot.GetComponentInParent<StageFitter>() : null;
            stageRoot = fitter != null ? fitter.transform : transform;
            UiSkin skin = topBar != null ? topBar.Skin : null;

            hintView = MakeView<FirstHintView>("FirstHint", stageRoot);
            hintView.Init(database);
            helperView = MakeView<HelperView>("Helpers", stageRoot);
            helperView.Init(database, skin);
            sellFx = MakeView<SellEffectsView>("SellEffects", stageRoot);
            sellFx.Init(skin);
            warningView = MakeView<BoxWarningView>("BoxWarning",
                clothShakeRoot != null ? clothShakeRoot.transform : stageRoot);
            warningView.Init();
        }

        static T MakeView<T>(string name, Transform parent) where T : MonoBehaviour
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        /// <summary>World point → stage px, through the real transforms, so a view that was
        /// moved or scaled in the scene is still hit where it is drawn.</summary>
        Vector2 WorldToStage(Vector3 world)
        {
            Vector3 p = stageRoot.InverseTransformPoint(world);
            return new Vector2(p.x / StageCoords.PX, -p.y / StageCoords.PX);
        }

        Vector2 SimToStage(float x, float y)
            => playRoot != null ? WorldToStage(playRoot.TransformPoint(StageCoords.Stage(x, y)))
                                : StageCoords.SimToStage(new Vector2(x, y));

        void OnEnable()
        {
            Sim.Merged += OnMerged;
            Sim.TierDiscovered += OnTierDiscovered;
            Sim.Shaken += OnShaken;
            Shop.CustomerArrived += OnCustomerArrived;
            Shop.StateChanged += OnShopStateChanged;
            if (pointer != null) pointer.Released += OnPointerReleased;
            sellFx.CoinLanded += OnCoinLanded;
        }

        void OnDisable()
        {
            // Mandatory: a missed unsubscribe survives into the next play session.
            Sim.Merged -= OnMerged;
            Sim.TierDiscovered -= OnTierDiscovered;
            Sim.Shaken -= OnShaken;
            Shop.CustomerArrived -= OnCustomerArrived;
            Shop.StateChanged -= OnShopStateChanged;
            if (pointer != null) pointer.Released -= OnPointerReleased;
            if (sellFx != null) sellFx.CoinLanded -= OnCoinLanded;
            if (Current == this) Current = null;
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            if (tuning == null) return;
            Sim.SetConfig(tuning);
            // The authored case order doubles as the spawn menu; progress mode keeps the
            // classic tier 0–3 pick. Re-pushed each frame so Studio edits apply live.
            Sim.SetSpawnPool(displayCase != null && !displayCase.FollowProgress
                             ? displayCase.SeatTiers : null);
            if (sfx != null) sfx.Muted = !tuning.SoundOn;

            // The opening calm: the run's first seconds play slowed and ease up to full
            // tempo. It scales the same dt everything ticks on, so the pile, merges and
            // the customer clock all breathe together — input stays real-time.
            float rawDt = Mathf.Min(0.032f, Time.deltaTime);
            float dt = rawDt * Mathf.Max(0.01f, tuning.TimeScale)
                     * StartCalm.Scale(runClock, tuning.StartCalmSec, tuning.StartCalmScale);
            bool frozen = tuning.Paused || GameOver;
            if (!frozen) runClock += rawDt;

            Day.Tick(dt, tuning.EndOfDay);

            if (!frozen)
            {
                watch.Restart();
                Sim.Tick(dt);
                watch.Stop();
                float sample = (float)watch.Elapsed.TotalMilliseconds;
                PhysicsMs += (sample - PhysicsMs) * 0.1f;

                // The bear's exit and the next countdown used to run in parallel, so the
                // sign was already ticking while the customer was still fading out. The
                // hold (stamped when the shop closes) keeps the clock parked until the
                // walk-out finishes; the sign shows the full wait, frozen, meanwhile.
                Shop.Tick(dt, Sim.Now, tuning, Day.TimerRuns && Time.time >= clockHoldUntil);

                if (TopOut.Tick(dt, Sim.Bodies, Sim.Now, tuning)) EndRun();
                Warning.Tick(Sim.Bodies, Sim.Now, tuning, TopOut);
            }

            UpdateHover();
            UpdateServeHold(rawDt);
            WatchDropLanding();
            SyncViews();
            SyncPlayerHelp(rawDt);
            SwitchStyles();
            ApplyCamShake();
            HandleServeTimeout(dt);
        }

        void SyncPlayerHelp(float dt)
        {
            Body match = null;      // the lowest dessert the held one would merge with
            for (int i = 0; i < Sim.Bodies.Count; i++)
                if (Sim.Bodies[i].tier == Sim.CurTier && (match == null || Sim.Bodies[i].y > match.y))
                    match = Sim.Bodies[i];
            hintView.Sync(tuning.Hint, Hint.Visible(tuning.Hint) && !GameOver, dt, match != null,
                          match != null ? SimToStage(match.x, tuning.DropY) : Vector2.zero,
                          match != null ? SimToStage(match.x, match.y) : Vector2.zero,
                          database != null ? database.Pastry(Sim.CurTier, Sim.CurSkin) : null,
                          TierTable.EffectiveRadius(Sim.CurTier, tuning));

            warningView.Sync(GameOver ? BoxLevel.Calm : Warning.Level, Warning.SecondsLeft,
                             tuning.TopOutLine, tuning.WallLeft, tuning.WallRight, dt);

            helperView.Sync(tuning.Helper, Streak.Count, Purse.Coins, tuning.HelperShakeCost,
                            tuning.HelperTossCost, Sim.HasAnyUpToTier(ClearanceMaxTier),
                            Sim.Bodies.Count > 0, GameOver ? BoxLevel.Calm : Warning.Level, dt);

            bool holding = holdTarget != null;
            sellFx.SyncHold(holding, holding ? SimToStage(holdTarget.x, holdTarget.y) : Vector2.zero,
                            holding ? TierTable.Er(holdTarget, tuning) * 1.5f : 0f, holdT / HoldServeSec);
        }

        /// <summary>
        /// Playtest keys, Editor and development builds only: 1 2 3 pick the hint (and show it
        /// again), 4 is the original buttons, 5 6 7 pick the helper. Writes to Tuning, so the
        /// last pick is what the asset keeps.
        /// </summary>
        void SwitchStyles()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var kb = Keyboard.current;
            if (kb == null) return;
            int hint = kb.digit1Key.wasPressedThisFrame ? 1 : kb.digit2Key.wasPressedThisFrame ? 2
                     : kb.digit3Key.wasPressedThisFrame ? 3 : 0;
            if (hint > 0) { tuning.Data.hintStyle = hint; Hint.ShowAgain(); }
            int helper = kb.digit4Key.wasPressedThisFrame ? 0 : kb.digit5Key.wasPressedThisFrame ? 1
                       : kb.digit6Key.wasPressedThisFrame ? 2 : kb.digit7Key.wasPressedThisFrame ? 3 : -1;
            if (helper >= 0) tuning.Data.helperStyle = helper;
#endif
        }

        void OnCoinLanded(int value)
        {
            Coins.Land(value);
            if (topBar != null) topBar.BumpCoins();
            if (sfx != null) sfx.Play("coin");
        }

        /// <summary>
        /// The plop: the dropped body falls with vy &gt; 0 (y-down) until its first bounce
        /// flips it — that flip is the landing, wherever it happens (cloth or pile). A
        /// body that merged on arrival is dead by now and the merge burst covers it.
        /// </summary>
        void WatchDropLanding()
        {
            if (watchedDrop == null) return;
            if (!watchedDrop.dead && watchedDrop.vy > 0f) return;
            if (!watchedDrop.dead && effects != null)
                effects.LandPuff(new Vector2(watchedDrop.x,
                                             watchedDrop.y + TierTable.Er(watchedDrop, tuning)
                                                           * tuning.TierShape(watchedDrop.tier).y),
                                 tuning.ParticleScale);
            watchedDrop = null;
        }

        /// <summary>Decaying two-axis wobble around the camera's resting position.</summary>
        void ApplyCamShake()
        {
            if (cam == null || camShakeAt < 0f) return;
            float k = (Time.time - camShakeAt) / CamShakeSec;
            if (k >= 1f)
            {
                cam.transform.localPosition = camHome;
                camShakeAt = -1f;
                return;
            }
            float px = camShakeAmp * (1f - k) * (1f - k) * StageCoords.PX;
            cam.transform.localPosition = camHome + new Vector3(
                Mathf.Sin(k * 25f) * px, Mathf.Sin(k * 33f + 1.7f) * px * 0.7f, 0f);
        }

        /// <summary>Thump the camera — later calls only ever raise the current amplitude.</summary>
        void CamShake(float ampStagePx)
        {
            if (camShakeAt >= 0f && camShakeAmp > ampStagePx) return;
            camShakeAt = Time.time;
            camShakeAmp = ampStagePx;
        }

        /// <summary>
        /// The serve press: began on the wanted dessert, held on it for HoldServeSec →
        /// serve. Runs on REAL time — the opening calm slows the pile, not the player's
        /// hands. hovered is this frame's servable hit, so "slid off" and "it merged
        /// away mid-press" are both just hovered != holdTarget.
        /// </summary>
        void UpdateServeHold(float rawDt)
        {
            bool down = pointer != null && pointer.IsDown;
            if (down && !wasPointerDown)
            {
                holdTarget = hovered;
                holdT = 0f;
                pressOnDessert = holdTarget != null;
            }
            wasPointerDown = down;

            if (holdTarget == null) return;
            if (!down || GameOver || hovered != holdTarget) { holdTarget = null; return; }

            holdT += rawDt;
            if (holdT < HoldServeSec) return;
            Body target = holdTarget;
            holdTarget = null;
            Serve(target);
        }

        /// <summary>
        /// The bell announces the visit, but the ORDER stays secret until the bear reaches
        /// the counter: rings, hover and tap-to-serve all reveal with the bubble, not the
        /// chime. pendingBubbleTier doubles as the walk-in tracker, so everything unlocks
        /// on the exact frame the bubble pops.
        /// </summary>
        bool OrderRevealed => Shop.OrderActive && pendingBubbleTier < 0;

        void UpdateHover()
        {
            hovered = null;
            if (pointer == null || !OrderRevealed || GameOver) return;
            float tol = Application.isMobilePlatform ? 16f : 6f;
            hovered = Sim.ServableAt(pointer.SimPosition.x, pointer.SimPosition.y, Shop.OrderTier, tol);
        }

        void SyncViews()
        {
            if (pendingBubbleTier >= 0 && Time.time >= pendingBubbleAt)
            {
                if (bubble != null) bubble.Show(pendingBubbleTier, Time.time,
                                                CoinPurse.ServePay(tuning, pendingBubbleTier));
                if (sfx != null) sfx.Play("pop");   // the reveal gets its own beat
                pendingBubbleTier = -1;
            }

            if (clothShakeRoot != null) clothShakeRoot.Sync(Sim.ShakeOffset());

            // Rings only once the bear has arrived, and they drop when the serve launches.
            if (bodies != null) bodies.Sync(Sim, tuning.SizeScale,
                                            OrderRevealed ? Shop.OrderTier : -1, hovered,
                                            holdTarget, holdT / HoldServeSec);
            if (floats != null) floats.Sync(Sim);

            bool canDrop = Day.CanDrop && Sim.CanDropNow && !GameOver;
            if (aim != null) aim.Sync(canDrop, pointer != null ? pointer.AimX : SimField.CX,
                                      Sim.CurTier, Sim.CurSkin, tuning.SizeScale,
                                      tuning.WallLeft, tuning.WallRight);

            // "Here it comes": the held pastry is HIDDEN for the whole drop cooldown, so the
            // moment it visually appears above the cloth is this rising edge — not the Drop()
            // that queued it. Firing from the edge also covers the start-of-day grace, the
            // fold reopening and Restart, which Drop() never sees.
            if (canDrop && !heldShown && aim != null && effects != null)
                effects.NextReady(aim.HeldSimPos, Sim.CurTier, tuning.ParticleScale);
            heldShown = canDrop;

            // The dashed line stays as the edit-mode handle for the lose height; in play
            // BoxWarningView speaks for it, and only when there is something to say.
            if (dangerLine != null)
                dangerLine.Sync(false, false, tuning.TopOutLine, false, Sim.Now,
                                tuning.WallLeft, tuning.WallRight);

            if (fold != null) fold.Sync(Day.CloseT, CurrentClothColor);
            if (topBar != null) topBar.Sync(Shop.Served, Coins.Shown(Purse.Coins));
            if (boostBar != null) boostBar.ShowButtons(OriginalButtons);
            if (boostBar != null && OriginalButtons)
            {
                // Finger-on-face state feeds the press squash; the READY rising edge earns
                // sparkles on the button so the charge-up visibly pays off.
                bool down = pointer != null && pointer.IsDown && tuning.BoostsOn && !GameOver;
                boostBar.SetPressed(down && HitStage(pointer.SimPosition, boostBar.ButtonRect),
                                    down && HitStage(pointer.SimPosition, boostBar.ClearanceRect));
                bool boostReady = Boost.Ready && tuning.BoostsOn && !GameOver;
                if (boostReady && !wasBoostReady)
                {
                    if (effects != null)
                        effects.SparkleWorld(boostBar.ButtonWorldCenter, tuning.ParticleScale);
                    if (sfx != null) sfx.Play("pop");
                }
                wasBoostReady = boostReady;

                boostBar.Sync(Boost.Charge, Boost.Ready, tuning.BoostsOn, Sim.Now);
                boostBar.SyncClearance(Purse.Coins, tuning.ClearanceCost,
                                       Sim.HasAnyUpToTier(ClearanceMaxTier), Sim.Now);
            }
            // arriving == the walk-in is still pending; NOT !OrderRevealed, which also
            // covers the serve flight — the sign must keep reading "now serving" then.
            if (sign != null) sign.Sync(Shop.State, Shop.SecondsShown, pendingBubbleTier >= 0);
            if (displayCase != null) displayCase.Sync(Sim);
            // The plaque keeps showing the OLD preview while the fresh deal is still hidden
            // by the drop cooldown, and swaps on the same rising edge that pops the held
            // dessert into view — Drop() advances NextTier instantly, and mirroring that
            // frame put "NEXT" a beat ahead of what the player could see.
            if (nextPlaque != null && canDrop) nextPlaque.Sync(Sim.NextTier, Sim.NextSkin);
        }

        bool OriginalButtons => tuning.Helper == HelperStyle.Original;

        Color CurrentClothColor
            => Palette.ClothSwatches[Mathf.Abs(tuning.ClothColorIndex) % Palette.ClothSwatches.Length];

        // ---------------------------------------------------------------- input

        void OnPointerReleased(Vector2 simPos)
        {
            if (GameOver)
            {
                // The card's only control is Play again.
                if (gameOverCard != null && HitStage(simPos, gameOverCard.ButtonRect)) Restart();
                return;
            }

            HelperTap tap = helperView.Hit(tuning.Helper, SimToStage(simPos.x, simPos.y));
            if (tap != HelperTap.None)
            {
                pressOnDessert = false;
                if (!(tap == HelperTap.Shake ? BuyShake() : TossSmall(tuning.HelperTossCost)))
                    helperView.Deny(tap);
                return;
            }

            if (boostBar != null && OriginalButtons && tuning.BoostsOn && HitStage(simPos, boostBar.ButtonRect))
            {
                if (!TryShake()) boostBar.Deny(Sim.Now);
                else boostBar.FireShake(Sim.Now);
                return;
            }

            if (boostBar != null && OriginalButtons && tuning.BoostsOn && HitStage(simPos, boostBar.ClearanceRect))
            {
                if (!TryClearance()) boostBar.DenyClearance(Sim.Now);
                else
                {
                    boostBar.FireClearance(Sim.Now);
                    if (effects != null)
                        effects.SparkleWorld(boostBar.ClearanceWorldCenter, tuning.ParticleScale);
                }
                return;
            }

            // Serving is HOLD-based (UpdateServeHold) — a release never serves. Any press
            // that began on the wanted dessert is fully consumed here, and so is a release
            // over it, so neither a too-short hold nor a stray tap dumps a pastry onto the
            // pile the player was aiming at.
            if (pressOnDessert)
            {
                pressOnDessert = false;
                return;
            }
            if (OrderRevealed)
            {
                float tol = Application.isMobilePlatform ? 16f : 6f;
                if (Sim.ServableAt(simPos.x, simPos.y, Shop.OrderTier, tol) != null) return;
            }

            if (Day.CanDrop && Sim.Drop(pointer.AimX, true))
            {
                // MakeBody appends, so the drop is the newest body — watch it for the plop.
                watchedDrop = Sim.Bodies.Count > 0 ? Sim.Bodies[Sim.Bodies.Count - 1] : null;
                if (sfx != null) sfx.Play("drop");
            }
        }

        /// <summary>Stage-space hit test — the bars live in stage px, not sim px.</summary>
        static bool HitStage(Vector2 simPos, Rect stageRect)
        {
            Vector2 stage = StageCoords.SimToStage(simPos);
            return stageRect.Contains(stage);
        }

        // ---------------------------------------------------------------- actions

        public bool TryShake()
        {
            if (!tuning.BoostsOn || !Boost.Ready || !Day.CanShake || GameOver) return false;
            Boost.Spend();
            Sim.DoShake();
            return true;
        }

        /// <summary>Ignores charge and cooldown — for the Tweaks window's Fire shake button.</summary>
        public void ForceShake() => Sim.DoShake();

        /// <summary>
        /// Day-old clearance: pay coins, pop every tier-0/1 pastry. Denies without
        /// spending when broke or when there is nothing to clear (spec 2026-08-04).
        /// </summary>
        public bool TryClearance()
        {
            return tuning.BoostsOn && TossSmall(tuning.ClearanceCost);
        }

        /// <summary>A shake paid in coins — the TwoIcons helper has no charge meter.</summary>
        bool BuyShake()
        {
            if (!Day.CanShake || GameOver || Sim.Bodies.Count == 0) return false;
            if (!Purse.TrySpend(tuning.HelperShakeCost)) return false;
            Sim.DoShake();
            return true;
        }

        /// <summary>Clears the two smallest desserts. cost 0 is the free one from the stamp card.</summary>
        bool TossSmall(int cost)
        {
            if (!Day.CanShake || GameOver) return false;
            if (!Sim.HasAnyUpToTier(ClearanceMaxTier)) return false;
            if (!Purse.TrySpend(cost)) return false;

            clearedBuffer.Clear();
            Sim.RemoveUpToTier(ClearanceMaxTier, clearedBuffer);
            if (effects != null)
                for (int i = 0; i < clearedBuffer.Count; i++)
                    effects.MergeBurst(clearedBuffer[i].pos, clearedBuffer[i].tier,
                                       TierTable.EffectiveRadius(clearedBuffer[i].tier, tuning),
                                       tuning.ParticleScale);
            Sim.AddFloat(SimField.CX, 120f, "Small ones cleared!");
            if (sfx != null) sfx.Play("serve");
            return true;
        }

        void Serve(Body b)
        {
            flyingTier = b.tier;
            int flyingSkin = b.skin;
            Vector2 stage = StageCoords.SimToStage(new Vector2(b.x, b.y));
            if (effects != null) effects.ServeBurst(new Vector2(b.x, b.y), b.tier, tuning.ParticleScale);
            Sim.RemoveForServe(b);
            Shop.ServeInFlight = true;

            // Keep a timeout so a missed animation callback cannot strand the flyer (§7.6).
            serveTimeout = tuning.FlySec + 0.6f;

            if (serveFlight != null)
            {
                serveFlight.Launch(flyingTier, flyingSkin, stage, tuning.FlySec, CompleteServe);
                if (effects != null) effects.FollowFlyer(serveFlight.FlyerTransform, tuning.ParticleScale);
            }
            else
                CompleteServe();
        }

        void CompleteServe()
        {
            if (!Shop.ServeInFlight) return;
            serveTimeout = -1f;
            int orderTier = Mathf.Max(0, Shop.OrderTier);
            if (effects != null)
            {
                effects.StopFollow();
                // The handover pops at the counter too — pickup already bursts, but the
                // moment the pastry reaches the bear used to pass silently.
                effects.ServeBurst(StageCoords.StageToSim(ServeFlightView.Target),
                                   orderTier, tuning.ParticleScale);
            }
            Shop.CompleteServe(Sim.Now, tuning);
            Score.AddServe(orderTier);
            // The money appears where the customer is, on the handover — not over the pile a
            // second earlier — and the chip counts it as the coins arrive.
            int pay = CoinPurse.ServePay(tuning, orderTier);
            Purse.Add(pay);
            Coins.Launch(pay);
            Vector2 counter = serveFlight != null
                ? WorldToStage(serveFlight.transform.TransformPoint(StageCoords.Stage(ServeFlightView.Target)))
                : ServeFlightView.Target;
            sellFx.Sale(pay, counter, topBar != null ? WorldToStage(topBar.CoinWorldPosition) : counter);
            if (tuning.Helper == HelperStyle.SaleReward && Streak.AddSale())
            {
                helperView.CardFull();
                TossSmall(0);
            }
            if (sfx != null) sfx.Play("serve");
            if (customer != null) customer.Celebrate();
            pendingBubbleTier = -1;
            if (bubble != null) bubble.Hide();
        }

        void HandleServeTimeout(float dt)
        {
            if (serveTimeout < 0f) return;
            serveTimeout -= dt;
            if (serveTimeout > 0f) return;
            if (serveFlight != null) serveFlight.Cancel();
            CompleteServe();
        }


        // ---------------------------------------------------------------- run lifecycle

        void EndRun()
        {
            if (GameOver) return;
            GameOver = true;
            // The run used to force the cloth shut here and let the fold do the talking.
            // Rotated almost flat, those two flaps read as a pair of stacked capsules right
            // under the "Sold out!" card — so the card talks and the shop stays open
            // (Yana, 2026-08-10). GameOver already blocks drops, shakes and serves; the fold
            // was never the thing enforcing that. End-of-day still folds as before.
            bool newBest = Score.CommitBest();
            if (serveFlight != null) serveFlight.Cancel();
            Shop.ServeInFlight = false;
            if (gameOverCard != null) gameOverCard.Show(Score.Score, Score.Best, newBest);
        }

        public void Restart()
        {
            GameOver = false;
            serveTimeout = -1f;
            pendingBubbleTier = -1;
            heldShown = false;          // the first pastry of the new run gets its cue
            runClock = 0f;              // the new run opens calm again
            wasBoostReady = false;      // the new run's first READY! sparkles again
            watchedDrop = null;
            holdTarget = null;
            pressOnDessert = false;
            Day.Reset();
            Sim.ResetRun();
            Shop.Reset(tuning);
            clockHoldUntil = 0f;        // Reset's Closed event stamps a hold; the bear hard-Leaves
            Boost.Reset();
            Score.ResetRun();
            Purse.Reset();
            Coins.Reset();
            sellFx.Clear();
            Streak.Reset();
            Warning.Reset();
            TopOut.Reset();
            if (gameOverCard != null) gameOverCard.Hide();
            if (bubble != null) bubble.Hide();
            if (customer != null) customer.Leave();
            if (serveFlight != null) serveFlight.Cancel();
            if (effects != null) effects.StopFollow();
        }

        // ---------------------------------------------------------------- events

        void OnMerged(int tier, Vector2 pos, int comboN)
        {
            Boost.AddMerge(tuning.ChargePerMerge);
            Hint.OnMerge();
            Score.AddMerge(tier, comboN);
            // Burst radius follows the dessert's real size, so a 200% purin bursts 200% wide.
            // Combos escalate the burst (capped at 2x) and a x3 chain earns the discovery
            // sparkle — the sim already floats "Combo N!", this makes the pile agree.
            float punch = tuning.ParticleScale * Mathf.Min(2f, 1f + 0.3f * (comboN - 1));
            if (effects != null)
            {
                effects.MergeBurst(pos, tier, TierTable.EffectiveRadius(tier, tuning), punch);
                if (comboN >= 3) effects.Discovery(pos, tuning.ParticleScale * 0.7f);
            }
            // Small merges stay quiet; big desserts and chains thump the screen a little.
            if (tier >= 2 || comboN >= 2)
                CamShake(Mathf.Min(5f, 1f + 0.8f * tier + 1.2f * (comboN - 1)));
            if (sfx != null) sfx.Play("merge", tier);
        }

        void OnTierDiscovered(int tier, Vector2 pos)
        {
            Score.AddDiscovery();
            // The celebration names the dessert — "New in the case!" never said WHAT was
            // new, and the case reveal is easy to miss while watching the pile. "Recipe
            // found" is the story frame: every discovery recovers a page of grandma's book.
            string name = database != null ? database.Name(tier) : null;
            Sim.AddFloat(pos.x, pos.y - TierTable.EffectiveRadius(tier, tuning) - 26f,
                         string.IsNullOrEmpty(name) ? "Recipe found!" : $"Recipe found! {name}");
            if (effects != null) effects.Discovery(pos, tuning.ParticleScale);
            // The case seat plays its reveal (silhouette → dessert) and earns sparkles of
            // its own, sized by how loud the chosen reveal style wants to be.
            if (displayCase != null && displayCase.TryReveal(tier, out Vector3 casePos)
                && effects != null)
                effects.SparkleWorld(casePos, tuning.ParticleScale * displayCase.RevealSparkle);
            if (sfx != null) sfx.Play("disco");
        }

        void OnShaken()
        {
            if (effects != null) effects.ShakeDust(tuning.ShakeDuration, tuning.ParticleScale);
            CamShake(3.5f);
            if (sfx != null) sfx.Play("shake");
        }

        void OnCustomerArrived(int orderTier)
        {
            if (sfx != null) sfx.Play("chime");
            if (customer != null) customer.Arrive(tuning.EntranceTime);
            pendingBubbleTier = orderTier;
            pendingBubbleAt = Time.time + tuning.EntranceTime;
        }

        void OnShopStateChanged(ShopState state)
        {
            if (state != ShopState.Closed) return;
            pendingBubbleTier = -1;
            if (bubble != null) bubble.Hide();
            // Waddle out, don't vanish — Restart still hard-Leaves after this fires.
            if (customer != null) customer.Depart(tuning.EntranceTime);
            // "next customer in" starts counting only once that walk-out has finished.
            clockHoldUntil = Time.time + tuning.EntranceTime;
        }

        // ---------------------------------------------------------------- editor hooks

        public void EditorWire(TuningConfig cfg, PastryDatabase db, Camera camera, Transform play,
                               ClothShaker shaker, PastryViewPool pastryPool,
                               FloatingTextPool textPool,
                               AimGuideView aimGuide, DangerLineView danger, FoldView foldView,
                               TopBarView top, BoostBarView boost, OrderBubbleView orderBubble,
                               SignView signView, DisplayCaseView caseView, CustomerView customerView,
                               ServeFlightView flight, GameOverCard card, NextPlaqueView plaque,
                               EffectsView effectsView, PointerInput input, SfxPlayer audio)
        {
            tuning = cfg; database = db; cam = camera; playRoot = play;
            clothShakeRoot = shaker; bodies = pastryPool;
            floats = textPool; aim = aimGuide;
            dangerLine = danger; fold = foldView; topBar = top; boostBar = boost;
            bubble = orderBubble; sign = signView; displayCase = caseView;
            customer = customerView; serveFlight = flight; gameOverCard = card;
            nextPlaque = plaque; effects = effectsView; pointer = input; sfx = audio;
        }

        public PastryDatabase Database => database;
    }
}
