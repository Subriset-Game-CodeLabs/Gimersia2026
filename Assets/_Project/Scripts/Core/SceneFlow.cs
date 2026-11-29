using UnityEngine;
using UnityEngine.SceneManagement;

// One place for every scene change, so time scale and scene names never drift apart.
public static class SceneFlow
{
    public const string MainMenuScene = "MainMenu";
    public const string LevelSelectionScene = "LevelSelection";
    public const string PreparationShopScene = "PreparationShop";
    public static bool IsLoading { get; private set; }
    public static bool IsGameplayLoading { get; private set; }
    private static int _gameplayReleasedFrame = -1;
    public static bool GameplayTransitionBlocksInput => IsGameplayLoading || Time.frameCount <= _gameplayReleasedFrame;
    public static event System.Action OnLoadingChanged;
    private static bool _openLevelSelectionOnArrival;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLoading()
    {
        IsLoading = false;
        IsGameplayLoading = false;
        _gameplayReleasedFrame = -1;
        OnLoadingChanged = null;
        _openLevelSelectionOnArrival = false;
    }
    // TODO: point this at the final gameplay scene once it replaces the playground.
    public const string GameplayScene = "Hakim_playground";

    public static void LoadMainMenu() => Load(MainMenuScene);
    public static void LoadLevelSelection() => Load(MainMenuScene, openLevelSelection: true);

    // A one-shot destination within MainMenu, not a persistent scene-object reference.
    public static bool ConsumeLevelSelectionRequest()
    {
        bool requested = _openLevelSelectionOnArrival;
        _openLevelSelectionOnArrival = false;
        return requested;
    }

    public static void Load(string sceneName) => Load(sceneName, openLevelSelection: false);

    // Gameplay entry only. Menus, result Back and Retry keep their existing routing.
    public static void LoadGameplay(string sceneName, LoadingScreen loadingScreenPrefab)
    {
        if (IsLoading) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneFlow] Gameplay scene '{sceneName}' is not in the active Build Profile.");
            return;
        }
        if (loadingScreenPrefab == null)
        {
            Debug.LogError("[SceneFlow] Assign the LoadingScreen prefab before entering gameplay.");
            return;
        }
        if (!loadingScreenPrefab.TryValidate(out string error))
        {
            Debug.LogError("[SceneFlow] LoadingScreen prefab: " + error);
            return;
        }
        if (!ShopRuntime.TryCheckpoint()) return;

        float previousTimeScale = Time.timeScale;
        bool completed = false;
        LoadingScreen instance = null;
        System.Action<bool> finish = succeeded =>
        {
            if (completed) return;
            completed = true;
            IsGameplayLoading = false;
            IsLoading = false;
            _gameplayReleasedFrame = Time.frameCount;
            Time.timeScale = succeeded ? 1f : previousTimeScale;
            OnLoadingChanged?.Invoke();
        };
        IsLoading = true;
        IsGameplayLoading = true;
        _openLevelSelectionOnArrival = false;
        try
        {
            Time.timeScale = 1f;
            OnLoadingChanged?.Invoke();
            instance = Object.Instantiate(loadingScreenPrefab);
            if (!instance.Begin(sceneName, finish))
            {
                finish(false);
                Object.Destroy(instance.gameObject);
            }
        }
        catch (System.Exception exception)
        {
            if (instance != null) Object.Destroy(instance.gameObject);
            finish(false);
            Debug.LogError("Gameplay loading transition failed: " + exception.Message);
        }
    }

    private static void Load(string sceneName, bool openLevelSelection)
    {
        if (IsLoading) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneFlow] Scene '{sceneName}' is not in the Build Profile scene list. " +
                           "Add the scene to the active Build Profile scene list.");
            return;
        }

        if (!ShopRuntime.TryCheckpoint()) return;
        _openLevelSelectionOnArrival = openLevelSelection;
        BeginLoad(sceneName, false);
    }

    // AsyncOperation owns the callback; no scene-host coroutine is destroyed mid-load.
    private static void BeginLoad(string sceneName, bool editorPath)
    {
        float previousTimeScale = Time.timeScale;
        IsLoading = true;
        try
        {
            Time.timeScale = 1f;
            AsyncOperation operation;
#if UNITY_EDITOR
            if (editorPath)
                operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    sceneName, new LoadSceneParameters(LoadSceneMode.Single));
            else
#endif
                operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null) throw new System.InvalidOperationException("Scene load did not start.");
            operation.completed += _ => { IsLoading = false; OnLoadingChanged?.Invoke(); };
            OnLoadingChanged?.Invoke();
        }
        catch (System.Exception exception)
        {
            IsLoading = false;
            _openLevelSelectionOnArrival = false;
            Time.timeScale = previousTimeScale;
            Debug.LogError("Scene load failed: " + exception.Message);
            OnLoadingChanged?.Invoke();
        }
    }

    // Restart the level that is playing now, from scratch.
    public static void RestartCurrent()
    {
        if (IsLoading || !ShopRuntime.TryCheckpoint()) return;
        Scene scene = SceneManager.GetActiveScene();

#if UNITY_EDITOR
        // Lets a dev scene that is not in the build list restart in Play mode too.
        if (scene.buildIndex < 0)
        {
            BeginLoad(scene.path, true);
            return;
        }
#endif
        BeginLoad(scene.path, false);
    }

    public static void Quit()
    {
        if (IsLoading || !ShopRuntime.TryCheckpoint()) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }
}
