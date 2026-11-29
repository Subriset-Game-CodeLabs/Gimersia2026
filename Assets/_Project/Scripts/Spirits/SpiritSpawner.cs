using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class SpiritSpawner : MonoBehaviour
{
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");

    [Header("References")]
    [Tooltip("Opsional: Otomatis mencari IslandSpawner di scene jika dikosongkan.")]
    [SerializeField] private IslandSpawner _islandSpawner;

    [Header("Spirit Prefabs & Offsets")]
    [Tooltip("Isi dengan 3 prefab Spirit yang berbeda (misal: Api, Air, Petir).")]
    [SerializeField] private SpiritView[] _spiritPrefabs = new SpiritView[3];

    [Tooltip("Offset posisi relatif terhadap Spirit Spawn Anchor pada grid block (dipakai jika Spirit Spawn Points terpisah tidak diisi).")]
    [SerializeField] private Vector3[] _spawnOffsets =
    {
        new Vector3(-1f, 0f, 0f),
        new Vector3(0f, 0f, 0f),
        new Vector3(1f, 0f, 0f)
    };

    [Tooltip("Menyelaraskan titik spawn ke permukaan NavMesh terdekat agar NavMeshAgent langsung aktif.")]
    [SerializeField] private bool _snapToNavMesh = true;

    [Header("Spirit Intro Spawn Polish")]
    [SerializeField, Min(0.1f)] private float _spiritPopDuration = 0.38f;
    [SerializeField, Min(0f)] private float _spiritSpawnStagger = 0.14f;
    [SerializeField, Min(0f)] private float _spiritDropHeight = 0.55f;
    [SerializeField, Min(1f)] private float _spiritPopOvershoot = 1.16f;
    [Tooltip("Opsional: Prefab VFX khusus per Spirit saat mendarat (index 0, 1, 2).")]
    [SerializeField] private GameObject[] _spiritSpawnVfxPrefabs = new GameObject[3];
    [Tooltip("Opsional: Prefab VFX umum jika slot per-Spirit di atas dikosongkan.")]
    [SerializeField] private GameObject _defaultSpiritSpawnVfxPrefab;

    private readonly List<SpiritView> _spirits = new List<SpiritView>();
    private bool _introSpawnTriggered;

    public IReadOnlyList<SpiritView> Spirits => _spirits;
    public bool IsFinishedSpawning { get; private set; }

    private void Start()
    {
        if (!IslandSpawner.IsIntroInProgress)
        {
            BeginIntroSpawn();
        }
    }

    public void BeginIntroSpawn()
    {
        if (_introSpawnTriggered) return;
        _introSpawnTriggered = true;
        StartCoroutine(SpawnSpiritsSequenceRoutine());
    }

    private IEnumerator SpawnSpiritsSequenceRoutine()
    {
        if (_spirits.Count > 0)
        {
            IsFinishedSpawning = true;
            yield break;
        }

        if (_islandSpawner == null)
        {
#if UNITY_2022_2_OR_NEWER
            _islandSpawner = FindFirstObjectByType<IslandSpawner>();
#else
            _islandSpawner = FindObjectOfType<IslandSpawner>();
#endif
        }

        int activePopAnimations = 0;

        for (int i = 0; i < _spiritPrefabs.Length; i++)
        {
            if (_spiritPrefabs[i] == null)
            {
                Debug.LogError($"SpiritSpawner: prefab pada index {i} belum di-assign.", this);
                continue;
            }

            Vector3 offset = (_spawnOffsets != null && _spawnOffsets.Length > 0)
                ? _spawnOffsets[i % _spawnOffsets.Length]
                : Vector3.zero;

            Vector3 spawnPos = transform.position + offset;
            Quaternion spawnRot = Quaternion.identity;

            if (_islandSpawner != null &&
                _islandSpawner.TryGetSpiritSpawnPose(i, offset, out Vector3 blockSpawnPos, out Quaternion blockSpawnRot))
            {
                spawnPos = blockSpawnPos;
                spawnRot = blockSpawnRot;
            }

            if (_snapToNavMesh && NavMesh.SamplePosition(spawnPos, out NavMeshHit navHit, 2f, NavMesh.AllAreas))
            {
                spawnPos = navHit.position;
            }

            SpiritView view = Instantiate(_spiritPrefabs[i], spawnPos, spawnRot, transform);
            view.name = $"Spirit {i + 1} ({view.Element})";

            NavMeshAgent agent = view.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isActiveAndEnabled)
            {
                agent.Warp(spawnPos);
            }

            view.Initialize(i);
            SpiritController controller = view.GetComponent<SpiritController>();
            if (controller != null) controller.InitializeBuffs(PhaseManager.Instance != null ? PhaseManager.Instance.Buffs : null);
            _spirits.Add(view);

            GameObject vfxPrefab = (_spiritSpawnVfxPrefabs != null && i < _spiritSpawnVfxPrefabs.Length && _spiritSpawnVfxPrefabs[i] != null)
                ? _spiritSpawnVfxPrefabs[i]
                : _defaultSpiritSpawnVfxPrefab;

            if (vfxPrefab != null)
            {
                Instantiate(vfxPrefab, spawnPos, Quaternion.identity);
            }

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySpiritSpawn(view.Element, spawnPos);
            }
            
            activePopAnimations++;
            StartCoroutine(AnimateSpiritPopInRoutine(view, spawnPos, () => activePopAnimations--));

            if (i < _spiritPrefabs.Length - 1 && _spiritSpawnStagger > 0f)
                yield return new WaitForSeconds(_spiritSpawnStagger);
        }

        while (activePopAnimations > 0)
            yield return null;

        IsFinishedSpawning = true;
    }

    private IEnumerator AnimateSpiritPopInRoutine(SpiritView view, Vector3 finalPos, System.Action onComplete)
    {
        if (view == null)
        {
            onComplete?.Invoke();
            yield break;
        }

        Transform t = view.transform;
        Vector3 targetScale = t.localScale;
        Vector3 startPos = finalPos + Vector3.up * _spiritDropHeight;

        Renderer[] renderers = view.GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
        Color elementGlow = ResolveSpiritRimColor(view.Element);

        t.position = startPos;
        t.localScale = targetScale * 0.04f;

        float dur = Mathf.Max(0.1f, _spiritPopDuration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            if (t == null) break;

            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);

            float dropEase = 1f - Mathf.Pow(1f - u, 3f);
            float scaleMult = u < 0.65f
                ? Mathf.Lerp(0.04f, _spiritPopOvershoot, Mathf.Sin((u / 0.65f) * Mathf.PI * 0.5f))
                : Mathf.Lerp(_spiritPopOvershoot, 1f, (u - 0.65f) / 0.35f);

            t.position = Vector3.Lerp(startPos, finalPos, dropEase);
            t.localScale = targetScale * scaleMult;

            float rimIntensity = Mathf.Sin(u * Mathf.PI);
            ApplySpiritRim(renderers, propBlock, elementGlow, rimIntensity);

            yield return null;
        }

        if (t != null)
        {
            t.position = finalPos;
            t.localScale = targetScale;
        }

        ApplySpiritRim(renderers, propBlock, Color.clear, 0f);
        onComplete?.Invoke();
    }

    private static void ApplySpiritRim(Renderer[] renderers, MaterialPropertyBlock block, Color rimColor, float intensity)
    {
        if (renderers == null) return;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null) continue;

            if (intensity <= 0.001f)
            {
                r.SetPropertyBlock(null);
            }
            else
            {
                r.GetPropertyBlock(block);
                Color c = rimColor;
                c.a = intensity;
                block.SetColor(RimColorId, c);
                r.SetPropertyBlock(block);
            }
        }
    }

    private static Color ResolveSpiritRimColor(ElementType element)
    {
        switch (element)
        {
            case ElementType.Fire: return new Color(1.4f, 0.55f, 0.2f, 1f);
            case ElementType.Water: return new Color(0.25f, 1.15f, 1.5f, 1f);
            case ElementType.Lightning: return new Color(1.4f, 1.25f, 0.3f, 1f);
            default: return new Color(1.2f, 1.2f, 1.2f, 1f);
        }
    }
}