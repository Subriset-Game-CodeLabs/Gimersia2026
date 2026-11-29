using System;
using UnityEngine;

public class PhaseManager : MonoBehaviour
{
    public static PhaseManager Instance { get; private set; }

    [SerializeField] private PhaseSettings _settings;
    [SerializeField] private NightRewardController _rewards;
    [SerializeField] private WinLoseChecker _results;
    [SerializeField] private DayTransitionUI _dayTransition;
    public NightRewardController Rewards => _rewards;
    public StageBuffState Buffs => _rewards != null ? _rewards.State : null;
    public event Action<int> OnRewardStart;
    // Release manual pause before the reward transaction snapshots the gameplay clock.
    public event Action OnBeforeRewardStart;
    private int _inputBlockedFrame = -1;
    private float _preRewardTimeScale = 1f;
    private bool _rewardPaused;
    public GameplayInputGate InputGate { get; } = new GameplayInputGate();
    public bool GameplayInputAllowed => GameplayPhaseAllowsInput && !InputGate.IsBlocked(Time.frameCount);
    // Item UI checks the phase without rejecting the input lock it owns itself.
    public bool GameplayPhaseAllowsInput => !SceneFlow.GameplayTransitionBlocksInput && !IslandSpawner.IsIntroInProgress
        && (CurrentPhase == PhaseType.Day || CurrentPhase == PhaseType.Night)
        && Time.frameCount > _inputBlockedFrame && (_results == null || _results.IsPlaying);
    internal bool SimulationAllowed => _results == null || _results.AllowsSimulation;
    internal bool IsRunPlaying => _results == null || _results.IsPlaying;

    internal void BeginFinalEnemyDeath()
    {
        if (CurrentPhase == PhaseType.Night && CurrentDay >= TotalDays && _results != null)
            _results.BeginFinalEnemyDeath();
    }

    internal void CompleteEnemyWave()
    {
        // Only the spawner can attest that scheduling AND every corpse have completed.
        if (_results != null && _results.IsFinishing) _results.CompleteFinalWave();
        else CompleteNight();
    }

    // The int is the day or night number (1 to TotalDays).
    public event Action<int> OnDayStart;
    public event Action<int> OnNightStart;
    
    // Raised once after the last night ends. Win/lose evaluation hooks in here later.
    public event Action OnRunFinished;

    public PhaseType CurrentPhase { get; private set; } = PhaseType.Finished;
    public int CurrentDay { get; private set; }
    public float TimeRemaining { get; private set; }
    public float PhaseDuration { get; private set; }
    public int TotalDays => _settings.TotalDays;
    public bool CanStartNightEarly => CurrentPhase == PhaseType.Day && GameplayInputAllowed;

    private bool _started;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (_results != null) _results.OnResult -= HandleResult;
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        if (!_started || (CurrentPhase != PhaseType.RewardSelection && CurrentPhase != PhaseType.DayTransition)
            || _results == null || !_results.IsPlaying) return;
        _preRewardTimeScale = Time.timeScale;
        _rewardPaused = true;
        Time.timeScale = 0f;
        if (CurrentPhase == PhaseType.DayTransition) ResumeDayTransition();
        else if (_rewards != null) _rewards.BeginSelection();
    }

    private void OnDisable()
    {
        if (_dayTransition != null) _dayTransition.Cancel();
        // A disabled phase host must not leave an invisible simulation pause behind.
        if (_rewardPaused && _results != null && _results.IsPlaying)
            Time.timeScale = _preRewardTimeScale;
        _rewardPaused = false;
    }

    private void Start()
    {
        if (_results == null) _results = FindAnyObjectByType<WinLoseChecker>();
        if (_results != null) _results.OnResult += HandleResult;
        else Debug.LogError("PhaseManager requires a WinLoseChecker for reward/result priority.", this);
        if (_rewards == null) Debug.LogError("Assign NightRewardController to PhaseManager.Rewards; non-final nights will block until configured.", this);
        if (_dayTransition == null) Debug.LogError("Assign DayTransitionUI to PhaseManager. Reward confirmation will wait for this setup; announcements are not skipped.", this);
    }

    private void HandleResult(RunResult result)
    {
        if (result != RunResult.Playing) Finish();
    }

    private void Update()
    {
        if (SceneFlow.IsGameplayLoading) return;
        if (!IsRunPlaying) return;
        // Tahan permulaan Day 1 hingga seluruh rangkaian intro pulau & Spirit selesai
        if (IslandSpawner.IsIntroInProgress) return;

        if (!_started)
        {
            _started = true;
            if (_results != null && _results.Result != RunResult.Playing) return;
            BeginDay(1);
        }

        // Nights end when the spawner reports the last enemy defeated.
        if (CurrentPhase != PhaseType.Day) return;

        TimeRemaining -= Time.deltaTime;
        if (TimeRemaining <= 0f) AdvancePhase();
    }

    // Called by the UI button. Only valid during the day.
    public void StartNightEarly()
    {
        if (!CanStartNightEarly) return;
        BeginNight();
    }

    public void CompleteNight()
    {
        if (CurrentPhase != PhaseType.Night) return;
        if (_results != null && _results.IsFinishing) return;
        if (_results == null || _results.Result != RunResult.Playing) return;
        if (TreeRegistry.Instance != null && TreeRegistry.Instance.AliveCount == 0)
        {
            Finish();
            return;
        }
        AdvancePhase();
    }

    private bool IsRewardOwner(NightRewardController owner) => isActiveAndEnabled && owner != null && owner == _rewards
        && CurrentPhase == PhaseType.RewardSelection && _results != null && _results.IsPlaying;

    public bool CanCompleteReward(NightRewardController owner) => IsRewardOwner(owner) && ValidateDayTransition();

    private bool ValidateDayTransition()
    {
        if (_dayTransition != null && _dayTransition.IsConfiguredFor(this)) return true;
        Debug.LogError("Configure and enable DayTransitionUI (separate panel, CanvasGroup, label and two numbers, valid timings), then retry confirmation or ResumeDayTransition. The announcement is not skipped.", this);
        return false;
    }

    public bool CompleteReward(NightRewardController owner)
    {
        if (!IsRewardOwner(owner)) return false;
        // Accepted handoff, not synchronous day start. Reward listeners have already hidden the cards.
        CurrentPhase = PhaseType.DayTransition;
        ResumeDayTransition();
        return true;
    }

    [ContextMenu("Resume Day Transition After Setup")]
    public void ResumeDayTransition()
    {
        if (!isActiveAndEnabled || CurrentPhase != PhaseType.DayTransition || _results == null
            || !_results.IsPlaying || !ValidateDayTransition()) return;
        _dayTransition.Play(this, CurrentDay, CurrentDay + 1, CompleteDayTransition);
    }

    private void CompleteDayTransition()
    {
        if (!isActiveAndEnabled || CurrentPhase != PhaseType.DayTransition || _results == null
            || !_results.IsPlaying) return;
        _inputBlockedFrame = Time.frameCount;
        if (_rewardPaused) Time.timeScale = _preRewardTimeScale;
        _rewardPaused = false;
        BeginDay(CurrentDay + 1);
    }

    private void AdvancePhase()
    {
        if (!IsRunPlaying) return;
        if (CurrentPhase == PhaseType.Day)
        {
            BeginNight();
        }
        else if (CurrentDay >= _settings.TotalDays)
        {
            Finish();
        }
        else
        {
            OnBeforeRewardStart?.Invoke();
            if (!isActiveAndEnabled || CurrentPhase != PhaseType.Night || _results == null || !_results.IsPlaying) return;
            CurrentPhase = PhaseType.RewardSelection;
            TimeRemaining = PhaseDuration = 0f;
            _inputBlockedFrame = Time.frameCount;
            _preRewardTimeScale = Time.timeScale;
            _rewardPaused = true;
            Time.timeScale = 0f;

            AudioManager.Instance.PlayNightCleared();

            OnRewardStart?.Invoke(CurrentDay);
            if (!isActiveAndEnabled || CurrentPhase != PhaseType.RewardSelection) return;
            if (_rewards != null) _rewards.BeginSelection();
            else Debug.LogError("Night cleared but Rewards is missing. Assign NightRewardController; no reward is skipped.", this);
        }
    }

    private void BeginDay(int day)
    {
        CurrentDay = day;
        CurrentPhase = PhaseType.Day;
        PhaseDuration = _settings.DayDuration;
        TimeRemaining = PhaseDuration;

        AudioManager.Instance.PlayDayMusic();
        AudioManager.Instance.PlayPhaseDayStart();

        OnDayStart?.Invoke(day);
    }

    private void BeginNight()
    {
        if (TreeRegistry.Instance != null && TreeRegistry.Instance.AliveCount == 0)
        {
            Finish();
            return;
        }

        CurrentPhase = PhaseType.Night;
        PhaseDuration = 0f;
        TimeRemaining = 0f;

        AudioManager.Instance.PlayNightMusic();
        AudioManager.Instance.PlayPhaseNightStart();

        OnNightStart?.Invoke(CurrentDay);
    }

    private void Finish()
    {
        if (_started && CurrentPhase == PhaseType.Finished) return;
        _started = true;
        CurrentPhase = PhaseType.Finished;
        if (_dayTransition != null) _dayTransition.Cancel();
        _rewardPaused = false;
        TimeRemaining = 0f;
        OnRunFinished?.Invoke();
    }
}