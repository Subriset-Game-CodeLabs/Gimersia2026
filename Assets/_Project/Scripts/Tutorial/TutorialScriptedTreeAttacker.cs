using System;
using UnityEngine;

public class TutorialScriptedTreeAttacker : MonoBehaviour
{
    private EnemyController _enemy;
    private TreeNode _targetTree;
    private Action<TreeNode> _onEnemyKilledByTree;
    private bool _triggered;

    public void Setup(TreeNode targetTree, Action<TreeNode> onEnemyKilledByTree)
    {
        _enemy = GetComponent<EnemyController>();
        _targetTree = targetTree;
        _onEnemyKilledByTree = onEnemyKilledByTree;

        if (_enemy != null)
        {
            _enemy.OnDeathStarted += HandleEnemyDeathStarted;
        }
    }

    private void OnDestroy()
    {
        if (_enemy != null)
        {
            _enemy.OnDeathStarted -= HandleEnemyDeathStarted;
        }
    }

    private void Update()
    {
        if (_triggered || _enemy == null || _enemy.Definition == null)
            return;

        // Begitu proyektil pohon elemen mengenai Skeleton (Hp berkurang dari MaxHp), langsung bunuh Skeleton
        if (_enemy.IsAlive && _enemy.MaxHp > 0f && _enemy.Hp < _enemy.MaxHp - 0.01f)
        {
            TriggerInstantKillAndReduceTreeHp();
        }
    }

    private void HandleEnemyDeathStarted(EnemyController deadEnemy)
    {
        if (_triggered) return;
        _triggered = true;
        _onEnemyKilledByTree?.Invoke(_targetTree);
    }

    private void TriggerInstantKillAndReduceTreeHp()
    {
        if (_triggered) return;
        _triggered = true;

        if (_enemy != null && _enemy.IsAlive)
        {
            // Memicu animasi kematian (Lose) & dissolve resmi milik EnemyController
            _enemy.TakeDamage(999999f);
        }

        _onEnemyKilledByTree?.Invoke(_targetTree);
    }
}