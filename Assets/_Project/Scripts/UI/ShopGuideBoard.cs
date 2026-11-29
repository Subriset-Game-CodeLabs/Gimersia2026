using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Keep this host active and OUTSIDE the board panel, including when the panel is hidden.
public sealed class ShopGuideBoard : MonoBehaviour
{
    [SerializeField] private CanvasGroup _panel;
    [SerializeField] private Image _pageImage;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Button _skipButton;
    [SerializeField, Min(0.01f)] private float _slideDuration = 0.35f;

    private RectTransform _panelRect;
    private Vector2 _authoredPosition;
    private Vector2 _offscreenPosition;
    private readonly Vector3[] _corners = new Vector3[4];
    private IReadOnlyList<Sprite> _pages;
    private Action _onClosed;
    private Sequence _transition;
    private UIFocusOnNavigate _focusNavigator;
    private int _pageIndex;
    private int _unlockAfterFrame = -1;
    private bool _positionCaptured;
    private bool _canAdvance;
    private bool _exiting;

    public bool IsShowing { get; private set; }

    public bool Contains(Transform target) => _panel != null && target != null
        && target.IsChildOf(_panel.transform);

    private void Awake()
    {
        if (!TryGetComponent(out _focusNavigator))
            _focusNavigator = gameObject.AddComponent<UIFocusOnNavigate>();
        // Do not hide an invalid ancestor: that would disable this host or the entire shop.
        if (_panel != null && !transform.IsChildOf(_panel.transform))
            HidePanel();
    }

    private void OnEnable()
    {
        if (_nextButton != null) _nextButton.onClick.AddListener(Next);
        if (_skipButton != null) _skipButton.onClick.AddListener(Skip);
    }

    private void OnDisable()
    {
        if (_nextButton != null) _nextButton.onClick.RemoveListener(Next);
        if (_skipButton != null) _skipButton.onClick.RemoveListener(Skip);
        CloseImmediately();
    }

    public bool TryValidate(out string error)
    {
        error = null;
        if (!isActiveAndEnabled || _panel == null || _pageImage == null || _nextButton == null
            || !(_panel.transform is RectTransform) || !(_panel.transform.parent is RectTransform)
            || transform.IsChildOf(_panel.transform)
            || !_pageImage.transform.IsChildOf(_panel.transform)
            || !_nextButton.transform.IsChildOf(_panel.transform)
            || !_pageImage.gameObject.activeSelf || !_nextButton.gameObject.activeSelf
            || !_nextButton.enabled || !_pageImage.enabled
            || !_panel.enabled
            || !_panel.transform.parent.gameObject.activeInHierarchy
            || float.IsNaN(_slideDuration) || float.IsInfinity(_slideDuration) || _slideDuration <= 0f)
        {
            error = "Use an active ShopGuideBoard host outside its panel, with a RectTransform parent, active page Image, active Next button and positive slide duration.";
            return false;
        }
        if (_skipButton != null && (_skipButton == _nextButton
            || !_skipButton.transform.IsChildOf(_panel.transform)
            || !_skipButton.gameObject.activeSelf || !_skipButton.enabled))
        {
            error = "The optional Skip button must be a distinct, enabled control inside the guide panel.";
            return false;
        }
        return true;
    }

    public bool TryShow(ShopGuideDefinition guide, Action onClosed)
    {
        if (IsShowing) return false;
        if (!TryValidate(out string error) || guide == null || !guide.TryValidate(out error))
        {
            Debug.LogError("Shop guide: " + (error ?? "Assign a valid guide definition."), this);
            return false;
        }

        _panelRect = (RectTransform)_panel.transform;
        _panel.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        Canvas canvas = _panel.GetComponentInParent<Canvas>();
        RectTransform parentRect = (RectTransform)_panelRect.parent;
        if (canvas == null || !canvas.isActiveAndEnabled || parentRect.rect.width <= 0f
            || _panelRect.rect.width <= 0f || _panelRect.rect.height <= 0f)
        {
            Debug.LogError("Shop guide: the panel needs an active Canvas and nonzero panel/parent dimensions.", this);
            HidePanel();
            return false;
        }
        if (!_pageImage.gameObject.activeInHierarchy || !_nextButton.gameObject.activeInHierarchy
            || (_skipButton != null && !_skipButton.gameObject.activeInHierarchy))
        {
            Debug.LogError("Shop guide: page Image and Next button must have active ancestors inside the panel.", this);
            HidePanel();
            return false;
        }
        if (!_positionCaptured)
        {
            _authoredPosition = _panelRect.anchoredPosition;
            _positionCaptured = true;
        }
        _panelRect.anchoredPosition = _authoredPosition;
        RectTransform parent = (RectTransform)_panelRect.parent;
        _panelRect.GetWorldCorners(_corners);
        float rightEdge = float.NegativeInfinity;
        for (int i = 0; i < _corners.Length; i++)
            rightEdge = Mathf.Max(rightEdge, parent.InverseTransformPoint(_corners[i]).x);
        // Shift the entire board beyond the parent's left edge, irrespective of pivot/anchors.
        _offscreenPosition = _authoredPosition + Vector2.left * Mathf.Max(0f, rightEdge - parent.rect.xMin + 1f);
        _pages = guide.Pages;
        _pageIndex = 0;
        _onClosed = onClosed;
        IsShowing = true;
        _exiting = false;
        _canAdvance = false;
        SetNextInteractable(false);
        _focusNavigator.SetDefaultTarget(null, clearCurrentSelection: true);
        _pageImage.preserveAspect = true;
        _pageImage.sprite = _pages[0];
        _panel.interactable = false;
        _panel.blocksRaycasts = true;
        _panel.alpha = 0f;
        _panelRect.anchoredPosition = _offscreenPosition;
        _transition = DOTween.Sequence().SetUpdate(true);
        _transition.Append(_panelRect.DOAnchorPos(_authoredPosition, _slideDuration).SetEase(Ease.OutCubic));
        _transition.Join(_panel.DOFade(1f, _slideDuration));
        _transition.OnComplete(() =>
        {
            _transition = null;
            _unlockAfterFrame = Time.frameCount;
        });
        return true;
    }

    private void Update()
    {
        // The host stays active when its panel is hidden by another UI/lifecycle owner.
        if (IsShowing && (_panel == null || !_panel.isActiveAndEnabled))
        {
            CloseImmediately();
            return;
        }
        if (_unlockAfterFrame >= 0 && IsInputHeld()) _unlockAfterFrame = Time.frameCount;
        if (!IsShowing || _exiting || _unlockAfterFrame < 0
            || Time.frameCount <= _unlockAfterFrame + 1 || IsInputHeld()) return;
        _unlockAfterFrame = -1;
        _canAdvance = true;
        _panel.interactable = true;
        SetNextInteractable(true);
        _focusNavigator.SetDefaultTarget(_nextButton, clearCurrentSelection: true);
    }

    private void Next()
    {
        if (!IsShowing || !_canAdvance || _exiting) return;
        _canAdvance = false;
        SetNextInteractable(false);
        if (_pageIndex + 1 < _pages.Count)
        {
            _pageImage.sprite = _pages[++_pageIndex];
            _unlockAfterFrame = Time.frameCount;
            return;
        }

        BeginExit();
    }

    private void Skip()
    {
        if (!IsShowing || !_canAdvance || _exiting) return;
        _canAdvance = false;
        SetNextInteractable(false);
        BeginExit();
    }

    private void BeginExit()
    {
        _exiting = true;
        _unlockAfterFrame = -1;
        _panel.interactable = false;
        _focusNavigator.SetDefaultTarget(null, clearCurrentSelection: true);
        _transition = DOTween.Sequence().SetUpdate(true);
        _transition.Append(_panelRect.DOAnchorPos(_offscreenPosition, _slideDuration).SetEase(Ease.InCubic));
        _transition.Join(_panel.DOFade(0f, _slideDuration));
        _transition.OnComplete(CloseImmediately);
    }

    private void CloseImmediately()
    {
        _transition?.Kill();
        _transition = null;
        bool wasShowing = IsShowing;
        IsShowing = false;
        _exiting = false;
        _canAdvance = false;
        _unlockAfterFrame = -1;
        _pages = null;
        Action callback = _onClosed;
        _onClosed = null;
        if (_focusNavigator != null)
            _focusNavigator.SetDefaultTarget(null, clearCurrentSelection: wasShowing);
        if (_panel != null && !transform.IsChildOf(_panel.transform)) HidePanel();
        // Clear all owned state before notifying: disable and completion can occur together.
        if (wasShowing) callback?.Invoke();
    }

    private void HidePanel()
    {
        _panel.interactable = false;
        _panel.blocksRaycasts = false;
        _panel.alpha = 0f;
        SetNextInteractable(false);
        if (_positionCaptured && _panelRect != null) _panelRect.anchoredPosition = _authoredPosition;
        _panel.gameObject.SetActive(false);
    }

    private void SetNextInteractable(bool value)
    {
        if (_nextButton == null) return;
        _nextButton.interactable = value;
        if (_nextButton.TryGetComponent(out UIStateButton stateButton)) stateButton.Refresh();
        if (_skipButton != null)
        {
            _skipButton.interactable = value;
            if (_skipButton.TryGetComponent(out UIStateButton skipStateButton)) skipStateButton.Refresh();
        }
    }

    // Also used by the shop's release gate so closing Submit/click never buys or starts a level.
    public static bool IsInputHeld()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad pad = Gamepad.current;
        Touchscreen touch = Touchscreen.current;
        return (keyboard != null && keyboard.anyKey.isPressed)
            || (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed))
            || (pad != null && (pad.buttonSouth.isPressed || pad.startButton.isPressed))
            || (touch != null && touch.primaryTouch.press.isPressed);
    }
}
