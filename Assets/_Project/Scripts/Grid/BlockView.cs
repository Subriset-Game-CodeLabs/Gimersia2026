using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BlockView : MonoBehaviour
{
    [SerializeField] private Renderer _tileRenderer;

    [SerializeField, HideInInspector] private Collider _tileCollider;
    [SerializeField] private List<Collider> _tileColliders = new List<Collider>();
    [SerializeField] private Transform _cleaningPoint;
    [SerializeField] private GameObject _dirtyVisualsRoot;
    [Tooltip("Isi dengan 1, 2, atau 3 bagian sampah sesuai kebutuhan blok ini. Jika dikosongkan semua, otomatis mengambil semua child langsung di dalam Dirty Visuals Root.")]
    [SerializeField] private GameObject[] _dirtyStageGroups = new GameObject[3];
    [SerializeField] private Renderer[] _groundRenderers;

    [Header("Optional Clean Block (Tanpa Pembersihan)")]
    [Tooltip("Centang pada prefab grid block yang sudah bersih sejak awal (misal blok tempat spawn Spirit) agar tidak memerlukan pembersihan.")]
    [SerializeField] private bool _startClean = false;

    [Header("Spirit Spawn Point (Isi Hanya pada Grid Block Tempat Spawn Spirit)")]
    [Tooltip("Assign child GameObject di dalam prefab grid block ini sebagai titik spawn ketiga Spirit. Biarkan kosong pada prefab grid block lainnya.")]
    [SerializeField] private Transform _spiritSpawnAnchor;
    [Tooltip("Opsional: Jika ingin setiap Spirit muncul di titik spesifiknya masing-masing, assign 3 child GameObject di sini.")]
    [SerializeField] private Transform[] _spiritSpawnPoints;

    [Header("Dirty Stage Clear Polish")]
    [Tooltip("Skala puncak sesaat sebelum dirty stage menyusut dan menghilang saat dibersihkan.")]
    [SerializeField, Min(1f)] private float _dirtyStageClearPopScale = 1.18f;
    [Tooltip("Durasi animasi membesar lalu menyusut saat satu dirty stage selesai dibersihkan.")]
    [SerializeField, Min(0.08f)] private float _dirtyStageClearDuration = 0.28f;
    [Tooltip("Sudut kemiringan/putaran halus saat dirty stage menghilang.")]
    [SerializeField] private float _dirtyStageClearSpinAngle = 14f;
    [Tooltip("Opsional: Prefab VFX kecil (misal kepulan daun/debu hilang) saat satu dirty stage selesai dibersihkan.")]
    [SerializeField] private GameObject _dirtyStageClearVfxPrefab;

    [Header("Hover & Click Polish")]
    [Tooltip("Opsional: Jika dikosongkan, otomatis mengangkat seluruh Ground Renderers dan Dirty Visuals secara bersamaan.")]
    [SerializeField] private Transform _visualRoot;
    [SerializeField] private float _hoverLiftHeight = 0.10f;
    [SerializeField] private float _hoverSmoothSpeed = 16f;
    [SerializeField] private float _clickDipDepth = 0.06f;
    [SerializeField] private float _clickDipDuration = 0.22f;
    [SerializeField] private Color _corruptedHoverTint = new Color(0.85f, 1.15f, 1.25f, 1f);
    [ColorUsage(true, true)]
    [SerializeField] private Color _corruptedHoverRim = new Color(0.25f, 0.95f, 1.1f, 0.85f);
    [ColorUsage(true, true)]
    [SerializeField] private Color _clickConfirmRim = new Color(0.5f, 1.3f, 1.4f, 1f);

    private bool _isHighlighted;
    private IslandTile[] _tiles;
    private Bounds _groundBounds;
    private bool _hasBounds;

    public IReadOnlyList<Collider> TileColliders => _tileColliders;
    public Vector3 CleaningPoint => _cleaningPoint != null ? _cleaningPoint.position : transform.position;
    public IReadOnlyList<IslandTile> Tiles => _tiles;
    public Renderer TileRenderer => _tileRenderer;
    public Renderer[] GroundRenderers => _groundRenderers;
    public IReadOnlyList<GameObject> DirtyStageGroups => _resolvedStageGroups;
    public bool IsCleanBlock => _startClean || (_data != null && _data.State == GridState.Clean);

    public bool HasSpiritSpawnPoint
    {
        get
        {
            if (_spiritSpawnAnchor != null) return true;
            if (_spiritSpawnPoints != null)
            {
                for (int i = 0; i < _spiritSpawnPoints.Length; i++)
                {
                    if (_spiritSpawnPoints[i] != null) return true;
                }
            }
            return false;
        }
    }

    public bool TryGetSpiritSpawnPose(int spiritIndex, Vector3 fallbackOffset, out Vector3 position, out Quaternion rotation)
    {
        if (_spiritSpawnPoints != null &&
            spiritIndex >= 0 &&
            spiritIndex < _spiritSpawnPoints.Length &&
            _spiritSpawnPoints[spiritIndex] != null)
        {
            Transform point = _spiritSpawnPoints[spiritIndex];
            position = point.position;
            rotation = point.rotation;
            return true;
        }

        if (_spiritSpawnAnchor != null)
        {
            position = _spiritSpawnAnchor.position + fallbackOffset;
            rotation = _spiritSpawnAnchor.rotation;
            return true;
        }

        position = transform.position + fallbackOffset;
        rotation = Quaternion.identity;
        return false;
    }

    private GridBlockData _data;
    private MaterialPropertyBlock _propBlock;
    private Color[] _baseMainColors;
    private Color[] _baseRimColors;
    private GameObject[] _resolvedStageGroups;
    private Vector3[] _stageBaseLocalPositions;
    private Quaternion[] _stageBaseLocalRotations;
    private Vector3[] _stageBaseLocalScales;
    private bool[] _stageClearedFlags;
    private int _activeStageClearCoroutines;
    private bool _suppressDirtyVisualsForIntro;

    // Visual lift & click feedback state
    private Vector3 _visualRootBaseLocalPos;
    private Vector3[] _groundBaseLocalPositions;
    private Vector3 _dirtyVisualsBaseLocalPos;
    private float _currentLiftY;
    private float _clickDipTimer;

    private struct TrackedOrder
    {
        public SpiritController spirit;
        public int commandId;
    }
    private readonly List<TrackedOrder> _trackedOrders = new List<TrackedOrder>();

    public GridBlockData Data => _data;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

    public void Initialize(GridBlockData data)
    {
        _data = data;
        if (_startClean && _data != null && _data.State != GridState.Clean)
        {
            _data.ForceStartClean();
        }

        CacheGroundAppearance();
        _data.OnStateChanged += HandleStateChanged;
        _data.OnCleanProgressChanged += HandleCleanProgressChanged;
        foreach (IslandTile tile in _tiles) tile.Initialize(this);
        RefreshState(instant: true);

        bool hasCollider = false;
        foreach (Collider collider in _tileColliders)
            if (collider != null) hasCollider = true;
        if (!_startClean && (_cleaningPoint == null || !hasCollider))
            Debug.LogError("BlockView needs a Cleaning Point and at least one whole-block click collider in Tile Colliders.", this);
    }

    public void PrepareDirtyVisualsForIntro()
    {
        _suppressDirtyVisualsForIntro = true;
        if (_dirtyVisualsRoot != null)
            _dirtyVisualsRoot.SetActive(false);
    }

    public IEnumerator PlayDirtyStagesIntroRoutine(float dropHeight, float stageDuration, float staggerDelay)
    {
        _suppressDirtyVisualsForIntro = false;

        if (_data == null || _data.State == GridState.Clean || _resolvedStageGroups == null || _resolvedStageGroups.Length == 0)
        {
            RefreshState(instant: true);
            yield break;
        }

        if (_dirtyVisualsRoot != null)
            _dirtyVisualsRoot.SetActive(true);

        int count = _resolvedStageGroups.Length;
        for (int i = 0; i < count; i++)
        {
            if (_resolvedStageGroups[i] != null)
            {
                _resolvedStageGroups[i].SetActive(false);
                _stageClearedFlags[i] = false;
            }
        }

        int completed = 0;
        for (int i = 0; i < count; i++)
        {
            GameObject stageObj = _resolvedStageGroups[i];
            if (stageObj == null)
            {
                completed++;
                continue;
            }

            StartCoroutine(AnimateSingleDirtyStageDropIn(i, dropHeight, stageDuration, () => completed++));

            if (i < count - 1 && staggerDelay > 0f)
                yield return new WaitForSeconds(staggerDelay);
        }

        while (completed < count)
            yield return null;
    }

    private IEnumerator AnimateSingleDirtyStageDropIn(int index, float dropHeight, float duration, System.Action onComplete)
    {
        GameObject stageObj = _resolvedStageGroups[index];
        Transform t = stageObj.transform;
        Vector3 endPos = _stageBaseLocalPositions[index];
        Quaternion endRot = _stageBaseLocalRotations[index];
        Vector3 endScale = _stageBaseLocalScales[index];
        Vector3 startPos = endPos + Vector3.up * dropHeight;

        t.localPosition = startPos;
        t.localRotation = endRot;
        t.localScale = endScale * 0.12f;
        stageObj.SetActive(true);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayIntroDirtyStageDrop(t.position);

        float dur = Mathf.Max(0.08f, duration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);

            // Smooth drop with subtle squash/bounce settle
            float posEase = 1f - Mathf.Pow(1f - u, 3f);
            float scaleOvershoot = u < 0.72f
                ? Mathf.Lerp(0.12f, 1.10f, Mathf.Sin((u / 0.72f) * Mathf.PI * 0.5f))
                : Mathf.Lerp(1.10f, 1.0f, (u - 0.72f) / 0.28f);

            t.localPosition = Vector3.LerpUnclamped(startPos, endPos, posEase);
            t.localScale = endScale * scaleOvershoot;
            yield return null;
        }

        t.localPosition = endPos;
        t.localRotation = endRot;
        t.localScale = endScale;
        onComplete?.Invoke();
    }

    private void OnDestroy()
    {
        if (_data != null)
        {
            _data.OnStateChanged -= HandleStateChanged;
            _data.OnCleanProgressChanged -= HandleCleanProgressChanged;
        }
    }

    private void HandleCleanProgressChanged(GridBlockData _)
    {
        if (_data == null) return;
        ApplyDirtyStageVisuals(_data.State == GridState.Clean, _data.CleanProgress, instant: false);
    }

    private void HandleStateChanged(GridBlockData _)
    {
        if (_data != null && _data.State == GridState.Clean && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayBlockCleaned(CleaningPoint);
        }
        RefreshState(instant: false);
    }

    private void RefreshState(bool instant = false)
    {
        bool clean = _data.State == GridState.Clean;
        foreach (Collider collider in _tileColliders)
            if (collider != null) collider.enabled = !clean;

        ApplyDirtyStageVisuals(clean, _data.CleanProgress, instant);

        foreach (IslandTile tile in _tiles) tile.SetSelectable(clean);

        _isHighlighted = false;
        _clickDipTimer = 0f;
        _currentLiftY = 0f;
        _trackedOrders.Clear();

        ApplyLiftOffset(0f);
        ApplyVisualState(0f, 0f);
        enabled = false;
    }

    private void ApplyDirtyStageVisuals(bool isClean, float normalizedProgress, bool instant)
    {
        if (_suppressDirtyVisualsForIntro)
        {
            if (_dirtyVisualsRoot != null)
                _dirtyVisualsRoot.SetActive(false);
            return;
        }

        if (_resolvedStageGroups == null || _resolvedStageGroups.Length == 0)
        {
            if (_dirtyVisualsRoot != null)
                _dirtyVisualsRoot.SetActive(!isClean);
            return;
        }

        int stageCount = _resolvedStageGroups.Length;
        int clearedCount = isClean
            ? stageCount
            : Mathf.Clamp(Mathf.FloorToInt(normalizedProgress * stageCount), 0, stageCount - 1);

        if (!isClean && _dirtyVisualsRoot != null)
            _dirtyVisualsRoot.SetActive(true);

        for (int i = 0; i < stageCount; i++)
        {
            GameObject stageObj = _resolvedStageGroups[i];
            if (stageObj == null) continue;

            bool shouldBeCleared = isClean || i < clearedCount;

            if (shouldBeCleared)
            {
                if (instant || !Application.isPlaying || !gameObject.activeInHierarchy)
                {
                    _stageClearedFlags[i] = true;
                    stageObj.SetActive(false);
                }
                else if (!_stageClearedFlags[i])
                {
                    _stageClearedFlags[i] = true;
                    if (stageObj.activeSelf)
                        StartCoroutine(AnimateDirtyStageClearRoutine(i));
                }
            }
            else
            {
                _stageClearedFlags[i] = false;
                stageObj.transform.localPosition = _stageBaseLocalPositions[i];
                stageObj.transform.localRotation = _stageBaseLocalRotations[i];
                stageObj.transform.localScale = _stageBaseLocalScales[i];
                stageObj.SetActive(true);
            }
        }

        if (isClean && _dirtyVisualsRoot != null && _activeStageClearCoroutines <= 0)
        {
            _dirtyVisualsRoot.SetActive(false);
        }
    }

    private IEnumerator AnimateDirtyStageClearRoutine(int stageIndex)
    {
        GameObject stageObj = _resolvedStageGroups[stageIndex];
        if (stageObj == null) yield break;

        _activeStageClearCoroutines++;

        Transform t = stageObj.transform;
        Vector3 basePos = _stageBaseLocalPositions[stageIndex];
        Quaternion baseRot = _stageBaseLocalRotations[stageIndex];
        Vector3 baseScale = _stageBaseLocalScales[stageIndex];

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayDirtyStageCleared(t.position);

        if (_dirtyStageClearVfxPrefab != null)
        {
            Instantiate(_dirtyStageClearVfxPrefab, t.position, Quaternion.identity);
        }

        float duration = Mathf.Max(0.08f, _dirtyStageClearDuration);
        float elapsed = 0f;
        float popRatio = 0.34f;
        float spinDir = (stageIndex % 2 == 0) ? 1f : -1f;

        while (elapsed < duration)
        {
            if (stageObj == null) break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);

            float scaleFactor;
            float hopY;
            if (u < popRatio)
            {
                float p = u / popRatio;
                float easeOut = 1f - Mathf.Pow(1f - p, 2f);
                scaleFactor = Mathf.Lerp(1f, _dirtyStageClearPopScale, easeOut);
                hopY = Mathf.Sin(p * Mathf.PI * 0.5f) * 0.08f;
            }
            else
            {
                float s = (u - popRatio) / (1f - popRatio);
                float easeIn = s * s;
                scaleFactor = Mathf.Lerp(_dirtyStageClearPopScale, 0f, easeIn);
                hopY = Mathf.Lerp(0.08f, -0.04f, easeIn);
            }

            t.localPosition = basePos + new Vector3(0f, hopY, 0f);
            t.localRotation = baseRot * Quaternion.Euler(0f, _dirtyStageClearSpinAngle * spinDir * u, _dirtyStageClearSpinAngle * 0.5f * spinDir * u);
            t.localScale = baseScale * Mathf.Max(0f, scaleFactor);
            yield return null;
        }

        if (stageObj != null)
        {
            t.localPosition = basePos;
            t.localRotation = baseRot;
            t.localScale = baseScale;
            stageObj.SetActive(false);
        }

        _activeStageClearCoroutines = Mathf.Max(0, _activeStageClearCoroutines - 1);
        if (_data != null && _data.State == GridState.Clean && _dirtyVisualsRoot != null && _activeStageClearCoroutines <= 0)
        {
            _dirtyVisualsRoot.SetActive(false);
        }
    }

    private void ResolveDirtyStageGroups()
    {
        var list = new List<GameObject>();

        if (_dirtyStageGroups != null)
        {
            for (int i = 0; i < _dirtyStageGroups.Length; i++)
            {
                if (_dirtyStageGroups[i] != null)
                    list.Add(_dirtyStageGroups[i]);
            }
        }

        if (list.Count == 0 && _dirtyVisualsRoot != null)
        {
            Transform root = _dirtyVisualsRoot.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                list.Add(root.GetChild(i).gameObject);
            }
        }

        _resolvedStageGroups = list.ToArray();
        _stageBaseLocalPositions = new Vector3[_resolvedStageGroups.Length];
        _stageBaseLocalRotations = new Quaternion[_resolvedStageGroups.Length];
        _stageBaseLocalScales = new Vector3[_resolvedStageGroups.Length];
        _stageClearedFlags = new bool[_resolvedStageGroups.Length];

        for (int i = 0; i < _resolvedStageGroups.Length; i++)
        {
            if (_resolvedStageGroups[i] == null) continue;
            Transform t = _resolvedStageGroups[i].transform;
            _stageBaseLocalPositions[i] = t.localPosition;
            _stageBaseLocalRotations[i] = t.localRotation;
            _stageBaseLocalScales[i] = t.localScale;
        }
    }

    public bool TryGetBounds(out Bounds bounds)
    {
        bounds = _groundBounds;
        return _hasBounds;
    }

    private void CacheGroundAppearance()
    {
        _propBlock = new MaterialPropertyBlock();
        _baseMainColors = new Color[_groundRenderers.Length];
        _baseRimColors = new Color[_groundRenderers.Length];

        for (int i = 0; i < _groundRenderers.Length; i++)
        {
            Renderer ground = _groundRenderers[i];
            if (ground == null) continue;

            Material material = ground.sharedMaterial;
            if (material != null)
            {
                _baseMainColors[i] = material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId)
                    : material.HasProperty(ColorId) ? material.GetColor(ColorId) : Color.white;
                _baseRimColors[i] = material.HasProperty(RimColorId) ? material.GetColor(RimColorId) : Color.clear;
            }
            else
            {
                _baseMainColors[i] = Color.white;
                _baseRimColors[i] = Color.clear;
            }
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        if (_isHighlighted == highlighted) return;
        _isHighlighted = highlighted;
        enabled = true;
    }

    public void TriggerClickFeedback(IReadOnlyList<SpiritView> dispatchedSpirits)
    {
        if (_data == null || _data.State != GridState.Corrupted) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayTileCommandClick(CleaningPoint);

        _clickDipTimer = _clickDipDuration;
        _trackedOrders.Clear();

        if (dispatchedSpirits != null)
        {
            for (int i = 0; i < dispatchedSpirits.Count; i++)
            {
                if (dispatchedSpirits[i] == null) continue;
                SpiritController ctrl = dispatchedSpirits[i].GetComponent<SpiritController>();
                if (ctrl != null)
                {
                    _trackedOrders.Add(new TrackedOrder
                    {
                        spirit = ctrl,
                        commandId = ctrl.CommandId
                    });
                }
            }
        }

        enabled = true;
    }

    private bool HasActiveDestinationOrders()
    {
        for (int i = _trackedOrders.Count - 1; i >= 0; i--)
        {
            TrackedOrder order = _trackedOrders[i];
            if (order.spirit == null ||
                order.spirit.CommandId != order.commandId ||
                (order.spirit.State != SpiritState.Moving && order.spirit.State != SpiritState.Interacting))
            {
                _trackedOrders.RemoveAt(i);
            }
        }
        return _trackedOrders.Count > 0;
    }

    private void Update()
    {
        bool hasDestination = HasActiveDestinationOrders();
        float targetY = _isHighlighted ? _hoverLiftHeight : 0f;

        if (_clickDipTimer > 0f)
        {
            _clickDipTimer = Mathf.Max(0f, _clickDipTimer - Time.deltaTime);
            float dipT = 1f - (_clickDipTimer / Mathf.Max(0.001f, _clickDipDuration));
            targetY -= Mathf.Sin(dipT * Mathf.PI) * _clickDipDepth;
        }

        _currentLiftY = Mathf.MoveTowards(_currentLiftY, targetY, _hoverSmoothSpeed * Time.deltaTime);
        ApplyLiftOffset(_currentLiftY);

        float hoverBlend = _isHighlighted ? 1f : 0f;
        float pulseBlend = 0f;

        if (_clickDipTimer > 0f)
        {
            float flashT = _clickDipTimer / Mathf.Max(0.001f, _clickDipDuration);
            pulseBlend = Mathf.Max(pulseBlend, flashT);
        }
        if (hasDestination)
        {
            float wave = 0.45f + 0.55f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5f));
            pulseBlend = Mathf.Max(pulseBlend, wave);
        }

        ApplyVisualState(hoverBlend, pulseBlend);

        if (!_isHighlighted && !hasDestination && _clickDipTimer <= 0f && Mathf.Abs(_currentLiftY) <= 0.0001f)
        {
            _currentLiftY = 0f;
            ApplyLiftOffset(0f);
            ApplyVisualState(0f, 0f);
            enabled = false;
        }
    }

    private void ApplyLiftOffset(float liftY)
    {
        Vector3 offset = new Vector3(0f, liftY, 0f);

        if (_visualRoot != null && _visualRoot != transform)
        {
            _visualRoot.localPosition = _visualRootBaseLocalPos + offset;
            return;
        }

        if (_groundRenderers != null && _groundBaseLocalPositions != null)
        {
            for (int i = 0; i < _groundRenderers.Length; i++)
            {
                Renderer ground = _groundRenderers[i];
                if (ground != null && ground.transform != transform)
                {
                    ground.transform.localPosition = _groundBaseLocalPositions[i] + offset;
                }
            }
        }

        if (_dirtyVisualsRoot != null && _dirtyVisualsRoot.transform != transform)
        {
            _dirtyVisualsRoot.transform.localPosition = _dirtyVisualsBaseLocalPos + offset;
        }
    }

    private void ApplyVisualState(float hoverBlend, float pulseBlend)
    {
        if (_baseMainColors == null || _propBlock == null) return;

        float totalGlow = Mathf.Clamp01(Mathf.Max(hoverBlend, pulseBlend));

        for (int i = 0; i < _groundRenderers.Length; i++)
        {
            Renderer ground = _groundRenderers[i];
            if (ground == null) continue;

            if (totalGlow <= 0.001f)
            {
                ground.SetPropertyBlock(null);
                continue;
            }

            ground.GetPropertyBlock(_propBlock);

            Color tinted = Color.Lerp(_baseMainColors[i], _baseMainColors[i] * _corruptedHoverTint, totalGlow);
            Color targetRim = Color.Lerp(_corruptedHoverRim, _clickConfirmRim, pulseBlend);
            Color finalRim = Color.Lerp(_baseRimColors[i], targetRim, totalGlow);

            _propBlock.SetColor(BaseColorId, tinted);
            _propBlock.SetColor(ColorId, tinted);
            _propBlock.SetColor(RimColorId, finalRim);
            ground.SetPropertyBlock(_propBlock);
        }
    }

    private void Awake()
    {
        if (_tileColliders == null) _tileColliders = new List<Collider>();
        if (_tileColliders.Count == 0 && _tileCollider != null)
            _tileColliders.Add(_tileCollider);

        ResolveDirtyStageGroups();

        _tiles = GetComponentsInChildren<IslandTile>();

        if (_groundRenderers == null || _groundRenderers.Length == 0)
            _groundRenderers = _tileRenderer != null ? new[] { _tileRenderer } : new Renderer[0];

        _groundBaseLocalPositions = new Vector3[_groundRenderers.Length];
        for (int i = 0; i < _groundRenderers.Length; i++)
        {
            Renderer ground = _groundRenderers[i];
            if (ground == null) continue;

            _groundBaseLocalPositions[i] = ground.transform.localPosition;
            if (!_hasBounds) { _groundBounds = ground.bounds; _hasBounds = true; }
            else _groundBounds.Encapsulate(ground.bounds);
        }

        if (_visualRoot != null && _visualRoot != transform)
            _visualRootBaseLocalPos = _visualRoot.localPosition;

        if (_dirtyVisualsRoot != null && _dirtyVisualsRoot.transform != transform)
            _dirtyVisualsBaseLocalPos = _dirtyVisualsRoot.transform.localPosition;

        enabled = false;
    }
}