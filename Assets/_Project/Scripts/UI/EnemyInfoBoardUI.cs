using UnityEngine;
using UnityEngine.UI;

// Keep this host active and OUTSIDE the panel it shows/hides.
[DisallowMultipleComponent]
public sealed class EnemyInfoBoardUI : MonoBehaviour
{
    [SerializeField] private PhaseManager _phases;
    [SerializeField] private GameObject _panel;
    [SerializeField] private Image _infoImage;
    [SerializeField] private Button _closeButton;
    [Tooltip("Optional fallback used only when entering the gameplay scene directly without LevelSelection.")]
    [SerializeField] private LevelFlowSettings _fallbackFlowSettings;

    private float _previousTimeScale = 1f;
    private bool _shown;

    public bool IsShowing { get; private set; }

    private void Awake()
    {
        if (_panel != null && _panel != gameObject && !transform.IsChildOf(_panel.transform))
            _panel.SetActive(false);
    }

    private void OnEnable()
    {
        if (_closeButton != null)
            _closeButton.onClick.AddListener(Close);
    }

    private void Start()
    {
        if (_phases == null)
            _phases = PhaseManager.Instance;

        if (_phases == null)
        {
            Debug.LogError("EnemyInfoBoardUI requires a PhaseManager in the scene.", this);
            return;
        }

        _phases.OnDayStart += HandleDayStart;

        if (_phases.CurrentPhase == PhaseType.Day && _phases.CurrentDay > 0)
            HandleDayStart(_phases.CurrentDay);
    }

    private void OnDisable()
    {
        if (_closeButton != null)
            _closeButton.onClick.RemoveListener(Close);

        if (IsShowing)
            Close();
    }

    private void OnDestroy()
    {
        if (_phases != null)
            _phases.OnDayStart -= HandleDayStart;
    }

    private void HandleDayStart(int day)
    {
        if (_shown || IsShowing) return;

        LevelFlowSettings flow = ShopRuntime.SelectedStage?.FlowSettings ?? _fallbackFlowSettings;
        if (flow == null || !flow.HasEnemyInfoForDay(day)) return;

        Show(flow.EnemyInfoImage);
    }

    public void Show(Sprite infoSprite)
    {
        if (IsShowing || infoSprite == null || _panel == null || _infoImage == null) return;
        if (_panel == gameObject || transform.IsChildOf(_panel.transform))
        {
            Debug.LogError("EnemyInfoBoardUI host must be outside the panel it shows/hides.", this);
            return;
        }

        _shown = true;
        IsShowing = true;

        _infoImage.sprite = infoSprite;
        _infoImage.preserveAspect = true;

        _previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        if (_phases != null)
            _phases.InputGate.Acquire(this);

        _panel.SetActive(true);
    }

    public void Close()
    {
        if (!IsShowing) return;
        IsShowing = false;

        if (_panel != null)
            _panel.SetActive(false);

        Time.timeScale = _previousTimeScale;

        if (_phases != null)
            _phases.InputGate.Release(this, Time.frameCount);
    }
}
