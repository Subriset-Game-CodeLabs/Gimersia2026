using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class EnemyHoverSelector : MonoBehaviour
{
    public static EnemyController CurrentHoveredEnemy { get; private set; }
    public static event Action<EnemyController> OnHoveredEnemyChanged;

    [SerializeField] private SpiritSelection _selection;
    [SerializeField] private Camera _camera;
    [SerializeField] private LayerMask _enemyLayers = Physics.DefaultRaycastLayers;
    [SerializeField, Min(0f)] private float _hoverAssistRadius = 0.45f;

    private EnemyController _hoveredEnemy;

    private static RaycastHit[] _targetHits = new RaycastHit[32];

    // Share tree-only click-through rules with command picking; all other colliders remain blockers.
    internal static bool TryGetTargetHit(Ray ray, float maxDistance, int mask,
        bool allowTreePiercing, float assistRadius, out RaycastHit hit)
    {
        hit = default;
        if (!allowTreePiercing && assistRadius <= 0f)
            return Physics.Raycast(ray, out hit, maxDistance, mask, QueryTriggerInteraction.Collide);

        int count;
        while (true)
        {
            count = assistRadius > 0f
                ? Physics.SphereCastNonAlloc(ray, assistRadius, _targetHits, maxDistance, mask, QueryTriggerInteraction.Collide)
                : Physics.RaycastNonAlloc(ray, _targetHits, maxDistance, mask, QueryTriggerInteraction.Collide);
            if (count < _targetHits.Length) break;
            // A saturated non-alloc query may omit the nearest blocker or enemy. Retry without truncation.
            Array.Resize(ref _targetHits, _targetHits.Length * 2);
        }

        bool found = false;
        bool foundNonTree = false;
        RaycastHit nearestNonTree = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit candidate = _targetHits[i];
            if (candidate.collider == null) continue;
            if (!found || candidate.distance < hit.distance)
            {
                hit = candidate;
                found = true;
            }
            if (candidate.collider.GetComponentInParent<TreeNode>() != null) continue;
            if (!foundNonTree || candidate.distance < nearestNonTree.distance)
            {
                nearestNonTree = candidate;
                foundNonTree = true;
            }
        }

        if (allowTreePiercing && found && foundNonTree &&
            hit.collider.GetComponentInParent<TreeNode>() != null)
        {
            EnemyController enemy = nearestNonTree.collider.GetComponentInParent<EnemyController>();
            if (enemy != null && enemy.IsTargetableBySpirit)
                hit = nearestNonTree;
        }
        return found;
    }

    private void Awake()
    {
        if (_camera == null) _camera = Camera.main;
        if (_selection == null) _selection = FindFirstObjectByType<SpiritSelection>();
    }

    private void Update()
    {
        bool hasSelectedSpirit = _selection != null && _selection.Selected.Count > 0;
        Mouse mouse = Mouse.current;

        if (!hasSelectedSpirit || mouse == null || _camera == null ||
            (PhaseManager.Instance != null && !PhaseManager.Instance.GameplayInputAllowed) ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            SetHoveredEnemy(null);
            return;
        }

        Ray ray = _camera.ScreenPointToRay(mouse.position.ReadValue());
        EnemyController hitEnemy = null;
        int mask = _enemyLayers & Physics.DefaultRaycastLayers;

        if (TryGetTargetHit(ray, 500f, mask, true, 0f, out RaycastHit hit))
        {
            EnemyController candidate = hit.collider.GetComponentInParent<EnemyController>();
            if (candidate != null && candidate.IsTargetableBySpirit)
            {
                hitEnemy = candidate;
            }
        }

        if (hitEnemy == null && _hoverAssistRadius > 0f &&
            TryGetTargetHit(ray, 500f, mask, true, _hoverAssistRadius, out RaycastHit assistHit))
        {
            EnemyController candidate = assistHit.collider.GetComponentInParent<EnemyController>();
            if (candidate != null && candidate.IsTargetableBySpirit)
            {
                hitEnemy = candidate;
            }
        }

        SetHoveredEnemy(hitEnemy);
    }

    private void SetHoveredEnemy(EnemyController enemy)
    {
        if (_hoveredEnemy == enemy) return;
        if (_hoveredEnemy != null) _hoveredEnemy.SetHovered(false);

        _hoveredEnemy = enemy;
        CurrentHoveredEnemy = enemy;

        if (_hoveredEnemy != null)
        {
            _hoveredEnemy.SetHovered(true);
            AudioManager.Instance.PlayEnemyHover(_hoveredEnemy.transform.position);
        }
        OnHoveredEnemyChanged?.Invoke(_hoveredEnemy);
    }

    private void OnDisable()
    {
        SetHoveredEnemy(null);
    }
}