using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ShopGuide", menuName = "Game/Shop Guide")]
public sealed class ShopGuideDefinition : ScriptableObject
{
    [SerializeField] private Sprite[] _pages = Array.Empty<Sprite>();

    // The wrapper prevents callers from casting the exposed collection back to the serialized array.
    public IReadOnlyList<Sprite> Pages => Array.AsReadOnly(_pages ?? Array.Empty<Sprite>());

    public bool TryValidate(out string error)
    {
        error = null;
        if (_pages == null || _pages.Length == 0)
        {
            error = "Assign at least one shop guide page.";
            return false;
        }

        for (int i = 0; i < _pages.Length; i++)
        {
            if (_pages[i] != null) continue;
            error = $"Shop guide page {i + 1} needs a sprite.";
            return false;
        }
        return true;
    }
}
