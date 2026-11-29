using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A disposable, parentless overlay. SceneFlow owns gameplay/input gates and the clock.
[DisallowMultipleComponent]
public sealed class LoadingScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private Image _background;
    [SerializeField] private RectTransform _spinner;
    [SerializeField] private float _rotationSpeedDegrees = 180f;
    [SerializeField] private float _fadeInDuration = 0.25f;
    [SerializeField] private float _fadeOutDuration = 0.25f;
    [SerializeField] private float _minimumDisplayDuration;

    private enum Stage { Idle, FadeIn, Covered, Loading, Startup, FadeOut, Release, Finished }
    private Stage _stage;
    private bool _begun;
    private bool _succeeded;
    private string _sceneName;
    private float _elapsed;
    private float _fadeElapsed;
    private int _boundaryFrame;
    private int _releasedFrame = -1;
    private Quaternion _authoredRotation;
    private AsyncOperation _operation;
    private Completion _completion;

    // This managed ticket outlives a destroyed presentation without retaining its scene objects.
    private sealed class Completion
    {
        private Action<bool> _callback;
        private AsyncOperation _pending;
        private bool _interrupted;
        private bool _loadCompleted;
        private bool _finished;

        public Completion(Action<bool> callback) { _callback = callback; }

        public void Track(AsyncOperation operation)
        {
            _pending = operation;
            operation.completed += OnCompleted;
        }

        private void OnCompleted(AsyncOperation operation)
        {
            operation.completed -= OnCompleted;
            _pending = null;
            _loadCompleted = true;
            if (_interrupted) Finish(true);
        }

        public void Interrupt()
        {
            _interrupted = true;
            if (_pending != null)
            {
                if (!_pending.isDone) return;
                _loadCompleted = true;
            }
            // Report scene activation, not presentation health: a loaded destination must
            // not inherit the paused source clock when its overlay is interrupted.
            Finish(_loadCompleted);
        }

        public void Finish(bool succeeded)
        {
            if (_finished) return;
            _finished = true;
            if (_pending != null) _pending.completed -= OnCompleted;
            _pending = null;
            Action<bool> callback = _callback;
            _callback = null;
            try { callback?.Invoke(succeeded); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }

    // Also works on a prefab asset: activeSelf/enabled are authored state, not scene state.
    public bool TryValidate(out string error)
    {
        error = null;
        Canvas canvas = GetComponent<Canvas>();
        GraphicRaycaster raycaster = GetComponent<GraphicRaycaster>();
        if (transform.parent != null || !(transform is RectTransform))
            error = "put LoadingScreen on the standalone RectTransform root, not a nested Canvas.";
        else if (!enabled || !gameObject.activeSelf)
            error = "enable LoadingScreen and its prefab root.";
        else if (canvas == null || !canvas.enabled || canvas.renderMode != RenderMode.ScreenSpaceOverlay || canvas.targetDisplay != 0)
            error = "the root needs an enabled Screen Space Overlay Canvas on display 1.";
        else if (raycaster == null || !raycaster.enabled)
            error = "the root needs an enabled GraphicRaycaster.";
        else if (_group == null || _group.gameObject != gameObject || !_group.enabled)
            error = "assign the enabled root CanvasGroup.";
        else if (_background == null || _background.transform.parent != transform || !_background.enabled || !IsBranchActive(_background.transform))
            error = "assign an enabled background Image directly beneath the root.";
        else if (_background.sprite != null || _background.overrideSprite != null || _background.material != _background.defaultMaterial
            || _background.color.a != 1f || !_background.raycastTarget || _background.type != Image.Type.Simple
            || _background.alphaHitTestMinimumThreshold != 0f || _background.transform.GetSiblingIndex() != 0)
            error = "make the background the first sibling: no sprite/custom material, Simple type, alpha 1, Raycast Target on, Alpha Hit Test Minimum Threshold 0.";
        else if (!IsFullScreen(_background.rectTransform))
            error = "stretch the background to all four root edges with zero offsets and identity rotation/scale.";
        else if (_spinner == null || _spinner == transform || !_spinner.IsChildOf(transform)
            || _spinner == _background.transform || _background.transform.IsChildOf(_spinner))
            error = "assign a separate child RectTransform for the spinning icon, never the root/background.";
        else if (!IsBranchActive(_spinner) || !HasPositiveSize(_spinner))
            error = "the spinner branch must be active with finite positive width, height and scale.";
        else
        {
            Image icon = _spinner.GetComponent<Image>();
            if (icon == null || !icon.enabled || icon.sprite == null || !icon.preserveAspect || icon.raycastTarget || icon.color.a <= 0f)
                error = "the spinner needs an enabled visible Image with a sprite, Preserve Aspect on and Raycast Target off.";
        }
        if (error == null && (!IsPositive(_rotationSpeedDegrees) || !IsPositive(_fadeInDuration)
            || !IsPositive(_fadeOutDuration) || !IsFinite(_minimumDisplayDuration) || _minimumDisplayDuration < 0f))
            error = "rotation speed and fade durations must be finite and positive; minimum display duration must be finite and nonnegative.";
        if (error != null) return false;

        // Another controller/Animator can silently hide the cover or change root alpha/geometry.
        foreach (Behaviour behaviour in GetComponentsInChildren<Behaviour>(true))
        {
            if (behaviour == this || behaviour == canvas || behaviour == raycaster || behaviour == _group
                || behaviour is Graphic || behaviour is CanvasScaler) continue;
            error = "remove additional controllers, Animators, nested Canvases/CanvasGroups and input components from the overlay: " + behaviour.GetType().Name + ".";
            return false;
        }
        return true;
    }

    public bool Begin(string sceneName, Action<bool> onFinished)
    {
        if (_begun) return false;
        if (!TryValidate(out string error))
        {
            Debug.LogError("LoadingScreen: " + error, this);
            return false;
        }
        if (!isActiveAndEnabled || !gameObject.scene.IsValid() || string.IsNullOrWhiteSpace(sceneName) || onFinished == null)
        {
            Debug.LogError("LoadingScreen: Begin requires an active scene instance, a destination and a completion callback.", this);
            return false;
        }

        _begun = true;
        _sceneName = sceneName;
        _completion = new Completion(onFinished);
        _authoredRotation = _spinner.localRotation;
        DontDestroyOnLoad(gameObject);
        GetComponent<Canvas>().sortingOrder = short.MaxValue;
        _group.alpha = 0f;
        _group.ignoreParentGroups = true;
        _group.interactable = false;
        _group.blocksRaycasts = true;
        _stage = Stage.FadeIn;
        return true;
    }

    private void Update()
    {
        if (!_begun || _stage == Stage.Finished) return;
        // Detect externally removed/hidden required visuals without inspecting authored text.
        if (_group == null || !_group.enabled || _background == null || !_background.isActiveAndEnabled
            || _spinner == null || !_spinner.gameObject.activeInHierarchy)
        {
            Interrupt();
            return;
        }
        float delta = Time.unscaledDeltaTime;
        _elapsed += delta;
        _spinner.Rotate(0f, 0f, -_rotationSpeedDegrees * delta, Space.Self);
        switch (_stage)
        {
            case Stage.FadeIn:
                _fadeElapsed += delta;
                _group.alpha = Mathf.Clamp01(_fadeElapsed / _fadeInDuration);
                if (_group.alpha >= 1f)
                {
                    _boundaryFrame = Time.frameCount;
                    _stage = Stage.Covered;
                }
                break;
            case Stage.Covered:
                // This Update must be later than the frame that first reached full opacity.
                // Unity rendered that covered source frame before any load/activation can begin.
                if (Time.frameCount > _boundaryFrame) StartLoad();
                break;
            case Stage.Loading:
                if (_operation.isDone)
                {
                    _succeeded = true;
                    _boundaryFrame = Time.frameCount;
                    _stage = Stage.Startup;
                }
                break;
            case Stage.Startup:
                // Start can run after this Update; retain one entire subsequent destination frame.
                if (Time.frameCount >= _boundaryFrame + 2 && _elapsed >= _minimumDisplayDuration)
                    StartFadeOut();
                break;
            case Stage.FadeOut:
                _fadeElapsed += delta;
                _group.alpha = 1f - Mathf.Clamp01(_fadeElapsed / _fadeOutDuration);
                if (_group.alpha <= 0f)
                {
                    _boundaryFrame = Time.frameCount;
                    _stage = Stage.Release;
                }
                break;
            case Stage.Release:
                if (IsOpeningInputHeld()) _releasedFrame = -1;
                else if (_releasedFrame < 0) _releasedFrame = Time.frameCount;
                else if (Time.frameCount > _releasedFrame && Time.frameCount > _boundaryFrame) Finish();
                break;
        }
    }

    private void StartLoad()
    {
        try
        {
            _operation = SceneManager.LoadSceneAsync(_sceneName, LoadSceneMode.Single);
            if (_operation == null) throw new InvalidOperationException("LoadSceneAsync returned no operation.");
            _completion.Track(_operation);
            _stage = Stage.Loading;
        }
        catch (Exception exception)
        {
            Debug.LogError("LoadingScreen: scene load failed: " + exception.Message, this);
            _succeeded = false;
            StartFadeOut();
        }
    }

    private void StartFadeOut()
    {
        _fadeElapsed = 0f;
        _stage = Stage.FadeOut;
    }

    private void Finish()
    {
        _stage = Stage.Finished;
        RestorePresentation();
        _completion.Finish(_succeeded);
        Destroy(gameObject);
    }

    private void OnDisable() { Interrupt(); }
    private void OnDestroy() { Interrupt(); }

    private void Interrupt()
    {
        if (!_begun || _stage == Stage.Finished) return;
        _stage = Stage.Finished;
        RestorePresentation();
        // An uncancellable load retains the caller's gate until its native completion event.
        _completion.Interrupt();
        Destroy(gameObject);
    }

    private void RestorePresentation()
    {
        if (_spinner != null) _spinner.localRotation = _authoredRotation;
        if (_group == null) return;
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        _group.interactable = false;
    }

    private bool IsBranchActive(Transform child)
    {
        for (Transform current = child; current != null; current = current.parent)
            if (!current.gameObject.activeSelf) return false;
        return true;
    }

    private static bool IsFullScreen(RectTransform rect)
    {
        return rect.anchorMin == Vector2.zero && rect.anchorMax == Vector2.one
            && rect.offsetMin == Vector2.zero && rect.offsetMax == Vector2.zero
            && rect.localRotation == Quaternion.identity && rect.localScale == Vector3.one;
    }

    private static bool HasPositiveSize(RectTransform rect)
    {
        // Overlay Canvas world scale may be driven to zero on an uninstantiated asset.
        // Validate authored icon geometry without requiring a live Canvas layout pass.
        return IsPositive(rect.rect.width) && IsPositive(rect.rect.height)
            && IsPositive(rect.localScale.x) && IsPositive(rect.localScale.y);
    }

    private static bool IsFinite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    private static bool IsPositive(float value) { return IsFinite(value) && value > 0f; }

    private static bool IsOpeningInputHeld()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed || keyboard.spaceKey.isPressed)) return true;
        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed)) return true;
        foreach (Gamepad pad in Gamepad.all)
            if (pad.buttonSouth.isPressed || pad.startButton.isPressed) return true;
        return false;
    }
}
