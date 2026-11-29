using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Scene-local owner: keep enabled outside any panels this scene hides.
[DisallowMultipleComponent]
public sealed class ContextualCursor : MonoBehaviour
{
    [Header("Optional world commands (leave empty in UI-only scenes)")]
    [SerializeField] private SpiritClickSelector _worldInput;

    [Header("Cursor textures and pixel hotspots (from top-left)")]
    [SerializeField] private Texture2D _normalTexture;
    [SerializeField] private Vector2 _normalHotspot;
    [SerializeField] private Texture2D _pointingTexture;
    [SerializeField] private Vector2 _pointingHotspot;
    [SerializeField] private Texture2D _attackTexture;
    [SerializeField] private Vector2 _attackHotspot;

    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>(16);
    private EventSystem _eventSystem;
    private PointerEventData _pointerData;
    private GameObject _uiObject;
    private Selectable _uiSelectable;
    private Texture2D _appliedTexture;
    private Vector2 _appliedHotspot;
    private bool _hasApplied;
    private bool _focused;

    private void Awake()
    {
        if (_worldInput == null) _worldInput = FindAnyObjectByType<SpiritClickSelector>();
    }

    private void OnEnable()
    {
        _focused = Application.isFocused;
        _hasApplied = false;
    }

    private void LateUpdate()
    {
        if (!_focused) return;
        SpiritClickSelector.PointerContext context = SpiritClickSelector.PointerContext.Normal;
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            Vector2 position = mouse.position.ReadValue();
            if (TryGetUIContext(position, out bool usable))
                context = usable ? SpiritClickSelector.PointerContext.Pointing : SpiritClickSelector.PointerContext.Normal;
            else if (_worldInput != null)
                context = _worldInput.GetPointerContext(position);
        }
        Apply(context);
    }

    private bool TryGetUIContext(Vector2 position, out bool usable)
    {
        usable = false;
        EventSystem current = EventSystem.current;
        if (current == null) return false;
        if (_eventSystem != current)
        {
            _eventSystem = current;
            _pointerData = new PointerEventData(current);
            _uiObject = null;
            _uiSelectable = null;
        }
        _pointerData.Reset();
        _pointerData.position = position;
        _uiHits.Clear();
        current.RaycastAll(_pointerData, _uiHits);
        for (int i = 0; i < _uiHits.Count; i++)
        {
            RaycastResult hit = _uiHits[i];
            if (!(hit.module is GraphicRaycaster) || hit.gameObject == null) continue;
            // Only the front UI hit may point; inert overlays still mask the world.
            if (_uiObject != hit.gameObject)
            {
                _uiObject = hit.gameObject;
                _uiSelectable = _uiObject.GetComponentInParent<Selectable>();
            }
            usable = _uiSelectable != null && _uiSelectable.isActiveAndEnabled && _uiSelectable.IsInteractable();
            return true;
        }
        _uiObject = null;
        _uiSelectable = null;
        return false;
    }

    private void Apply(SpiritClickSelector.PointerContext context)
    {
        Texture2D texture = _normalTexture;
        Vector2 hotspot = _normalHotspot;
        if (context == SpiritClickSelector.PointerContext.Pointing && _pointingTexture != null)
        {
            texture = _pointingTexture;
            hotspot = _pointingHotspot;
        }
        else if (context == SpiritClickSelector.PointerContext.Attack && _attackTexture != null)
        {
            texture = _attackTexture;
            hotspot = _attackHotspot;
        }
        hotspot = texture != null ? ClampHotspot(hotspot, texture) : Vector2.zero;
        if (_hasApplied && _appliedTexture == texture && _appliedHotspot == hotspot) return;
        Cursor.SetCursor(texture, hotspot, CursorMode.Auto);
        _appliedTexture = texture;
        _appliedHotspot = hotspot;
        _hasApplied = true;
    }

    private static Vector2 ClampHotspot(Vector2 hotspot, Texture2D texture)
    {
        float x = float.IsNaN(hotspot.x) || float.IsInfinity(hotspot.x) ? 0f : hotspot.x;
        float y = float.IsNaN(hotspot.y) || float.IsInfinity(hotspot.y) ? 0f : hotspot.y;
        return new Vector2(Mathf.Clamp(x, 0f, texture.width - 1), Mathf.Clamp(y, 0f, texture.height - 1));
    }

    private void RestoreSystemCursor()
    {
        if (!_hasApplied) return;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        _hasApplied = false;
    }

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        if (!focused) RestoreSystemCursor();
        else _hasApplied = false;
    }

    private void OnDisable() => RestoreSystemCursor();
    private void OnDestroy() => RestoreSystemCursor();
}
