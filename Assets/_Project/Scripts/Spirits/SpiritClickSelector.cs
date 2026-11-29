using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class SpiritClickSelector : MonoBehaviour
{
    [SerializeField] private InputActionReference _clickAction;
    [SerializeField] private SpiritSelection _selection;
    [SerializeField] private SpiritCommander _commander;
    [SerializeField] private IslandSpawner _island;
    [SerializeField] private TreeElementMenu _treeElementMenu;
    [SerializeField] private float _maxDistance = 200f;
    [SerializeField] private LayerMask _clickLayers = Physics.DefaultRaycastLayers;

    private Camera _camera;
    private bool _clickPending;
    private Vector2 _pendingScreenPosition;

    public enum PointerContext { Normal, Pointing, Attack }

    private Collider _pointerCollider;
    private SpiritView _pointerSpirit;
    private EnemyController _pointerEnemy;
    private TreeNode _pointerTree;
    private TreeNode _cachedWorkTree;
    private TreeInteractable _pointerGrowth;
    private TreeHealInteractable _pointerHeal;
    private BlockView _pointerBlock;
    private GridInteractable _pointerCleaning;
    private IslandTile _pointerTile;

    private void CachePointerHit(Collider collider)
    {
        if (_pointerCollider != collider)
        {
            _pointerCollider = collider;
            _cachedWorkTree = null;
            _pointerGrowth = null;
            _pointerHeal = null;
            _pointerSpirit = collider.GetComponentInParent<SpiritView>();
            _pointerEnemy = collider.GetComponentInParent<EnemyController>();
            _pointerTree = collider.GetComponentInParent<TreeNode>();
            _pointerBlock = _island != null ? _island.GetViewFromCollider(collider) : null;
            _pointerCleaning = _pointerBlock != null ? _pointerBlock.GetComponent<GridInteractable>() : null;
            _pointerTile = _island != null ? _island.GetTileFromCollider(collider) : null;
        }
        TreeNode tree = _pointerTree;
        if (tree == null && _pointerTile != null && _pointerTile.IsSelectable) tree = _pointerTile.Tree;
        if (_cachedWorkTree != tree)
        {
            _cachedWorkTree = tree;
            _pointerGrowth = tree != null ? tree.GetComponent<TreeInteractable>() : null;
            _pointerHeal = tree != null ? tree.GetComponent<TreeHealInteractable>() : null;
        }
    }

    // Cursor feedback and commands share tree-only piercing while a spirit is selected.
    private bool TryGetPointerHit(Vector2 screenPosition, out RaycastHit hit)
    {
        hit = default;
        bool canAttack = _selection != null && _selection.Selected.Count > 0;
        return _camera != null && EnemyHoverSelector.TryGetTargetHit(
            _camera.ScreenPointToRay(screenPosition), _maxDistance,
            _clickLayers & Physics.DefaultRaycastLayers, canAttack, 0f, out hit);
    }

    public PointerContext GetPointerContext(Vector2 screenPosition)
    {
        if (!isActiveAndEnabled || (PhaseManager.Instance != null && !PhaseManager.Instance.GameplayInputAllowed)
            || !TryGetPointerHit(screenPosition, out RaycastHit hit)) return PointerContext.Normal;
        CachePointerHit(hit.collider);
        if (_pointerSpirit != null)
            return _selection != null && _pointerSpirit.isActiveAndEnabled ? PointerContext.Pointing : PointerContext.Normal;
        bool canCommand = _selection != null && _selection.Selected.Count > 0 && _commander != null && _island != null;
        if (_pointerEnemy != null)
            return canCommand && _pointerEnemy.isActiveAndEnabled && _commander.CanAttackEnemy(_pointerEnemy)
                && _island.TryGetBounds(out _) ? PointerContext.Attack : PointerContext.Normal;
        if (_pointerBlock != null && _pointerBlock.Data != null && _pointerBlock.Data.State == GridState.Corrupted)
            return canCommand && _pointerCleaning != null && _pointerCleaning.isActiveAndEnabled && _pointerCleaning.CanInteract
                ? PointerContext.Pointing : PointerContext.Normal;
        if (_cachedWorkTree != null && _cachedWorkTree.IsTargetable)
        {
            if (_cachedWorkTree.Data.IsFullyGrown)
                return _treeElementMenu != null && _treeElementMenu.isActiveAndEnabled ? PointerContext.Pointing : PointerContext.Normal;
            bool usable = _cachedWorkTree.Data.NeedsHealing
                ? _pointerHeal != null && _pointerHeal.isActiveAndEnabled && _pointerHeal.CanInteract
                : _pointerGrowth != null && _pointerGrowth.isActiveAndEnabled && _pointerGrowth.CanAcceptNewCommand;
            return canCommand && usable ? PointerContext.Pointing : PointerContext.Normal;
        }
        return canCommand && _pointerTile != null && _pointerTile.CanMoveTo ? PointerContext.Pointing : PointerContext.Normal;
    }

    private void Awake()
    {
        _camera = Camera.main;
    }

    private void OnEnable()
    {
        if (_clickAction != null && _clickAction.action != null)
        {
            _clickAction.action.Enable();
            _clickAction.action.performed += OnClick;
        }
    }

    private void OnDisable()
    {
        if (_clickAction != null && _clickAction.action != null)
        {
            _clickAction.action.performed -= OnClick;
            _clickAction.action.Disable();
        }
        _clickPending = false;
    }

    private void OnClick(InputAction.CallbackContext context)
    {
        if (PhaseManager.Instance != null && !PhaseManager.Instance.GameplayInputAllowed) { _clickPending = false; return; }
        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        _pendingScreenPosition = mouse.position.ReadValue();
        _clickPending = true;
    }

    private void Update()
    {
        if (!_clickPending) return;
        _clickPending = false;

        ProcessClick(_pendingScreenPosition);
    }

    private void ProcessClick(Vector2 screenPosition)
    {
        if (PhaseManager.Instance != null && !PhaseManager.Instance.GameplayInputAllowed) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;

        if (_treeElementMenu != null) _treeElementMenu.Close();
        if (!TryGetPointerHit(screenPosition, out RaycastHit hit)) return;
        CachePointerHit(hit.collider);

        // 1. Klik Spirit:
        SpiritView spirit = _pointerSpirit;
        if (spirit != null)
        {
            bool isLeftShiftHeld = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
            if (isLeftShiftHeld)
                _selection.ToggleMulti(spirit);
            else
                _selection.ToggleSingle(spirit);
            return;
        }

        bool hasSelectedSpirit = _selection != null && _selection.Selected.Count > 0;

        // 2. Klik Musuh -> Dapat diklik di mana saja (termasuk di ujung laut); Spirit akan menuju tepi pulau
        EnemyController enemy = _pointerEnemy;
        if (enemy != null)
        {
            if (hasSelectedSpirit && _commander.CanAttackEnemy(enemy) && _island.TryGetBounds(out Bounds islandBounds))
                _commander.AttackSelected(enemy, islandBounds);
            return;
        }

        // 3. Klik Blok Kotor (Corrupted) -> Butuh Spirit terpilih
        BlockView block = _pointerBlock;
        if (block != null && block.Data.State == GridState.Corrupted)
        {
            if (!hasSelectedSpirit) return;

            GridInteractable cleaning = _pointerCleaning;
            if (cleaning != null && cleaning.CanInteract)
            {
                block.TriggerClickFeedback(_selection.Selected);
                _commander.InteractSelected(cleaning);
            }
            return;
        }

        // 4. Klik Petak Bersih / Pohon
        IslandTile tile = _pointerTile;
        TreeNode tree = _cachedWorkTree;
        if (tree != null && tree.IsTargetable)
        {
            if (tree.Data.IsFullyGrown)
            {
                if (_treeElementMenu != null) _treeElementMenu.Open(tree, screenPosition);
                return;
            }

            if (!hasSelectedSpirit) return;

            tree.PlayClickFeedback();
            if (tile != null) tile.TriggerClickFeedback(_selection.Selected);

            if (tree.Data.NeedsHealing)
            {
                TreeHealInteractable healWork = _pointerHeal;
                if (healWork != null && healWork.CanInteract)
                    _commander.InteractSelected(healWork);
            }
            else
            {
                TreeInteractable growthWork = _pointerGrowth;
                if (growthWork != null)
                {
                    growthWork.PrepareForNewCommand();
                    if (growthWork.CanInteract)
                        _commander.InteractSelected(growthWork);
                }
            }
            return;
        }

        // 5. Klik Petak Tujuan Gerak -> Butuh Spirit terpilih
        if (tile != null && tile.CanMoveTo)
        {
            if (!hasSelectedSpirit) return;

            tile.TriggerClickFeedback(_selection.Selected);
            _commander.MoveSelectedTo(tile.MovementPoint);
            return;
        }

        // 6. Fallback klik meleset tipis di permukaan air di dekat musuh bergerak yang valid
        if (hasSelectedSpirit && _island.TryGetBounds(out Bounds fallbackBounds))
        {
            _commander.TryAttackNearClick(hit.point, fallbackBounds);
        }
    }
}