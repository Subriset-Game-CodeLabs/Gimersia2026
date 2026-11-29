using System;
using UnityEngine;
using UnityEngine.Serialization;

public enum RunResult { Playing, Won, Lost }

public class WinLoseChecker : MonoBehaviour
{
    [Header("Finish cinematic (presentation tuning)")]
    [SerializeField, Range(0.01f, 1f)] private float _winTimeScale = 0.5f;
    [FormerlySerializedAs("_finishTimeScale")]
    [SerializeField, Range(0.01f, 1f)] private float _loseTimeScale = 0.2f;
    [Tooltip("Real-time seconds of last-tree downgrade feedback before the loss popup.")]
    [SerializeField, Min(0.01f)] private float _loseHoldDuration = 1.5f;
    public RunResult Result { get; private set; } = RunResult.Playing;
    public bool IsFinishing => _pendingResult != RunResult.Playing;
    public bool IsPlaying => Result == RunResult.Playing && !IsFinishing;
    public event Action<RunResult> OnResult;

    private PhaseManager _phases;
    private TreeRegistry _registry;
    private RunResult _pendingResult;
    private int _finishFrame;
    private float _loseElapsed;
    private bool _corpsesComplete;
    private bool _ownsSlowMotion;
    private float _previousTimeScale;
    private float _ownedTimeScale;

    // Resolve hits already due in the decisive frame independently of actor Update order.
    internal bool AllowsSimulation => IsPlaying || (Result == RunResult.Playing
        && _pendingResult == RunResult.Won && Time.frameCount == _finishFrame);

    private void Start()
    {
        // Subscribe in Start, same as the other phase listeners.
        _phases = PhaseManager.Instance;
        _registry = TreeRegistry.Instance;
        _registry.OnTreeDied += HandleTreeDied;
        _registry.OnTreeDeathStarted += HandleTreeDeathStarted;
        _phases.OnRunFinished += HandleRunFinished;
    }

    private void OnDestroy()
    {
        if (_registry != null)
        {
            _registry.OnTreeDied -= HandleTreeDied;
            _registry.OnTreeDeathStarted -= HandleTreeDeathStarted;
        }
        if (_phases != null) _phases.OnRunFinished -= HandleRunFinished;
        ReleaseSlowMotion();
    }

    private void OnEnable()
    {
        if (IsFinishing && Result == RunResult.Playing) AcquireSlowMotion();
    }

    private void OnDisable() => ReleaseSlowMotion();

    private void OnValidate()
    {
        if (!IsPositiveFinite(_winTimeScale)) _winTimeScale = 0.5f;
        _winTimeScale = Mathf.Clamp(_winTimeScale, 0.01f, 1f);
        if (!IsPositiveFinite(_loseTimeScale)) _loseTimeScale = 0.2f;
        _loseTimeScale = Mathf.Clamp(_loseTimeScale, 0.01f, 1f);
        if (!IsPositiveFinite(_loseHoldDuration)) _loseHoldDuration = 1.5f;
    }

    private static bool IsPositiveFinite(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

    private void AcquireSlowMotion()
    {
        if (SceneFlow.IsLoading || !isActiveAndEnabled) return;
        if (_ownsSlowMotion && Time.timeScale != _ownedTimeScale) return;
        OnValidate();
        // A pending win can become a loss without taking a new restoration snapshot.
        if (!_ownsSlowMotion)
            _previousTimeScale = IsPositiveFinite(Time.timeScale) ? Time.timeScale : 1f;
        _ownedTimeScale = _pendingResult == RunResult.Lost ? _loseTimeScale : _winTimeScale;
        _ownsSlowMotion = true;
        Time.timeScale = _ownedTimeScale;
    }

    private void ReleaseSlowMotion()
    {
        if (!_ownsSlowMotion) return;
        if (!SceneFlow.IsLoading && Time.timeScale == _ownedTimeScale)
            Time.timeScale = _previousTimeScale;
        _ownsSlowMotion = false;
    }

    internal void BeginFinalEnemyDeath()
    {
        if (!IsPlaying) return;
        BeginFinish(_registry.AliveCount == 0 ? RunResult.Lost : RunResult.Won);
    }

    private void HandleTreeDeathStarted(TreeNode tree)
    {
        if (_registry.AliveCount == 0) BeginFinish(RunResult.Lost);
    }

    private void BeginFinish(RunResult result)
    {
        if (Result != RunResult.Playing || _pendingResult == RunResult.Lost || _pendingResult == result) return;
        _pendingResult = result;
        _finishFrame = Time.frameCount;
        _loseElapsed = 0f;
        AcquireSlowMotion();
    }

    internal void CompleteFinalWave()
    {
        if (_pendingResult == RunResult.Won) _corpsesComplete = true;
    }

    private void LateUpdate()
    {
        if (!IsFinishing || Result != RunResult.Playing || SceneFlow.IsLoading) return;
        if (_pendingResult == RunResult.Lost)
        {
            if (Time.frameCount == _finishFrame) return;
            _loseElapsed += Time.unscaledDeltaTime;
            if (_loseElapsed >= _loseHoldDuration) Finish(RunResult.Lost);
        }
        else if (_corpsesComplete && Time.frameCount > _finishFrame)
            Finish(_registry.AliveCount > 0 ? RunResult.Won : RunResult.Lost);
    }

    private void HandleTreeDied(TreeNode tree)
    {
        // Lose only when the count reaches 0, so an empty start is not a loss.
        if (_registry.AliveCount == 0) BeginFinish(RunResult.Lost);
    }

    private void HandleRunFinished()
    {
        // Night 7 ended: at least 1 tree alive wins, otherwise it is a loss.
        if (!IsFinishing) Finish(_registry.AliveCount > 0 ? RunResult.Won : RunResult.Lost);
    }

    private void Finish(RunResult result)
    {
        // The first result wins, so a late event cannot overwrite it.
        if (Result != RunResult.Playing) return;
        Result = result;
        _pendingResult = RunResult.Playing;
        _ownsSlowMotion = false; // Transfer the clock to the terminal result/SceneFlow.
        Debug.Log($"[Run] Result: {result}");
        if (AudioManager.Instance != null)
        {
            if (result == RunResult.Won) AudioManager.Instance.PlayResultVictory();
            else if (result == RunResult.Lost) AudioManager.Instance.PlayResultLose();
        }
        Time.timeScale = 0f; // ResultHud displays the end screen; SceneFlow restores timeScale on restart/menu.
        OnResult?.Invoke(result);
    }

#if UNITY_EDITOR
    [ContextMenu("Debug/Force Win")]
    private void DebugForceWin()
    {
        if (Application.isPlaying) Finish(RunResult.Won);
    }

    [ContextMenu("Debug/Force Lose")]
    private void DebugForceLose()
    {
        if (Application.isPlaying) Finish(RunResult.Lost);
    }
#endif
}
