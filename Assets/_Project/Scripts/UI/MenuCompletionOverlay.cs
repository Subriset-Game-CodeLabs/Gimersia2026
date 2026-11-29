using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Put this controller on an always-active host outside the panel it hides.
// The caller owns the underlying menu's input and restores it through onClosed.
public class MenuCompletionOverlay : MonoBehaviour
{
    [SerializeField] private CanvasGroup _panel;
    [SerializeField] private Image _image;
    [SerializeField] private Button _closeButton;

    private UIFocusOnNavigate _focusNavigator;
    private Button _listenedButton;
    private UIStateButton _closeVisual;
    private Action _onClosed;
    private bool _showing;
    private bool _armed;
    private bool _closing;
    private int _showFrame;
    private int _armedFrame;

    private void Awake()
    {
        // Do not borrow a navigator that may belong to the underlying menu.
        _focusNavigator = gameObject.AddComponent<UIFocusOnNavigate>();
        _focusNavigator.enabled = false;
        if (_closeButton != null) _closeVisual = _closeButton.GetComponent<UIStateButton>();
        if (TryValidate(out string error)) HidePanel();
        else Debug.LogError("MenuCompletionOverlay: " + error, this);
    }

    private void OnEnable()
    {
        _listenedButton = _closeButton;
        if (_listenedButton != null)
        {
            _listenedButton.onClick.AddListener(OnCloseClicked);
            _closeVisual = _listenedButton.GetComponent<UIStateButton>();
        }
    }

    private void OnDisable()
    {
        if (_listenedButton != null) _listenedButton.onClick.RemoveListener(OnCloseClicked);
        _listenedButton = null;
        Close();
    }

    public bool TryShow(Sprite image, Action onClosed)
    {
        if (_showing || _closing)
        {
            Debug.LogError("MenuCompletionOverlay: a presentation is already open or closing.", this);
            return false;
        }
        if (image == null || !isActiveAndEnabled || _listenedButton != _closeButton
            || _focusNavigator == null)
        {
            Debug.LogError("MenuCompletionOverlay: supply an image and an enabled, initialized host with its bound close button.", this);
            return false;
        }
        if (!TryValidate(out string error))
        {
            Debug.LogError("MenuCompletionOverlay: " + error, this);
            return false;
        }

        _showing = true;
        _armed = false;
        _showFrame = Time.frameCount;
        _onClosed = onClosed;
        _focusNavigator.SetDefaultTarget(null);
        _focusNavigator.enabled = false;
        SetCloseInteractable(false);
        _image.sprite = image;
        _image.preserveAspect = true;
        _panel.alpha = 1f;
        _panel.interactable = true;
        _panel.blocksRaycasts = true;
        _panel.gameObject.SetActive(true);
        return true;
    }

    private void LateUpdate()
    {
        if (!_showing) return;
        // External panel deactivation must not strand the caller's menu gate.
        if (_panel == null || !_panel.gameObject.activeInHierarchy)
        {
            Close();
            return;
        }
        // Arm only after EventSystem has processed a later, fully released frame.
        if (_armed || Time.frameCount <= _showFrame || IsOpeningInputHeld()) return;
        _armed = true;
        _armedFrame = Time.frameCount;
        SetCloseInteractable(true);
        _focusNavigator.enabled = true;
        _focusNavigator.SetDefaultTarget(_closeButton);
    }

    private void OnCloseClicked()
    {
        if (!_showing || !_armed || Time.frameCount <= _armedFrame
            || _closeButton == null || !_closeButton.isActiveAndEnabled || !_closeButton.IsInteractable()) return;
        Close();
    }

    private void Close()
    {
        if (!_showing || _closing) return;
        _closing = true;
        _showing = false;
        _armed = false;
        Action callback = _onClosed;
        _onClosed = null;
        if (_focusNavigator != null)
        {
            _focusNavigator.SetDefaultTarget(null);
            _focusNavigator.enabled = false;
        }
        HidePanel();
        // Complete cleanup before the caller restores its own navigation.
        try { callback?.Invoke(); }
        finally { _closing = false; }
    }

    private void HidePanel()
    {
        SetCloseInteractable(false);
        if (_panel == null) return;
        _panel.interactable = false;
        _panel.blocksRaycasts = false;
        _panel.alpha = 0f;
        _panel.gameObject.SetActive(false);
    }

    private void SetCloseInteractable(bool interactable)
    {
        if (_closeButton == null) return;
        _closeButton.interactable = interactable;
        if (_closeVisual != null) _closeVisual.Refresh();
    }

    private bool TryValidate(out string error)
    {
        error = null;
        if (_panel == null || _image == null || _closeButton == null)
            error = "assign the panel CanvasGroup, completion Image, and Close Button.";
        else if (!(_panel.transform is RectTransform) || !(_panel.transform.parent is RectTransform))
            error = "the panel must be a UI root under a Canvas/RectTransform.";
        else if (transform.IsChildOf(_panel.transform))
            error = "the host must be outside the panel (not on it or beneath it). Nothing was hidden.";
        else if (_image.transform == _panel.transform || _closeButton.transform == _panel.transform
            || !_image.transform.IsChildOf(_panel.transform) || !_closeButton.transform.IsChildOf(_panel.transform))
            error = "the image and Close must be children of their own panel, not unrelated menu controls.";
        else if (_image.transform.IsChildOf(_closeButton.transform) || _closeButton.transform.IsChildOf(_image.transform))
            error = "use separate completion-image and Close branches; the artwork must not be the Close button.";
        else if (!_image.enabled || !_closeButton.enabled || !IsBranchActive(_image.transform) || !IsBranchActive(_closeButton.transform))
            error = "enable the image and Close and their child branches; only the panel root may start inactive.";
        else if (!_panel.transform.parent.gameObject.activeInHierarchy)
            error = "the panel's parent must remain active independently of hidden menu content.";
        return error == null;
    }

    private bool IsBranchActive(Transform child)
    {
        for (Transform current = child; current != _panel.transform; current = current.parent)
            if (!current.gameObject.activeSelf) return false;
        return true;
    }

    private static bool IsOpeningInputHeld()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed || keyboard.spaceKey.isPressed))
            return true;
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed) return true;
        // Check all connected pads, not just whichever was most recently current.
        foreach (Gamepad pad in Gamepad.all)
            if (pad.buttonSouth.isPressed || pad.startButton.isPressed) return true;
        return false;
    }
}
