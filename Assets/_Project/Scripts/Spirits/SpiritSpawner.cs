using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class SpiritSpawner : MonoBehaviour
{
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

    private readonly List<SpiritView> _spirits = new List<SpiritView>();

    public IReadOnlyList<SpiritView> Spirits => _spirits;

    private void Start()
    {
        SpawnSpirits();
    }

    private void SpawnSpirits()
    {
        if (_spirits.Count > 0) return;

        if (_islandSpawner == null)
        {
#if UNITY_2022_2_OR_NEWER
            _islandSpawner = FindFirstObjectByType<IslandSpawner>();
#else
            _islandSpawner = FindObjectOfType<IslandSpawner>();
#endif
        }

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
        }
    }
}