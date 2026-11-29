using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

// Keep this active host outside the warning panel; the panel owns only the visuals.
public sealed class NightCountdownUI : MonoBehaviour
{
    [SerializeField] private PhaseManager _phases;
    [SerializeField] private WinLoseChecker _results;
    [SerializeField] private CanvasGroup _panel;
    [SerializeField] private TMP_Text _countdownText;
    [SerializeField] private Image _moonIcon;
    [SerializeField, Min(1)] private int _warningThresholdSeconds = 10;
    [Tooltip("SFX hitung mundur hanya diputar pada N detik terakhir menjelang malam.")]
    [SerializeField, Min(1)] private int _soundThresholdSeconds = 5;
    [Tooltip("SFX hitung mundur utama (nada tegas) pada N detik terakhir menjelang malam.")]
    [SerializeField, Min(1)] private int _urgentSoundThresholdSeconds = 5;
    [Tooltip("TMP numeric format: use {0} for remaining seconds, e.g. Night in {0}…")]
    [SerializeField] private string _countdownFormat = "Night in {0}…";
    [FormerlySerializedAs("_blinkNumbers")]
    [SerializeField] private bool _pulseNumbers = true;
    [Tooltip("Largest numeric group scale relative to its authored mesh (1–2).")]
    [SerializeField, Min(1f)] private float _pulseMaxScale = 1.2f;
    [FormerlySerializedAs("_blinkCycleSeconds")]
    [Tooltip("Full original-larger-original cycle in scaled seconds; minimum 0.5 seconds.")]
    [SerializeField, Min(0.5f)] private float _pulseCycleSeconds = 1f;

    private int _shownSeconds = -1;
    private float _pulseElapsed;
    private TMP_TextInfo _pulseMesh;
    private TMP_Text _pulseOwner;
    private TMP_Text _subscribedText;
    private TMP_CharacterInfo[] _pulseCharacters;
    private Vector3[][] _pulseBuffers;
    private Mesh[] _pulseMeshes;
    private int _pulseCharacterCount;
    private int _pulseMaterialCount;
    private int[] _numericGroups;
    private Vector3[] _authoredVertices;
    private Vector3[] _groupCenters;
    private bool _started;
    private bool _formatValid;
    private bool _warnedInvalid;
    private bool _validationPending;

    private void Awake() => Hide();
    private void OnEnable()
    {
        UpdateTextSubscription();
        ValidateSetup(_started);
        if (_started) Subscribe();
        Refresh();
    }

    private void Start()
    {
        if (_phases == null) _phases = PhaseManager.Instance;
        if (_results == null) _results = FindAnyObjectByType<WinLoseChecker>();
        _started = true;
        ValidateSetup(true);
        Subscribe();
        Refresh();
    }

    private void Subscribe()
    {
        if (_phases != null)
        {
            _phases.OnDayStart += HandlePhaseStart;
            _phases.OnNightStart += HandlePhaseStart;
            _phases.OnRewardStart += HandlePhaseStart;
            _phases.OnRunFinished += Hide;
        }
        if (_results != null) _results.OnResult += HandleResult;
    }

    private void OnDisable()
    {
        if (_phases != null)
        {
            _phases.OnDayStart -= HandlePhaseStart;
            _phases.OnNightStart -= HandlePhaseStart;
            _phases.OnRewardStart -= HandlePhaseStart;
            _phases.OnRunFinished -= Hide;
        }
        if (_results != null) _results.OnResult -= HandleResult;
        if (_subscribedText != null) _subscribedText.OnPreRenderText -= HandleTextMesh;
        _subscribedText = null;
        Hide();
    }

    private void UpdateTextSubscription()
    {
        if (_subscribedText == _countdownText) return;
        if (_subscribedText != null) _subscribedText.OnPreRenderText -= HandleTextMesh;
        Hide();
        _subscribedText = _countdownText;
        if (_subscribedText != null) _subscribedText.OnPreRenderText += HandleTextMesh;
    }

    private void HandlePhaseStart(int day)
    {
        Hide();
        Refresh();
    }
    private void HandleResult(RunResult result) => Refresh();

    private void OnValidate()
    {
        // Validation can run before TMP has reconciled its managed and native geometry.
        SanitizePulseSettings();
        ValidateFormat();
        _validationPending = true;
    }

    private void ValidateFormat()
    {
        // Restrict the editable format to TMP's numeric placeholder, not string.Format syntax.
        string remainder = _countdownFormat == null ? null : _countdownFormat.Replace("{0}", "");
        _formatValid = !string.IsNullOrWhiteSpace(_countdownFormat) && _countdownFormat.Contains("{0}")
            && remainder.IndexOf('{') < 0 && remainder.IndexOf('}') < 0;
    }

    private void ValidateSetup(bool warn)
    {
        _validationPending = false;
        SanitizePulseSettings();
        ValidateFormat();
        bool valid = HasValidSetup();
        if (warn && !valid && !_warnedInvalid)
            Debug.LogWarning("NightCountdownUI needs PhaseManager and WinLoseChecker (auto-resolved at Start if omitted), a separate CanvasGroup panel outside the host's ancestors, an enabled TMP label inside it, a positive threshold and a format using only {0} placeholders. An optional moon Image must also be inside the panel. Fix setup, then re-enable this host.", this);
        if (warn) _warnedInvalid = !valid;
        if (!valid) Hide();
    }

    private bool HasValidSetup()
    {
        return _phases != null && _results != null && _panel != null && _countdownText != null
            && _panel.gameObject != gameObject && !transform.IsChildOf(_panel.transform)
            && _countdownText.enabled && _countdownText.transform.IsChildOf(_panel.transform)
            && (_moonIcon == null || _moonIcon.transform.IsChildOf(_panel.transform))
            && _warningThresholdSeconds > 0 && _formatValid;
    }

    // Read after PhaseManager.Update so timer expiry cannot display a stale zero.
    private void LateUpdate()
    {
        UpdateTextSubscription();
        if (_validationPending)
        {
            Hide();
            ValidateSetup(true);
        }
        SanitizePulseSettings();
        int previousSeconds = _shownSeconds;
        Refresh();
        if (_shownSeconds < 0) return;
        if (!HasCurrentPulseMesh())
        {
            TMP_Text previousOwner = _pulseOwner;
            InvalidatePulseMesh();
            _panel.alpha = 0f;
            if (previousOwner != null) previousOwner.havePropertiesChanged = true;
            return;
        }
        if (!_pulseNumbers) _pulseElapsed = 0f;
        else if (previousSeconds == _shownSeconds)
            _pulseElapsed = (_pulseElapsed + Time.deltaTime) % _pulseCycleSeconds;
        ApplyNumberScale(NumberScale());
        _countdownText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    private void SanitizePulseSettings()
    {
        _pulseMaxScale = float.IsNaN(_pulseMaxScale) || float.IsInfinity(_pulseMaxScale)
            ? 1.2f : Mathf.Clamp(_pulseMaxScale, 1f, 2f);
        _pulseCycleSeconds = float.IsNaN(_pulseCycleSeconds) || float.IsInfinity(_pulseCycleSeconds)
            ? 1f : Mathf.Max(0.5f, _pulseCycleSeconds);
    }

    private float NumberScale()
    {
        if (!_pulseNumbers || _shownSeconds < 0) return 1f;
        float pulse = (1f - Mathf.Cos(2f * Mathf.PI * _pulseElapsed / _pulseCycleSeconds)) * 0.5f;
        return 1f + (_pulseMaxScale - 1f) * pulse;
    }

    private void HandleTextMesh(TMP_TextInfo info)
    {
        if (_shownSeconds < 0 || _countdownText == null || _subscribedText != _countdownText
            || !ReferenceEquals(info, _countdownText.textInfo)) return;
        // TMP supplies fresh authored geometry before rendering, including layout rebuilds.
        _pulseMesh = info;
        _pulseOwner = _countdownText;
        _pulseCharacters = info.characterInfo;
        _pulseCharacterCount = info.characterCount;
        _pulseMaterialCount = info.materialCount;
        if (_pulseBuffers == null || _pulseBuffers.Length < info.materialCount
            || _pulseMeshes == null || _pulseMeshes.Length < info.materialCount)
        {
            _pulseBuffers = new Vector3[info.materialCount][];
            _pulseMeshes = new Mesh[info.materialCount];
        }
        for (int i = 0; i < info.materialCount; i++)
        {
            _pulseBuffers[i] = info.meshInfo[i].vertices;
            _pulseMeshes[i] = info.meshInfo[i].mesh;
        }
        if (_numericGroups == null || _numericGroups.Length < info.characterCount)
        {
            _numericGroups = new int[info.characterCount];
            _authoredVertices = new Vector3[info.characterCount * 4];
            _groupCenters = new Vector3[info.characterCount];
        }
        int digits = 1;
        for (int value = _shownSeconds; value >= 10; value /= 10) digits++;
        for (int i = 0; i < info.characterCount; i++)
        {
            var character = info.characterInfo[i];
            int group = -1;
            int offset = 0;
            // Source ranges exclude unrelated digits and rich-text tags; repeated placeholders
            // each get their own center rather than stretching the label between them.
            if (_shownSeconds >= 0 && _formatValid && character.isVisible)
            {
                for (int p = 0; p < _countdownFormat.Length - 2; p++)
                {
                    if (_countdownFormat[p] != '{' || _countdownFormat[p + 1] != '0'
                        || _countdownFormat[p + 2] != '}') continue;
                    int start = p + offset;
                    if (character.index >= start && character.index < start + digits) group = start;
                    offset += digits - 3;
                    p += 2;
                }
            }
            _numericGroups[i] = group;
            if (group < 0) continue;
            var vertices = info.meshInfo[character.materialReferenceIndex].vertices;
            for (int v = 0; v < 4; v++) _authoredVertices[i * 4 + v] = vertices[character.vertexIndex + v];
        }
        for (int i = 0; i < info.characterCount; i++)
        {
            if (_numericGroups[i] < 0) continue;
            Vector3 min = _authoredVertices[i * 4];
            Vector3 max = min;
            for (int j = 0; j < info.characterCount; j++)
            {
                if (_numericGroups[j] != _numericGroups[i]) continue;
                for (int v = 0; v < 4; v++)
                {
                    min = Vector3.Min(min, _authoredVertices[j * 4 + v]);
                    max = Vector3.Max(max, _authoredVertices[j * 4 + v]);
                }
            }
            _groupCenters[i] = (min + max) * 0.5f;
        }
        ApplyNumberScale(NumberScale());
    }

    private void InvalidatePulseMesh()
    {
        _pulseMesh = null;
        _pulseOwner = null;
    }

    private bool HasCurrentPulseMesh()
    {
        if (_pulseMesh == null || _countdownText == null || _pulseOwner != _countdownText
            || !_countdownText.isActiveAndEnabled || _countdownText.havePropertiesChanged
            || !ReferenceEquals(_pulseMesh, _countdownText.textInfo)
            || !ReferenceEquals(_pulseCharacters, _pulseMesh.characterInfo)
            || _pulseCharacterCount != _pulseMesh.characterCount
            || _pulseMaterialCount != _pulseMesh.materialCount
            || _pulseBuffers == null || _pulseBuffers.Length < _pulseMaterialCount
            || _pulseMeshes == null || _pulseMeshes.Length < _pulseMaterialCount
            || _pulseMesh.meshInfo == null || _pulseMesh.meshInfo.Length < _pulseMaterialCount)
            return false;

        // A text-info object is mutable. Check the captured buffers and native capacity,
        // not just its identity, before TMP's vertices-only upload retains existing triangles.
        for (int i = 0; i < _pulseMaterialCount; i++)
        {
            var meshInfo = _pulseMesh.meshInfo[i];
            if (!ReferenceEquals(_pulseBuffers[i], meshInfo.vertices) || meshInfo.vertices == null
                || meshInfo.mesh == null || _pulseMeshes[i] != meshInfo.mesh
                || (i == 0 && meshInfo.mesh != _countdownText.mesh)
                || meshInfo.mesh.vertexCount != meshInfo.vertices.Length)
                return false;
        }
        return true;
    }

    private void ApplyNumberScale(float scale)
    {
        if (_pulseMesh == null) return;
        for (int i = 0; i < _pulseMesh.characterCount; i++)
        {
            if (_numericGroups[i] < 0) continue;
            var character = _pulseMesh.characterInfo[i];
            var vertices = _pulseMesh.meshInfo[character.materialReferenceIndex].vertices;
            Vector3 center = _groupCenters[i];
            for (int v = 0; v < 4; v++)
            {
                Vector3 original = _authoredVertices[i * 4 + v];
                // Copy exactly at rest; never scale the already-deformed mesh.
                vertices[character.vertexIndex + v] = scale == 1f
                    ? original : center + (original - center) * scale;
            }
        }
    }

    private void Refresh()
    {
        if (!isActiveAndEnabled || !HasValidSetup()
            || !_results.IsPlaying || _phases.CurrentPhase != PhaseType.Day)
        {
            Hide();
            return;
        }

        float remaining = _phases.TimeRemaining;
        if (!(remaining > 0f && remaining <= _warningThresholdSeconds))
        {
            Hide();
            return;
        }

        int seconds = Mathf.CeilToInt(remaining);
        if (seconds != _shownSeconds)
        {
            InvalidatePulseMesh();
            _shownSeconds = seconds;
            _pulseElapsed = 0f;
            _countdownText.SetText(_countdownFormat, seconds);
            _countdownText.ForceMeshUpdate();
            if (seconds <= _soundThresholdSeconds && AudioManager.Instance != null)
                AudioManager.Instance.PlayNightCountdownTick(urgent: seconds <= _urgentSoundThresholdSeconds);
        }
        _countdownText.raycastTarget = false;
        if (_moonIcon != null) _moonIcon.raycastTarget = false;
        _panel.interactable = _panel.blocksRaycasts = false;
        _panel.alpha = _pulseMesh != null ? 1f : 0f;
    }

    private void Hide()
    {
        TMP_Text previousOwner = _pulseOwner;
        _pulseElapsed = 0f;
        InvalidatePulseMesh();
        _shownSeconds = -1;
        if (_panel != null)
        {
            _panel.alpha = 0f;
            _panel.interactable = _panel.blocksRaycasts = false;
        }
        // Let TMP rebuild authored geometry, including topology, on its normal render path.
        if (previousOwner != null) previousOwner.havePropertiesChanged = true;
    }
}
