using System;
using System.Collections.Generic;
using UnityEngine;

// Presentation/routing definitions only. Completion history stays in the save service.
[CreateAssetMenu(fileName = "LevelFlow", menuName = "Game/Level Flow Settings")]
public sealed class LevelFlowSettings : ScriptableObject
{
    [SerializeField] private bool _skipPreparationShop;
    [SerializeField] private ShopGuideDefinition _shopGuide;
    [SerializeField] private Sprite _completionImage;
    [Tooltip("Stable level IDs that must all be completed. An empty list requires only this level's victory.")]
    [SerializeField] private string[] _requiredCompletedLevelIds = Array.Empty<string>();

    [Header("Enemy Info Board")]
    [SerializeField] private Sprite _enemyInfoImage;
    [SerializeField, Min(1)] private int _enemyInfoDay = 1;

    public bool SkipPreparationShop => _skipPreparationShop;
    public ShopGuideDefinition ShopGuide => _shopGuide;
    public Sprite CompletionImage => _completionImage;
    public IReadOnlyList<string> RequiredCompletedLevelIds => Array.AsReadOnly(_requiredCompletedLevelIds);
    public Sprite EnemyInfoImage => _enemyInfoImage;
    public int EnemyInfoDay => _enemyInfoDay;
    public bool HasEnemyInfoForDay(int day) => _enemyInfoImage != null && _enemyInfoDay == day;

    public bool TryValidate(out string error)
    {
        error = null;
        if (_skipPreparationShop && _shopGuide != null)
        {
            error = "A level that skips the shop cannot also display a shop guide.";
            return false;
        }
        if (_shopGuide != null && !_shopGuide.TryValidate(out error)) return false;
        if (_requiredCompletedLevelIds == null)
        {
            error = "The required completion list must not be null.";
            return false;
        }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in _requiredCompletedLevelIds)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 256 || !ids.Add(id))
            {
                error = "Required completed levels need distinct stable IDs of 1–256 characters.";
                return false;
            }
        }
        if (_enemyInfoImage != null && _enemyInfoDay < 1)
        {
            error = "Enemy info day must be at least 1 when an enemy info image is assigned.";
            return false;
        }
        return true;
    }

    public bool ShouldShowCompletion(ISet<string> completedLevelIds)
    {
        if (_completionImage == null || completedLevelIds == null || !TryValidate(out _)) return false;
        foreach (string id in _requiredCompletedLevelIds)
            if (!completedLevelIds.Contains(id)) return false;
        return true;
    }
}
