using UnityEngine;

public class TutorialBlockTargetMarker : MonoBehaviour
{
    public enum TutorialBlockRole
    {
        SpiritSpawnBlockTarget,
        FirstDirtyBlockAndTreeTarget,
        ReservedDay2Target
    }

    [Tooltip("Peran blok grid ini di dalam Level Tutorial. Aman dipasang di prefab karena otomatis diabaikan pada level non-tutorial.")]
    [SerializeField] private TutorialBlockRole _role = TutorialBlockRole.FirstDirtyBlockAndTreeTarget;

    [Header("Target Pohon Spesifik (Untuk Role: First Dirty Block And Tree Target)")]
    [Tooltip("Drag IslandTile di dalam prefab grid block ini yang memiliki pohon target untuk Step 1.3b, 1.4, dan 1.5.")]
    [SerializeField] private IslandTile _targetTreeTile;

    [Tooltip("Opsional: Alternatif jika ingin drag Transform TreePoint secara langsung.")]
    [SerializeField] private Transform _targetTreePoint;

    [Tooltip("Dipakai otomatis jika Target Tree Tile & Target Tree Point kosong (0 = pohon pertama di blok ini).")]
    [SerializeField, Min(0)] private int _fallbackTreeIndex = 0;

    [Header("Optional Visual Cue Anchor")]
    [Tooltip("Opsional: Titik khusus di dalam prefab ini tempat panah 3D tutorial muncul saat Step 1.3a.")]
    [SerializeField] private Transform _customMarkerAnchor;

    public TutorialBlockRole Role => _role;

    private void Start()
    {
        if (TutorialDirector.Instance == null)
            return;

        BlockView blockView = GetComponentInParent<BlockView>();
        if (blockView == null)
            blockView = GetComponent<BlockView>();

        if (blockView != null)
        {
            TreeNode resolvedTree = GetResolvedTargetTree(blockView);
            TutorialDirector.Instance.RegisterPrefabBlockTarget(_role, blockView, resolvedTree, _customMarkerAnchor);
        }
    }

    public TreeNode GetResolvedTargetTree(BlockView blockView = null)
    {
        if (_role != TutorialBlockRole.FirstDirtyBlockAndTreeTarget)
            return null;

        if (blockView == null)
            blockView = GetComponentInParent<BlockView>() ?? GetComponent<BlockView>();

        if (_targetTreeTile != null)
        {
            if (_targetTreeTile.TreePoint != null)
            {
                TreeNode nodeFromPoint = _targetTreeTile.TreePoint.GetComponentInChildren<TreeNode>(true);
                if (nodeFromPoint != null) return nodeFromPoint;
            }

            TreeNode nodeFromTile = _targetTreeTile.GetComponentInChildren<TreeNode>(true);
            if (nodeFromTile != null) return nodeFromTile;
        }

        if (_targetTreePoint != null)
        {
            TreeNode nodeFromCustomPoint = _targetTreePoint.GetComponentInChildren<TreeNode>(true);
            if (nodeFromCustomPoint != null) return nodeFromCustomPoint;
        }

        if (blockView != null)
        {
            TreeNode[] allTreesInBlock = blockView.GetComponentsInChildren<TreeNode>(true);
            if (allTreesInBlock != null && allTreesInBlock.Length > 0)
            {
                int clampedIndex = Mathf.Clamp(_fallbackTreeIndex, 0, allTreesInBlock.Length - 1);
                return allTreesInBlock[clampedIndex];
            }
        }

        return null;
    }
}