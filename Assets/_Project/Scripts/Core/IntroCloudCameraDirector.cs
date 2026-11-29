using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

[RequireComponent(typeof(Camera))]
[RequireComponent(typeof(IsometricCameraRig))]
public class IntroCloudCameraDirector : MonoBehaviour
{
    public enum ZoomTriggerMode
    {
        Seconds,
        Frames
    }

    [Serializable]
    public struct CloudAnimationEntry
    {
        [Tooltip("3D Object awan di dalam scene yang menutupi kamera.")]
        public GameObject cloudObject;
        [Tooltip("AnimationClip gerakan awan menyingkir dari kamera.")]
        public AnimationClip clip;
    }

    [Header("Master Switch")]
    [SerializeField] private bool _playOpeningSequence = true;

    [Header("1. 3D Clouds Parting (6 Cloud Objects & Clips)")]
    [SerializeField] private CloudAnimationEntry[] _clouds = new CloudAnimationEntry[6];
    [Tooltip("Otomatis menonaktifkan objek awan setelah animasinya selesai agar hemat performa.")]
    [SerializeField] private bool _deactivateCloudsWhenFinished = true;
    [Tooltip("Opsional: Parent container ke-6 awan jika ingin seluruh grup ikut dinonaktifkan setelah selesai.")]
    [SerializeField] private GameObject _cloudsContainer;

    [Header("2. Orthographic Camera Zoom-In Trigger")]
    [Tooltip("Pilih apakah waktu mulai zoom-in dihitung berdasarkan Detik atau Nomor Frame animasi awan.")]
    [SerializeField] private ZoomTriggerMode _zoomTriggerMode = ZoomTriggerMode.Frames;
    [Tooltip("Dipakai jika Zoom Trigger Mode = Seconds. Waktu (detik) sejak animasi awan mulai diputar.")]
    [SerializeField, Min(0f)] private float _zoomStartSeconds = 0.45f;
    [Tooltip("Dipakai jika Zoom Trigger Mode = Frames. Nomor frame animasi awan saat kamera mulai zoom-in.")]
    [SerializeField, Min(0)] private int _zoomStartFrame = 25;
    [Tooltip("FPS referensi jika AnimationClip tidak memiliki data frameRate (default 60 FPS).")]
    [SerializeField, Min(1f)] private float _fallbackClipFrameRate = 60f;

    [Header("3. Orthographic Camera Zoom-In Settings")]
    [Tooltip("Nilai Projection Size awal kamera sebelum zoom-in (harus lebih besar dari size normal 13.56344).")]
    [SerializeField, Min(1f)] private float _startOrthoSize = 19.5f;
    [Tooltip("Gunakan otomatis ukuran asli dari IsometricCameraRig (13.56344). Matikan hanya jika ingin target manual.")]
    [SerializeField] private bool _useFramedOrthoSizeAsTarget = true;
    [SerializeField, Min(1f)] private float _customTargetOrthoSize = 13.56344f;
    [Tooltip("Durasi animasi kamera zoom-in dari Start Ortho Size menuju ukuran aslinya.")]
    [SerializeField, Min(0.1f)] private float _zoomInDuration = 1.35f;
    [Tooltip("Tambahan ketinggian kamera saat awal di balik awan agar terasa turun perlahan menuju laut.")]
    [SerializeField, Min(0f)] private float _startCraneHeightOffset = 1.6f;
    [SerializeField] private AnimationCurve _zoomEaseCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("4. Jeda Sebelum Island Grid Spawn")]
    [Tooltip("Jeda waktu (detik) setelah kamera selesai zoom-in sebelum 144 tile pulau mulai naik.")]
    [SerializeField, Min(0f)] private float _postZoomDelaySeconds = 0.65f;

    [Header("5. Optional Gameplay HUD Fade-In")]
    [Tooltip("Opsional: Masukkan Canvas HUD gameplay agar tersembunyi selama intro dan fade-in saat Spirit muncul.")]
    [SerializeField] private Canvas[] _gameplayHudCanvases;
    [SerializeField, Min(0.1f)] private float _hudFadeInDuration = 0.45f;

    private CanvasGroup[] _resolvedHudGroups;
    private Camera _camera;
    private IsometricCameraRig _cameraRig;
    private PlayableGraph _cloudGraph;
    private bool _hasCloudGraph;
    private float _maxCloudDuration;
    private float _detectedClipFrameRate;
    private bool _hudRevealed;

    public bool IsOpeningFinished { get; private set; }

    private void Awake()
    {
        _camera = GetComponent<Camera>();
        _cameraRig = GetComponent<IsometricCameraRig>();

        if (_gameplayHudCanvases != null && _gameplayHudCanvases.Length > 0)
        {
            _resolvedHudGroups = new CanvasGroup[_gameplayHudCanvases.Length];
            for (int i = 0; i < _gameplayHudCanvases.Length; i++)
            {
                Canvas c = _gameplayHudCanvases[i];
                if (c == null) continue;
                CanvasGroup cg = c.GetComponent<CanvasGroup>();
                if (cg == null) cg = c.gameObject.AddComponent<CanvasGroup>();
                _resolvedHudGroups[i] = cg;
            }
        }

        if (_playOpeningSequence)
        {
            SetHudVisibility(0f, interactable: false);
        }
    }

    private IEnumerator Start()
    {
        if (!_playOpeningSequence)
        {
            while (SceneFlow.IsGameplayLoading) yield return null;
            IsOpeningFinished = true;
            SetHudVisibility(1f, interactable: true);
            yield break;
        }

        _cameraRig.EnsureFramed();
        float targetSize = _useFramedOrthoSizeAsTarget ? _cameraRig.FramedOrthoSize : _customTargetOrthoSize;
        Vector3 targetPos = _cameraRig.FramedPosition;

        // Posisikan kamera dalam kondisi zoomed-out pada frame pertama sebelum rendering dimulai
        _camera.orthographicSize = Mathf.Max(_startOrthoSize, targetSize);
        transform.position = targetPos + Vector3.up * _startCraneHeightOffset;

        // Prepare the camera under cover, but do not animate clouds unseen behind the overlay.
        while (SceneFlow.IsGameplayLoading) yield return null;
        SetupCloudPlayableGraph();
        StartCoroutine(RunOpeningSequenceRoutine(targetPos, targetSize));
    }

    private void Update()
    {
        if (!_hudRevealed && _playOpeningSequence && !IslandSpawner.IsIntroTilesRising && !IslandSpawner.IsIntroInProgress)
        {
            _hudRevealed = true;
            StartCoroutine(FadeInHudRoutine());
        }
    }

    private void OnDestroy()
    {
        DestroyCloudGraph();
    }

    private void SetupCloudPlayableGraph()
    {
        _maxCloudDuration = 0f;
        _detectedClipFrameRate = _fallbackClipFrameRate;

        if (_clouds == null || _clouds.Length == 0)
            return;

        if (_cloudsContainer != null && !_cloudsContainer.activeSelf)
            _cloudsContainer.SetActive(true);

        _cloudGraph = PlayableGraph.Create("IntroCloudsGraph");
        _cloudGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        int validOutputs = 0;
        bool foundClipFps = false;

        for (int i = 0; i < _clouds.Length; i++)
        {
            CloudAnimationEntry entry = _clouds[i];
            if (entry.cloudObject == null || entry.clip == null)
                continue;

            if (!entry.cloudObject.activeSelf)
                entry.cloudObject.SetActive(true);

            Animator animator = entry.cloudObject.GetComponent<Animator>();
            if (animator == null)
                animator = entry.cloudObject.AddComponent<Animator>();

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(_cloudGraph, entry.clip);
            clipPlayable.SetApplyFootIK(false);
            clipPlayable.SetApplyPlayableIK(false);
            clipPlayable.SetDuration(entry.clip.length);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_cloudGraph, $"IntroCloud_{i}", animator);
            output.SetSourcePlayable(clipPlayable);

            if (entry.clip.length > _maxCloudDuration)
                _maxCloudDuration = entry.clip.length;

            if (!foundClipFps && entry.clip.frameRate > 0.01f)
            {
                _detectedClipFrameRate = entry.clip.frameRate;
                foundClipFps = true;
            }

            validOutputs++;
        }

        if (validOutputs > 0)
        {
            _hasCloudGraph = true;
            // Evaluasi frame 0 seketika agar posisi awan sudah menutup kamera sejak frame pertama
            _cloudGraph.Evaluate(0f);
            _cloudGraph.Play();
        }
        else
        {
            _cloudGraph.Destroy();
        }
    }

    private IEnumerator RunOpeningSequenceRoutine(Vector3 targetCamPos, float targetOrthoSize)
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayIntroCloudParting();
        }

        float fps = _detectedClipFrameRate > 0.01f ? _detectedClipFrameRate : _fallbackClipFrameRate;
        float zoomTriggerDelay = _zoomTriggerMode == ZoomTriggerMode.Frames
            ? (_zoomStartFrame / fps)
            : _zoomStartSeconds;

        float cloudElapsed = 0f;
        bool cloudsFinished = !_hasCloudGraph || _maxCloudDuration <= 0.001f;
        bool zoomFinished = false;

        StartCoroutine(WaitAndRunCameraZoomRoutine(zoomTriggerDelay, targetCamPos, targetOrthoSize, () => zoomFinished = true));

        while (!cloudsFinished || !zoomFinished)
        {
            if (!cloudsFinished)
            {
                cloudElapsed += Time.deltaTime;
                if (cloudElapsed >= _maxCloudDuration)
                {
                    cloudsFinished = true;
                    FinishAndCleanupClouds();
                }
            }
            yield return null;
        }

        if (_postZoomDelaySeconds > 0f)
        {
            yield return new WaitForSeconds(_postZoomDelaySeconds);
        }

        IsOpeningFinished = true;

        // Tunggu sampai pulau selesai naik lalu tampilkan HUD saat Spirit mulai muncul
        while (IslandSpawner.IsIntroTilesRising)
            yield return null;

        if (!_hudRevealed)
        {
            _hudRevealed = true;
            yield return StartCoroutine(FadeInHudRoutine());
        }
    }

    private IEnumerator WaitAndRunCameraZoomRoutine(float triggerDelay, Vector3 targetCamPos, float targetOrthoSize, Action onComplete)
    {
        if (triggerDelay > 0f)
        {
            yield return new WaitForSeconds(triggerDelay);
        }

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayIntroCameraZoomIn();
            AudioManager.Instance.StartIslandAmbience();
        }

        float startSize = _camera.orthographicSize;
        Vector3 startPos = transform.position;
        float duration = Mathf.Max(0.1f, _zoomInDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / duration);
            float eased = _zoomEaseCurve != null ? _zoomEaseCurve.Evaluate(u) : Mathf.SmoothStep(0f, 1f, u);

            _camera.orthographicSize = Mathf.LerpUnclamped(startSize, targetOrthoSize, eased);
            transform.position = Vector3.LerpUnclamped(startPos, targetCamPos, eased);
            yield return null;
        }

        _camera.orthographicSize = targetOrthoSize;
        transform.position = targetCamPos;
        onComplete?.Invoke();
    }

    private void FinishAndCleanupClouds()
    {
        DestroyCloudGraph();

        if (!_deactivateCloudsWhenFinished)
            return;

        if (_clouds != null)
        {
            for (int i = 0; i < _clouds.Length; i++)
            {
                if (_clouds[i].cloudObject != null)
                    _clouds[i].cloudObject.SetActive(false);
            }
        }

        if (_cloudsContainer != null)
        {
            _cloudsContainer.SetActive(false);
        }
    }

    private void DestroyCloudGraph()
    {
        if (_hasCloudGraph && _cloudGraph.IsValid())
        {
            _cloudGraph.Destroy();
        }
        _hasCloudGraph = false;
    }

    private void SetHudVisibility(float alpha, bool interactable)
    {
        if (_resolvedHudGroups == null) return;

        for (int i = 0; i < _resolvedHudGroups.Length; i++)
        {
            CanvasGroup group = _resolvedHudGroups[i];
            if (group == null) continue;
            group.alpha = alpha;
            group.interactable = interactable;
            group.blocksRaycasts = interactable;
        }
    }

    private IEnumerator FadeInHudRoutine()
    {
        if (_resolvedHudGroups == null || _resolvedHudGroups.Length == 0)
            yield break;

        float dur = Mathf.Max(0.1f, _hudFadeInDuration);
        float elapsed = 0f;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Clamp01(elapsed / dur);
            SetHudVisibility(alpha, interactable: false);
            yield return null;
        }

        SetHudVisibility(1f, interactable: true);
    }
}