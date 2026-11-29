using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BlockTreeRevealer : MonoBehaviour
{
    private GridBlockData _block;
    private List<TreeNode> _nodes;
    private bool _hasRevealedOnce;
    private Coroutine _waitRoutine;

    public void Initialize(GridBlockData block, List<TreeNode> nodes)
    {
        _block = block;
        _nodes = nodes;
        _block.OnStateChanged += HandleStateChanged;
        Refresh();
    }

    private void OnDestroy()
    {
        if (_block != null) _block.OnStateChanged -= HandleStateChanged;
    }

    private void HandleStateChanged(GridBlockData _)
    {
        Refresh();
    }

    private void Refresh()
    {
        bool revealed = _block.State == GridState.Clean;

        if (revealed && IslandSpawner.IsIntroTilesRising)
        {
            foreach (var node in _nodes)
                node.SetRevealed(false);

            if (_waitRoutine == null)
                _waitRoutine = StartCoroutine(WaitForTilesAndRevealRoutine());
            return;
        }

        bool animatePop = revealed && !_hasRevealedOnce && Application.isPlaying;
        if (revealed)
            _hasRevealedOnce = true;

        foreach (var node in _nodes)
            node.SetRevealed(revealed, animatePop);
    }

    private IEnumerator WaitForTilesAndRevealRoutine()
    {
        while (IslandSpawner.IsIntroTilesRising)
            yield return null;

        _waitRoutine = null;
        Refresh();
    }
}