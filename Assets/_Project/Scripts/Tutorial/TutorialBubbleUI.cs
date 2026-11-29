using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialBubbleUI : MonoBehaviour
{
    [Header("Canvas Parent untuk Spawn Prefab Bubble")]
    [Tooltip("Drag HUD_Canvas ke sini agar Prefab BubbleChat di-spawn di dalam Canvas yang benar.")]
    [SerializeField] private Canvas _targetCanvas;

    [Header("Default Bubble Chat References (Jika Custom Bubble Kosong)")]
    [SerializeField] private RectTransform _bubbleRoot;
    [SerializeField] private CanvasGroup _canvasGroup;
    [SerializeField] private Image _featureIconImage;
    [SerializeField] private TMP_Text _stepBadgeText;
    [SerializeField] private TMP_Text _titleText;
    [SerializeField] private TMP_Text _bodyText;
    [SerializeField] private Button _nextButton;
    [SerializeField] private TMP_Text _nextButtonText;

    [Header("Default Slide Settings")]
    [SerializeField] private Vector2 _defaultHiddenPosition = new Vector2(-1430f, -330f);
    [SerializeField] private Vector2 _defaultVisiblePosition = new Vector2(-521f, -330f);
    [SerializeField, Min(0.05f)] private float _slideDuration = 0.42f;
    [SerializeField] private AnimationCurve _slideEaseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Coroutine _activeSlideRoutine;
    private RectTransform _activeTargetRect;
    private GameObject _spawnedPrefabInstance;
    private Vector2 _activeHiddenPos;
    private Action _onNextClicked;

    private void Update()
    {
        if (_nextButton != null && _nextButton.gameObject.activeInHierarchy && !_nextButton.interactable)
        {
            _nextButton.interactable = true;
        }
    }
    private void Awake()
    {
        if (_nextButton != null)
            _nextButton.onClick.AddListener(HandleNextButtonClicked);

        if (_bubbleRoot != null)
        {
            _bubbleRoot.anchoredPosition = _defaultHiddenPosition;
            _bubbleRoot.gameObject.SetActive(false);
        }
    }

    public void ShowBubble(
        string stepCode,
        string title,
        string message,
        Sprite featureIcon,
        bool showNextButton,
        string nextButtonLabel,
        Vector2 fromPosition,
        Vector2 toPosition,
        GameObject customBubbleSlotObject = null,
        TMP_Text customMessageText = null,
        Action onNextButtonClicked = null)
    {
        _onNextClicked = onNextButtonClicked;
        CleanupSpawnedInstance();

        RectTransform targetRect = _bubbleRoot;
        bool isPrefabAsset = false;

        if (customBubbleSlotObject != null)
        {
            isPrefabAsset = !customBubbleSlotObject.scene.IsValid();

            if (isPrefabAsset)
            {
                Canvas canvas = ResolveTargetCanvas();
                if (canvas != null)
                {
                    _spawnedPrefabInstance = Instantiate(customBubbleSlotObject, canvas.transform, false);
                    targetRect = _spawnedPrefabInstance.GetComponent<RectTransform>();
                }
            }
            else
            {
                targetRect = customBubbleSlotObject.GetComponent<RectTransform>();
            }

            if (_bubbleRoot != null && _bubbleRoot != targetRect)
                _bubbleRoot.gameObject.SetActive(false);
        }

        if (targetRect == null)
        {
            CreateRuntimeFallbackBubble();
            targetRect = _bubbleRoot;
        }

        PopulateTextsAndIcon(
            targetRect.gameObject,
            isPrefabAsset,
            stepCode,
            title,
            message,
            featureIcon,
            showNextButton,
            nextButtonLabel,
            customMessageText);

        if (_activeSlideRoutine != null)
            StopCoroutine(_activeSlideRoutine);

        _activeTargetRect = targetRect;
        _activeHiddenPos = fromPosition;

        targetRect.gameObject.SetActive(true);
        targetRect.anchoredPosition = fromPosition;

        CanvasGroup cg = targetRect.GetComponent<CanvasGroup>();
        if (cg == null && targetRect == _bubbleRoot)
            cg = _canvasGroup;

        _activeSlideRoutine = StartCoroutine(SlideRoutine(targetRect, cg, fromPosition, toPosition, fadeIn: true, deactivateOnEnd: false));
    }

    public IEnumerator HideCurrentBubbleRoutine()
    {
        if (_activeTargetRect == null || !_activeTargetRect.gameObject.activeSelf)
        {
            CleanupSpawnedInstance();
            yield break;
        }

        if (_activeSlideRoutine != null)
            StopCoroutine(_activeSlideRoutine);

        CanvasGroup cg = _activeTargetRect.GetComponent<CanvasGroup>();
        if (cg == null && _activeTargetRect == _bubbleRoot)
            cg = _canvasGroup;

        yield return StartCoroutine(SlideRoutine(
            _activeTargetRect,
            cg,
            _activeTargetRect.anchoredPosition,
            _activeHiddenPos,
            fadeIn: false,
            deactivateOnEnd: true));

        CleanupSpawnedInstance();
        _activeTargetRect = null;
        _activeSlideRoutine = null;
    }

    private void CleanupSpawnedInstance()
    {
        if (_spawnedPrefabInstance != null)
        {
            Destroy(_spawnedPrefabInstance);
            _spawnedPrefabInstance = null;
        }
    }

    private Canvas ResolveTargetCanvas()
    {
        if (_targetCanvas != null) return _targetCanvas;
        _targetCanvas = GetComponentInParent<Canvas>();
        if (_targetCanvas != null) return _targetCanvas;

#if UNITY_2022_2_OR_NEWER
        _targetCanvas = FindFirstObjectByType<Canvas>();
#else
        _targetCanvas = FindObjectOfType<Canvas>();
#endif
        return _targetCanvas;
    }

    private void PopulateTextsAndIcon(
        GameObject rootObj,
        bool isSpawnedFromPrefab,
        string stepCode,
        string title,
        string message,
        Sprite featureIcon,
        bool showNextButton,
        string nextButtonLabel,
        TMP_Text customMessageText)
    {
        if (rootObj == (_bubbleRoot != null ? _bubbleRoot.gameObject : null))
        {
            if (_stepBadgeText != null) _stepBadgeText.text = stepCode;
            if (_titleText != null) _titleText.text = title;
            if (_bodyText != null) _bodyText.text = message;

            if (_featureIconImage != null)
            {
                _featureIconImage.sprite = featureIcon;
                _featureIconImage.enabled = featureIcon != null;
            }

            if (_nextButton != null)
            {
                _nextButton.gameObject.SetActive(showNextButton);
                if (_nextButtonText != null && !string.IsNullOrEmpty(nextButtonLabel))
                    _nextButtonText.text = nextButtonLabel;
            }
            return;
        }

        if (customMessageText != null)
        {
            if (isSpawnedFromPrefab)
            {
                TMP_Text[] allTexts = rootObj.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < allTexts.Length; i++)
                {
                    if (allTexts[i].name == customMessageText.name)
                    {
                        allTexts[i].text = message;
                        break;
                    }
                }
            }
            else
            {
                customMessageText.text = message;
            }
        }
        else
        {
            TMP_Text[] texts = rootObj.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].GetComponentInParent<Button>() != null)
                    continue;

                texts[i].text = message;
                break;
            }
        }

        if (featureIcon != null)
        {
            Image[] images = rootObj.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i].gameObject != rootObj && images[i].GetComponent<Button>() == null)
                {
                    images[i].sprite = featureIcon;
                    break;
                }
            }
        }

        Button customBtn = rootObj.GetComponentInChildren<Button>(true);
        if (customBtn != null)
        {
            customBtn.gameObject.SetActive(showNextButton);
            customBtn.onClick.RemoveListener(HandleNextButtonClicked);
            customBtn.onClick.AddListener(HandleNextButtonClicked);
        }
    }

    private IEnumerator SlideRoutine(
        RectTransform rect,
        CanvasGroup cg,
        Vector2 startPos,
        Vector2 endPos,
        bool fadeIn,
        bool deactivateOnEnd)
    {
        float dur = Mathf.Max(0.05f, _slideDuration);
        float elapsed = 0f;

        if (cg != null)
            cg.alpha = fadeIn ? 0f : 1f;

        while (elapsed < dur)
        {
            if (rect == null) yield break;

            elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float eased = _slideEaseCurve != null ? _slideEaseCurve.Evaluate(u) : Mathf.SmoothStep(0f, 1f, u);

            rect.anchoredPosition = Vector2.LerpUnclamped(startPos, endPos, eased);
            if (cg != null)
                cg.alpha = fadeIn ? u : (1f - u);

            yield return null;
        }

        if (rect != null)
        {
            rect.anchoredPosition = endPos;
            if (cg != null)
                cg.alpha = fadeIn ? 1f : 0f;

            if (deactivateOnEnd)
                rect.gameObject.SetActive(false);
        }
    }

    private void HandleNextButtonClicked()
    {
        _onNextClicked?.Invoke();
    }

    private void CreateRuntimeFallbackBubble()
    {
        Canvas parentCanvas = ResolveTargetCanvas();
        if (parentCanvas == null) return;

        GameObject panelObj = new GameObject("Runtime_TutorialBubble", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        panelObj.transform.SetParent(parentCanvas.transform, false);

        RectTransform rect = panelObj.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(680f, 165f);

        Image bg = panelObj.GetComponent<Image>();
        bg.color = new Color(0.11f, 0.17f, 0.15f, 0.94f);

        GameObject textObj = new GameObject("BodyText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(panelObj.transform, false);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(28f, 20f);
        textRect.offsetMax = new Vector2(-28f, -20f);

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        tmp.fontSize = 22f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.MidlineLeft;
        tmp.textWrappingMode = TextWrappingModes.Normal;

        _bubbleRoot = rect;
        _canvasGroup = panelObj.GetComponent<CanvasGroup>();
        _bodyText = tmp;
    }
}