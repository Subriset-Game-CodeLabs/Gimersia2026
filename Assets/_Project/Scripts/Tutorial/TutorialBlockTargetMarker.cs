using System.Collections;
using UnityEngine;

public class TutorialBlockTargetMarker : MonoBehaviour
{
    public enum TutorialBlockRole
    {
        SpiritSpawnBlockTarget,
        FirstDirtyBlockAndTreeTarget,
        ReservedDay2Target,
        Step2_2_HealTreeTarget
    }

    [Header("Tutorial Target Role")]
    [Tooltip("Pilih peran blok/pohon ini dalam alur tutorial.")]
    [SerializeField] private TutorialBlockRole _role = TutorialBlockRole.FirstDirtyBlockAndTreeTarget;

    [Header("Optional Direct Overrides")]
    [Tooltip("Opsional: Isi jika marker tidak ditempel langsung pada GameObject BlockView.")]
    [SerializeField] private BlockView _blockOverride;
    [Tooltip("Opsional: Drag langsung TreeNode tertentu yang ingin ditargetkan (misal pohon khusus untuk di-heal di Step 2.2).")]
    [SerializeField] private TreeNode _treeOverride;
    [Tooltip("Opsional: Titik anchor khusus untuk World Marker indicator pada step ini.")]
    [SerializeField] private Transform _customCueAnchor;

    public TutorialBlockRole Role => _role;

    private void Start()
    {
        if (!TryRegisterToDirector())
        {
            StartCoroutine(DelayedRegisterRoutine());
        }
    }

    private IEnumerator DelayedRegisterRoutine()
    {
        yield return null;
        TryRegisterToDirector();
    }

    private bool TryRegisterToDirector()
    {
        if (TutorialDirector.Instance == null)
            return false;

        BlockView resolvedBlock = ResolveBlockView();
        TreeNode resolvedTree = GetResolvedTargetTree(resolvedBlock);

        TutorialDirector.Instance.RegisterPrefabBlockTarget(
            _role,
            resolvedBlock,
            resolvedTree,
            _customCueAnchor
        );

        return true;
    }

    public BlockView ResolveBlockView()
    {
        if (_blockOverride != null)
            return _blockOverride;

        BlockView parentBlock = GetComponentInParent<BlockView>(true);
        if (parentBlock != null)
            return parentBlock;

        return GetComponentInChildren<BlockView>(true);
    }

    public TreeNode GetResolvedTargetTree(BlockView fallbackBlock = null)
    {
        if (_treeOverride != null)
            return _treeOverride;

        TreeNode selfTree = GetComponent<TreeNode>();
        if (selfTree != null)
            return selfTree;

        TreeNode parentTree = GetComponentInParent<TreeNode>(true);
        if (parentTree != null)
            return parentTree;

        TreeNode childTree = GetComponentInChildren<TreeNode>(true);
        if (childTree != null)
            return childTree;

        BlockView block = fallbackBlock != null ? fallbackBlock : ResolveBlockView();
        if (block != null)
            return block.GetComponentInChildren<TreeNode>(true);

        return null;
    }
}