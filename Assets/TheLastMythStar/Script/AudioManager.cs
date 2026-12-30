using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pusat kontrol Audio berbasis event untuk The Last Myth Star:
/// - 3 jalur AudioSource terpisah: BGM (dual-deck crossfade), SFX (pitch variance + anti-spam throttle), dan Voice Line
/// - Ditambah jalur khusus activeLoopSfx (misal dengungan aura Reality Marble) dengan fade-in/fade-out halus
/// - Otomatis mendengarkan WaveManager (Normal vs Boss BGM di Wave 5/10/15, Victory, GameOver),
///   SkillManager (castVoiceSfx, castSfx, activeLoopSfx), dan PlayerAutoAttack (arrowShootSfx)
/// - Seluruh pemanggilan AudioClip aman terhadap null agar game tetap mulus bila klip belum diisi di Inspector.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("System References (Auto-Resolved Jika Kosong)")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private PlayerAutoAttack playerAutoAttack;

    [Header("Audio Sources (Auto-Created Jika Kosong)")]
    [SerializeField] private AudioSource bgmSource;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioSource skillLoopSource;

    [Header("Volume Controls")]
    [Range(0f, 1f)] [SerializeField] private float bgmVolume = 0.65f;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;
    [Range(0f, 1f)] [SerializeField] private float voiceVolume = 1.0f;

    [Header("BGM Clips & Crossfade")]
    [SerializeField] private AudioClip normalBgm;
    [SerializeField] private AudioClip bossBgm;
    [SerializeField] private AudioClip victoryClip;
    [SerializeField] private AudioClip gameOverClip;
    [Tooltip("Daftar nomor wave yang memicu crossfade ke Boss BGM (default: Wave 5, 10, 15).")]
    [SerializeField] private int[] bossWaveNumbers = { 5, 10, 15 };
    [SerializeField, Min(0.1f)] private float bgmCrossfadeDuration = 1.25f;
    [SerializeField, Min(0.1f)] private float endFadeOutDuration = 1.0f;
    [SerializeField] private bool playNormalBgmOnStart = true;

    [Header("Player & Arrow SFX")]
    [Tooltip("SFX saat panah dilepaskan dari busur.")]
    [SerializeField] private AudioClip arrowShootSfx;
    [Tooltip("SFX saat panah normal mengenai musuh.")]
    [SerializeField] private AudioClip arrowHitSfx;
    [Tooltip("SFX tambahan yang lebih tajam/berdenging saat Critical Hit (isCrit == true).")]
    [SerializeField] private AudioClip arrowCritSfx;
    [Tooltip("SFX tambahan saat panah menembus armor/daging (armorPenetration > 0).")]
    [SerializeField] private AudioClip arrowPenetrateSfx;

    [Header("SFX Polish & Anti-Spam Throttle")]
    [Tooltip("Variasi pitch acak (±) untuk SFX agar suara berulang tidak terasa robotik (disarankan 0.05–0.08).")]
    [SerializeField, Range(0f, 0.2f)] private float defaultPitchVariance = 0.065f;
    [SerializeField, Min(1)] private int sfxVoicePoolSize = 6;
    [SerializeField, Min(0f)] private float arrowShootThrottle = 0.045f;
    [SerializeField, Min(0f)] private float arrowHitThrottle = 0.055f;
    [SerializeField, Min(0f)] private float arrowCritThrottle = 0.07f;
    [SerializeField, Min(0f)] private float arrowPenetrateThrottle = 0.07f;
    [SerializeField, Min(0f)] private float enemyWalkThrottle = 0.14f;
    [SerializeField, Min(0f)] private float enemyAttackThrottle = 0.08f;
    [SerializeField, Min(0f)] private float enemyDeathThrottle = 0.06f;

    private AudioSource bgmSecondarySource;
    private AudioSource activeBgmDeck;
    private AudioSource inactiveBgmDeck;
    private AudioClip currentTargetBgmClip;
    private Coroutine bgmTransitionCoroutine;

    private AudioClip currentSkillLoopClip;
    private Coroutine skillLoopFadeCoroutine;

    private readonly List<AudioSource> sfxPool = new List<AudioSource>(8);
    private int sfxPoolCursor;
    private readonly Dictionary<string, float> lastPlayedTimestamps = new Dictionary<string, float>(32);

    public float BgmVolume
    {
        get => bgmVolume;
        set
        {
            bgmVolume = Mathf.Clamp01(value);
            ApplyBgmVolumeLive();
        }
    }

    public float SfxVolume
    {
        get => sfxVolume;
        set
        {
            sfxVolume = Mathf.Clamp01(value);
            if (skillLoopSource != null && skillLoopSource.isPlaying && skillLoopFadeCoroutine == null)
            {
                skillLoopSource.volume = sfxVolume * 0.65f;
            }
        }
    }

    public float VoiceVolume
    {
        get => voiceVolume;
        set
        {
            voiceVolume = Mathf.Clamp01(value);
            if (voiceSource != null)
            {
                voiceSource.volume = voiceVolume;
            }
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveSystemReferences();
        EnsureAudioSources();
    }

    private void OnEnable()
    {
        ResolveSystemReferences();
        SubscribeEvents();
    }

    private void Start()
    {
        if (playNormalBgmOnStart && normalBgm != null && currentTargetBgmClip == null)
        {
            CrossfadeBgm(normalBgm, fadeDuration: 0.75f);
        }
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
        StopAllAudioCoroutines();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void OnValidate()
    {
        bgmVolume = Mathf.Clamp01(bgmVolume);
        sfxVolume = Mathf.Clamp01(sfxVolume);
        voiceVolume = Mathf.Clamp01(voiceVolume);
        ApplyBgmVolumeLive();
        if (voiceSource != null) voiceSource.volume = voiceVolume;
    }

    #region Setup & Event Wiring

    private void ResolveSystemReferences()
    {
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        if (skillManager == null) skillManager = FindFirstObjectByType<SkillManager>();
        if (playerAutoAttack == null) playerAutoAttack = FindFirstObjectByType<PlayerAutoAttack>();
    }

    private void EnsureAudioSources()
    {
        if (bgmSource == null)
        {
            bgmSource = CreateChildAudioSource("BGM_Primary", loop: true);
        }
        else
        {
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.spatialBlend = 0f;
        }

        if (bgmSecondarySource == null)
        {
            bgmSecondarySource = CreateChildAudioSource("BGM_Secondary", loop: true);
            bgmSecondarySource.outputAudioMixerGroup = bgmSource.outputAudioMixerGroup;
        }

        activeBgmDeck = bgmSource;
        inactiveBgmDeck = bgmSecondarySource;

        if (sfxSource == null)
        {
            sfxSource = CreateChildAudioSource("SFX_Source", loop: false);
        }
        else
        {
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        if (voiceSource == null)
        {
            voiceSource = CreateChildAudioSource("Voice_Source", loop: false);
        }
        else
        {
            voiceSource.loop = false;
            voiceSource.playOnAwake = false;
            voiceSource.spatialBlend = 0f;
        }
        voiceSource.volume = voiceVolume;

        if (skillLoopSource == null)
        {
            skillLoopSource = CreateChildAudioSource("SkillLoop_Source", loop: true);
            skillLoopSource.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
        }
        else
        {
            skillLoopSource.loop = true;
            skillLoopSource.playOnAwake = false;
            skillLoopSource.spatialBlend = 0f;
        }

        // Bangun pool kecil AudioSource SFX agar variasi pitch tiap bunyi tidak mengubah pitch bunyi lain yang sedang berbunyi
        if (sfxPool.Count == 0)
        {
            int count = Mathf.Clamp(sfxVoicePoolSize, 2, 12);
            sfxPool.Add(sfxSource);
            for (int i = 1; i < count; i++)
            {
                AudioSource pooled = CreateChildAudioSource($"SFX_Pool_{i}", loop: false);
                pooled.outputAudioMixerGroup = sfxSource.outputAudioMixerGroup;
                sfxPool.Add(pooled);
            }
        }
    }

    private AudioSource CreateChildAudioSource(string childName, bool loop)
    {
        GameObject child = new GameObject(childName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.loop = loop;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        return src;
    }

    private void SubscribeEvents()
    {
        if (waveManager != null)
        {
            waveManager.OnWaveStarted += HandleWaveStarted;
            waveManager.OnAllWavesCleared += HandleVictory;
            waveManager.OnGameOver += HandleGameOver;
        }

        if (skillManager != null)
        {
            skillManager.OnSkillActivated += HandleSkillActivated;
            skillManager.OnSkillEffectEnded += HandleSkillEffectEnded;
        }

        if (playerAutoAttack != null)
        {
            playerAutoAttack.OnAttackFired += HandlePlayerAttackFired;
        }
    }

    private void UnsubscribeEvents()
    {
        if (waveManager != null)
        {
            waveManager.OnWaveStarted -= HandleWaveStarted;
            waveManager.OnAllWavesCleared -= HandleVictory;
            waveManager.OnGameOver -= HandleGameOver;
        }

        if (skillManager != null)
        {
            skillManager.OnSkillActivated -= HandleSkillActivated;
            skillManager.OnSkillEffectEnded -= HandleSkillEffectEnded;
        }

        if (playerAutoAttack != null)
        {
            playerAutoAttack.OnAttackFired -= HandlePlayerAttackFired;
        }
    }

    #endregion

    #region BGM System (Normal vs Boss Wave 5/10/15, Victory & Game Over)

    private void HandleWaveStarted(int currentWave, int totalWaves)
    {
        if (IsBossWave(currentWave))
        {
            AudioClip target = bossBgm != null ? bossBgm : normalBgm;
            CrossfadeBgm(target, bgmCrossfadeDuration);
        }
        else
        {
            CrossfadeBgm(normalBgm, bgmCrossfadeDuration);
        }
    }

    private void HandleVictory()
    {
        StopSkillLoop(0.35f);
        FadeOutBgmAndPlayEndClip(victoryClip);
    }

    private void HandleGameOver()
    {
        StopSkillLoop(0.35f);
        FadeOutBgmAndPlayEndClip(gameOverClip);
    }

    private bool IsBossWave(int waveNumber)
    {
        if (bossWaveNumbers == null || bossWaveNumbers.Length == 0)
        {
            return waveNumber == 5 || waveNumber == 10 || waveNumber == 15;
        }

        for (int i = 0; i < bossWaveNumbers.Length; i++)
        {
            if (bossWaveNumbers[i] == waveNumber) return true;
        }

        return false;
    }

    /// <summary>
    /// Melakukan crossfade halus ke track BGM target (aman jika clip null atau sudah diputar).
    /// </summary>
    public void CrossfadeBgm(AudioClip nextClip, float fadeDuration = -1f)
    {
        if (nextClip == null || activeBgmDeck == null) return;

        if (currentTargetBgmClip == nextClip && (activeBgmDeck.isPlaying || bgmTransitionCoroutine != null))
        {
            return;
        }

        currentTargetBgmClip = nextClip;
        float duration = fadeDuration > 0f ? fadeDuration : bgmCrossfadeDuration;

        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
        }

        bgmTransitionCoroutine = StartCoroutine(CrossfadeBgmRoutine(nextClip, duration));
    }

    public void FadeOutBgm(float duration = -1f)
    {
        currentTargetBgmClip = null;
        float fadeTime = duration > 0f ? duration : endFadeOutDuration;

        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
        }

        bgmTransitionCoroutine = StartCoroutine(FadeOutBgmRoutine(fadeTime, null));
    }

    private void FadeOutBgmAndPlayEndClip(AudioClip endClip)
    {
        currentTargetBgmClip = null;

        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
        }

        bgmTransitionCoroutine = StartCoroutine(FadeOutBgmRoutine(endFadeOutDuration, endClip));
    }

    private IEnumerator CrossfadeBgmRoutine(AudioClip nextClip, float duration)
    {
        AudioSource outgoing = activeBgmDeck;
        AudioSource incoming = inactiveBgmDeck;

        incoming.Stop();
        incoming.clip = nextClip;
        incoming.loop = true;
        incoming.volume = 0f;
        incoming.Play();

        float startOutgoingVol = outgoing != null && outgoing.isPlaying ? outgoing.volume : 0f;
        float safeDuration = Mathf.Max(0.05f, duration);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);

            if (outgoing != null && outgoing.isPlaying)
            {
                outgoing.volume = Mathf.Lerp(startOutgoingVol, 0f, t);
            }

            incoming.volume = Mathf.Lerp(0f, bgmVolume, t);
            yield return null;
        }

        if (outgoing != null)
        {
            outgoing.volume = 0f;
            outgoing.Stop();
        }

        incoming.volume = bgmVolume;

        // Tukar peran deck aktif dan nonaktif
        activeBgmDeck = incoming;
        inactiveBgmDeck = outgoing;
        bgmTransitionCoroutine = null;
    }

    private IEnumerator FadeOutBgmRoutine(float duration, AudioClip endClipToPlay)
    {
        float startPrimary = activeBgmDeck != null && activeBgmDeck.isPlaying ? activeBgmDeck.volume : 0f;
        float startSecondary = inactiveBgmDeck != null && inactiveBgmDeck.isPlaying ? inactiveBgmDeck.volume : 0f;
        float safeDuration = Mathf.Max(0.05f, duration);
        float elapsed = 0f;

        if (endClipToPlay != null)
        {
            PlaySfx(endClipToPlay, volumeScale: 1f, pitchVariance: 0f);
        }

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);

            if (activeBgmDeck != null && activeBgmDeck.isPlaying)
            {
                activeBgmDeck.volume = Mathf.Lerp(startPrimary, 0f, t);
            }

            if (inactiveBgmDeck != null && inactiveBgmDeck.isPlaying)
            {
                inactiveBgmDeck.volume = Mathf.Lerp(startSecondary, 0f, t);
            }

            yield return null;
        }

        if (activeBgmDeck != null)
        {
            activeBgmDeck.volume = 0f;
            activeBgmDeck.Stop();
        }

        if (inactiveBgmDeck != null)
        {
            inactiveBgmDeck.volume = 0f;
            inactiveBgmDeck.Stop();
        }

        bgmTransitionCoroutine = null;
    }

    private void ApplyBgmVolumeLive()
    {
        if (bgmTransitionCoroutine == null && activeBgmDeck != null && activeBgmDeck.isPlaying)
        {
            activeBgmDeck.volume = bgmVolume;
        }
    }

    #endregion

    #region Core SFX & Voice Playback (Pitch Variance + Anti-Spam Throttle)

    /// <summary>
    /// Memutar efek suara (SFX) sekali bunyi dengan variasi pitch tipis opsional dan proteksi anti-spam throttle.
    /// Aman dipanggil walau clip == null.
    /// </summary>
    public void PlaySfx(
        AudioClip clip,
        float volumeScale = 1f,
        float pitchVariance = -1f,
        string throttleKey = null,
        float minInterval = 0f)
    {
        if (clip == null || sfxVolume <= 0.001f || volumeScale <= 0f) return;

        if (minInterval > 0f && !TryPassThrottle(string.IsNullOrEmpty(throttleKey) ? clip.name : throttleKey, minInterval))
        {
            return;
        }

        AudioSource channel = GetNextSfxChannel();
        if (channel == null) return;

        float variance = pitchVariance < 0f ? defaultPitchVariance : pitchVariance;
        channel.pitch = variance > 0f ? 1f + Random.Range(-variance, variance) : 1f;
        channel.PlayOneShot(clip, Mathf.Clamp01(sfxVolume * volumeScale));
    }

    /// <summary>
    /// Memutar voice line karakter pada saluran voiceSource terpisah agar tidak bertabrakan dengan SFX tempur.
    /// </summary>
    public void PlayVoiceLine(AudioClip voiceClip, float volumeScale = 1f)
    {
        if (voiceClip == null || voiceSource == null || voiceVolume <= 0.001f) return;

        voiceSource.Stop();
        voiceSource.pitch = 1f;
        voiceSource.clip = voiceClip;
        voiceSource.volume = Mathf.Clamp01(voiceVolume * volumeScale);
        voiceSource.Play();
    }

    private AudioSource GetNextSfxChannel()
    {
        if (sfxPool.Count == 0) return sfxSource;

        AudioSource channel = sfxPool[sfxPoolCursor % sfxPool.Count];
        sfxPoolCursor = (sfxPoolCursor + 1) % sfxPool.Count;
        return channel;
    }

    private bool TryPassThrottle(string key, float minInterval)
    {
        float now = Time.unscaledTime;
        if (lastPlayedTimestamps.TryGetValue(key, out float lastTime) && now - lastTime < minInterval)
        {
            return false;
        }

        lastPlayedTimestamps[key] = now;
        return true;
    }

    #endregion

    #region Gameplay Event Audio API (Player, Enemy, Skill)

    private void HandlePlayerAttackFired(Enemy primaryTarget)
    {
        bool ultActive = skillManager != null &&
                         skillManager.UltimateSkill != null &&
                         skillManager.UltimateSkill.IsActive;
        PlayArrowShoot(ultActive);
    }

    public void PlayArrowShoot(bool isRealityMarbleActive = false)
    {
        if (arrowShootSfx == null) return;

        float volScale = isRealityMarbleActive ? 0.92f : 0.85f;
        PlaySfx(arrowShootSfx, volScale, defaultPitchVariance, "ArrowShoot", arrowShootThrottle);
    }

    /// <summary>
    /// Memutar suara panah mengenai musuh, plus lapisan suara Crit dan/atau Armor Penetration (pierce).
    /// </summary>
    public void PlayArrowHit(bool isCrit, bool didPenetrateArmor)
    {
        if (arrowHitSfx != null)
        {
            PlaySfx(arrowHitSfx, isCrit ? 0.78f : 0.85f, defaultPitchVariance, "ArrowHit", arrowHitThrottle);
        }

        if (isCrit && arrowCritSfx != null)
        {
            PlaySfx(arrowCritSfx, 1.0f, defaultPitchVariance * 0.75f, "ArrowCrit", arrowCritThrottle);
        }

        if (didPenetrateArmor && arrowPenetrateSfx != null)
        {
            PlaySfx(arrowPenetrateSfx, 0.90f, defaultPitchVariance * 0.8f, "ArrowPenetrate", arrowPenetrateThrottle);
        }
    }

    public void PlayEnemyWalk(EnemyDataSO enemyData)
    {
        if (enemyData == null || enemyData.walkSfx == null) return;

        string throttleKey = $"EnemyWalk_{enemyData.enemyType}";
        float volScale = enemyData.enemyType == EnemyType.Boss || enemyData.enemyType == EnemyType.Elite
            ? 0.78f
            : 0.55f;
        PlaySfx(enemyData.walkSfx, volScale, defaultPitchVariance, throttleKey, enemyWalkThrottle);
    }

    public void PlayEnemyAttack(EnemyDataSO enemyData)
    {
        if (enemyData == null || enemyData.attackSfx == null) return;

        string throttleKey = $"EnemyAttack_{enemyData.enemyType}";
        float volScale = enemyData.enemyType == EnemyType.Boss ? 1.0f : 0.88f;
        PlaySfx(enemyData.attackSfx, volScale, defaultPitchVariance, throttleKey, enemyAttackThrottle);
    }

    public void PlayEnemyDeath(EnemyDataSO enemyData)
    {
        if (enemyData == null || enemyData.deathSfx == null) return;

        string throttleKey = $"EnemyDeath_{enemyData.enemyType}";
        PlaySfx(enemyData.deathSfx, 0.85f, defaultPitchVariance, throttleKey, enemyDeathThrottle);
    }

    private void HandleSkillActivated(SkillSlotType slot, BaseSkill skill)
    {
        if (skill == null || skill.Data == null) return;
        PlaySkillCast(skill.Data);
    }

    private void HandleSkillEffectEnded(SkillSlotType slot, BaseSkill skill)
    {
        if (skill == null || skill.Data == null) return;

        if (skill.Data.activeLoopSfx != null && currentSkillLoopClip == skill.Data.activeLoopSfx)
        {
            StopSkillLoop(0.35f);
        }
    }

    public void PlaySkillCast(SkillDataSO skillData)
    {
        if (skillData == null) return;

        if (skillData.castVoiceSfx != null)
        {
            PlayVoiceLine(skillData.castVoiceSfx);
        }

        if (skillData.castSfx != null)
        {
            // Tanpa pitch variance besar agar efek power-up / ledakan skill tetap berwibawa
            PlaySfx(skillData.castSfx, 1.0f, pitchVariance: 0.025f);
        }

        if (skillData.activeLoopSfx != null)
        {
            StartSkillLoop(skillData.activeLoopSfx, fadeInDuration: 0.25f);
        }
    }

    public void PlaySkillImpact(SkillDataSO skillData)
    {
        if (skillData == null || skillData.impactSfx == null) return;
        PlaySfx(skillData.impactSfx, 1.0f, pitchVariance: 0.04f, $"SkillImpact_{skillData.skillId}", 0.05f);
    }

    private void StartSkillLoop(AudioClip loopClip, float fadeInDuration)
    {
        if (loopClip == null || skillLoopSource == null) return;

        currentSkillLoopClip = loopClip;
        if (skillLoopFadeCoroutine != null)
        {
            StopCoroutine(skillLoopFadeCoroutine);
        }

        skillLoopFadeCoroutine = StartCoroutine(FadeSkillLoopRoutine(loopClip, sfxVolume * 0.65f, fadeInDuration, stopAtEnd: false));
    }

    public void StopSkillLoop(float fadeOutDuration = 0.35f)
    {
        if (skillLoopSource == null || !skillLoopSource.isPlaying)
        {
            currentSkillLoopClip = null;
            return;
        }

        if (skillLoopFadeCoroutine != null)
        {
            StopCoroutine(skillLoopFadeCoroutine);
        }

        skillLoopFadeCoroutine = StartCoroutine(FadeSkillLoopRoutine(null, 0f, fadeOutDuration, stopAtEnd: true));
    }

    private IEnumerator FadeSkillLoopRoutine(AudioClip newClip, float targetVol, float duration, bool stopAtEnd)
    {
        if (newClip != null)
        {
            skillLoopSource.Stop();
            skillLoopSource.clip = newClip;
            skillLoopSource.loop = true;
            skillLoopSource.volume = 0f;
            skillLoopSource.Play();
        }

        float startVol = skillLoopSource.volume;
        float safeDuration = Mathf.Max(0.05f, duration);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / safeDuration);
            skillLoopSource.volume = Mathf.Lerp(startVol, targetVol, t);
            yield return null;
        }

        skillLoopSource.volume = targetVol;
        if (stopAtEnd)
        {
            skillLoopSource.Stop();
            currentSkillLoopClip = null;
        }

        skillLoopFadeCoroutine = null;
    }

    private void StopAllAudioCoroutines()
    {
        if (bgmTransitionCoroutine != null)
        {
            StopCoroutine(bgmTransitionCoroutine);
            bgmTransitionCoroutine = null;
        }

        if (skillLoopFadeCoroutine != null)
        {
            StopCoroutine(skillLoopFadeCoroutine);
            skillLoopFadeCoroutine = null;
        }
    }

    #endregion
}
