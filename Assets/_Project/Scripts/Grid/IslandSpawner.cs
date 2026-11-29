using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class IslandSpawner : MonoBehaviour
{
    public static bool IsIntroInProgress { get; private set; }
    public static bool IsIntroTilesRising { get; private set; }

    [SerializeField] private IslandDefinition _definition;
    [SerializeField] private Transform _blocksParent;

    [Header("Intro Sequence Polish (Island -> Dirty -> Spirits -> Play)")]
    [SerializeField] private bool _playIntroSequence = true;
    [Tooltip("Kedalaman awal seluruh 144 tile di bawah laut sebelum naik ke permukaan.")]
    [SerializeField, Min(0.2f)] private float _tileStartDepth = 2.4f;
    [Tooltip("Skala awal tiap tile saat mulai naik dari bawah laut.")]
    [SerializeField, Range(0.01f, 1f)] private float _tileStartScale = 0.15f;
    [Tooltip("Durasi pergerakan naik untuk satu buah tile.")]
    [SerializeField, Min(0.1f)] private float _tileRiseDuration = 0.42f;
    [Tooltip("Jeda gelombang antar baris diagonal belah ketupat dari sudut paling atas ke bawah.")]
    [SerializeField, Min(0.01f)] private float _tileWaveRowDelay = 0.045f;
    [Tooltip("Ketinggian awal dirty stage sebelum turun bertahap ke atas blok.")]
    [SerializeField, Min(0.2f)] private float _dirtyDropHeight = 1.6f;
    [Tooltip("Durasi jatuh tiap dirty stage ke permukaan blok.")]
    [SerializeField, Min(0.08f)] private float _dirtyStageDropDuration = 0.28f;
    [Tooltip("Jeda antar dirty stage (stage 1, 2, 3) pada blok yang sama.")]
    [SerializeField, Min(0f)] private float _dirtyStageStagger = 0.13f;
    [Tooltip("Jeda gelombang antar grid block kotor agar dirty stage tidak aktif serentak di 1 frame.")]
    [SerializeField, Min(0f)] private float _dirtyBlockWaveDelay = 0.045f;

    [Tooltip("Opsional: Otomatis mencari SpiritSpawner di scene jika dikosongkan.")]
    [SerializeField] private SpiritSpawner _spiritSpawner;

    [Tooltip("Opsional: Otomatis mencari IntroCloudCameraDirector di scene jika dikosongkan.")]
    [SerializeField] private IntroCloudCameraDirector _openingDirector;

    private readonly Dictionary<Collider, BlockView> _viewsByCollider = new Dictionary<Collider, BlockView>();
    private readonly Dictionary<Collider, IslandTile> _tilesByCollider = new Dictionary<Collider, IslandTile>();
    private readonly List<BlockView> _views = new List<BlockView>();
    public IslandData Data { get; private set; }
    public BlockView SpiritSpawnBlock { get; private set; }

    [Tooltip("Prefab cadangan jika TreeDefinition pada suatu tile belum diisi Prefab-nya.")]
    [SerializeField] private TreeNode _treePrefab;

    [SerializeField] private TeamworkSettings _teamworkSettings;

    private struct TileIntroEntry
    {
        public IslandTile tile;
        public Transform transform;
        public MeshRenderer[] renderers;
        public Vector3 targetLocalPos;
        public Vector3 targetLocalScale;
        public float screenTopScore;
        public float screenLeftTieBreaker;
    }

    private readonly List<TileIntroEntry> _preparedTileEntries = new List<TileIntroEntry>(160);

    private void Awake()
    {
        BlockGroundDetailSpawner.ResetSharedCache();

        if (_definition == null)
        {
            Debug.LogError("IslandSpawner needs this level's IslandDefinition.", this);
            return;
        }
        var ids = new HashSet<string>();
        foreach (GridBlockDefinition block in _definition.Blocks)
        {
            if (block == null || string.IsNullOrWhiteSpace(block.Id) || !ids.Add(block.Id))
            {
                Debug.LogError("IslandDefinition needs non-empty, unique block IDs.", _definition);
                return;
            }
        }

        if (_playIntroSequence)
        {
            IsIntroInProgress = true;
            IsIntroTilesRising = true;
        }

        Data = new IslandData(_definition);
        SpawnBlocks();

        if (_playIntroSequence)
        {
            PrepareTilesForIntro();
        }
    }

    private void Start()
    {
        if (_playIntroSequence)
        {
            StartCoroutine(RunIslandIntroSequenceRoutine());
        }
    }

    private void OnDestroy()
    {
        IsIntroInProgress = false;
        IsIntroTilesRising = false;
    }

    private void SpawnBlocks()
    {
        SpiritSpawnBlock = null;

        foreach (var blockDef in _definition.Blocks)
        {
            if (blockDef.ViewPrefab == null)
            {
                Debug.LogError($"Block '{blockDef.Id}' has no View Prefab in IslandDefinition.", _definition);
                continue;
            }

            GridBlockData block = Data.GetBlock(blockDef.Id);

            BlockView view = Instantiate(blockDef.ViewPrefab, Vector3.zero, Quaternion.identity, _blocksParent);
            view.name = $"Block_{block.Id}";
            view.Initialize(block);
            _views.Add(view);

            if (_playIntroSequence)
            {
                view.PrepareDirtyVisualsForIntro();
            }

            if (view.HasSpiritSpawnPoint)
            {
                SpiritSpawnBlock = view;
            }

            view.GetComponent<GridInteractable>()?.Initialize(block, _teamworkSettings);

            foreach (Collider collider in view.TileColliders)
                if (collider != null) _viewsByCollider[collider] = view;

            foreach (IslandTile tile in view.Tiles)
                if (tile.ClickCollider != null) _tilesByCollider[tile.ClickCollider] = tile;

            SpawnTrees(view, block);
        }
    }

    private IEnumerator RunIslandIntroSequenceRoutine()
    {
        // Tunggu 1 frame agar seluruh Start() (termasuk IslandNavigation.BuildNavMesh) selesai
        // selagi semua MeshRenderer tile masih aktif di permukaan Y=0 dan kamera masih tertutup awan.
        yield return null;

        SetPreparedTilesRendererEnabled(false);

        // NavMesh has sampled visible tiles; hide them before the loading screen reveals the intro.
        while (SceneFlow.IsGameplayLoading) yield return null;

        if (_openingDirector == null)
        {
#if UNITY_2022_2_OR_NEWER
            _openingDirector = FindFirstObjectByType<IntroCloudCameraDirector>();
#else
            _openingDirector = FindObjectOfType<IntroCloudCameraDirector>();
#endif
        }

        if (_openingDirector != null)
        {
            while (!_openingDirector.IsOpeningFinished)
                yield return null;
        }

        // Tahap 1: Gelombang kemunculan seluruh 144 tile pulau dari sudut puncak atas belah ketupat
        yield return StartCoroutine(PlayTilesRisingWaveRoutine());
        IsIntroTilesRising = false;

        // Beri jeda 1 frame agar BlockGroundDetailSpawner & BlockTreeRevealer pada blok bersih mulai tumbuh
        yield return null;

        // Tahap 2: Kemunculan bertahap dirty stage dari atas ke masing-masing grid block kotor
        yield return StartCoroutine(PlayDirtyStagesDropInRoutine());

        // Tahap 3: Kemunculan ketiga Spirit di blok spawn
        if (_spiritSpawner == null)
        {
#if UNITY_2022_2_OR_NEWER
            _spiritSpawner = FindFirstObjectByType<SpiritSpawner>();
#else
            _spiritSpawner = FindObjectOfType<SpiritSpawner>();
#endif
        }

        if (_spiritSpawner != null)
        {
            _spiritSpawner.BeginIntroSpawn();
            while (!_spiritSpawner.IsFinishedSpawning)
                yield return null;
        }

        // Tahap 4: Intro selesai, buka kontrol & mulai permainan
        IsIntroInProgress = false;
    }

    private static void GetScreenDiagonalAxes(out Vector3 topDirXZ, out Vector3 leftDirXZ)
    {
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 camUpXZ = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            if (camUpXZ.sqrMagnitude < 0.001f)
                camUpXZ = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            topDirXZ = camUpXZ.normalized;

            Vector3 camLeftXZ = Vector3.ProjectOnPlane(-cam.transform.right, Vector3.up);
            leftDirXZ = camLeftXZ.sqrMagnitude > 0.001f ? camLeftXZ.normalized : Vector3.left;
        }
        else
        {
            topDirXZ = new Vector3(1f, 0f, 1f).normalized;
            leftDirXZ = new Vector3(-1f, 0f, 1f).normalized;
        }
    }

    private void PrepareTilesForIntro()
    {
        _preparedTileEntries.Clear();
        GetScreenDiagonalAxes(out Vector3 topDirXZ, out Vector3 leftDirXZ);

        for (int b = 0; b < _views.Count; b++)
        {
            BlockView view = _views[b];
            if (view == null || view.Tiles == null) continue;

            for (int t = 0; t < view.Tiles.Count; t++)
            {
                IslandTile tile = view.Tiles[t];
                if (tile == null) continue;

                Transform tileTransform = tile.transform;
                Vector3 targetLocalPos = tileTransform.localPosition;
                Vector3 targetLocalScale = tileTransform.localScale;
                Vector3 worldPos = tileTransform.position;

                MeshRenderer[] renderers = tile.GetComponentsInChildren<MeshRenderer>(true);
                tile.SetIntroAnimating(true);

                _preparedTileEntries.Add(new TileIntroEntry
                {
                    tile = tile,
                    transform = tileTransform,
                    renderers = renderers,
                    targetLocalPos = targetLocalPos,
                    targetLocalScale = targetLocalScale,
                    screenTopScore = Vector3.Dot(worldPos, topDirXZ),
                    screenLeftTieBreaker = Vector3.Dot(worldPos, leftDirXZ)
                });
            }
        }

        if (_preparedTileEntries.Count > 0)
        {
            _preparedTileEntries.Sort((a, b) =>
            {
                int topCmp = b.screenTopScore.CompareTo(a.screenTopScore);
                if (topCmp != 0) return topCmp;
                return b.screenLeftTieBreaker.CompareTo(a.screenLeftTieBreaker);
            });
        }
    }

    private void SetPreparedTilesRendererEnabled(bool isEnabled)
    {
        for (int i = 0; i < _preparedTileEntries.Count; i++)
        {
            MeshRenderer[] renderers = _preparedTileEntries[i].renderers;
            if (renderers == null) continue;

            for (int r = 0; r < renderers.Length; r++)
            {
                if (renderers[r] != null)
                    renderers[r].enabled = isEnabled;
            }
        }
    }

    private IEnumerator PlayTilesRisingWaveRoutine()
    {
        if (_preparedTileEntries.Count == 0)
            PrepareTilesForIntro();

        if (_preparedTileEntries.Count == 0)
            yield break;

        for (int i = 0; i < _preparedTileEntries.Count; i++)
        {
            TileIntroEntry entry = _preparedTileEntries[i];
            if (entry.transform != null)
            {
                entry.transform.localPosition = entry.targetLocalPos + Vector3.down * _tileStartDepth;
                entry.transform.localScale = entry.targetLocalScale * _tileStartScale;
            }
        }

        SetPreparedTilesRendererEnabled(true);

        float topMostScore = _preparedTileEntries[0].screenTopScore;
        float rowBandSize = 0.65f;
        int activeRisingTiles = 0;
        int currentBand = 0;

        if (AudioManager.Instance != null && _preparedTileEntries[0].transform != null)
            AudioManager.Instance.PlayIntroTileRise(_preparedTileEntries[0].transform.position);

        for (int i = 0; i < _preparedTileEntries.Count; i++)
        {
            TileIntroEntry entry = _preparedTileEntries[i];
            int bandIndex = Mathf.Max(0, Mathf.FloorToInt((topMostScore - entry.screenTopScore) / rowBandSize));

            if (bandIndex > currentBand)
            {
                int stepDiff = bandIndex - currentBand;
                currentBand = bandIndex;
                yield return new WaitForSeconds(_tileWaveRowDelay * stepDiff);

                if (AudioManager.Instance != null && entry.transform != null)
                    AudioManager.Instance.PlayIntroTileRise(entry.transform.position);
            }

            activeRisingTiles++;
            StartCoroutine(AnimateSingleTileRiseRoutine(entry, () => activeRisingTiles--));
        }

        while (activeRisingTiles > 0)
            yield return null;
    }

    private IEnumerator AnimateSingleTileRiseRoutine(TileIntroEntry entry, System.Action onComplete)
    {
        Transform t = entry.transform;
        Vector3 startPos = entry.targetLocalPos + Vector3.down * _tileStartDepth;
        Vector3 endPos = entry.targetLocalPos;
        Vector3 endScale = entry.targetLocalScale;

        float dur = Mathf.Max(0.1f, _tileRiseDuration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            if (t == null) break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);

            float posEase = u < 0.78f
                ? Mathf.Lerp(0f, 1.04f, 1f - Mathf.Pow(1f - (u / 0.78f), 3f))
                : Mathf.Lerp(1.04f, 1f, (u - 0.78f) / 0.22f);

            float scaleEase = u < 0.75f
                ? Mathf.Lerp(_tileStartScale, 1.06f, Mathf.Sin((u / 0.75f) * Mathf.PI * 0.5f))
                : Mathf.Lerp(1.06f, 1f, (u - 0.75f) / 0.25f);

            t.localPosition = Vector3.LerpUnclamped(startPos, endPos, posEase);
            t.localScale = endScale * scaleEase;

            if (entry.tile != null)
            {
                float rimFlash = u > 0.65f ? Mathf.Sin(((u - 0.65f) / 0.35f) * Mathf.PI) * 0.75f : 0f;
                entry.tile.SetIntroRimFlash(rimFlash);
            }

            yield return null;
        }

        if (t != null)
        {
            t.localPosition = endPos;
            t.localScale = endScale;
        }

        if (entry.tile != null)
        {
            entry.tile.SetIntroAnimating(false);
        }

        onComplete?.Invoke();
    }

    private IEnumerator PlayDirtyStagesDropInRoutine()
    {
        GetScreenDiagonalAxes(out Vector3 topDirXZ, out _);

        var orderedBlocks = new List<BlockView>(_views.Count);
        for (int i = 0; i < _views.Count; i++)
        {
            if (_views[i] != null)
                orderedBlocks.Add(_views[i]);
        }

        orderedBlocks.Sort((a, b) =>
        {
            float scoreA = Vector3.Dot(a.CleaningPoint, topDirXZ);
            float scoreB = Vector3.Dot(b.CleaningPoint, topDirXZ);
            return scoreB.CompareTo(scoreA);
        });

        int activeBlocks = 0;

        for (int i = 0; i < orderedBlocks.Count; i++)
        {
            BlockView view = orderedBlocks[i];
            activeBlocks++;
            StartCoroutine(RunSingleBlockDirtyIntro(view, () => activeBlocks--));

            if (!view.IsCleanBlock && _dirtyBlockWaveDelay > 0f && i < orderedBlocks.Count - 1)
            {
                yield return new WaitForSeconds(_dirtyBlockWaveDelay);
            }
        }

        while (activeBlocks > 0)
            yield return null;
    }

    private IEnumerator RunSingleBlockDirtyIntro(BlockView view, System.Action onComplete)
    {
        yield return StartCoroutine(view.PlayDirtyStagesIntroRoutine(_dirtyDropHeight, _dirtyStageDropDuration, _dirtyStageStagger));
        onComplete?.Invoke();
    }

    public bool TryGetSpiritSpawnPose(int spiritIndex, Vector3 fallbackOffset, out Vector3 position, out Quaternion rotation)
    {
        if (SpiritSpawnBlock != null)
        {
            return SpiritSpawnBlock.TryGetSpiritSpawnPose(spiritIndex, fallbackOffset, out position, out rotation);
        }

        position = Vector3.zero;
        rotation = Quaternion.identity;
        return false;
    }

    public IslandTile GetTileFromCollider(Collider collider)
    {
        return collider != null && _tilesByCollider.TryGetValue(collider, out var tile) ? tile : null;
    }

    public BlockView GetViewFromCollider(Collider collider)
    {
        return collider != null && _viewsByCollider.TryGetValue(collider, out var view) ? view : null;
    }

    public bool TryGetBounds(out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (var view in _views)
        {
            if (!view.TryGetBounds(out Bounds blockBounds)) continue;
            if (!found) { bounds = blockBounds; found = true; }
            else bounds.Encapsulate(blockBounds);
        }
        return found;
    }

    private void SpawnTrees(BlockView view, GridBlockData block)
    {
        var nodes = new List<TreeNode>();
        foreach (IslandTile tile in view.Tiles)
        {
            if (tile.TreeDefinition == null) continue;

            TreeNode prefab = tile.TreeDefinition.Prefab != null
                ? tile.TreeDefinition.Prefab
                : _treePrefab;

            if (prefab == null || tile.TreePoint == null || tile.InteractionPoint == null || TreeRegistry.Instance == null)
            {
                Debug.LogError($"Cannot spawn tree on tile '{tile.name}': assign Prefab in TreeDefinition (or fallback Tree Prefab), TreeRegistry, Tree Point and Interaction Point.", tile);
                continue;
            }

            Transform point = tile.TreePoint;
            var node = Instantiate(prefab, point.position, point.rotation, point);
            node.SetInteractionPoint(tile.InteractionPoint);
            node.Initialize(tile.TreeDefinition);

            TreeInteractable growth = node.GetComponent<TreeInteractable>();
            if (growth != null) growth.Initialize(_teamworkSettings);
            else Debug.LogError("Tree Prefab needs TreeInteractable.", node);

            TreeElementInteractable element = node.GetComponent<TreeElementInteractable>();
            if (element == null) element = node.gameObject.AddComponent<TreeElementInteractable>();
            element.Initialize(_teamworkSettings);

            TreeRegistry.Instance.Register(node);
            tile.SetTree(node);
            nodes.Add(node);
        }

        view.gameObject.AddComponent<BlockTreeRevealer>().Initialize(block, nodes);
    }
}