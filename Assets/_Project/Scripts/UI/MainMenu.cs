using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Main menu: Start Game, Settings pop-up, Credit pop-up, Exit.
// Only one pop-up is open at a time; while it is open the main buttons cannot take focus.
// Nothing is auto-selected on open: keyboard focus appears only after the first Arrow press.
public class MainMenu : MonoBehaviour
{
    // Retained for serialized compatibility; Start now opens the local page.
    [SerializeField, HideInInspector] private string _gameplayScene = SceneFlow.LevelSelectionScene;

    [Header("Main")]
    [SerializeField] private CanvasGroup _mainPanel;
    [SerializeField] private Button _startButton;
    [SerializeField] private Button _settingsButton;
    [SerializeField] private Button _creditButton;
    [SerializeField] private Button _exitButton;

    [Header("Title screen (optional)")]
    [SerializeField] private TMP_Text _pressAnyKeyText;
    [SerializeField] private RectTransform _logo;
    [SerializeField] private Vector2 _logoOpeningOffset = new Vector2(0f, -70f);
    [SerializeField, Min(0.01f)] private float _promptFadeDuration = 0.15f;
    [SerializeField, Min(0.01f)] private float _logoMoveDuration = 0.35f;
    [SerializeField, Min(0.01f)] private float _buttonRevealDuration = 0.25f;
    [SerializeField, Min(0f)] private float _buttonStagger = 0.06f;
    [SerializeField, Min(0f)] private float _buttonSlideDistance = 25f;
    [SerializeField, Min(0.01f)] private float _promptPulseDuration = 1f;

    private Button[] _revealButtons;
    private RectTransform[] _buttonRects;
    private CanvasGroup[] _buttonGroups;
    private Vector2[] _buttonPositions;
    private float[] _buttonAlphas;
    private bool[] _buttonInteractable;
    private bool[] _buttonBlocksRaycasts;
    private Vector2 _logoMenuPosition;
    private CanvasGroup _logoGroup;
    private float _logoAlpha;
    private bool _logoBlocksRaycasts;
    private float _promptAlpha;
    private InputAction _titleInput;
    private Tween _promptPulse;
    private Sequence _titleSequence;
    private bool _waitingForTitleInput;
    private bool _menuReady;
    private bool _started;
    private int _unlockAfterFrame = -1;

    [Header("Level-selection page")]
    [Tooltip("A separate UI branch containing the existing LevelSelection component and all its controls.")]
    [SerializeField] private CanvasGroup _levelSelectionPage;
    [SerializeField, Min(0.01f)] private float _menuPageFadeDuration = 0.3f;
    [SerializeField, Min(0.01f)] private float _levelPageMoveDuration = 0.6f;
    [SerializeField, Min(0f)] private float _levelPageOverlap = 0.1f;

    private LevelSelection _levelSelection;
    private RectTransform _levelPageRect;
    private Vector2 _levelPagePosition;
    private float _mainPanelAlpha;
    private Sequence _pageSequence;
    private bool _showingLevels;
    private bool _pageTransition;
    private int _pageUnlockAfterFrame = -1;

    [Header("Post-victory completion image")]
    [SerializeField] private MenuCompletionOverlay _completionOverlay;
    private bool _completionModalOpen;

    [Header("Settings pop-up")]
    [SerializeField] private GameObject _settingsPopup;
    // Preserve existing scenes and MenuFlowBuilder output while reusing the shared component.
    [SerializeField, HideInInspector] private Slider _musicSlider;
    [SerializeField, HideInInspector] private Slider _sfxSlider;
    [SerializeField, HideInInspector] private Button _settingsCloseButton;
    private AudioSettingsPanel _audioSettings;

    [Header("Credit pop-up")]
    [SerializeField] private GameObject _creditPopup;
    [SerializeField] private Button _creditCloseButton;

    private GameObject _openPopup;
    private Selectable _focusBeforePopup;
    private UIFocusOnNavigate _focusNavigator;

    private void Awake()
    {
        if (!TryGetComponent(out _focusNavigator))
            _focusNavigator = gameObject.AddComponent<UIFocusOnNavigate>();

        _audioSettings = AudioSettingsPanel.Resolve(_settingsPopup, _musicSlider, _sfxSlider, _settingsCloseButton);
        if (_audioSettings != null) _audioSettings.OnCloseRequested += ClosePopup;
        _startButton.onClick.AddListener(StartGame);
        _settingsButton.onClick.AddListener(OpenSettings);
        _creditButton.onClick.AddListener(OpenCredit);
        _exitButton.onClick.AddListener(SceneFlow.Quit);
        _creditCloseButton.onClick.AddListener(ClosePopup);

        // Pasang SFX hover & klik otomatis ke seluruh tombol Main Menu
        UIButtonAudio.Attach(_startButton, UIButtonAudio.ClickSoundType.StartGame);
        UIButtonAudio.Attach(_settingsButton, UIButtonAudio.ClickSoundType.StandardClick);
        UIButtonAudio.Attach(_creditButton, UIButtonAudio.ClickSoundType.StandardClick);
        UIButtonAudio.Attach(_exitButton, UIButtonAudio.ClickSoundType.StandardClick);
        UIButtonAudio.Attach(_creditCloseButton, UIButtonAudio.ClickSoundType.None);

#if UNITY_WEBGL && !UNITY_EDITOR
        // A browser tab cannot be closed by the game.
        _exitButton.gameObject.SetActive(false);
#endif
        _settingsPopup.SetActive(false);
        _creditPopup.SetActive(false);
        InitializeLevelSelectionPage();
        InitializeTitleScreen();
    }

    private void OnEnable()
    {
        _titleInput.performed += OnTitleInput;
        _titleInput.Enable();
        if (_started && _pageTransition) CompletePageTransition();
    }

    private void OnDisable()
    {
        _titleInput.performed -= OnTitleInput;
        _titleInput.Disable();
        _promptPulse?.Kill();
        _titleSequence?.Kill();
        _pageSequence?.Kill();
        // An interrupted entrance must not leave an invisible, unusable menu.
        if (_started && !_menuReady) CompleteTitleReveal();
    }

    private void Start()
    {
        // The main menu can be entered from a paused result screen.
        Time.timeScale = 1f;
        AudioManager.Instance.PlayMenuMusic();
        _started = true;
        bool openLevelSelection = SceneFlow.ConsumeLevelSelectionRequest();
        // A qualifying victory takes precedence over the result screen's usual level-page route.
        if (ShopRuntime.TryConsumeCompletionImage(out Sprite completionImage))
        {
            CompleteTitleReveal();
            ShowCompletionImage(completionImage);
            return;
        }
        if (openLevelSelection)
        {
            CompleteTitleReveal();
            if (ValidateLevelSelectionPage())
            {
                _showingLevels = true;
                _levelSelectionPage.gameObject.SetActive(true);
                CompletePageTransition();
            }
            return;
        }
        _focusNavigator.SetDefaultTarget(_menuReady ? _startButton : null, clearCurrentSelection: true);
        if (_waitingForTitleInput)
        {
            _promptPulse = _pressAnyKeyText.DOFade(_promptAlpha * 0.45f, _promptPulseDuration)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }
    }

    private void OnDestroy()
    {
        _promptPulse?.Kill();
        _titleSequence?.Kill();
        _pageSequence?.Kill();
        _titleInput?.Dispose();
        _startButton.onClick.RemoveListener(StartGame);
        _settingsButton.onClick.RemoveListener(OpenSettings);
        _creditButton.onClick.RemoveListener(OpenCredit);
        _exitButton.onClick.RemoveListener(SceneFlow.Quit);
        if (_audioSettings != null) _audioSettings.OnCloseRequested -= ClosePopup;
        _creditCloseButton.onClick.RemoveListener(ClosePopup);
    }

    private void Update()
    {
        if (_unlockAfterFrame >= 0 && Time.frameCount > _unlockAfterFrame && !IsSubmitHeld())
            CompleteTitleReveal();
        if (_pageUnlockAfterFrame >= 0 && Time.frameCount > _pageUnlockAfterFrame && !IsSubmitHeld())
            CompletePageTransition();

        // Esc closes the open pop-up, like its Close button.
        if (_openPopup == null) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ClosePopup();
    }

    private void StartGame()
    {
        if (!_menuReady || _completionModalOpen || _pageTransition || _showingLevels || _openPopup != null || SceneFlow.IsLoading) return;
        if (!ValidateLevelSelectionPage()) return;
        TransitionPage(showLevels: true);
    }

    public void ShowMainMenu()
    {
        if (_completionModalOpen || !_showingLevels || _pageTransition || SceneFlow.IsLoading) return;
        TransitionPage(showLevels: false);
    }

    private void OpenSettings()
    {
        if (_audioSettings == null)
        {
            Debug.LogError("MainMenu: add AudioSettingsPanel to the settings pop-up and assign its controls.", this);
            return;
        }
        if (!_audioSettings.TryValidate(out string error))
        {
            Debug.LogError("MainMenu: " + error, this);
            return;
        }
        OpenPopup(_settingsPopup, _audioSettings.FirstControl, _settingsButton);
    }

    private void OpenCredit() => OpenPopup(_creditPopup, _creditCloseButton, _creditButton);

    private void OpenPopup(GameObject popup, Selectable firstControl, Selectable returnTarget)
    {
        if (!_menuReady || _completionModalOpen || _pageTransition || _showingLevels || SceneFlow.IsLoading) return;
        if (_openPopup != null) ClosePopup();
        _openPopup = popup;
        _focusBeforePopup = returnTarget;
        popup.SetActive(true);
        AudioManager.Instance.PlayUiPopupOpen();
        // Trap keyboard/gamepad navigation inside the pop-up without auto-highlighting anything.
        _mainPanel.interactable = false;
        _focusNavigator.SetDefaultTarget(firstControl, clearCurrentSelection: true);
    }

    private void ClosePopup()
    {
        if (_openPopup == null) return;
        AudioManager.Instance.PlayUiPopupClose();
        _openPopup.SetActive(false);
        _openPopup = null;
        _mainPanel.interactable = true;
        _focusNavigator.SetDefaultTarget(_focusBeforePopup != null ? _focusBeforePopup : _startButton,
            clearCurrentSelection: true);
    }

    private void InitializeTitleScreen()
    {
        _titleInput = new InputAction("Dismiss title", InputActionType.Button);
        _titleInput.AddBinding("<Keyboard>/anyKey");
        _titleInput.AddBinding("<Mouse>/leftButton");
        _titleInput.AddBinding("<Gamepad>/buttonSouth");
        _titleInput.AddBinding("<Gamepad>/start");

        if (_logo != null)
        {
            if (!_logo.TryGetComponent(out _logoGroup))
                _logoGroup = _logo.gameObject.AddComponent<CanvasGroup>();
            _logoAlpha = _logoGroup.alpha;
            _logoBlocksRaycasts = _logoGroup.blocksRaycasts;
        }

        // Existing scenes/build tools remain usable until the prompt is assigned.
        _menuReady = _pressAnyKeyText == null;
        if (_menuReady)
        {
            if (_logo != null) _logoMenuPosition = _logo.anchoredPosition;
            return;
        }

        _revealButtons = new[] { _startButton, _settingsButton, _creditButton, _exitButton };
        int count = _revealButtons.Length;
        _buttonRects = new RectTransform[count];
        _buttonGroups = new CanvasGroup[count];
        _buttonPositions = new Vector2[count];
        _buttonAlphas = new float[count];
        _buttonInteractable = new bool[count];
        _buttonBlocksRaycasts = new bool[count];
        Canvas.ForceUpdateCanvases();
        for (int i = 0; i < count; i++)
        {
            Button button = _revealButtons[i];
            _buttonRects[i] = (RectTransform)button.transform;
            _buttonPositions[i] = _buttonRects[i].anchoredPosition;
            if (!button.TryGetComponent(out CanvasGroup group))
                group = button.gameObject.AddComponent<CanvasGroup>();
            _buttonGroups[i] = group;
            _buttonAlphas[i] = group.alpha;
            _buttonInteractable[i] = group.interactable;
            _buttonBlocksRaycasts[i] = group.blocksRaycasts;
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            _buttonRects[i].anchoredPosition = _buttonPositions[i] + Vector2.down * _buttonSlideDistance;
        }

        if (_logo != null)
        {
            _logoMenuPosition = _logo.anchoredPosition;
            _logo.anchoredPosition += _logoOpeningOffset;
        }
        _promptAlpha = _pressAnyKeyText.alpha;
        _pressAnyKeyText.raycastTarget = false;
        _pressAnyKeyText.gameObject.SetActive(true);
        _mainPanel.interactable = false;
        _focusNavigator.SetDefaultTarget(null, clearCurrentSelection: true);
        _waitingForTitleInput = true;
    }

    private void OnTitleInput(InputAction.CallbackContext context)
    {
        if (!_started || !_waitingForTitleInput) return;
        _waitingForTitleInput = false;
        _promptPulse?.Kill();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayUiClick();

        _titleSequence = DOTween.Sequence().SetUpdate(true);
        _titleSequence.Insert(0f, _pressAnyKeyText.DOFade(0f, _promptFadeDuration));
        if (_logo != null)
        {
            _titleSequence.Insert(0f, _logo.DOAnchorPos(_logoMenuPosition, _logoMoveDuration)
                .SetEase(Ease.OutCubic));
        }
        int visibleIndex = 0;
        for (int i = 0; i < _revealButtons.Length; i++)
        {
            if (!_revealButtons[i].gameObject.activeInHierarchy) continue;
            float delay = _promptFadeDuration + visibleIndex * _buttonStagger;
            _titleSequence.Insert(delay, _buttonGroups[i].DOFade(_buttonAlphas[i], _buttonRevealDuration));
            _titleSequence.Insert(delay, _buttonRects[i].DOAnchorPos(_buttonPositions[i], _buttonRevealDuration)
                .SetEase(Ease.OutCubic));
            visibleIndex++;
        }
        // Unlock after the EventSystem has consumed the opening press, including held Submit.
        _titleSequence.OnComplete(() => _unlockAfterFrame = Time.frameCount);
    }

    private static bool IsSubmitHeld()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        Mouse mouse = Mouse.current;
        return (keyboard != null && (keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed || keyboard.spaceKey.isPressed))
            || (gamepad != null && gamepad.buttonSouth.isPressed)
            || (mouse != null && mouse.leftButton.isPressed);
    }

    private void CompleteTitleReveal()
    {
        _unlockAfterFrame = -1;
        _waitingForTitleInput = false;
        _menuReady = true;
        if (_pressAnyKeyText != null) _pressAnyKeyText.gameObject.SetActive(false);
        if (_logo != null) _logo.anchoredPosition = _logoMenuPosition;
        if (_revealButtons != null)
        {
            for (int i = 0; i < _revealButtons.Length; i++)
            {
                _buttonRects[i].anchoredPosition = _buttonPositions[i];
                _buttonGroups[i].alpha = _buttonAlphas[i];
                _buttonGroups[i].interactable = _buttonInteractable[i];
                _buttonGroups[i].blocksRaycasts = _buttonBlocksRaycasts[i];
            }
        }
        _mainPanel.interactable = _openPopup == null;
        _focusNavigator.SetDefaultTarget(_startButton, clearCurrentSelection: true);
    }

    private void InitializeLevelSelectionPage()
    {
        _mainPanelAlpha = _mainPanel.alpha;
        if (_levelSelectionPage == null) return;
        _levelPageRect = _levelSelectionPage.transform as RectTransform;
        _levelSelection = _levelSelectionPage.GetComponentInChildren<LevelSelection>(true);
        if (!ValidateLevelSelectionPage()) return;
        Canvas.ForceUpdateCanvases();
        _levelPagePosition = _levelPageRect.anchoredPosition;
        _levelSelection.SetMenuHost(this);
        _levelSelectionPage.interactable = false;
        _levelSelectionPage.blocksRaycasts = false;
        _levelSelectionPage.alpha = 0f;
        _levelSelectionPage.gameObject.SetActive(false);
    }

    private void ShowCompletionImage(Sprite image)
    {
        _completionModalOpen = true;
        _mainPanel.alpha = 0f;
        _mainPanel.interactable = false;
        _mainPanel.blocksRaycasts = false;
        if (_logoGroup != null)
        {
            _logoGroup.alpha = 0f;
            _logoGroup.blocksRaycasts = false;
        }
        _focusNavigator.SetDefaultTarget(null, clearCurrentSelection: true);
        if (_completionOverlay != null && _completionOverlay.TryShow(image, CloseCompletionImage)) return;

        Debug.LogError("MainMenu: a completion image was requested, but the MenuCompletionOverlay is missing or invalid.", this);
        CloseCompletionImage();
    }

    private void CloseCompletionImage()
    {
        if (!_completionModalOpen) return;
        _completionModalOpen = false;
        _mainPanel.alpha = _mainPanelAlpha;
        _mainPanel.interactable = true;
        _mainPanel.blocksRaycasts = true;
        if (_logoGroup != null)
        {
            _logoGroup.alpha = _logoAlpha;
            _logoGroup.blocksRaycasts = _logoBlocksRaycasts;
        }
        _focusNavigator.SetDefaultTarget(_startButton, clearCurrentSelection: true);
    }

    private bool ValidateLevelSelectionPage()
    {
        if (_levelSelectionPage != null && _levelSelection != null && _levelPageRect != null
            && _levelPageRect.parent is RectTransform
            && !transform.IsChildOf(_levelPageRect)
            && !_mainPanel.transform.IsChildOf(_levelPageRect)
            && !_levelPageRect.IsChildOf(_mainPanel.transform)) return true;

        Debug.LogError("MainMenu: Start now opens a local page instead of loading '" + _gameplayScene
            + "'. Assign a level-selection CanvasGroup under the menu Canvas, separate from MainButtons. "
            + "It must contain the existing LevelSelection component and must not contain the MainMenu controller.", this);
        return false;
    }

    private Vector2 GetLevelPageHiddenPosition()
    {
        // Canvas-local dimensions keep the entrance offscreen across aspect ratios and UI scaling.
        RectTransform parent = (RectTransform)_levelPageRect.parent;
        float offset = parent.rect.width + _levelPageRect.rect.width + Mathf.Abs(_levelPagePosition.x);
        return _levelPagePosition + Vector2.right * Mathf.Max(1f, offset);
    }

    private void TransitionPage(bool showLevels)
    {
        _pageTransition = true;
        _showingLevels = showLevels;
        _mainPanel.interactable = false;
        _mainPanel.blocksRaycasts = false;
        _levelSelectionPage.interactable = false;
        _levelSelectionPage.blocksRaycasts = false;
        _focusNavigator.SetDefaultTarget(null, clearCurrentSelection: true);
        _levelSelection.SetPageInteractive(false);
        if (_logoGroup != null) _logoGroup.blocksRaycasts = false;
        if (showLevels)
        {
            _levelPageRect.anchoredPosition = GetLevelPageHiddenPosition();
            _levelSelectionPage.alpha = 0f;
            _levelSelectionPage.gameObject.SetActive(true);
        }

        _pageSequence?.Kill();
        _pageSequence = DOTween.Sequence().SetUpdate(true);
        float overlap = Mathf.Min(_levelPageOverlap, _menuPageFadeDuration);
        if (showLevels)
        {
            _pageSequence.Append(_mainPanel.DOFade(0f, _menuPageFadeDuration));
            if (_logoGroup != null)
                _pageSequence.Join(_logoGroup.DOFade(0f, _menuPageFadeDuration));
            float entranceTime = _menuPageFadeDuration - overlap;
            _pageSequence.Insert(entranceTime, _levelSelectionPage.DOFade(1f, _levelPageMoveDuration));
            _pageSequence.Insert(entranceTime, _levelPageRect.DOAnchorPos(_levelPagePosition, _levelPageMoveDuration)
                .SetEase(Ease.OutCubic));
        }
        else
        {
            _pageSequence.Append(_levelSelectionPage.DOFade(0f, _levelPageMoveDuration));
            _pageSequence.Join(_levelPageRect.DOAnchorPos(GetLevelPageHiddenPosition(), _levelPageMoveDuration)
                .SetEase(Ease.InCubic));
            _pageSequence.Insert(Mathf.Max(0f, _levelPageMoveDuration - overlap),
                _mainPanel.DOFade(_mainPanelAlpha, _menuPageFadeDuration));
            if (_logoGroup != null)
                _pageSequence.Insert(Mathf.Max(0f, _levelPageMoveDuration - overlap),
                    _logoGroup.DOFade(_logoAlpha, _menuPageFadeDuration));
        }
        _pageSequence.OnComplete(() => _pageUnlockAfterFrame = Time.frameCount);
    }

    private void CompletePageTransition()
    {
        _pageUnlockAfterFrame = -1;
        _pageTransition = false;
        _mainPanel.alpha = _showingLevels ? 0f : _mainPanelAlpha;
        _mainPanel.interactable = !_showingLevels;
        _mainPanel.blocksRaycasts = !_showingLevels;
        if (_logoGroup != null)
        {
            _logoGroup.alpha = _showingLevels ? 0f : _logoAlpha;
            _logoGroup.blocksRaycasts = !_showingLevels && _logoBlocksRaycasts;
        }
        _levelPageRect.anchoredPosition = _levelPagePosition;
        _levelSelectionPage.alpha = _showingLevels ? 1f : 0f;
        _levelSelectionPage.interactable = _showingLevels;
        _levelSelectionPage.blocksRaycasts = _showingLevels;
        _levelSelectionPage.gameObject.SetActive(_showingLevels);
        _focusNavigator.SetDefaultTarget(_showingLevels ? null : _startButton, clearCurrentSelection: true);
        _levelSelection.SetPageInteractive(_showingLevels);
    }

}