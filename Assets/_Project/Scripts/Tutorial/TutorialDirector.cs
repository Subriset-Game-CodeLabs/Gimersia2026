using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public class TutorialDirector : MonoBehaviour
{
    public enum TutorialStepId
    {
        IntroGate_0_0,
        Step_1_1_SelectAndMoveSingleSpirit,
        Step_1_2_MultiSelectSpirits,
        Step_1_3a_CleanDirtyGridWithTeamwork,
        Step_1_3b_GrowInitialSprout,
        Step_1_4_GrowTreeToCompleteAndCancelTip,
        Step_1_5_ChooseTreeElement,
        Step_1_6_Day1FreePreparation,
        Step_2_1_ElementalWeaknessAndAttack,
        Step_2_2_ElementTreeDefenseAndHealing,
        Step_2_3_SurvivalWinLoseCondition,
        Step_2_4_RogueliteBlessingCard,
        Step_5_1_FreePlayMode,
        Step_5_2_VictoryCondition,
        TutorialCompleted
    }

    [Serializable]
    public class TutorialBoardPage
    {
        [Tooltip("Opsional: Sprite gambar yang ditampilkan pada komponen Image board untuk halaman ini.")]
        public Sprite pageSprite;
        [Tooltip("Opsional: Child GameObject khusus untuk halaman ini (aktif hanya saat halaman ini tampil).")]
        public GameObject pageObject;
        [Tooltip("Opsional: Label tombol khusus di halaman ini. Kosongkan untuk memakai label default.")]
        public string customButtonLabel;
    }

    [Serializable]
    public class TutorialImageBoardConfig
    {
        [Tooltip("Centang untuk memunculkan UI Image Board besar pada fase ini.")]
        public bool enabled = false;
        [Tooltip("Opsional: Override GameObject Image Board khusus untuk step ini. Kosongkan jika memakai Default Image Board di TutorialDirector.")]
        public GameObject customBoardObject;
        [Tooltip("Opsional: Override komponen Image target tempat Sprite halaman dipasang.")]
        public Image customDisplayImage;
        [Tooltip("Opsional: Override tombol Next Page pada board khusus ini.")]
        public Button customNextButton;
        [Tooltip("Opsional: Override teks TMP pada tombol Next Page board khusus ini.")]
        public TMP_Text customNextButtonText;
        [Tooltip("Daftar halaman (page) board. Klik tombol Next berpindah halaman sampai halaman terakhir lalu menutup board.")]
        public List<TutorialBoardPage> pages = new List<TutorialBoardPage>();
        [Tooltip("Teks tombol saat masih ada halaman berikutnya.")]
        public string nextPageButtonLabel = "Next";
        [Tooltip("Teks tombol saat berada di halaman terakhir untuk menutup board.")]
        public string finishBoardButtonLabel = "Got It";
    }

    [Serializable]
    public class TutorialStepSlot
    {
        public TutorialStepId stepId;
        public string stepCode = "1.1";
        public string stepTitle = "Select & Move 1 Spirit";

        [Header("Large Image Board (Sebelum & Sesudah Bubble Chat)")]
        [Tooltip("Image Board besar yang muncul SEBELUM UI Bubble Chat tampil (game otomatis pause selama board tampil).")]
        public TutorialImageBoardConfig beforeBubbleBoard = new TutorialImageBoardConfig();
        [Tooltip("Image Board besar yang muncul SETELAH UI Bubble Chat selesai & menghilang (game otomatis pause selama board tampil).")]
        public TutorialImageBoardConfig afterBubbleBoard = new TutorialImageBoardConfig();

        [Header("Bubble Chat Slot & Slide Movement")]
        public bool showBubbleChat = true;
        [Tooltip("Opsional: Drag GameObject Bubble Chat dari Hierarchy untuk step ini. Kosongkan (None) jika memakai Default Bubble UI.")]
        public GameObject customBubbleChatObject;
        [Tooltip("Posisi awal Bubble Chat di luar sebelah kiri layar (Anchored Position).")]
        public Vector2 slideFromPosition = new Vector2(-1430f, -330f);
        [Tooltip("Posisi tujuan Bubble Chat di layar.")]
        public Vector2 slideToPosition = new Vector2(-521f, -330f);
        public Sprite featureIcon;
        [TextArea(2, 4)]
        public string bubbleMessage;
        [Tooltip("Opsional: Drag komponen TMP_Text dari dalam BubbleChat agar teks masuk langsung ke objek tersebut.")]
        public TMP_Text customMessageText;
        public bool showGotItButton = false;
        public string gotItButtonLabel = "Got It";

        [Header("Optional ScriptableObject Dialogue & Visual Cues")]
        public ScriptableObject optionalDialogueData;
        public Transform worldTargetCueAnchor;
        public RectTransform hudHighlightTarget;

        [Header("Step Events")]
        public UnityEvent onStepStarted;
        public UnityEvent onStepCompleted;
    }

    public static TutorialDirector Instance { get; private set; }

    [Header("Core References")]
    [SerializeField] private TutorialBubbleUI _defaultBubbleUI;
    [SerializeField] private MonoBehaviour _dialogueController;
    [SerializeField] private GameObject _worldMarkerIndicator;
    [SerializeField] private RectTransform _hudHighlightRing;

    [Header("Large Image Board UI References")]
    [Tooltip("GameObject root UI Image Board besar di layar (otomatis ditambahkan CanvasGroup untuk Fade In/Out).")]
    [SerializeField] private GameObject _defaultImageBoardRoot;
    [Tooltip("Komponen Image di dalam Image Board yang menampilkan gambar/sprite tiap halaman.")]
    [SerializeField] private Image _defaultImageBoardDisplayImage;
    [Tooltip("Tombol Next Page di dalam Image Board untuk berpindah halaman hingga menutup board.")]
    [SerializeField] private Button _defaultImageBoardNextButton;
    [Tooltip("Opsional: Komponen TMP_Text pada tombol Next Page di Image Board.")]
    [SerializeField] private TMP_Text _defaultImageBoardNextButtonText;
    [Tooltip("Durasi animasi Fade In dan Fade Out (detik) saat Image Board muncul dan menghilang.")]
    [SerializeField, Min(0.05f)] private float _imageBoardFadeDuration = 0.35f;

    [Header("HUD Interactable Locking (Berlaku Sebelum Step 2.2)")]
    [Tooltip("Drag HUD_Canvas ke sini. Mulai dari Step 2.2 ke atas seluruh HUD otomatis bebas diakses.")]
    [SerializeField] private Canvas _hudCanvas;
    [Tooltip("Masukkan Button Pause Menu (atau root PauseUI) dan objek UI yang harus SELALU bisa diklik selama Step 1.1 - 2.1.")]
    [SerializeField] private List<GameObject> _alwaysInteractableHudObjects = new List<GameObject>();
    [Tooltip("Opsional: Referensi langsung tombol Start Night Wave Early agar otomatis terbuka di Step 1.6.")]
    [SerializeField] private Selectable _startNightEarlySelectable;
    [Tooltip("Opsional: Referensi langsung tombol BAG HUD / Backpack.")]
    [SerializeField] private Selectable _bagHudSelectable;
    [Tooltip("Opsional: Referensi langsung tombol ElementWeaknessGuide agar otomatis terbuka di Step 2.1.")]
    [SerializeField] private Selectable _elementWeaknessSelectable;
    [Tooltip("Opsional: Root UI TreeElementPanel (Elemen Pohon Panel).")]
    [SerializeField] private GameObject _treeElementPanelRoot;
    [Tooltip("Opsional: Referensi langsung tombol Heal Tree di dalam TreeElementPanel.")]
    [SerializeField] private Selectable _healTreeSelectable;
    [Tooltip("Root UI Roguelite Blessing Card (NightRewardHUD). Otomatis dicari jika kosong.")]
    [SerializeField] private GameObject _nightRewardHudRoot;

    [Header("Target References (Day 1 - Auto-Detected / Filled by Prefab Marker)")]
    [SerializeField] private BlockView _spiritSpawnBlockTarget;
    [SerializeField] private BlockView _firstDirtyBlockTarget;
    [SerializeField] private TreeNode _firstTreeTarget;
    [SerializeField] private BlockView _reservedDay2CleanBlock;

    [Header("Wave 1 - Night 1 & Finale Settings (Step 2.1 - 5.2)")]
    [Tooltip("Mulai dari Step 2.2 ke atas: lama detik Bubble Chat muncul sebelum otomatis menghilang kembali.")]
    [SerializeField, Min(0.5f)] private float _autoHideBubbleDuration = 5.0f;

    [Tooltip("Step 2.1: Detik tunda SETELAH musuh pertama kali spawn sebelum game di-pause sejenak & bubble chat 2.1 muncul.")]
    [SerializeField, Min(0f)] private float _step2_1DelayAfterFirstEnemySpawn = 4.0f;

    [Tooltip("Step 2.2: Prefab musuh khusus yang akan spawn di dekat pohon elemen.")]
    [SerializeField] private GameObject _step2_2EnemyPrefab;
    [Tooltip("Step 2.2: Asset EnemyDefinition (misal SkeletonDefinition) agar EnemyController aktif dan menyerang pohon.")]
    [SerializeField] private EnemyDefinition _step2_2EnemyDefinition;
    [Tooltip("Step 2.2: Transform posisi spawn musuh di scene game (dekat pohon yang bisa diserang).")]
    [SerializeField] private Transform _step2_2EnemySpawnPoint;
    [Tooltip("Step 2.2: Opsional - Pohon elemen target yang diserang (biarkan None agar otomatis memakai pohon elemen pertama).")]
    [SerializeField] private TreeNode _step2_2TargetTreeOverride;
    [Tooltip("Step 2.2: Detik tunda setelah Step 2.1 selesai sebelum musuh 2.2 di-spawn.")]
    [SerializeField, Min(0f)] private float _step2_2DelayBeforeEnemySpawn = 1.0f;
    [Tooltip("Step 2.2: Detik jeda setelah musuh mati & HP pohon turun menjadi 50% sebelum berlanjut ke Step 2.3.")]
    [SerializeField, Min(0.5f)] private float _step2_2PostKillHoldSeconds = 2.5f;

    [Tooltip("Step 2.3: Detik tunda setelah Step 2.2 selesai sebelum tutorial 2.3 muncul.")]
    [SerializeField, Min(0f)] private float _step2_3DelayAfterStep2_2 = 1.5f;

    [Tooltip("Step 5.2: Detik jeda setelah Bubble Step 5.1 menghilang sebelum Bubble Step 5.2 muncul.")]
    [SerializeField, Min(0f)] private float _step5_2DelayAfterStep5_1 = 1.5f;

    [Header("Tutorial Steps Configuration (1.1 - 5.2)")]
    [SerializeField] private List<TutorialStepSlot> _steps = new List<TutorialStepSlot>();

    public TutorialStepId CurrentStep { get; private set; } = TutorialStepId.IntroGate_0_0;

    private readonly Dictionary<Selectable, bool> _originalHudInteractableStates = new Dictionary<Selectable, bool>();
    private readonly Dictionary<Collider, bool> _lockedOtherTreeColliders = new Dictionary<Collider, bool>();
    private readonly Dictionary<Selectable, bool> _lockedRogueliteSelectables = new Dictionary<Selectable, bool>();

    private PhaseManager _boundPhaseManager;
    private int _selectedSpiritCount;
    private bool _singleSpiritSelectedFlag;
    private bool _singleSpiritMovedFlag;
    private Vector3 _trackedSpiritStartPos;
    private SpiritController _trackedSpirit;
    private bool _gotItClickedFlag;
    private bool _day1FinishedFlag;
    private bool _night1RewardStartedFlag;
    private bool _day2StartedFlag;
    private bool _step2_2ScriptedEnemyKilledFlag;
    private bool _step2_2PostKillHoldFinishedFlag;
    private bool _isTutorialTimePaused;
    private BlockView _step2_2TargetBlock;

    private Coroutine _tutorialFlowRoutine;
    private Coroutine _activeAutoHideRoutine;
    private Coroutine _unscaledSlideFallbackRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (_steps == null || _steps.Count == 0)
        {
            PopulateDefaultSteps_1_1_To_5_2();
        }
        else
        {
            EnsureNight1AndFinaleStepsExist();
        }

        TutorialControlMask.Activate(TutorialControlFlags.None);
    }

    private void Start()
    {
        if (_worldMarkerIndicator != null) _worldMarkerIndicator.SetActive(false);
        if (_hudHighlightRing != null) _hudHighlightRing.gameObject.SetActive(false);
        if (_defaultImageBoardRoot != null) _defaultImageBoardRoot.SetActive(false);

        BindPhaseEvents();
        ResolveHudReferences();
        ApplyHudLockState();
        _tutorialFlowRoutine = StartCoroutine(RunFullWave1TutorialRoutine());
    }

    private void OnDestroy()
    {
        UnbindPhaseEvents();

        if (Instance == this)
        {
            SetGameplayTimePaused(false);
            RestoreRogueliteCardInteractables();
            RestoreOtherTreeColliders();
            RestoreAllHudInteractables();
            TutorialControlMask.Deactivate();
            Instance = null;
        }
    }

    private void BindPhaseEvents()
    {
        PhaseManager current = PhaseManager.Instance;
        if (current == null || _boundPhaseManager == current)
            return;

        UnbindPhaseEvents();
        _boundPhaseManager = current;
        _boundPhaseManager.OnRewardStart += HandlePhaseRewardStart;
        _boundPhaseManager.OnDayStart += HandlePhaseDayStart;
    }

    private void UnbindPhaseEvents()
    {
        if (_boundPhaseManager == null)
            return;

        _boundPhaseManager.OnRewardStart -= HandlePhaseRewardStart;
        _boundPhaseManager.OnDayStart -= HandlePhaseDayStart;
        _boundPhaseManager = null;
    }

    private void HandlePhaseRewardStart(int nightIndex)
    {
        if (nightIndex <= 1 || CurrentStep >= TutorialStepId.Step_2_1_ElementalWeaknessAndAttack)
        {
            _night1RewardStartedFlag = true;
        }
    }

    private void HandlePhaseDayStart(int dayIndex)
    {
        if (dayIndex >= 2)
        {
            _day2StartedFlag = true;
        }
    }

    private static bool IsStepUnrestricted(TutorialStepId step)
    {
        return step >= TutorialStepId.Step_2_2_ElementTreeDefenseAndHealing;
    }

    #region Public Notification & Prefab Marker Hooks

    public void RegisterPrefabBlockTarget(
        TutorialBlockTargetMarker.TutorialBlockRole role,
        BlockView blockView,
        TreeNode treeNode,
        Transform customAnchor = null)
    {
        if (role == TutorialBlockTargetMarker.TutorialBlockRole.SpiritSpawnBlockTarget)
        {
            if (blockView != null)
            {
                _spiritSpawnBlockTarget = blockView;
                if (CurrentStep == TutorialStepId.IntroGate_0_0 ||
                    CurrentStep == TutorialStepId.Step_1_1_SelectAndMoveSingleSpirit ||
                    CurrentStep == TutorialStepId.Step_1_2_MultiSelectSpirits)
                {
                    TutorialControlMask.SetAllowedMovementBlock(_spiritSpawnBlockTarget);
                }
            }

            if (customAnchor != null)
            {
                TutorialStepSlot slot11 = GetStepSlot(TutorialStepId.Step_1_1_SelectAndMoveSingleSpirit);
                if (slot11 != null && slot11.worldTargetCueAnchor == null)
                    slot11.worldTargetCueAnchor = customAnchor;
            }
        }
        else if (role == TutorialBlockTargetMarker.TutorialBlockRole.FirstDirtyBlockAndTreeTarget)
        {
            if (blockView != null)
                _firstDirtyBlockTarget = blockView;

            if (treeNode != null)
                _firstTreeTarget = treeNode;

            if (customAnchor != null)
            {
                TutorialStepSlot slot13a = GetStepSlot(TutorialStepId.Step_1_3a_CleanDirtyGridWithTeamwork);
                if (slot13a != null && slot13a.worldTargetCueAnchor == null)
                    slot13a.worldTargetCueAnchor = customAnchor;
            }
        }
        else if (role == TutorialBlockTargetMarker.TutorialBlockRole.ReservedDay2Target)
        {
            if (blockView != null)
                _reservedDay2CleanBlock = blockView;
        }
        else if (role == TutorialBlockTargetMarker.TutorialBlockRole.Step2_2_HealTreeTarget)
        {
            if (blockView != null)
                _step2_2TargetBlock = blockView;

            TreeNode resolvedTree = treeNode != null
                ? treeNode
                : (blockView != null ? blockView.GetComponentInChildren<TreeNode>(true) : null);

            if (resolvedTree != null)
                _step2_2TargetTreeOverride = resolvedTree;

            if (customAnchor != null)
            {
                TutorialStepSlot slot22 = GetStepSlot(TutorialStepId.Step_2_2_ElementTreeDefenseAndHealing);
                if (slot22 != null && slot22.worldTargetCueAnchor == null)
                    slot22.worldTargetCueAnchor = customAnchor;
            }
        }
    }

    public void NotifySpiritsSelected(int count)
    {
        _selectedSpiritCount = count;
        if (count == 1)
            _singleSpiritSelectedFlag = true;
    }

    public void NotifySpiritMoveCommanded(SpiritController spirit, Vector3 destination)
    {
        if (spirit != null)
            _singleSpiritSelectedFlag = true;
    }

    public void NotifyDay1TimerEnded()
    {
        _day1FinishedFlag = true;
    }

    #endregion

    private IEnumerator RunFullWave1TutorialRoutine()
    {
        // =====================================================================
        // STEP 0.0: INTRO GATE
        // =====================================================================
        CurrentStep = TutorialStepId.IntroGate_0_0;
        TutorialControlMask.SetAllowedFlags(TutorialControlFlags.None);
        SetPhaseTimerPaused(true);
        ApplyHudLockState();

        while (SceneFlow.IsGameplayLoading || IslandSpawner.IsIntroInProgress)
            yield return null;

        while (SpiritController.RegisteredSpirits.Count == 0)
            yield return null;

        BindPhaseEvents();
        ResolveSceneTutorialTargets();
        yield return new WaitForSeconds(0.35f);

        // =====================================================================
        // STEP 1.1: SELEKSI & GERAK 1 SPIRIT (HANYA DI GRID BLOCK SPAWN)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_1_SelectAndMoveSingleSpirit,
            TutorialControlFlags.CanSelectSingleSpirit | TutorialControlFlags.CanMoveSpirit,
            allowedMoveBlock: _spiritSpawnBlockTarget,
            allowedTreeTarget: null,
            pausePhaseTimer: true,
            freezeGameTime: false,
            defaultWorldTarget: _spiritSpawnBlockTarget != null ? _spiritSpawnBlockTarget.transform : null,
            onEnter: () =>
            {
                _singleSpiritSelectedFlag = false;
                _singleSpiritMovedFlag = false;
                _trackedSpirit = SpiritController.RegisteredSpirits[0];
                _trackedSpiritStartPos = _trackedSpirit.transform.position;
            },
            waitCondition: () =>
            {
                for (int i = 0; i < SpiritController.RegisteredSpirits.Count; i++)
                {
                    SpiritController s = SpiritController.RegisteredSpirits[i];
                    if (s == null) continue;

                    if (s.State == SpiritState.Moving)
                    {
                        _singleSpiritSelectedFlag = true;
                        _trackedSpirit = s;
                    }
                }

                if (_trackedSpirit != null && _singleSpiritSelectedFlag)
                {
                    float movedDist = Vector3.Distance(_trackedSpirit.transform.position, _trackedSpiritStartPos);
                    if (movedDist >= 0.45f && _trackedSpirit.State == SpiritState.Idle)
                        _singleSpiritMovedFlag = true;
                }

                return _singleSpiritSelectedFlag && _singleSpiritMovedFlag;
            }));

        // =====================================================================
        // STEP 1.2: MULTI-SELECT SPIRIT (MASIH DI GRID BLOCK SPAWN)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_2_MultiSelectSpirits,
            TutorialControlFlags.CanSelectSingleSpirit | TutorialControlFlags.CanMultiSelectSpirit | TutorialControlFlags.CanMoveSpirit,
            allowedMoveBlock: _spiritSpawnBlockTarget,
            allowedTreeTarget: null,
            pausePhaseTimer: true,
            freezeGameTime: false,
            onEnter: () =>
            {
                _selectedSpiritCount = 0;
            },
            waitCondition: () =>
            {
                if (_selectedSpiritCount >= 2)
                    return true;

                int movingCount = 0;
                for (int i = 0; i < SpiritController.RegisteredSpirits.Count; i++)
                {
                    if (SpiritController.RegisteredSpirits[i] != null &&
                        SpiritController.RegisteredSpirits[i].State == SpiritState.Moving)
                    {
                        movingCount++;
                    }
                }
                return movingCount >= 2;
            }));

        // =====================================================================
        // STEP 1.3a: MEMBERSIHKAN GRID KOTOR (TEAMWORK)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_3a_CleanDirtyGridWithTeamwork,
            TutorialControlFlags.CanSelectSingleSpirit | TutorialControlFlags.CanMultiSelectSpirit
                | TutorialControlFlags.CanMoveSpirit | TutorialControlFlags.CanCleanGrid,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: true,
            freezeGameTime: false,
            defaultWorldTarget: _firstDirtyBlockTarget != null ? _firstDirtyBlockTarget.transform : null,
            onEnter: () =>
            {
                ResolveSceneTutorialTargets();
            },
            waitCondition: () =>
            {
                return _firstDirtyBlockTarget == null || _firstDirtyBlockTarget.IsCleanBlock;
            }));

        yield return null;
        ResolveFirstTreeOnCleanedBlock();

        // =====================================================================
        // STEP 1.3b: MENUMBUHKAN TUNAS AWAL (HANYA POHON TARGET TERPILIH)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_3b_GrowInitialSprout,
            TutorialControlFlags.CanSelectSingleSpirit | TutorialControlFlags.CanMultiSelectSpirit
                | TutorialControlFlags.CanMoveSpirit | TutorialControlFlags.CanCleanGrid | TutorialControlFlags.CanInteractTree,
            allowedMoveBlock: null,
            allowedTreeTarget: _firstTreeTarget,
            pausePhaseTimer: true,
            freezeGameTime: false,
            defaultWorldTarget: _firstTreeTarget != null ? _firstTreeTarget.transform : null,
            waitCondition: () =>
            {
                if (_firstTreeTarget == null) return true;
                return GetTreeGrowthStage(_firstTreeTarget) >= 1;
            }));

        // =====================================================================
        // STEP 1.4: PERTUMBUHAN POHON KE COMPLETE (POHON TARGET YANG SAMA)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_4_GrowTreeToCompleteAndCancelTip,
            TutorialControlFlags.CanSelectSingleSpirit | TutorialControlFlags.CanMultiSelectSpirit
                | TutorialControlFlags.CanMoveSpirit | TutorialControlFlags.CanCleanGrid
                | TutorialControlFlags.CanInteractTree | TutorialControlFlags.CanCancelSpiritAction,
            allowedMoveBlock: null,
            allowedTreeTarget: _firstTreeTarget,
            pausePhaseTimer: true,
            freezeGameTime: false,
            defaultWorldTarget: _firstTreeTarget != null ? _firstTreeTarget.transform : null,
            waitCondition: () =>
            {
                if (_firstTreeTarget == null) return true;
                return IsTreeComplete(_firstTreeTarget);
            }));

        // =====================================================================
        // STEP 1.5: MEMILIH ELEMEN POHON (POHON TARGET YANG SAMA)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_5_ChooseTreeElement,
            TutorialControlFlags.CanInteractTree | TutorialControlFlags.CanSelectElement,
            allowedMoveBlock: null,
            allowedTreeTarget: _firstTreeTarget,
            pausePhaseTimer: true,
            freezeGameTime: false,
            defaultWorldTarget: _firstTreeTarget != null ? _firstTreeTarget.transform : null,
            waitCondition: () =>
            {
                if (_firstTreeTarget == null) return true;
                return HasTreeAssignedElement(_firstTreeTarget);
            }));

        // =====================================================================
        // STEP 1.6: PERSIAPAN SISA WAKTU SIANG 1
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_6_Day1FreePreparation,
            TutorialControlFlags.AllDay1Controls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: false,
            freezeGameTime: false,
            onEnter: () =>
            {
                _day1FinishedFlag = false;
            },
            waitCondition: () =>
            {
                return _day1FinishedFlag || IsNightPhaseActive();
            }));

        // =====================================================================
        // WAVE 1 - NIGHT 1 TRANSITION: TUNGGU MALAM & MUSUH PERTAMA SPAWN
        // =====================================================================
        BindPhaseEvents();
        _night1RewardStartedFlag = false;
        _day2StartedFlag = false;

        TutorialControlMask.SetAllowedFlags(TutorialControlFlags.AllNight1Controls);
        TutorialControlMask.SetAllowedMovementBlock(null);
        TutorialControlMask.SetAllowedTreeTarget(null);
        ApplyExclusiveTreeLock(null);
        SetPhaseTimerPaused(false);
        ApplyHudLockState();

        while (!IsNightPhaseActive())
            yield return null;

        // Tunggu sampai musuh pertama kali spawn di scene
        Transform firstEnemyTransform = null;
        while (firstEnemyTransform == null)
        {
            firstEnemyTransform = FindAnyActiveEnemyTransform();
            yield return null;
        }

        // Tunggu detik tunda yang diatur di Inspector sebelum bubble chat 2.1 muncul
        if (_step2_1DelayAfterFirstEnemySpawn > 0f)
        {
            yield return new WaitForSeconds(_step2_1DelayAfterFirstEnemySpawn);
        }

        // =====================================================================
        // STEP 2.1: ELEMENTAL WEAKNESS & MENYERANG MUSUH (PAUSE SEJENAK)
        // =====================================================================
        RectTransform elementGuideRect = _elementWeaknessSelectable != null
            ? _elementWeaknessSelectable.GetComponent<RectTransform>()
            : null;

        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_2_1_ElementalWeaknessAndAttack,
            TutorialControlFlags.AllNight1Controls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: false,
            freezeGameTime: true,
            defaultWorldTarget: firstEnemyTransform != null ? firstEnemyTransform : FindAnyActiveEnemyTransform(),
            defaultHudTarget: elementGuideRect,
            waitCondition: () =>
            {
                return Input.GetMouseButtonDown(0);
            }));

        // =====================================================================
        // MULAI STEP 2.2 KE ATAS: BUKA SEMUA INTERAKSI & UI HUD (TANPA BLOCK)
        // =====================================================================
        UnlockAllInteractionsAndHud();

        // =====================================================================
        // STEP 2.2: PERTAHANAN POHON ELEMEN & TREE HEALING
        // =====================================================================
        if (_step2_2DelayBeforeEnemySpawn > 0f)
            yield return new WaitForSeconds(_step2_2DelayBeforeEnemySpawn);

        TreeNode attackedElementTree = ResolveStep2_2TargetTree();
        GameObject spawnedScriptedEnemy = SpawnStep2_2Enemy(attackedElementTree);

        // Beri jeda 1 frame setelah enemy spawn sebelum bubble 2.2 muncul
        yield return null;

        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_2_2_ElementTreeDefenseAndHealing,
            TutorialControlFlags.AllControls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: false,
            freezeGameTime: false,
            unrestrictedMode: true,
            autoHideBubbleSeconds: _autoHideBubbleDuration,
            defaultWorldTarget: attackedElementTree != null
                ? attackedElementTree.transform
                : (spawnedScriptedEnemy != null ? spawnedScriptedEnemy.transform : null),
            waitCondition: () =>
            {
                if (IsRogueliteRewardActive() || !IsNightPhaseActive())
                    return true;

                if (!_step2_2ScriptedEnemyKilledFlag && spawnedScriptedEnemy != null)
                    return false;

                if (attackedElementTree == null || attackedElementTree.Data == null || !attackedElementTree.Data.IsAlive)
                    return true;

                return _step2_2PostKillHoldFinishedFlag || GetTreeHealthRatio(attackedElementTree) >= 0.95f;
            }));

        // =====================================================================
        // STEP 2.3: SYARAT BERTAHAN HIDUP (WIN/LOSE CONDITION - BEBAS BERTARUNG)
        // =====================================================================
        if (_step2_3DelayAfterStep2_2 > 0f && !IsRogueliteRewardActive() && IsNightPhaseActive())
            yield return new WaitForSeconds(_step2_3DelayAfterStep2_2);

        if (!IsRogueliteRewardActive() && IsNightPhaseActive())
        {
            yield return StartCoroutine(ExecuteStep(
                TutorialStepId.Step_2_3_SurvivalWinLoseCondition,
                TutorialControlFlags.AllControls,
                allowedMoveBlock: null,
                allowedTreeTarget: null,
                pausePhaseTimer: false,
                freezeGameTime: false,
                unrestrictedMode: true,
                autoHideBubbleSeconds: _autoHideBubbleDuration,
                waitCondition: () =>
                {
                    return IsRogueliteRewardActive() || !IsNightPhaseActive();
                }));
        }

        // Tunggu sampai Wave Night 1 selesai dan kondisi sedang memilih Roguelite Card
        while (!IsRogueliteRewardActive() && !_day2StartedFlag && !IsDayPhaseActive())
            yield return null;

        // =====================================================================
        // STEP 2.4: PEMILIHAN ROGUELITE BLESSING CARD (SAAT MEMILIH KARTU)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_2_4_RogueliteBlessingCard,
            TutorialControlFlags.AllControls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: false,
            freezeGameTime: false,
            unrestrictedMode: true,
            autoHideBubbleSeconds: _autoHideBubbleDuration,
            waitCondition: () =>
            {
                return _day2StartedFlag || IsDayPhaseActive();
            }));

        // Pastikan scene game sudah memasuki Wave Siang 2
        while (!_day2StartedFlag && !IsDayPhaseActive())
            yield return null;

        // =====================================================================
        // STEP 5.1: PELEPASAN PEMAIN (FREE PLAY MODE)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_5_1_FreePlayMode,
            TutorialControlFlags.AllControls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: false,
            freezeGameTime: false,
            unrestrictedMode: true,
            autoHideBubbleSeconds: _autoHideBubbleDuration,
            waitCondition: null));

        // =====================================================================
        // STEP 5.2: VICTORY CONDITION (LEVEL TUTORIAL SELESAI)
        // =====================================================================
        if (_step5_2DelayAfterStep5_1 > 0f)
            yield return new WaitForSecondsRealtime(_step5_2DelayAfterStep5_1);

        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_5_2_VictoryCondition,
            TutorialControlFlags.AllControls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pausePhaseTimer: false,
            freezeGameTime: false,
            unrestrictedMode: true,
            autoHideBubbleSeconds: _autoHideBubbleDuration,
            waitCondition: null));

        CurrentStep = TutorialStepId.TutorialCompleted;
        UnlockAllInteractionsAndHud();
        TutorialControlMask.Deactivate();
        Debug.Log("[TutorialDirector] Seluruh rangkaian tutorial (hingga Step 5.2) selesai! Mode bebas aktif penuh.");
    }

    private bool IsRogueliteRewardActive()
    {
        if (_night1RewardStartedFlag)
            return true;

        if (PhaseManager.Instance != null)
        {
            string phaseName = PhaseManager.Instance.CurrentPhase.ToString();
            if (phaseName.IndexOf("Reward", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                _night1RewardStartedFlag = true;
                return true;
            }
        }

        return IsNightRewardPopupVisible();
    }

    private void UnlockAllInteractionsAndHud()
    {
        TutorialControlMask.SetAllowedFlags(TutorialControlFlags.AllControls);
        TutorialControlMask.SetAllowedMovementBlock(null);
        TutorialControlMask.SetAllowedTreeTarget(null);
        ApplyExclusiveTreeLock(null);
        RestoreRogueliteCardInteractables();
        RestoreAllHudInteractables();
        SetPhaseTimerPaused(false);
        SetGameplayTimePaused(false);
    }

    private IEnumerator ExecuteStep(
        TutorialStepId stepId,
        TutorialControlFlags allowedFlags,
        BlockView allowedMoveBlock,
        TreeNode allowedTreeTarget,
        bool pausePhaseTimer,
        bool freezeGameTime,
        Func<bool> waitCondition,
        Action onEnter = null,
        Transform defaultWorldTarget = null,
        RectTransform defaultHudTarget = null,
        bool forceShowGotItButton = false,
        bool lockRogueliteCards = false,
        bool unrestrictedMode = false,
        float autoHideBubbleSeconds = 0f)
    {
        CurrentStep = stepId;

        if (unrestrictedMode || IsStepUnrestricted(stepId))
        {
            UnlockAllInteractionsAndHud();
        }
        else
        {
            TutorialControlMask.SetAllowedFlags(allowedFlags);
            TutorialControlMask.SetAllowedMovementBlock(allowedMoveBlock);
            TutorialControlMask.SetAllowedTreeTarget(allowedTreeTarget);
            ApplyExclusiveTreeLock(allowedTreeTarget);
            SetPhaseTimerPaused(pausePhaseTimer);
            ApplyHudLockState();

            if (lockRogueliteCards)
                LockRogueliteCardInteractables();
            else
                RestoreRogueliteCardInteractables();

            SetGameplayTimePaused(freezeGameTime);
        }

        _gotItClickedFlag = false;
        onEnter?.Invoke();

        TutorialStepSlot slot = GetStepSlot(stepId);
        if (slot != null)
        {
            slot.onStepStarted?.Invoke();
        }

        // =====================================================================
        // 1. IMAGE BOARD SEBELUM BUBBLE CHAT (PAUSE GAME + MULTI-PAGE NEXT)
        // =====================================================================
        if (slot != null && slot.beforeBubbleBoard != null && slot.beforeBubbleBoard.enabled)
        {
            yield return StartCoroutine(ShowImageBoardRoutine(
                slot.beforeBubbleBoard,
                keepPausedAfterClose: freezeGameTime));
        }

        // =====================================================================
        // 2. UI BUBBLE CHAT
        // =====================================================================
        Transform markerTarget = (slot != null && slot.worldTargetCueAnchor != null)
            ? slot.worldTargetCueAnchor
            : defaultWorldTarget;

        RectTransform hudTarget = (slot != null && slot.hudHighlightTarget != null)
            ? slot.hudHighlightTarget
            : defaultHudTarget;

        UpdateVisualCues(markerTarget, hudTarget);

        bool useAutoHide = autoHideBubbleSeconds > 0f;
        bool useGotItButton = !useAutoHide && (forceShowGotItButton || (slot != null && slot.showGotItButton));
        bool bubbleCycleCompleted = !(slot != null && slot.showBubbleChat && _defaultBubbleUI != null);

        if (_activeAutoHideRoutine != null)
        {
            StopCoroutine(_activeAutoHideRoutine);
            _activeAutoHideRoutine = null;
        }

        if (_unscaledSlideFallbackRoutine != null)
        {
            StopCoroutine(_unscaledSlideFallbackRoutine);
            _unscaledSlideFallbackRoutine = null;
        }

        if (slot != null)
        {
            if (slot.optionalDialogueData != null && _dialogueController != null)
            {
                _dialogueController.SendMessage("StartDialogue", slot.optionalDialogueData, SendMessageOptions.DontRequireReceiver);
            }

            if (slot.showBubbleChat && _defaultBubbleUI != null)
            {
                BringTutorialBubbleToFront();

                GameObject sceneCustomBubble = (slot.customBubbleChatObject != null && slot.customBubbleChatObject.scene.IsValid())
                    ? slot.customBubbleChatObject
                    : null;

                _defaultBubbleUI.ShowBubble(
                    stepCode: slot.stepCode,
                    title: slot.stepTitle,
                    message: slot.bubbleMessage,
                    featureIcon: slot.featureIcon,
                    showNextButton: useGotItButton,
                    nextButtonLabel: string.IsNullOrEmpty(slot.gotItButtonLabel) ? "Next" : slot.gotItButtonLabel,
                    fromPosition: slot.slideFromPosition,
                    toPosition: slot.slideToPosition,
                    customBubbleSlotObject: sceneCustomBubble,
                    customMessageText: slot.customMessageText,
                    onNextButtonClicked: () => _gotItClickedFlag = true
                );

                if (Time.timeScale <= 0.01f)
                {
                    RectTransform bubbleRect = sceneCustomBubble != null
                        ? sceneCustomBubble.GetComponent<RectTransform>()
                        : _defaultBubbleUI.GetComponent<RectTransform>();

                    if (bubbleRect != null)
                    {
                        _unscaledSlideFallbackRoutine = StartCoroutine(
                            UnscaledSlideBubbleRoutine(bubbleRect, slot.slideFromPosition, slot.slideToPosition, 0.35f));
                    }
                }

                if (useAutoHide)
                {
                    _activeAutoHideRoutine = StartCoroutine(AutoHideBubbleAfterDelayRoutine(
                        autoHideBubbleSeconds,
                        () => bubbleCycleCompleted = true));
                }
            }
        }

        if (useAutoHide)
        {
            if (waitCondition != null)
            {
                while (!bubbleCycleCompleted || !waitCondition())
                    yield return null;
            }
            else
            {
                while (!bubbleCycleCompleted)
                    yield return null;
            }
        }
        else if (useGotItButton)
        {
            while (!_gotItClickedFlag)
                yield return null;
        }
        else if (waitCondition != null)
        {
            while (!waitCondition())
                yield return null;
        }

        if (freezeGameTime)
            SetGameplayTimePaused(false);

        UpdateVisualCues(null, null);

        if (_defaultBubbleUI != null && !bubbleCycleCompleted)
        {
            yield return StartCoroutine(_defaultBubbleUI.HideCurrentBubbleRoutine());
        }

        _activeAutoHideRoutine = null;
        _unscaledSlideFallbackRoutine = null;

        // =====================================================================
        // 3. IMAGE BOARD SETELAH BUBBLE CHAT (PAUSE GAME + MULTI-PAGE NEXT)
        // =====================================================================
        if (slot != null && slot.afterBubbleBoard != null && slot.afterBubbleBoard.enabled)
        {
            yield return StartCoroutine(ShowImageBoardRoutine(
                slot.afterBubbleBoard,
                keepPausedAfterClose: false));
        }

        slot?.onStepCompleted?.Invoke();
        yield return new WaitForSecondsRealtime(0.15f);
    }

    #region Large Image Board (Fade In/Out + Pause + Multi-Page)

    private IEnumerator ShowImageBoardRoutine(TutorialImageBoardConfig config, bool keepPausedAfterClose)
    {
        if (config == null || !config.enabled)
            yield break;

        GameObject boardObj = (config.customBoardObject != null && config.customBoardObject.scene.IsValid())
            ? config.customBoardObject
            : _defaultImageBoardRoot;

        if (boardObj == null)
        {
            Debug.LogWarning($"[TutorialDirector] Step {CurrentStep}: Image Board diaktifkan, tetapi '_defaultImageBoardRoot' / 'customBoardObject' belum di-assign di Inspector!");
            yield break;
        }

        Image displayImage = config.customDisplayImage != null
            ? config.customDisplayImage
            : _defaultImageBoardDisplayImage;

        Button nextButton = config.customNextButton != null
            ? config.customNextButton
            : (_defaultImageBoardNextButton != null
                ? _defaultImageBoardNextButton
                : boardObj.GetComponentInChildren<Button>(true));

        if (nextButton == null)
        {
            Debug.LogWarning($"[TutorialDirector] Step {CurrentStep}: Tombol Next Page pada Image Board '{boardObj.name}' tidak ditemukan!");
            yield break;
        }

        TMP_Text nextButtonText = config.customNextButtonText != null
            ? config.customNextButtonText
            : (_defaultImageBoardNextButtonText != null
                ? _defaultImageBoardNextButtonText
                : nextButton.GetComponentInChildren<TMP_Text>(true));

        // Pause game dan kunci input gameplay selama Image Board tampil
        TutorialControlFlags previousControlFlags = TutorialControlMask.AllowedFlags;
        bool wasAlreadyPaused = _isTutorialTimePaused;
        TutorialControlMask.SetAllowedFlags(TutorialControlFlags.None);
        SetGameplayTimePaused(true);

        boardObj.SetActive(true);
        BringObjectToFront(boardObj.transform);

        CanvasGroup canvasGroup = boardObj.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = boardObj.AddComponent<CanvasGroup>();

        int totalPages = (config.pages != null && config.pages.Count > 0) ? config.pages.Count : 1;

        void ApplyBoardPage(int pageIndex)
        {
            if (config.pages != null)
            {
                for (int i = 0; i < config.pages.Count; i++)
                {
                    if (config.pages[i] != null && config.pages[i].pageObject != null)
                        config.pages[i].pageObject.SetActive(i == pageIndex);
                }
            }

            bool isLastPage = pageIndex >= totalPages - 1;
            string resolvedLabel = isLastPage
                ? (string.IsNullOrEmpty(config.finishBoardButtonLabel) ? "Got It" : config.finishBoardButtonLabel)
                : (string.IsNullOrEmpty(config.nextPageButtonLabel) ? "Next" : config.nextPageButtonLabel);

            if (config.pages != null && pageIndex >= 0 && pageIndex < config.pages.Count && config.pages[pageIndex] != null)
            {
                TutorialBoardPage page = config.pages[pageIndex];
                if (displayImage != null && page.pageSprite != null)
                {
                    displayImage.sprite = page.pageSprite;
                    displayImage.enabled = true;
                }

                if (!string.IsNullOrEmpty(page.customButtonLabel))
                    resolvedLabel = page.customButtonLabel;
            }

            if (nextButtonText != null)
                nextButtonText.text = resolvedLabel;
        }

        // Siapkan halaman pertama sebelum Fade In dimulai
        ApplyBoardPage(0);

        // 1. FADE IN
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = false;
        nextButton.interactable = true;

        float fadeDur = Mathf.Max(0.05f, _imageBoardFadeDuration);
        float elapsed = 0f;
        while (elapsed < fadeDur)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Clamp01(elapsed / fadeDur);
            yield return null;
        }
        canvasGroup.alpha = 1f;
        canvasGroup.interactable = true;

        // 2. TUNGGU KLIK NEXT PAGE HINGGA HALAMAN TERAKHIR SELESAI
        bool nextPageClicked = false;
        UnityAction onNextClicked = () => nextPageClicked = true;
        nextButton.onClick.AddListener(onNextClicked);

        int currentPageIndex = 0;
        while (currentPageIndex < totalPages)
        {
            nextPageClicked = false;
            while (!nextPageClicked)
                yield return null;

            currentPageIndex++;
            if (currentPageIndex < totalPages)
            {
                ApplyBoardPage(currentPageIndex);
            }
        }

        nextButton.onClick.RemoveListener(onNextClicked);

        // 3. FADE OUT
        canvasGroup.interactable = false;
        elapsed = 0f;
        while (elapsed < fadeDur)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeDur);
            yield return null;
        }
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;

        // Nonaktifkan semua pageObject dan sembunyikan Image Board
        if (config.pages != null)
        {
            for (int i = 0; i < config.pages.Count; i++)
            {
                if (config.pages[i] != null && config.pages[i].pageObject != null)
                    config.pages[i].pageObject.SetActive(false);
            }
        }
        boardObj.SetActive(false);

        // Kembalikan kontrol & unpause game sebelum lanjut ke Bubble Chat / step berikutnya
        TutorialControlMask.SetAllowedFlags(previousControlFlags);
        if (!keepPausedAfterClose && !wasAlreadyPaused)
        {
            SetGameplayTimePaused(false);
        }

        yield return new WaitForSecondsRealtime(0.1f);
    }

    private void BringObjectToFront(Transform targetTransform)
    {
        if (targetTransform == null)
            return;

        if (_hudCanvas != null && targetTransform.IsChildOf(_hudCanvas.transform))
        {
            Transform tutorialRoot = _hudCanvas.transform.Find("Tutorial");
            if (tutorialRoot != null && targetTransform.IsChildOf(tutorialRoot))
                tutorialRoot.SetAsLastSibling();
        }

        targetTransform.SetAsLastSibling();

        int highestSortingOrder = 0;
#if UNITY_2022_2_OR_NEWER
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
#else
        Canvas[] allCanvases = FindObjectsOfType<Canvas>();
#endif
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null || c.transform.IsChildOf(targetTransform)) continue;
            if (c.sortingOrder > highestSortingOrder)
                highestSortingOrder = c.sortingOrder;
        }

        Canvas targetCanvas = targetTransform.GetComponent<Canvas>();
        if (targetCanvas == null)
            targetCanvas = targetTransform.gameObject.AddComponent<Canvas>();

        targetCanvas.overrideSorting = true;
        targetCanvas.sortingOrder = highestSortingOrder + 20;

        if (targetTransform.GetComponent<GraphicRaycaster>() == null)
            targetTransform.gameObject.AddComponent<GraphicRaycaster>();
    }

    #endregion

    private void BringTutorialBubbleToFront()
    {
        if (_defaultBubbleUI == null)
            return;

        Transform tutorialRoot = _defaultBubbleUI.transform;
        if (_hudCanvas != null)
        {
            Transform found = _hudCanvas.transform.Find("Tutorial");
            if (found != null)
            {
                tutorialRoot = found;
                tutorialRoot.SetAsLastSibling();
            }
        }

        _defaultBubbleUI.transform.SetAsLastSibling();

        int highestSortingOrder = 0;
#if UNITY_2022_2_OR_NEWER
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
#else
        Canvas[] allCanvases = FindObjectsOfType<Canvas>();
#endif
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null || c.transform.IsChildOf(tutorialRoot)) continue;
            if (c.sortingOrder > highestSortingOrder)
                highestSortingOrder = c.sortingOrder;
        }

        Canvas tutorialCanvas = tutorialRoot.GetComponent<Canvas>();
        if (tutorialCanvas == null)
            tutorialCanvas = tutorialRoot.gameObject.AddComponent<Canvas>();

        tutorialCanvas.overrideSorting = true;
        tutorialCanvas.sortingOrder = highestSortingOrder + 10;

        if (tutorialRoot.GetComponent<GraphicRaycaster>() == null)
            tutorialRoot.gameObject.AddComponent<GraphicRaycaster>();
    }

    private static IEnumerator UnscaledSlideBubbleRoutine(RectTransform rect, Vector2 fromPos, Vector2 toPos, float duration)
    {
        if (rect == null) yield break;

        rect.anchoredPosition = fromPos;
        float elapsed = 0f;
        float dur = Mathf.Max(0.05f, duration);

        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            rect.anchoredPosition = Vector2.LerpUnclamped(fromPos, toPos, eased);
            yield return null;
        }

        rect.anchoredPosition = toPos;
    }

    private IEnumerator AutoHideBubbleAfterDelayRoutine(float delaySeconds, Action onHidden)
    {
        if (delaySeconds > 0f)
            yield return new WaitForSecondsRealtime(delaySeconds);

        UpdateVisualCues(null, null);

        if (_defaultBubbleUI != null)
        {
            yield return StartCoroutine(_defaultBubbleUI.HideCurrentBubbleRoutine());

            if (Time.timeScale <= 0.01f)
            {
                RectTransform rect = _defaultBubbleUI.GetComponent<RectTransform>();
                if (rect != null)
                    rect.anchoredPosition = new Vector2(-1430f, rect.anchoredPosition.y);
            }
        }

        onHidden?.Invoke();
    }

    #region Step 2.2 Scripted Enemy & 50% Tree HP Logic

    private TreeNode ResolveStep2_2TargetTree()
    {
        if (_step2_2TargetTreeOverride != null &&
            _step2_2TargetTreeOverride.Data != null &&
            _step2_2TargetTreeOverride.Data.IsAlive)
        {
            return _step2_2TargetTreeOverride;
        }

        if (_step2_2TargetBlock != null)
        {
            TreeNode blockTree = _step2_2TargetBlock.GetComponentInChildren<TreeNode>(true);
            if (blockTree != null && blockTree.Data != null && blockTree.Data.IsAlive)
            {
                _step2_2TargetTreeOverride = blockTree;
                return blockTree;
            }
        }

        if (_firstTreeTarget != null && _firstTreeTarget.Data != null && _firstTreeTarget.Data.IsAlive)
            return _firstTreeTarget;

#if UNITY_2022_2_OR_NEWER
        TreeNode[] nodes = FindObjectsByType<TreeNode>(FindObjectsSortMode.None);
#else
        TreeNode[] nodes = FindObjectsOfType<TreeNode>();
#endif
        Vector3 refPos = _step2_2EnemySpawnPoint != null ? _step2_2EnemySpawnPoint.position : Vector3.zero;
        TreeNode bestTree = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < nodes.Length; i++)
        {
            TreeNode node = nodes[i];
            if (node == null || !node.IsTargetable) continue;

            float d = Vector3.Distance(refPos, node.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                bestTree = node;
            }
        }

        return bestTree;
    }

    private GameObject SpawnStep2_2Enemy(TreeNode targetTree)
    {
        _step2_2ScriptedEnemyKilledFlag = false;
        _step2_2PostKillHoldFinishedFlag = false;

        if (_step2_2EnemyPrefab == null)
        {
            Debug.LogWarning("[TutorialDirector] Step 2.2: _step2_2EnemyPrefab belum di-assign di Inspector! Melewati spawn musuh khusus.");
            _step2_2ScriptedEnemyKilledFlag = true;
            _step2_2PostKillHoldFinishedFlag = true;
            return null;
        }

        Vector3 spawnPos = _step2_2EnemySpawnPoint != null
            ? _step2_2EnemySpawnPoint.position
            : (targetTree != null ? targetTree.transform.position + new Vector3(1.4f, 0f, 1.4f) : Vector3.zero);

        Quaternion spawnRot = _step2_2EnemySpawnPoint != null
            ? _step2_2EnemySpawnPoint.rotation
            : Quaternion.identity;

        GameObject enemyInstance = Instantiate(_step2_2EnemyPrefab, spawnPos, spawnRot);

        GameObject enemiesContainer = GameObject.Find("Enemies");
        if (enemiesContainer != null)
            enemyInstance.transform.SetParent(enemiesContainer.transform, true);

        EnemyController enemyCtrl = enemyInstance.GetComponent<EnemyController>();
        EnemyDefinition resolvedDef = ResolveStep2_2EnemyDefinition();

        if (enemyCtrl != null)
        {
            if (resolvedDef != null)
            {
                enemyCtrl.Initialize(resolvedDef);

                if (targetTree != null)
                {
                    MethodInfo setTargetMethod = typeof(EnemyController).GetMethod(
                        "SetTargetTree",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                    setTargetMethod?.Invoke(enemyCtrl, new object[] { targetTree });
                }
            }
            else
            {
                Debug.LogError("[TutorialDirector] Step 2.2: EnemyDefinition untuk Skeleton tidak ditemukan! Assign 'Step 2_2 Enemy Definition' di Inspector TutorialDirector.");
            }
        }

        TutorialScriptedTreeAttacker tracker = enemyInstance.GetComponent<TutorialScriptedTreeAttacker>();
        if (tracker == null)
            tracker = enemyInstance.AddComponent<TutorialScriptedTreeAttacker>();

        tracker.Setup(targetTree, HandleStep2_2ScriptedEnemyKilled);
        return enemyInstance;
    }

    private EnemyDefinition ResolveStep2_2EnemyDefinition()
    {
        if (_step2_2EnemyDefinition != null)
            return _step2_2EnemyDefinition;

        string prefabName = _step2_2EnemyPrefab != null ? _step2_2EnemyPrefab.name : string.Empty;
        for (int i = 0; i < EnemyController.ActiveEnemies.Count; i++)
        {
            EnemyController active = EnemyController.ActiveEnemies[i];
            if (active != null && active.Definition != null)
            {
                if (!string.IsNullOrEmpty(prefabName) &&
                    active.Definition.name.IndexOf(prefabName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return active.Definition;
                }
            }
        }

        if (EnemyController.ActiveEnemies.Count > 0 && EnemyController.ActiveEnemies[0] != null &&
            EnemyController.ActiveEnemies[0].Definition != null)
        {
            return EnemyController.ActiveEnemies[0].Definition;
        }

#if UNITY_2022_2_OR_NEWER
        EnemySpawner spawner = FindFirstObjectByType<EnemySpawner>();
#else
        EnemySpawner spawner = FindObjectOfType<EnemySpawner>();
#endif
        if (spawner != null)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
            FieldInfo wavesField = typeof(EnemySpawner).GetField("_waves", flags);
            if (wavesField != null && wavesField.GetValue(spawner) is System.Collections.IList waves && waves.Count > 0)
            {
                object wave0 = waves[0];
                if (wave0 != null)
                {
                    PropertyInfo groupsProp = wave0.GetType().GetProperty("Groups", flags);
                    if (groupsProp != null && groupsProp.GetValue(wave0) is System.Collections.IList groups && groups.Count > 0)
                    {
                        object group0 = groups[0];
                        if (group0 != null)
                        {
                            PropertyInfo defProp = group0.GetType().GetProperty("EnemyDefinition", flags);
                            if (defProp != null && defProp.GetValue(group0) is EnemyDefinition def)
                                return def;
                        }
                    }
                }
            }
        }

        return null;
    }

    private void HandleStep2_2ScriptedEnemyKilled(TreeNode attackedTree)
    {
        if (_step2_2ScriptedEnemyKilledFlag)
            return;

        _step2_2ScriptedEnemyKilledFlag = true;

        if (attackedTree != null)
        {
            SetTreeHealthToHalf(attackedTree);
        }

        StartCoroutine(HoldAfterStep2_2KillRoutine());
    }

    private IEnumerator HoldAfterStep2_2KillRoutine()
    {
        if (_step2_2PostKillHoldSeconds > 0f)
            yield return new WaitForSeconds(_step2_2PostKillHoldSeconds);

        _step2_2PostKillHoldFinishedFlag = true;
    }

    private static float GetTreeHealthRatio(TreeNode tree)
    {
        if (tree == null || tree.Data == null) return 1f;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        object data = tree.Data;
        Type dataType = data.GetType();

        float maxHp = -1f;
        string[] maxNames = { "MaxHp", "MaxHealth", "_maxHp", "_maxHealth", "BaseMaxHp" };
        for (int i = 0; i < maxNames.Length; i++)
        {
            PropertyInfo p = dataType.GetProperty(maxNames[i], flags);
            if (p != null && p.CanRead && (p.PropertyType == typeof(float) || p.PropertyType == typeof(int)))
            {
                maxHp = Convert.ToSingle(p.GetValue(data));
                break;
            }

            FieldInfo f = dataType.GetField(maxNames[i], flags);
            if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
            {
                maxHp = Convert.ToSingle(f.GetValue(data));
                break;
            }
        }

        float currentHp = -1f;
        string[] curNames = { "Hp", "CurrentHp", "CurrentHealth", "Health", "_hp", "_currentHp", "_currentHealth", "_health" };
        for (int i = 0; i < curNames.Length; i++)
        {
            PropertyInfo p = dataType.GetProperty(curNames[i], flags);
            if (p != null && p.CanRead && (p.PropertyType == typeof(float) || p.PropertyType == typeof(int)))
            {
                currentHp = Convert.ToSingle(p.GetValue(data));
                break;
            }

            FieldInfo f = dataType.GetField(curNames[i], flags);
            if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
            {
                currentHp = Convert.ToSingle(f.GetValue(data));
                break;
            }
        }

        if (maxHp <= 0f) return 1f;
        return Mathf.Clamp01(currentHp / maxHp);
    }

    private static void SetTreeHealthToHalf(TreeNode tree)
    {
        if (tree == null || tree.Data == null) return;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        object data = tree.Data;
        Type dataType = data.GetType();

        float maxHp = -1f;
        string[] maxNames = { "MaxHp", "MaxHealth", "_maxHp", "_maxHealth", "BaseMaxHp" };
        for (int i = 0; i < maxNames.Length; i++)
        {
            PropertyInfo p = dataType.GetProperty(maxNames[i], flags);
            if (p != null && p.CanRead && (p.PropertyType == typeof(float) || p.PropertyType == typeof(int)))
            {
                maxHp = Convert.ToSingle(p.GetValue(data));
                break;
            }

            FieldInfo f = dataType.GetField(maxNames[i], flags);
            if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
            {
                maxHp = Convert.ToSingle(f.GetValue(data));
                break;
            }
        }

        float currentHp = -1f;
        string[] curNames = { "Hp", "CurrentHp", "CurrentHealth", "Health", "_hp", "_currentHp", "_currentHealth", "_health" };
        for (int i = 0; i < curNames.Length; i++)
        {
            PropertyInfo p = dataType.GetProperty(curNames[i], flags);
            if (p != null && p.CanRead && (p.PropertyType == typeof(float) || p.PropertyType == typeof(int)))
            {
                currentHp = Convert.ToSingle(p.GetValue(data));
                break;
            }

            FieldInfo f = dataType.GetField(curNames[i], flags);
            if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
            {
                currentHp = Convert.ToSingle(f.GetValue(data));
                break;
            }
        }

        if (maxHp <= 0f && currentHp > 0f)
            maxHp = currentHp;

        if (maxHp > 0f)
        {
            float targetHalfHp = maxHp * 0.5f;

            if (currentHp > targetHalfHp + 0.01f)
            {
                MethodInfo takeDamageMethod = dataType.GetMethod("TakeDamage", flags, null, new[] { typeof(float), typeof(EnemyController) }, null);
                if (takeDamageMethod != null)
                {
                    takeDamageMethod.Invoke(data, new object[] { currentHp - targetHalfHp, null });
                    return;
                }
            }

            for (int i = 0; i < curNames.Length; i++)
            {
                PropertyInfo p = dataType.GetProperty(curNames[i], flags);
                if (p != null && p.CanWrite && (p.PropertyType == typeof(float) || p.PropertyType == typeof(int)))
                {
                    p.SetValue(data, p.PropertyType == typeof(int) ? Mathf.RoundToInt(targetHalfHp) : (object)targetHalfHp);
                    break;
                }

                FieldInfo f = dataType.GetField(curNames[i], flags);
                if (f != null && (f.FieldType == typeof(float) || f.FieldType == typeof(int)))
                {
                    f.SetValue(data, f.FieldType == typeof(int) ? Mathf.RoundToInt(targetHalfHp) : (object)targetHalfHp);
                    break;
                }
            }
        }

        tree.SendMessage("Refresh", SendMessageOptions.DontRequireReceiver);
    }

    #endregion

    #region Roguelite Blessing Card Locking

    private bool IsNightRewardPopupVisible()
    {
        ResolveHudReferences();
        if (_nightRewardHudRoot == null)
            return false;

        if (!_nightRewardHudRoot.activeInHierarchy)
            return false;

        Button[] buttons = _nightRewardHudRoot.GetComponentsInChildren<Button>(false);
        return buttons != null && buttons.Length > 0;
    }

    private void LockRogueliteCardInteractables()
    {
        ResolveHudReferences();
        if (_nightRewardHudRoot == null) return;

        Selectable[] selectables = _nightRewardHudRoot.GetComponentsInChildren<Selectable>(true);
        for (int i = 0; i < selectables.Length; i++)
        {
            Selectable sel = selectables[i];
            if (sel == null) continue;

            if (!_lockedRogueliteSelectables.ContainsKey(sel))
                _lockedRogueliteSelectables[sel] = sel.interactable;

            sel.interactable = false;
        }
    }

    private void RestoreRogueliteCardInteractables()
    {
        foreach (var kvp in _lockedRogueliteSelectables)
        {
            if (kvp.Key != null)
                kvp.Key.interactable = kvp.Value;
        }
        _lockedRogueliteSelectables.Clear();
    }

    #endregion

    #region Exclusive Tree & HUD Locking

    private void ResolveHudReferences()
    {
        if (_hudCanvas == null)
        {
            GameObject hudObj = GameObject.Find("HUD_Canvas");
            if (hudObj != null)
                _hudCanvas = hudObj.GetComponent<Canvas>();
        }

        if (_hudCanvas != null)
        {
            if (_elementWeaknessSelectable == null)
            {
                Transform guideTr = _hudCanvas.transform.Find("ElementWeaknessGuide");
                if (guideTr != null)
                    _elementWeaknessSelectable = guideTr.GetComponentInChildren<Selectable>(true);
            }

            if (_bagHudSelectable == null)
            {
                Transform bagTr = _hudCanvas.transform.Find("BagUIRoot");
                if (bagTr != null)
                    _bagHudSelectable = bagTr.GetComponentInChildren<Selectable>(true);
            }

            if (_treeElementPanelRoot == null)
            {
                Transform treePanelTr = _hudCanvas.transform.Find("TreeElementPanel");
                if (treePanelTr != null)
                    _treeElementPanelRoot = treePanelTr.gameObject;
            }

            if (_nightRewardHudRoot == null)
            {
                Transform[] allHudChildren = _hudCanvas.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < allHudChildren.Length; i++)
                {
                    string objName = allHudChildren[i].name;
                    if (objName.IndexOf("NightReward", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        objName.IndexOf("Blessing", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _nightRewardHudRoot = allHudChildren[i].gameObject;
                        break;
                    }
                }
            }
        }
    }

    private void ApplyExclusiveTreeLock(TreeNode exclusiveTree)
    {
        RestoreOtherTreeColliders();

        if (exclusiveTree == null)
            return;

#if UNITY_2022_2_OR_NEWER
        TreeNode[] allTrees = FindObjectsByType<TreeNode>(FindObjectsSortMode.None);
#else
        TreeNode[] allTrees = FindObjectsOfType<TreeNode>();
#endif
        for (int i = 0; i < allTrees.Length; i++)
        {
            TreeNode node = allTrees[i];
            if (node == null || node == exclusiveTree)
                continue;

            Collider[] cols = node.GetComponentsInChildren<Collider>(true);
            for (int c = 0; c < cols.Length; c++)
            {
                Collider col = cols[c];
                if (col == null) continue;

                if (!_lockedOtherTreeColliders.ContainsKey(col))
                    _lockedOtherTreeColliders[col] = col.enabled;

                col.enabled = false;
            }
        }
    }

    private void RestoreOtherTreeColliders()
    {
        foreach (var kvp in _lockedOtherTreeColliders)
        {
            if (kvp.Key != null)
                kvp.Key.enabled = kvp.Value;
        }
        _lockedOtherTreeColliders.Clear();
    }

    private void ApplyHudLockState()
    {
        ResolveHudReferences();

        if (IsStepUnrestricted(CurrentStep))
        {
            RestoreRogueliteCardInteractables();
            RestoreAllHudInteractables();
            return;
        }

        bool allowTreePanelInteract = TutorialControlMask.CanSelectElement;

        if (_hudCanvas != null)
        {
            Selectable[] selectables = _hudCanvas.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                Selectable sel = selectables[i];
                if (sel == null) continue;

                // 1. Jangan pernah mengunci tombol di dalam Tutorial / BubbleChat / ImageBoard
                if ((_defaultBubbleUI != null && sel.transform.IsChildOf(_defaultBubbleUI.transform)) ||
                    sel.GetComponentInParent<TutorialBubbleUI>(true) != null ||
                    IsInsideImageBoardHierarchy(sel.transform) ||
                    IsInsideTutorialHierarchy(sel.transform))
                {
                    sel.interactable = true;
                    continue;
                }

                // 2. Tombol Pause & daftar Always Interactable mendapat prioritas tertinggi
                if (IsAlwaysInteractableHudObject(sel.gameObject))
                {
                    sel.interactable = true;
                    continue;
                }

                // 3. Tombol Heal Tree khusus
                if (_healTreeSelectable != null && sel == _healTreeSelectable)
                {
                    sel.interactable = allowTreePanelInteract || TutorialControlMask.CanInteractTree;
                    continue;
                }

                // 4. Keseluruhan TreeElementPanel (Elemen Pohon Panel)
                if ((_treeElementPanelRoot != null && sel.transform.IsChildOf(_treeElementPanelRoot.transform)) ||
                    sel.GetComponentInParent<TreeElementMenu>(true) != null)
                {
                    sel.interactable = allowTreePanelInteract;
                    continue;
                }

                // 5. Jangan sentuh kartu Roguelite saat tidak sedang dikunci
                if (_nightRewardHudRoot != null && sel.transform.IsChildOf(_nightRewardHudRoot.transform))
                    continue;

                if (!_originalHudInteractableStates.ContainsKey(sel))
                    _originalHudInteractableStates[sel] = sel.interactable;

                sel.interactable = false;
            }
        }

        if (_startNightEarlySelectable != null)
            _startNightEarlySelectable.interactable = TutorialControlMask.CanAdvancePhaseTimer;

        if (_bagHudSelectable != null)
            _bagHudSelectable.interactable = TutorialControlMask.CanOpenBackpack;

        if (_elementWeaknessSelectable != null)
            _elementWeaknessSelectable.interactable = TutorialControlMask.CanOpenElementGuide;

        if (_healTreeSelectable != null)
            _healTreeSelectable.interactable = allowTreePanelInteract || TutorialControlMask.CanInteractTree;
    }

    private bool IsInsideImageBoardHierarchy(Transform tr)
    {
        if (tr == null) return false;

        if (_defaultImageBoardRoot != null && tr.IsChildOf(_defaultImageBoardRoot.transform))
            return true;

        for (int i = 0; i < _steps.Count; i++)
        {
            TutorialStepSlot s = _steps[i];
            if (s == null) continue;

            if (s.beforeBubbleBoard != null && s.beforeBubbleBoard.customBoardObject != null &&
                tr.IsChildOf(s.beforeBubbleBoard.customBoardObject.transform))
                return true;

            if (s.afterBubbleBoard != null && s.afterBubbleBoard.customBoardObject != null &&
                tr.IsChildOf(s.afterBubbleBoard.customBoardObject.transform))
                return true;
        }

        return false;
    }

    private static bool IsInsideTutorialHierarchy(Transform tr)
    {
        Transform cur = tr;
        while (cur != null)
        {
            if (cur.name.IndexOf("Tutorial", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cur.name.IndexOf("BubbleChat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cur.name.IndexOf("ImageBoard", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            cur = cur.parent;
        }
        return false;
    }

    private bool IsAlwaysInteractableHudObject(GameObject targetObj)
    {
        if (targetObj == null) return false;

        Transform cur = targetObj.transform;
        while (cur != null)
        {
            if (cur.name.IndexOf("Pause", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            cur = cur.parent;
        }

        for (int i = 0; i < _alwaysInteractableHudObjects.Count; i++)
        {
            GameObject allowed = _alwaysInteractableHudObjects[i];
            if (allowed == null) continue;
            if (targetObj == allowed || targetObj.transform.IsChildOf(allowed.transform))
                return true;
        }

        return false;
    }

    private void RestoreAllHudInteractables()
    {
        foreach (var kvp in _originalHudInteractableStates)
        {
            if (kvp.Key != null)
                kvp.Key.interactable = kvp.Value;
        }
        _originalHudInteractableStates.Clear();
    }

    #endregion

    #region Helper & Inspection Methods

    private TutorialStepSlot GetStepSlot(TutorialStepId id)
    {
        for (int i = 0; i < _steps.Count; i++)
        {
            if (_steps[i].stepId == id)
                return _steps[i];
        }
        return null;
    }

    private void UpdateVisualCues(Transform worldTarget, RectTransform hudTarget)
    {
        if (_worldMarkerIndicator != null)
        {
            if (worldTarget != null)
            {
                _worldMarkerIndicator.SetActive(true);
                _worldMarkerIndicator.transform.position = worldTarget.position + Vector3.up * 1.4f;
            }
            else
            {
                _worldMarkerIndicator.SetActive(false);
            }
        }

        if (_hudHighlightRing != null)
        {
            if (hudTarget != null)
            {
                _hudHighlightRing.gameObject.SetActive(true);
                _hudHighlightRing.position = hudTarget.position;
            }
            else
            {
                _hudHighlightRing.gameObject.SetActive(false);
            }
        }
    }

    private void ResolveSceneTutorialTargets()
    {
        if (_spiritSpawnBlockTarget == null)
        {
#if UNITY_2022_2_OR_NEWER
            IslandSpawner spawner = FindFirstObjectByType<IslandSpawner>();
#else
            IslandSpawner spawner = FindObjectOfType<IslandSpawner>();
#endif
            if (spawner != null && spawner.SpiritSpawnBlock != null)
                _spiritSpawnBlockTarget = spawner.SpiritSpawnBlock;
        }

        if (_firstDirtyBlockTarget == null)
        {
#if UNITY_2022_2_OR_NEWER
            BlockView[] blocks = FindObjectsByType<BlockView>(FindObjectsSortMode.None);
#else
            BlockView[] blocks = FindObjectsOfType<BlockView>();
#endif
            Vector3 refPos = SpiritController.RegisteredSpirits.Count > 0
                ? SpiritController.RegisteredSpirits[0].transform.position
                : Vector3.zero;

            float bestDist = float.MaxValue;
            for (int i = 0; i < blocks.Length; i++)
            {
                if (blocks[i] == null || blocks[i].IsCleanBlock || blocks[i] == _reservedDay2CleanBlock)
                    continue;

                float d = Vector3.Distance(refPos, blocks[i].CleaningPoint);
                if (d < bestDist)
                {
                    bestDist = d;
                    _firstDirtyBlockTarget = blocks[i];
                }
            }
        }

        ResolveFirstTreeOnCleanedBlock();
    }

    private void ResolveFirstTreeOnCleanedBlock()
    {
        if (_firstDirtyBlockTarget != null)
        {
            TutorialBlockTargetMarker marker = _firstDirtyBlockTarget.GetComponentInChildren<TutorialBlockTargetMarker>(true);
            if (marker != null)
            {
                TreeNode markedTree = marker.GetResolvedTargetTree(_firstDirtyBlockTarget);
                if (markedTree != null)
                {
                    _firstTreeTarget = markedTree;
                    return;
                }
            }

            if (_firstTreeTarget == null)
            {
                TreeNode node = _firstDirtyBlockTarget.GetComponentInChildren<TreeNode>(true);
                if (node != null)
                {
                    _firstTreeTarget = node;
                    return;
                }
            }
        }

        if (_firstTreeTarget == null && TreeRegistry.Instance != null)
        {
#if UNITY_2022_2_OR_NEWER
            TreeNode[] nodes = FindObjectsByType<TreeNode>(FindObjectsSortMode.None);
#else
            TreeNode[] nodes = FindObjectsOfType<TreeNode>();
#endif
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].gameObject.activeInHierarchy)
                {
                    _firstTreeTarget = nodes[i];
                    break;
                }
            }
        }
    }

    private static Transform FindAnyActiveEnemyTransform()
    {
        GameObject enemiesRoot = GameObject.Find("Enemies");
        if (enemiesRoot != null)
        {
            for (int i = 0; i < enemiesRoot.transform.childCount; i++)
            {
                Transform child = enemiesRoot.transform.GetChild(i);
                if (child != null && child.gameObject.activeInHierarchy)
                    return child;
            }
        }

#if UNITY_2022_2_OR_NEWER
        MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
#else
        MonoBehaviour[] allBehaviours = FindObjectsOfType<MonoBehaviour>();
#endif
        for (int i = 0; i < allBehaviours.Length; i++)
        {
            MonoBehaviour mb = allBehaviours[i];
            if (mb == null || !mb.gameObject.activeInHierarchy) continue;
            string typeName = mb.GetType().Name;
            if (typeName.IndexOf("Enemy", StringComparison.OrdinalIgnoreCase) >= 0 &&
                typeName.IndexOf("Spawner", StringComparison.OrdinalIgnoreCase) < 0 &&
                typeName.IndexOf("SpawnPoint", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return mb.transform;
            }
        }

        return null;
    }

    private static int GetTreeGrowthStage(TreeNode tree)
    {
        if (tree == null || tree.Data == null) return 0;

        switch (tree.Data.Stage)
        {
            case TreeStage.Initial:      return 0;
            case TreeStage.Intermediate: return 1;
            case TreeStage.Complete:     return 2;
            default:                     return 0;
        }
    }

    private static bool IsTreeComplete(TreeNode tree)
    {
        if (tree == null || tree.Data == null) return false;
        return tree.Data.Stage == TreeStage.Complete;
    }

    private static bool HasTreeAssignedElement(TreeNode tree)
    {
        if (tree == null || tree.Data == null) return false;
        return tree.Data.Stage == TreeStage.Complete && tree.Data.Element != ElementType.None;
    }

    private static void SetPhaseTimerPaused(bool paused)
    {
        if (PhaseManager.Instance == null) return;
        PhaseManager.Instance.SendMessage("SetTutorialTimerPaused", paused, SendMessageOptions.DontRequireReceiver);
    }

    private void SetGameplayTimePaused(bool paused)
    {
        if (paused)
        {
            _isTutorialTimePaused = true;
            Time.timeScale = 0.0001f;
        }
        else if (_isTutorialTimePaused)
        {
            _isTutorialTimePaused = false;
            Time.timeScale = 1f;
        }
    }

    private static bool IsDayPhaseActive()
    {
        if (PhaseManager.Instance == null) return false;
        return PhaseManager.Instance.CurrentPhase == PhaseType.Day;
    }

    private static bool IsNightPhaseActive()
    {
        if (PhaseManager.Instance == null) return false;
        return PhaseManager.Instance.CurrentPhase == PhaseType.Night;
    }

    #endregion

    [ContextMenu("Append Night 1 & Finale Steps (2.1 - 5.2)")]
    public void EnsureNight1AndFinaleStepsExist()
    {
        if (_steps == null)
            _steps = new List<TutorialStepSlot>();

        if (GetStepSlot(TutorialStepId.Step_2_1_ElementalWeaknessAndAttack) == null)
        {
            _steps.Add(new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_2_1_ElementalWeaknessAndAttack,
                stepCode = "2.1",
                stepTitle = "Elemental Weakness & Menyerang Musuh",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                showGotItButton = true,
                gotItButtonLabel = "Got It",
                bubbleMessage = "Night has fallen and enemies are invading! Match your Spirits' Elements against enemy weaknesses for bonus damage (check the Elemental Guide on the HUD), then Left-Click an enemy to attack!"
            });
        }

        if (GetStepSlot(TutorialStepId.Step_2_2_ElementTreeDefenseAndHealing) == null)
        {
            _steps.Add(new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_2_2_ElementTreeDefenseAndHealing,
                stepCode = "2.2",
                stepTitle = "Pertahanan Pohon Elemen & Tree Healing",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                showGotItButton = false,
                bubbleMessage = "Awakened Element Trees automatically blast nearby enemies! If a tree takes damage and loses HP, select your Spirits, Left-Click the tree, and press Heal to restore its health."
            });
        }

        if (GetStepSlot(TutorialStepId.Step_2_3_SurvivalWinLoseCondition) == null)
        {
            _steps.Add(new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_2_3_SurvivalWinLoseCondition,
                stepCode = "2.3",
                stepTitle = "Syarat Bertahan Hidup (Win/Lose)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                showGotItButton = false,
                bubbleMessage = "Defend the island until dawn! Keep at least one tree alive to survive the night—if every tree is destroyed, the island falls. Defeat the remaining enemies!"
            });
        }

        if (GetStepSlot(TutorialStepId.Step_2_4_RogueliteBlessingCard) == null)
        {
            _steps.Add(new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_2_4_RogueliteBlessingCard,
                stepCode = "2.4",
                stepTitle = "Pemilihan Roguelite Blessing Card",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                showGotItButton = false,
                bubbleMessage = "Night cleared! Choose one Roguelite Blessing Card to empower your Spirits or Trees before the next wave begins."
            });
        }

        if (GetStepSlot(TutorialStepId.Step_5_1_FreePlayMode) == null)
        {
            _steps.Add(new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_5_1_FreePlayMode,
                stepCode = "5.1",
                stepTitle = "Pelepasan Pemain (Free Play Mode)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                showGotItButton = false,
                bubbleMessage = "All core controls and HUD features are now completely unlocked! Command your Spirits freely to cleanse the island, grow Element Trees, and prepare your defenses."
            });
        }

        if (GetStepSlot(TutorialStepId.Step_5_2_VictoryCondition) == null)
        {
            _steps.Add(new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_5_2_VictoryCondition,
                stepCode = "5.2",
                stepTitle = "Victory Condition (Level Tutorial Selesai)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                showGotItButton = false,
                bubbleMessage = "Survive and defeat the remaining waves while protecting your trees to achieve Victory and complete the Tutorial Level. Good luck, Guardian!"
            });
        }
    }

    [ContextMenu("Populate All Default Steps (1.1 - 5.2)")]
    public void PopulateDefaultSteps_1_1_To_5_2()
    {
        _steps = new List<TutorialStepSlot>
        {
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_1_SelectAndMoveSingleSpirit,
                stepCode = "1.1",
                stepTitle = "Select & Move 1 Spirit",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Welcome, Guardian! Each Spirit carries Fire, Water, or Lightning power. Left-Click a Spirit to select it, then Left-Click the ground to move."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_2_MultiSelectSpirits,
                stepCode = "1.2",
                stepTitle = "Multi-Select Spirits (Group)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Command your Spirits together! Hold Left Shift + Left-Click on the other Spirits to group them (Right-Click anytime to deselect)."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_3a_CleanDirtyGridWithTeamwork,
                stepCode = "1.3a",
                stepTitle = "Purify Corrupted Grid (Teamwork)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Corrupted tiles choke the island's life! Left-Click the polluted grid block—sending multiple Spirits together purifies it much faster!"
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_3b_GrowInitialSprout,
                stepCode = "1.3b",
                stepTitle = "Grow Initial Sprout",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "A dormant sprout has emerged! Left-Click the young sprout to channel Spirit energy and help it grow."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_4_GrowTreeToCompleteAndCancelTip,
                stepCode = "1.4",
                stepTitle = "Grow to Complete & Cancel",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Keep channeling until the tree reaches the Complete stage! (Tip: Left-Click a selected Spirit again to cancel its current action)."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_5_ChooseTreeElement,
                stepCode = "1.5",
                stepTitle = "Choose Tree Element",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Your tree is fully grown! Left-Click the tree and choose an Element to awaken its turret and boost your Spirits' Element Power."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_6_Day1FreePreparation,
                stepCode = "1.6",
                stepTitle = "Prepare with Remaining Daylight",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Great job! Use the remaining daylight to cleanse nearby tiles and grow more trees before night falls."
            }
        };

        EnsureNight1AndFinaleStepsExist();
    }
}