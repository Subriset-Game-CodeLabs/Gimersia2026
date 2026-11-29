using System;
using UnityEngine;

[Flags]
public enum TutorialControlFlags
{
    None                    = 0,
    CanSelectSingleSpirit   = 1 << 0,
    CanMultiSelectSpirit    = 1 << 1,
    CanMoveSpirit           = 1 << 2,
    CanCancelSpiritAction = 1 << 3,
    CanCleanGrid            = 1 << 4,
    CanInteractTree         = 1 << 5,
    CanSelectElement        = 1 << 6,
    CanAttackEnemy          = 1 << 7,
    CanOpenElementGuide     = 1 << 8,
    CanOpenBackpack         = 1 << 9,
    CanUseItem              = 1 << 10,
    CanSelectRogueliteCard  = 1 << 11,
    CanAdvancePhaseTimer    = 1 << 12,

    AllDay1Controls = CanSelectSingleSpirit | CanMultiSelectSpirit | CanMoveSpirit
                    | CanCancelSpiritAction | CanCleanGrid | CanInteractTree
                    | CanSelectElement | CanAdvancePhaseTimer,

    AllNight1Controls = CanSelectSingleSpirit | CanMultiSelectSpirit | CanMoveSpirit
                      | CanCancelSpiritAction | CanInteractTree | CanAttackEnemy
                      | CanOpenElementGuide,

    AllControls = ~0
}

public static class TutorialControlMask
{
    public static bool IsTutorialActive { get; private set; }
    public static TutorialControlFlags AllowedFlags { get; private set; } = TutorialControlFlags.AllControls;

    public static BlockView AllowedMovementBlock { get; private set; }
    public static TreeNode AllowedTreeTarget { get; private set; }

    public static void Activate(TutorialControlFlags initialFlags = TutorialControlFlags.None)
    {
        IsTutorialActive = true;
        AllowedFlags = initialFlags;
        AllowedMovementBlock = null;
        AllowedTreeTarget = null;
    }

    public static void Deactivate()
    {
        IsTutorialActive = false;
        AllowedFlags = TutorialControlFlags.AllControls;
        AllowedMovementBlock = null;
        AllowedTreeTarget = null;
    }

    public static void SetAllowedFlags(TutorialControlFlags flags)
    {
        AllowedFlags = flags;
    }

    public static void SetAllowedMovementBlock(BlockView block)
    {
        AllowedMovementBlock = block;
    }

    public static void SetAllowedTreeTarget(TreeNode tree)
    {
        AllowedTreeTarget = tree;
    }

    public static bool IsAllowed(TutorialControlFlags flag)
    {
        if (!IsTutorialActive) return true;
        return (AllowedFlags & flag) == flag;
    }

    public static bool CanSelectSingleSpirit   => IsAllowed(TutorialControlFlags.CanSelectSingleSpirit);
    public static bool CanMultiSelectSpirit    => IsAllowed(TutorialControlFlags.CanMultiSelectSpirit);
    public static bool CanMoveSpirit           => IsAllowed(TutorialControlFlags.CanMoveSpirit);
    public static bool CanCancelSpiritAction => IsAllowed(TutorialControlFlags.CanCancelSpiritAction);
    public static bool CanCleanGrid            => IsAllowed(TutorialControlFlags.CanCleanGrid);
    public static bool CanInteractTree         => IsAllowed(TutorialControlFlags.CanInteractTree);
    public static bool CanSelectElement        => IsAllowed(TutorialControlFlags.CanSelectElement);
    public static bool CanAttackEnemy          => IsAllowed(TutorialControlFlags.CanAttackEnemy);
    public static bool CanOpenElementGuide     => IsAllowed(TutorialControlFlags.CanOpenElementGuide);
    public static bool CanOpenBackpack         => IsAllowed(TutorialControlFlags.CanOpenBackpack);
    public static bool CanUseItem              => IsAllowed(TutorialControlFlags.CanUseItem);
    public static bool CanSelectRogueliteCard  => IsAllowed(TutorialControlFlags.CanSelectRogueliteCard);
    public static bool CanAdvancePhaseTimer    => IsAllowed(TutorialControlFlags.CanAdvancePhaseTimer);

    public static bool IsBlockAllowedForMove(BlockView targetBlock)
    {
        if (!IsTutorialActive) return true;
        if (!CanMoveSpirit) return false;
        if (AllowedMovementBlock == null) return true;
        return targetBlock == AllowedMovementBlock;
    }

    public static bool IsTileAllowedForMove(IslandTile tile)
    {
        if (!IsTutorialActive) return true;
        if (!CanMoveSpirit) return false;
        if (AllowedMovementBlock == null) return true;
        if (tile == null) return false;

        BlockView owner = tile.GetComponentInParent<BlockView>();
        return owner == AllowedMovementBlock;
    }

    public static bool IsMovePointAllowed(Vector3 worldPoint)
    {
        if (!IsTutorialActive) return true;
        if (!CanMoveSpirit) return false;
        if (AllowedMovementBlock == null) return true;

        if (AllowedMovementBlock.Tiles != null)
        {
            const float maxTileRadiusSqr = 0.72f * 0.72f;
            for (int i = 0; i < AllowedMovementBlock.Tiles.Count; i++)
            {
                IslandTile t = AllowedMovementBlock.Tiles[i];
                if (t == null) continue;

                float dx = worldPoint.x - t.transform.position.x;
                float dz = worldPoint.z - t.transform.position.z;
                if ((dx * dx + dz * dz) <= maxTileRadiusSqr)
                    return true;
            }
        }

        if (AllowedMovementBlock.TryGetBounds(out Bounds bounds))
        {
            bounds.Expand(new Vector3(-0.05f, 4f, -0.05f));
            return bounds.Contains(worldPoint);
        }

        return false;
    }

    public static bool IsTreeAllowedForInteract(TreeNode tree)
    {
        if (!IsTutorialActive) return true;
        if (!CanInteractTree) return false;
        if (AllowedTreeTarget == null) return true;
        return tree == AllowedTreeTarget;
    }

    public static bool CanInteractWithTarget(IInteractable target)
    {
        if (!IsTutorialActive || target == null) return true;

        if (target is Component comp)
        {
            if (comp.GetComponentInParent<GridInteractable>() != null)
                return CanCleanGrid;

            TreeNode treeNode = comp.GetComponentInParent<TreeNode>();
            if (treeNode != null ||
                comp.GetComponentInParent<TreeInteractable>() != null ||
                comp.GetComponentInParent<TreeElementInteractable>() != null)
            {
                return IsTreeAllowedForInteract(treeNode);
            }
        }

        return true;
    }
}