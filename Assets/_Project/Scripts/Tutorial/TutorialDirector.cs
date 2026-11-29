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
        Wave1_Night1_Pending
    }

    [Serializable]
    public class TutorialStepSlot
    {
        public TutorialStepId stepId;
        public string stepCode = "1.1";
        public string stepTitle = "Seleksi & Gerak 1 Spirit";

        [Header("Bubble Chat Slot & Slide Movement")]
        public bool showBubbleChat = true;
        [Tooltip("Opsional: Drag GameObject Bubble Chat khusus untuk step ini. Kosongkan jika memakai Default Bubble UI.")]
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

    [Header("HUD Interactable Locking (Pause Menu Tetap Aktif)")]
    [Tooltip("Drag HUD_Canvas ke sini. Semua Button/Selectable di dalamnya otomatis di-disable kecuali yang ada di daftar Always Interactable.")]
    [SerializeField] private Canvas _hudCanvas;
    [Tooltip("Masukkan Button Pause Menu (atau root PauseUI) dan objek UI yang harus SELALU bisa diklik selama tutorial.")]
    [SerializeField] private List<GameObject> _alwaysInteractableHudObjects = new List<GameObject>();
    [Tooltip("Opsional: Referensi langsung tombol Start Night Wave Early agar otomatis terbuka di Step 1.6.")]
    [SerializeField] private Selectable _startNightEarlySelectable;
    [Tooltip("Opsional: Referensi langsung tombol BAG HUD / Backpack agar otomatis terbuka di Wave 2 (Step 3.1).")]
    [SerializeField] private Selectable _bagHudSelectable;
    [Tooltip("Opsional: Referensi langsung tombol ElementWeaknessGuide agar otomatis terbuka di Wave 1 Malam 1 (Step 2.1).")]
    [SerializeField] private Selectable _elementWeaknessSelectable;

    [Header("Target References (Auto-Detected / Filled by Prefab Marker)")]
    [SerializeField] private BlockView _spiritSpawnBlockTarget;
    [SerializeField] private BlockView _firstDirtyBlockTarget;
    [SerializeField] private TreeNode _firstTreeTarget;
    [SerializeField] private BlockView _reservedDay2CleanBlock;

    [Header("Tutorial Steps Configuration (1.1 - 1.6)")]
    [SerializeField] private List<TutorialStepSlot> _steps = new List<TutorialStepSlot>();

    public TutorialStepId CurrentStep { get; private set; } = TutorialStepId.IntroGate_0_0;

    private readonly Dictionary<Selectable, bool> _originalHudInteractableStates = new Dictionary<Selectable, bool>();
    private readonly Dictionary<Collider, bool> _lockedOtherTreeColliders = new Dictionary<Collider, bool>();
    private int _selectedSpiritCount;
    private bool _singleSpiritSelectedFlag;
    private bool _singleSpiritMovedFlag;
    private Vector3 _trackedSpiritStartPos;
    private SpiritController _trackedSpirit;
    private bool _gotItClickedFlag;
    private bool _day1FinishedFlag;

    private Coroutine _tutorialFlowRoutine;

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
            PopulateDefaultSteps_1_1_To_1_6();
        }

        TutorialControlMask.Activate(TutorialControlFlags.None);
    }

    private void Start()
    {
        if (_worldMarkerIndicator != null) _worldMarkerIndicator.SetActive(false);
        if (_hudHighlightRing != null) _hudHighlightRing.gameObject.SetActive(false);

        ApplyHudLockState();
        _tutorialFlowRoutine = StartCoroutine(RunTutorialWave1Day1Routine());
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            RestoreOtherTreeColliders();
            RestoreAllHudInteractables();
            TutorialControlMask.Deactivate();
            Instance = null;
        }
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

    private IEnumerator RunTutorialWave1Day1Routine()
    {
        // =====================================================================
        // STEP 0.0: INTRO GATE
        // =====================================================================
        CurrentStep = TutorialStepId.IntroGate_0_0;
        TutorialControlMask.SetAllowedFlags(TutorialControlFlags.None);
        SetPhaseTimerPaused(true);
        ApplyHudLockState();

        while (IslandSpawner.IsIntroInProgress)
            yield return null;

        while (SpiritController.RegisteredSpirits.Count == 0)
            yield return null;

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
            pauseTimer: true,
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
            pauseTimer: true,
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
            pauseTimer: true,
            defaultWorldTarget: _firstDirtyBlockTarget != null ? _firstDirtyBlockTarget.transform : null,
            onEnter: () =>
            {
                ResolveSceneTutorialTargets();
            },
            waitCondition: () =>
            {
                return _firstDirtyBlockTarget == null || _firstDirtyBlockTarget.IsCleanBlock;
            }));

        // Tunggu 1 frame agar BlockTreeRevealer memunculkan tunas pohon pada blok yang baru bersih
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
            pauseTimer: true,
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
            pauseTimer: true,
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
            pauseTimer: true,
            defaultWorldTarget: _firstTreeTarget != null ? _firstTreeTarget.transform : null,
            waitCondition: () =>
            {
                if (_firstTreeTarget == null) return true;
                return HasTreeAssignedElement(_firstTreeTarget);
            }));

        // =====================================================================
        // STEP 1.6: PERSIAPAN SISA WAKTU SIANG 1 (SEMUA POHON & BLOK TERBUKA)
        // =====================================================================
        yield return StartCoroutine(ExecuteStep(
            TutorialStepId.Step_1_6_Day1FreePreparation,
            TutorialControlFlags.AllDay1Controls,
            allowedMoveBlock: null,
            allowedTreeTarget: null,
            pauseTimer: false,
            onEnter: () =>
            {
                _day1FinishedFlag = false;
            },
            waitCondition: () =>
            {
                return _day1FinishedFlag || IsNightPhaseActive();
            }));

        CurrentStep = TutorialStepId.Wave1_Night1_Pending;
        Debug.Log("[TutorialDirector] Wave 1 - Siang 1 (Step 1.1 - 1.6) selesai! Siap lanjut ke Step 2.1 - 2.4.");
    }

    private IEnumerator ExecuteStep(
        TutorialStepId stepId,
        TutorialControlFlags allowedFlags,
        BlockView allowedMoveBlock,
        TreeNode allowedTreeTarget,
        bool pauseTimer,
        Func<bool> waitCondition,
        Action onEnter = null,
        Transform defaultWorldTarget = null)
    {
        CurrentStep = stepId;
        TutorialControlMask.SetAllowedFlags(allowedFlags);
        TutorialControlMask.SetAllowedMovementBlock(allowedMoveBlock);
        TutorialControlMask.SetAllowedTreeTarget(allowedTreeTarget);
        ApplyExclusiveTreeLock(allowedTreeTarget);
        SetPhaseTimerPaused(pauseTimer);
        ApplyHudLockState();
        _gotItClickedFlag = false;

        onEnter?.Invoke();

        TutorialStepSlot slot = GetStepSlot(stepId);
        Transform markerTarget = (slot != null && slot.worldTargetCueAnchor != null)
            ? slot.worldTargetCueAnchor
            : defaultWorldTarget;

        UpdateVisualCues(markerTarget, slot != null ? slot.hudHighlightTarget : null);

        if (slot != null)
        {
            slot.onStepStarted?.Invoke();

            if (slot.optionalDialogueData != null && _dialogueController != null)
            {
                _dialogueController.SendMessage("StartDialogue", slot.optionalDialogueData, SendMessageOptions.DontRequireReceiver);
            }

            if (slot.showBubbleChat && _defaultBubbleUI != null)
            {
                _defaultBubbleUI.ShowBubble(
                    stepCode: slot.stepCode,
                    title: slot.stepTitle,
                    message: slot.bubbleMessage,
                    featureIcon: slot.featureIcon,
                    showNextButton: slot.showGotItButton,
                    nextButtonLabel: slot.gotItButtonLabel,
                    fromPosition: slot.slideFromPosition,
                    toPosition: slot.slideToPosition,
                    customBubbleSlotObject: slot.customBubbleChatObject,
                    customMessageText: slot.customMessageText,
                    onNextButtonClicked: () => _gotItClickedFlag = true
                );
            }
        }

        if (slot != null && slot.showGotItButton)
        {
            while (!_gotItClickedFlag)
                yield return null;
        }
        else if (waitCondition != null)
        {
            while (!waitCondition())
                yield return null;
        }

        UpdateVisualCues(null, null);

        if (_defaultBubbleUI != null)
        {
            yield return StartCoroutine(_defaultBubbleUI.HideCurrentBubbleRoutine());
        }

        slot?.onStepCompleted?.Invoke();
        yield return new WaitForSeconds(0.15f);
    }

    #region Exclusive Tree & HUD Locking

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
        if (_hudCanvas == null)
        {
            GameObject hudObj = GameObject.Find("HUD_Canvas");
            if (hudObj != null)
                _hudCanvas = hudObj.GetComponent<Canvas>();
        }

        if (_hudCanvas != null)
        {
            Selectable[] selectables = _hudCanvas.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                Selectable sel = selectables[i];
                if (sel == null) continue;

                if (sel.GetComponentInParent<TreeElementMenu>(true) != null)
                {
                    sel.interactable = TutorialControlMask.CanSelectElement;
                    continue;
                }

                if (_defaultBubbleUI != null && sel.transform.IsChildOf(_defaultBubbleUI.transform))
                    continue;

                if (IsAlwaysInteractableHudObject(sel.gameObject))
                {
                    sel.interactable = true;
                    continue;
                }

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
            _elementWeaknessSelectable.interactable = TutorialControlMask.CanAttackEnemy || TutorialControlMask.CanSelectElement;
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

    private static bool IsNightPhaseActive()
    {
        if (PhaseManager.Instance == null) return false;
        Type t = PhaseManager.Instance.GetType();
        PropertyInfo nightProp = t.GetProperty("IsNight") ?? t.GetProperty("IsNightPhase");
        if (nightProp != null && nightProp.PropertyType == typeof(bool))
            return (bool)nightProp.GetValue(PhaseManager.Instance);

        return false;
    }

    #endregion

    [ContextMenu("Populate Default Steps (1.1 - 1.6)")]
    public void PopulateDefaultSteps_1_1_To_1_6()
    {
        _steps = new List<TutorialStepSlot>
        {
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_1_SelectAndMoveSingleSpirit,
                stepCode = "1.1",
                stepTitle = "Seleksi & Gerak 1 Spirit",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Welcome, Guardian! Each Spirit carries Fire, Water, or Lightning power. Left-Click a Spirit to select it, then Left-Click the ground to move."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_2_MultiSelectSpirits,
                stepCode = "1.2",
                stepTitle = "Multi-Select Spirit (Group)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Command your Spirits together! Hold Left Shift + Left-Click on the other Spirits to group them (Right-Click anytime to deselect)."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_3a_CleanDirtyGridWithTeamwork,
                stepCode = "1.3a",
                stepTitle = "Membersihkan Grid Kotor (Teamwork)",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Corrupted tiles choke the island's life! Left-Click the polluted grid block—sending multiple Spirits together purifies it much faster!"
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_3b_GrowInitialSprout,
                stepCode = "1.3b",
                stepTitle = "Menumbuhkan Tunas Awal",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "A dormant sprout has emerged! Left-Click the young sprout to channel Spirit energy and help it grow."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_4_GrowTreeToCompleteAndCancelTip,
                stepCode = "1.4",
                stepTitle = "Pertumbuhan ke Complete & Cancel",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Keep channeling until the tree reaches the Complete stage! (Tip: Left-Click a selected Spirit again to cancel its current action)."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_5_ChooseTreeElement,
                stepCode = "1.5",
                stepTitle = "Memilih Elemen Pohon",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Your tree is fully grown! Left-Click the tree and choose an Element to awaken its turret and boost your Spirits' Element Power."
            },
            new TutorialStepSlot
            {
                stepId = TutorialStepId.Step_1_6_Day1FreePreparation,
                stepCode = "1.6",
                stepTitle = "Persiapan Sisa Waktu Siang 1",
                slideFromPosition = new Vector2(-1430f, -330f),
                slideToPosition = new Vector2(-521f, -330f),
                bubbleMessage = "Great job! Use the remaining daylight to cleanse nearby tiles and grow more trees before night falls."
            }
        };
    }
}