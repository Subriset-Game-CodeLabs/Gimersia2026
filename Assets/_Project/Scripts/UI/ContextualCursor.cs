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

    [Header("UI rendering (dedicated RawImage, no layout controller)")]
    [SerializeField] private RawImage _cursorImage;
    [Tooltip("Aspect-fit bounding box in Canvas units, not source texture pixels.")]
    [SerializeField] private Vector2 _cursorSize = new Vector2(64f, 64f);

    private readonly List<RaycastResult> _uiHits = new List<RaycastResult>(16);
    private EventSystem _eventSystem;
    private PointerEventData _pointerData;
    private GameObject _uiObject;
    private Selectable _uiSelectable;
    private bool _ownsCursor;
    private bool _previousVisible;
    private bool _focused;

    private void Awake()
    {
        if (_worldInput == null) _worldInput = FindAnyObjectByType<SpiritClickSelector>();
    }

    private void OnEnable()
    {
        _focused = Application.isFocused;
        _previousVisible = Cursor.visible;
        if (_cursorImage != null)
        {
            _cursorImage.raycastTarget = false;
            _cursorImage.enabled = false;
        }
    }

    private void LateUpdate()
    {
        Mouse mouse = Mouse.current;
        if (!_focused || mouse == null || Cursor.lockState == CursorLockMode.Locked)
        {
            RestoreSystemCursor();
            return;
        }
        Vector2 position = mouse.position.ReadValue();
        if (!IsFinite(position.x) || !IsFinite(position.y) || position.x < 0f || position.y < 0f
            || position.x >= Screen.width || position.y >= Screen.height)
        {
            RestoreSystemCursor();
            return;
        }
        SpiritClickSelector.PointerContext context = SpiritClickSelector.PointerContext.Normal;
        if (TryGetUIContext(position, out bool usable))
            context = usable ? SpiritClickSelector.PointerContext.Pointing : SpiritClickSelector.PointerContext.Normal;
        else if (_worldInput != null)
            context = _worldInput.GetPointerContext(position);
        Apply(context, position);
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
            if (!(hit.module is GraphicRaycaster) || hit.gameObject == null
                || (_cursorImage != null && hit.gameObject == _cursorImage.gameObject)) continue;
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

    private void Apply(SpiritClickSelector.PointerContext context, Vector2 position)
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
        if (_cursorImage == null || !_cursorImage.gameObject.activeInHierarchy || texture == null
            || texture.width <= 0 || texture.height <= 0
            || !IsFinite(_cursorSize.x) || !IsFinite(_cursorSize.y) || _cursorSize.x <= 0f || _cursorSize.y <= 0f)
        {
            RestoreSystemCursor();
            return;
        }
        Canvas canvas = _cursorImage.canvas;
        RectTransform rect = _cursorImage.rectTransform;
        RectTransform parent = rect.parent as RectTransform;
        Canvas root = canvas != null ? canvas.rootCanvas : null;
        if (root == null || !canvas.isActiveAndEnabled || !root.isActiveAndEnabled || parent == null
            || root.renderMode == RenderMode.WorldSpace
            || (root.renderMode == RenderMode.ScreenSpaceCamera && root.worldCamera == null))
        {
            RestoreSystemCursor();
            return;
        }
        Camera camera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, position, camera, out Vector2 local))
        {
            RestoreSystemCursor();
            return;
        }
        hotspot = ClampHotspot(hotspot, texture);
        float scale = Mathf.Min(_cursorSize.x / texture.width, _cursorSize.y / texture.height);
        // The pivot is the original pixel hotspot: resizing never moves the click point.
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(hotspot.x / texture.width, 1f - hotspot.y / texture.height);
        rect.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
        rect.localScale = Vector3.one;
        rect.localEulerAngles = Vector3.zero;
        rect.localPosition = new Vector3(local.x, local.y, 0f);
        _cursorImage.raycastTarget = false;
        if (_cursorImage.texture != texture) _cursorImage.texture = texture;
        _cursorImage.enabled = true;
        if (!_ownsCursor)
        {
            // Clear any native texture left by the previous renderer/script reload.
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            _ownsCursor = true;
        }
        Cursor.visible = false;
    }

    private static Vector2 ClampHotspot(Vector2 hotspot, Texture2D texture)
    {
        float x = float.IsNaN(hotspot.x) || float.IsInfinity(hotspot.x) ? 0f : hotspot.x;
        float y = float.IsNaN(hotspot.y) || float.IsInfinity(hotspot.y) ? 0f : hotspot.y;
        return new Vector2(Mathf.Clamp(x, 0f, texture.width - 1), Mathf.Clamp(y, 0f, texture.height - 1));
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private void RestoreSystemCursor()
    {
        if (_cursorImage != null) _cursorImage.enabled = false;
        if (!_ownsCursor) return;
        Cursor.visible = _previousVisible;
        _ownsCursor = false;
    }

    private void OnApplicationFocus(bool focused)
    {
        _focused = focused;
        if (!focused) RestoreSystemCursor();
    }

    private void OnDisable() => RestoreSystemCursor();
    private void OnDestroy() => RestoreSystemCursor();
}
