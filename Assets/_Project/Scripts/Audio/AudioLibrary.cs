using UnityEngine;

[CreateAssetMenu(fileName = "AudioLibrary", menuName = "Game/Audio Library")]
public class AudioLibrary : ScriptableObject
{
    [Header("1. BGM - Menu & Gameplay")]
    public AudioClip menuBgm;
    [Range(0f, 1f)] public float menuBgmVolume = 0.32f;

    public AudioClip dayBgm;
    [Range(0f, 1f)] public float dayBgmVolume = 0.28f;

    public AudioClip nightBgm;
    [Range(0f, 1f)] public float nightBgmVolume = 0.32f;

    [Tooltip("Opsional: Suara ombak laut & angin pulau yang diputar pelan selama gameplay.")]
    public AudioClip islandAmbienceLoop;
    [Range(0f, 1f)] public float islandAmbienceVolume = 0.36f;

    [Header("2. SFX - UI & Menu")]
    public SoundCue uiButtonHover = new SoundCue { volume = 0.55f, pitchRange = new Vector2(0.98f, 1.04f), cooldown = 0.04f };
    public SoundCue uiButtonClick = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.96f, 1.04f) };
    public SoundCue uiStartGame = new SoundCue { volume = 0.95f, pitchRange = new Vector2(1f, 1f) };
    public SoundCue uiPopupOpen = new SoundCue { volume = 0.8f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue uiPopupClose = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue uiLevelNodeSelect = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.95f, 1.05f) };
    public SoundCue uiSliderTick = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.98f, 1.05f), cooldown = 0.08f };
    public SoundCue uiActionBlocked = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.95f, 1.02f), cooldown = 0.12f };

    [Header("3. SFX - Fase Siang, Malam & Wave")]
    public SoundCue phaseDayStart = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue phaseNightStart = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue nightCleared = new SoundCue { volume = 0.90f, pitchRange = new Vector2(1f, 1f) };
    [Tooltip("Suara tick hitung mundur alternatif/fallback menjelang Wave Night.")]
    public SoundCue nightCountdownTick = new SoundCue { volume = 0.72f, pitchRange = new Vector2(0.98f, 1.03f), cooldown = 0.15f };
    [Tooltip("Suara hitung mundur utama untuk 5 detik terakhir sebelum Wave Night (detik 5..1).")]
    public SoundCue nightCountdownUrgent = new SoundCue { volume = 0.85f, pitchRange = new Vector2(1.0f, 1.04f), cooldown = 0.15f };
    [Tooltip("Fanfare kemenangan saat pemain menyelesaikan seluruh malam.")]
    public SoundCue resultVictory = new SoundCue { volume = 0.95f, pitchRange = new Vector2(1f, 1f) };
    [Tooltip("Jingle kekalahan saat semua pohon tumbang.")]
    public SoundCue resultLose = new SoundCue { volume = 0.92f, pitchRange = new Vector2(1f, 1f) };

    [Header("4. SFX - Grid Island & Pembersihan Blok")]
    public SoundCue tileHover = new SoundCue { volume = 0.45f, pitchRange = new Vector2(0.95f, 1.08f), cooldown = 0.06f };
    public SoundCue tileCommandClick = new SoundCue { volume = 0.80f, pitchRange = new Vector2(0.94f, 1.06f), cooldown = 0.05f };
    public SoundCue blockCleaningTick = new SoundCue { volume = 0.55f, pitchRange = new Vector2(0.95f, 1.07f), cooldown = 0.85f };
    public SoundCue dirtyStageCleared = new SoundCue { volume = 0.80f, pitchRange = new Vector2(0.95f, 1.08f), cooldown = 0.08f };
    public SoundCue blockCleaned = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.97f, 1.03f) };

    [Header("5. SFX - Pohon (Pertumbuhan, Elemen, Heal & Pertahanan)")]
    public SoundCue treeClick = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.95f, 1.05f), cooldown = 0.06f };
    public SoundCue treeWorkTick = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.94f, 1.08f), cooldown = 0.65f };
    public SoundCue treeHealTick = new SoundCue { volume = 0.60f, pitchRange = new Vector2(0.96f, 1.06f), cooldown = 0.65f };
    public SoundCue treeStageUp = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.98f, 1.03f) };
    public SoundCue treeElementFire = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue treeElementWater = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue treeElementLightning = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.98f, 1.02f) };
    public SoundCue treeHitByEnemy = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.90f, 1.10f), cooldown = 0.16f };
    public SoundCue treeStageDown = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.96f, 1.02f) };
    public SoundCue treeTurretFire = new SoundCue { volume = 0.70f, pitchRange = new Vector2(0.94f, 1.06f), cooldown = 0.12f };
    public SoundCue treeTurretWater = new SoundCue { volume = 0.70f, pitchRange = new Vector2(0.94f, 1.06f), cooldown = 0.12f };
    public SoundCue treeTurretLightning = new SoundCue { volume = 0.70f, pitchRange = new Vector2(0.94f, 1.06f), cooldown = 0.12f };
    public SoundCue treeDowngradeShot = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.97f, 1.03f) };

    [Header("6. SFX - Spirit (Seleksi, Perintah, Gerak & Serangan)")]
    public SoundCue spiritSelect = new SoundCue { volume = 0.80f, pitchRange = new Vector2(0.96f, 1.06f), cooldown = 0.06f };
    public SoundCue spiritDeselect = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.96f, 1.02f), cooldown = 0.06f };
    public SoundCue spiritCommandMove = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.95f, 1.06f), cooldown = 0.08f };
    public SoundCue spiritCommandAttack = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.96f, 1.04f), cooldown = 0.08f };
    [Tooltip("Suara melayang/hover lembut saat Spirit bergerak di udara (bukan langkah kaki).")]
    public SoundCue spiritMoveStep = new SoundCue { volume = 0.24f, pitchRange = new Vector2(0.94f, 1.08f), cooldown = 0.55f };
    public SoundCue spiritAttackFire = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.94f, 1.08f), cooldown = 0.08f };
    public SoundCue spiritAttackWater = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.94f, 1.08f), cooldown = 0.08f };
    public SoundCue spiritAttackLightning = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.94f, 1.08f), cooldown = 0.08f };
    public SoundCue spiritSpecialAttack = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.97f, 1.03f), cooldown = 0.10f };
    public SoundCue spiritProjectileHit = new SoundCue { volume = 0.70f, pitchRange = new Vector2(0.92f, 1.10f), cooldown = 0.08f };

    [Header("7. SFX - Enemy (Spawn, Gerak, Serangan, Hit & Kematian)")]
    public SoundCue enemyHover = new SoundCue { volume = 0.40f, pitchRange = new Vector2(0.96f, 1.06f), cooldown = 0.08f };
    public SoundCue enemySpawnWater = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.92f, 1.08f), cooldown = 0.18f };
    public SoundCue enemySpawnAir = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.92f, 1.08f), cooldown = 0.18f };
    public SoundCue enemyIslandJump = new SoundCue { volume = 0.80f, pitchRange = new Vector2(0.94f, 1.06f), cooldown = 0.15f };
    public SoundCue enemyWormEmerge = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.93f, 1.05f), cooldown = 0.20f };
    public SoundCue enemyWormSubmerge = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.93f, 1.05f), cooldown = 0.20f };
    public SoundCue enemyAttackMelee = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.92f, 1.08f), cooldown = 0.12f };
    public SoundCue enemyAttackRanged = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.94f, 1.08f), cooldown = 0.12f };
    public SoundCue enemyProjectileHit = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.92f, 1.08f), cooldown = 0.12f };
    public SoundCue enemyHit = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.90f, 1.12f), cooldown = 0.14f };
    public SoundCue enemyDeath = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.92f, 1.06f), cooldown = 0.10f };

    [Header("8. SFX - Intro Sequence & Kemunculan Objek")]
    [Tooltip("Suara embusan angin/awan saat 6 objek cloud menyingkir dari depan kamera.")]
    public SoundCue introCloudParting = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.97f, 1.03f) };
    [Tooltip("Suara transisi halus saat kamera melakukan zoom-in menuju permukaan laut.")]
    public SoundCue introCameraZoomIn = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.98f, 1.02f) };
    [Tooltip("Suara gelombang tiap baris tile pulau naik dari bawah air laut.")]
    public SoundCue introTileRise = new SoundCue { volume = 0.55f, pitchRange = new Vector2(0.92f, 1.12f), cooldown = 0.055f };
    [Tooltip("Suara tiap lapisan dirty stage jatuh bertahap ke atas grid block.")]
    public SoundCue introDirtyStageDrop = new SoundCue { volume = 0.65f, pitchRange = new Vector2(0.92f, 1.08f), cooldown = 0.07f };
    [Tooltip("Suara pop-up saat rumput, bunga, dan batu tumbuh di atas blok bersih.")]
    public SoundCue groundDetailPop = new SoundCue { volume = 0.50f, pitchRange = new Vector2(0.94f, 1.14f), cooldown = 0.07f };
    [Tooltip("Suara pop-up saat tunas/pohon muncul di atas blok bersih.")]
    public SoundCue treeRevealPop = new SoundCue { volume = 0.75f, pitchRange = new Vector2(0.95f, 1.06f), cooldown = 0.10f };
    [Tooltip("Suara umum saat Spirit muncul di blok spawn (dipakai jika slot per-elemen di bawah kosong).")]
    public SoundCue spiritSpawn = new SoundCue { volume = 0.85f, pitchRange = new Vector2(0.96f, 1.06f), cooldown = 0.08f };
    [Tooltip("Opsional: Suara khusus saat Spirit Fire muncul.")]
    public SoundCue spiritSpawnFire = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.98f, 1.03f), cooldown = 0.05f };
    [Tooltip("Opsional: Suara khusus saat Spirit Water muncul.")]
    public SoundCue spiritSpawnWater = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.98f, 1.03f), cooldown = 0.05f };
    [Tooltip("Opsional: Suara khusus saat Spirit Lightning muncul.")]
    public SoundCue spiritSpawnLightning = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.98f, 1.03f), cooldown = 0.05f };

    [Header("9. SFX - Item Consumable (Bag / Prep Shop)")]
    [Tooltip("SFX saat item Area Freeze digunakan untuk membekukan musuh.")]
    public SoundCue itemFreeze = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.96f, 1.05f) };
    [Tooltip("SFX saat item Area Bomb meledak mengenai musuh.")]
    public SoundCue itemBomb = new SoundCue { volume = 0.95f, pitchRange = new Vector2(0.94f, 1.05f) };
    [Tooltip("SFX saat item Instant Growth menumbuhkan pohon secara instan.")]
    public SoundCue itemInstantGrowth = new SoundCue { volume = 0.92f, pitchRange = new Vector2(0.97f, 1.04f) };
    [Tooltip("SFX saat item Tree Shield melindungi pohon di area target.")]
    public SoundCue itemTreeShield = new SoundCue { volume = 0.90f, pitchRange = new Vector2(0.97f, 1.04f) };
    [Tooltip("SFX saat item Team Haste mempercepat seluruh Spirit.")]
    public SoundCue itemHaste = new SoundCue { volume = 0.88f, pitchRange = new Vector2(0.98f, 1.05f) };
    [Tooltip("SFX saat item Team Power / Empowerment meningkatkan serangan seluruh Spirit.")]
    public SoundCue itemPower = new SoundCue { volume = 0.92f, pitchRange = new Vector2(0.98f, 1.04f) };
}