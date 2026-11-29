#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically applies recommended AudioImporter settings for newly added audio files under
/// Assets/_Project/Audio/ and keeps AudioLibrary.asset synced with new/revised SFX & BGM clips.
/// </summary>
[InitializeOnLoad]
public sealed class AudioLibrarySyncUtility : AssetPostprocessor
{
    private const string AudioRoot = "Assets/_Project/Audio";
    private const string BgmRoot = "Assets/_Project/Audio/BGM";
    private const string SfxRoot = "Assets/_Project/Audio/SFX";
    private const string DefaultLibraryPath = "Assets/_Project/ScriptableObjects/Audio/AudioLibrary.asset";

    private static bool _syncQueued;

    static AudioLibrarySyncUtility()
    {
        QueueAutoSync();
    }

    private void OnPreprocessAudio()
    {
        if (!assetImporter.importSettingsMissing) return;
        string normalized = assetPath.Replace('\\', '/');
        if (!normalized.StartsWith(AudioRoot + "/", StringComparison.OrdinalIgnoreCase)) return;

        AudioImporter importer = assetImporter as AudioImporter;
        if (importer == null) return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;

        if (normalized.StartsWith(BgmRoot + "/", StringComparison.OrdinalIgnoreCase))
        {
            importer.forceToMono = false;
            importer.loadInBackground = true;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.70f;
            importer.defaultSampleSettings = settings;
            return;
        }

        if (normalized.StartsWith(SfxRoot + "/", StringComparison.OrdinalIgnoreCase))
        {
            bool isWorld3DSfx =
                normalized.Contains("/03_Island/") ||
                normalized.Contains("/04_Trees/") ||
                normalized.Contains("/05_Spirits/") ||
                normalized.Contains("/06_Enemies/") ||
                (normalized.Contains("/07_Items/") &&
                 !normalized.Contains("SFX_Item_Haste") &&
                 !normalized.Contains("SFX_Item_Power"));

            importer.forceToMono = isWorld3DSfx;
            importer.loadInBackground = false;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
        }
    }

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (TouchesAudioFolder(importedAssets) || TouchesAudioFolder(deletedAssets) || TouchesAudioFolder(movedAssets))
        {
            QueueAutoSync();
        }
    }

    private static bool TouchesAudioFolder(string[] paths)
    {
        if (paths == null) return false;
        for (int i = 0; i < paths.Length; i++)
        {
            if (paths[i] != null && paths[i].Replace('\\', '/').StartsWith(AudioRoot + "/", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static void QueueAutoSync()
    {
        if (_syncQueued) return;
        _syncQueued = true;
        EditorApplication.delayCall += RunDeferredAutoSync;
    }

    private static void RunDeferredAutoSync()
    {
        _syncQueued = false;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isUpdating) return;
        SyncAudioLibrary(forceOverwriteNonEmpty: false, logWhenUnchanged: false);
    }

    [MenuItem("Tools/Audio/Sync AudioLibrary From Assets")]
    public static void SyncFromMenu()
    {
        SyncAudioLibrary(forceOverwriteNonEmpty: true, logWhenUnchanged: true);
    }

    public static void SyncAudioLibrary(bool forceOverwriteNonEmpty, bool logWhenUnchanged)
    {
        AudioLibrary library = LoadAudioLibrary();
        if (library == null)
        {
            if (logWhenUnchanged)
                Debug.LogWarning($"[AudioLibrarySync] AudioLibrary asset not found at '{DefaultLibraryPath}'.");
            return;
        }

        bool dirty = false;

        // 1. BGM & Ambience
        dirty |= SyncSingleClip(ref library.menuBgm, BgmRoot, "BGM_MainMenu", forceOverwriteNonEmpty);
        dirty |= SyncSingleClip(ref library.dayBgm, BgmRoot, "BGM_Day", forceOverwriteNonEmpty);
        dirty |= SyncSingleClip(ref library.nightBgm, BgmRoot, "BGM_Night", forceOverwriteNonEmpty);
        dirty |= SyncSingleClip(ref library.islandAmbienceLoop, BgmRoot, "AMB_IslandLoop", forceOverwriteNonEmpty);

        // 2. Phase / Wave Countdown / Victory & Lose
        dirty |= SyncCue(library.nightCountdownTick, SfxRoot + "/02_Phase", "SFX_Phase_NightCountdownTick_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.nightCountdownUrgent, SfxRoot + "/02_Phase", "SFX_Phase_NightCountdownUrgent_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.resultVictory, SfxRoot + "/02_Phase", "SFX_Result_Victory_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.resultLose, SfxRoot + "/02_Phase", "SFX_Result_Lose_", forceOverwriteNonEmpty);

        // 3. Island Grid Spawn & Revised Cleaning Tick
        dirty |= SyncCue(library.introTileRise, SfxRoot + "/03_Island", "SFX_Island_TileRise_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.blockCleaningTick, SfxRoot + "/03_Island", "SFX_Island_BlockCleaningTick_", forceOverwriteNonEmpty);

        // 4. Revised Spirit Hover / Float Movement
        dirty |= SyncCue(library.spiritMoveStep, SfxRoot + "/05_Spirits", "SFX_Spirit_MoveStep_", forceOverwriteNonEmpty);

        // 5. Consumable Items (Bag / Prep Shop)
        dirty |= SyncCue(library.itemFreeze, SfxRoot + "/07_Items", "SFX_Item_Freeze_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.itemBomb, SfxRoot + "/07_Items", "SFX_Item_Bomb_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.itemInstantGrowth, SfxRoot + "/07_Items", "SFX_Item_InstantGrowth_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.itemTreeShield, SfxRoot + "/07_Items", "SFX_Item_TreeShield_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.itemHaste, SfxRoot + "/07_Items", "SFX_Item_Haste_", forceOverwriteNonEmpty);
        dirty |= SyncCue(library.itemPower, SfxRoot + "/07_Items", "SFX_Item_Power_", forceOverwriteNonEmpty);

        if (dirty)
        {
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log("[AudioLibrarySync] Synced new/revised SFX & BGM clips into AudioLibrary.asset.", library);
        }
        else if (logWhenUnchanged)
        {
            Debug.Log("[AudioLibrarySync] AudioLibrary.asset is already up to date.", library);
        }
    }

    private static AudioLibrary LoadAudioLibrary()
    {
        AudioLibrary library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(DefaultLibraryPath);
        if (library != null) return library;

        string[] guids = AssetDatabase.FindAssets("t:AudioLibrary");
        if (guids != null && guids.Length > 0)
            return AssetDatabase.LoadAssetAtPath<AudioLibrary>(AssetDatabase.GUIDToAssetPath(guids[0]));

        return null;
    }

    private static bool SyncSingleClip(ref AudioClip field, string folder, string namePrefix, bool force)
    {
        if (!force && field != null) return false;
        List<AudioClip> clips = FindClipsByPrefix(folder, namePrefix);
        if (clips.Count == 0 || field == clips[0]) return false;
        field = clips[0];
        return true;
    }

    private static bool SyncCue(SoundCue cue, string folder, string namePrefix, bool force)
    {
        if (cue == null) return false;
        List<AudioClip> found = FindClipsByPrefix(folder, namePrefix);
        if (found.Count == 0) return false;

        bool needsUpdate = force || cue.clips == null || cue.clips.Length != found.Count;
        if (!needsUpdate)
        {
            for (int i = 0; i < found.Count; i++)
            {
                if (cue.clips[i] != found[i])
                {
                    needsUpdate = true;
                    break;
                }
            }
        }

        if (!needsUpdate) return false;
        cue.clips = found.ToArray();
        return true;
    }

    private static List<AudioClip> FindClipsByPrefix(string folder, string namePrefix)
    {
        var results = new List<AudioClip>();
        if (!AssetDatabase.IsValidFolder(folder)) return results;

        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { folder });
        var matchedPaths = new List<string>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string fileName = Path.GetFileNameWithoutExtension(path);
            if (fileName.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
                matchedPaths.Add(path);
        }

        matchedPaths.Sort(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < matchedPaths.Count; i++)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(matchedPaths[i]);
            if (clip != null) results.Add(clip);
        }

        return results;
    }
}
#endif
