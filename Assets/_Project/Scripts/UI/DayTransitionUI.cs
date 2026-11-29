using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

// Put the host outside the hidden panel. Keep label and numbers outside layout-driven motion.
public sealed class DayTransitionUI : MonoBehaviour
{
    [SerializeField] private PhaseManager _phases;
    [SerializeField] private CanvasGroup _panel;
    [SerializeField] private TMP_Text _dayLabel;
    [SerializeField] private TMP_Text _oldNumber;
    [SerializeField] private TMP_Text _newNumber;
    [Header("Unscaled announcement timing (seconds)")]
    [SerializeField, Min(0.01f)] private float _fadeInDuration = 0.25f;
    [SerializeField, Min(0f)] private float _beforeRollHold = 0.4f;
    [SerializeField, Min(0.01f)] private float _rollDuration = 0.5f;
    [SerializeField, Min(0f)] private float _afterRollHold = 0.7f;
    [SerializeField, Min(0.01f)] private float _fadeOutDuration = 0.3f;
    [SerializeField, Min(0.01f)] private float _slideDistance = 70f;
    private Sequence _sequence;
    private RectTransform _cachedOld;
    private RectTransform _cachedNew;
    private Vector2 _oldAnchor;
    private Vector2 _newAnchor;
    private int _generation;

    private void OnEnable() { if (_phases != null) _phases.ResumeDayTransition(); }
    private void Start()
    {
        if (!IsConfiguredFor(_phases))
            Debug.LogError("DayTransitionUI needs a separate panel/CanvasGroup, three distinct enabled TMP labels and finite positive fade/roll/distance settings. Configure, then re-enable or resume from PhaseManager.", this);
        if (_phases != null && _phases.CurrentPhase == PhaseType.DayTransition) _phases.ResumeDayTransition();
        else Cancel();
    }
    private void OnDisable()
    {
        bool interrupted = _sequence != null;
        Cancel();
        if (interrupted && _phases != null && _phases.CurrentPhase == PhaseType.DayTransition)
            Debug.LogError("Day announcement interrupted. The phase remains paused; re-enable this host or use PhaseManager.ResumeDayTransition after fixing the panel. No day is skipped.", this);
    }

    public bool IsConfiguredFor(PhaseManager phases)
    {
        if (!isActiveAndEnabled || phases == null || _phases != phases || _panel == null
            || _panel.gameObject == gameObject || transform.IsChildOf(_panel.transform)
            || _panel.transform.parent == null || !_panel.transform.parent.gameObject.activeInHierarchy) return false;
        if (!ValidText(_dayLabel) || !ValidText(_oldNumber) || !ValidText(_newNumber)
            || _dayLabel == _oldNumber || _dayLabel == _newNumber || _oldNumber == _newNumber) return false;
        // Moving either number must not move the stationary label or the other number.
        if (_dayLabel.transform.IsChildOf(_oldNumber.transform) || _dayLabel.transform.IsChildOf(_newNumber.transform)
            || _oldNumber.transform.IsChildOf(_newNumber.transform) || _newNumber.transform.IsChildOf(_oldNumber.transform)) return false;
        return Positive(_fadeInDuration) && NonNegative(_beforeRollHold) && Positive(_rollDuration)
            && NonNegative(_afterRollHold) && Positive(_fadeOutDuration) && Positive(_slideDistance)
            && Finite(_oldNumber.rectTransform.anchoredPosition.y - _slideDistance)
            && Finite(_newNumber.rectTransform.anchoredPosition.y + _slideDistance)
            && Finite(_fadeInDuration + _beforeRollHold + _rollDuration + _afterRollHold + _fadeOutDuration);
    }

    private bool ValidText(TMP_Text text)
    {
        if (text == null || !text.enabled || !text.transform.IsChildOf(_panel.transform)) return false;
        for (Transform node = text.transform; node != _panel.transform; node = node.parent)
            if (!node.gameObject.activeSelf) return false;
        Vector2 position = text.rectTransform.anchoredPosition;
        return Finite(position.x) && Finite(position.y);
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool Positive(float value) => Finite(value) && value > 0f;
    private static bool NonNegative(float value) => Finite(value) && value >= 0f;

    public void Play(PhaseManager phases, int oldDay, int nextDay, Action completed)
    {
        if (_sequence != null || !IsConfiguredFor(phases)) return;
        CacheAnchors();
        ResetNumbers();
        _dayLabel.text = "Day";
        _dayLabel.alpha = 1f;
        _oldNumber.text = oldDay.ToString();
        _newNumber.text = nextDay.ToString();
        _newNumber.rectTransform.anchoredPosition = _newAnchor + Vector2.up * _slideDistance;
        _oldNumber.alpha = 1f;
        _newNumber.alpha = 0f;
        _panel.alpha = 0f;
        _panel.interactable = false;
        _panel.blocksRaycasts = false;
        _dayLabel.raycastTarget = _oldNumber.raycastTarget = _newNumber.raycastTarget = false;
        int generation = ++_generation;
        _panel.gameObject.SetActive(true);
        _sequence = DOTween.Sequence().SetUpdate(true);
        _sequence.Append(_panel.DOFade(1f, _fadeInDuration))
            .AppendInterval(_beforeRollHold)
            .Append(_oldNumber.rectTransform.DOAnchorPos(_oldAnchor + Vector2.down * _slideDistance, _rollDuration).SetEase(Ease.InOutCubic))
            .Join(_oldNumber.DOFade(0f, _rollDuration))
            .Join(_newNumber.rectTransform.DOAnchorPos(_newAnchor, _rollDuration).SetEase(Ease.InOutCubic))
            .Join(_newNumber.DOFade(1f, _rollDuration))
            .AppendInterval(_afterRollHold)
            .Append(_panel.DOFade(0f, _fadeOutDuration))
            .OnUpdate(() =>
            {
                if (_panel != null && _panel.gameObject.activeInHierarchy) return;
                Cancel();
                Debug.LogError("Day announcement panel was hidden externally. Restore it and use PhaseManager.ResumeDayTransition; the day has not started.", this);
            })
            .OnComplete(() =>
            {
                if (generation != _generation) return;
                _sequence = null;
                Hide();
                completed?.Invoke();
            })
            .OnKill(() =>
            {
                if (generation != _generation || _sequence == null) return;
                ++_generation;
                _sequence = null;
                Hide();
                Debug.LogError("Day announcement tween was killed. Use PhaseManager.ResumeDayTransition to replay it; the day has not started.", this);
            });
    }

    private void CacheAnchors()
    {
        if (_cachedOld != _oldNumber.rectTransform)
        {
            _cachedOld = _oldNumber.rectTransform;
            _oldAnchor = _cachedOld.anchoredPosition;
        }
        if (_cachedNew != _newNumber.rectTransform)
        {
            _cachedNew = _newNumber.rectTransform;
            _newAnchor = _cachedNew.anchoredPosition;
        }
    }
    private void ResetNumbers()
    {
        if (_cachedOld != null) _cachedOld.anchoredPosition = _oldAnchor;
        if (_cachedNew != null) _cachedNew.anchoredPosition = _newAnchor;
        if (_oldNumber != null) _oldNumber.alpha = 1f;
        if (_newNumber != null) _newNumber.alpha = 1f;
    }
    private void Hide()
    {
        ResetNumbers();
        if (_panel == null || _panel.gameObject == gameObject || transform.IsChildOf(_panel.transform)) return;
        _panel.alpha = 0f;
        _panel.interactable = _panel.blocksRaycasts = false;
        _panel.gameObject.SetActive(false);
    }
    public void Cancel()
    {
        ++_generation;
        _sequence?.Kill();
        _sequence = null;
        Hide();
    }
}
