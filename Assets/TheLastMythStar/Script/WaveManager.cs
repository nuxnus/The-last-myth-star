using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum WaveState
{
    Idle,
    InProgress,
    WaitingForUpgrade,
    Victory,
    GameOver
}

public class WaveManager : MonoBehaviour
{
    private const float DefaultMinEnemyMultiplier = 0.7f;
    private const float DefaultMaxEnemyMultiplier = 1.6f;
    private const float DefaultMultiplierStep = 0.15f;

    [Header("References")]
    [SerializeField] private WaveSpawner waveSpawner;
    [SerializeField] private WallHealth wallHealth;

    [Header("Wave Sequence (Wave 1 - 15)")]
    [SerializeField] private List<WaveDataSO> waves = new List<WaveDataSO>();

    [Header("Flow Settings")]
    [Tooltip("Otomatis mulai Wave 1 saat Play (matikan nanti jika sudah ada layar pemilihan Active Skill).")]
    [SerializeField] private bool startOnPlay = true;

    [Tooltip("Otomatis lanjut ke wave berikutnya setelah jeda (matikan nanti saat UpgradePanelUI sudah aktif).")]
    [SerializeField] private bool autoStartNextWave = true;

    [Min(0f)]
    [SerializeField] private float interWaveDelay = 2f;

    [Header("Dynamic Enemy Count (No-Hit vs Took Damage)")]
    [Min(0.1f)]
    [Tooltip("Batas minimum multiplier jumlah musuh common (default 0.7).")]
    [SerializeField] private float minMultiplier = DefaultMinEnemyMultiplier;

    [Min(0.1f)]
    [Tooltip("Batas maksimum multiplier jumlah musuh common (default 1.6).")]
    [SerializeField] private float maxMultiplier = DefaultMaxEnemyMultiplier;

    [Min(0.01f)]
    [Tooltip("Perubahan multiplier setiap selesai wave (+0.15 jika no-hit, -0.15 jika tembok terkena damage).")]
    [SerializeField] private float multiplierStep = DefaultMultiplierStep;

    private readonly HashSet<Enemy> trackedEnemies = new HashSet<Enemy>();
    private Coroutine nextWaveCoroutine;
    private int currentWaveIndex = -1;
    private int currentWaveTotalEnemies;
    private int currentWaveKilledEnemies;
    private bool tookDamageThisWave;
    private float commonEnemyCountMultiplier = 1f;
    private WaveState currentState = WaveState.Idle;

    public event Action<int, int> OnWaveStarted;          // (currentWaveNumber, totalWaves)
    public event Action<int, int> OnWaveCompleted;        // (completedWaveNumber, totalWaves)
    public event Action<int> OnAliveEnemyCountChanged;    // (aliveCount)
    public event Action<float, float> OnWaveProgressChanged; // (currentWaveClearProgress, overallWaveProgress)
    public event Action<WaveState> OnWaveStateChanged;
    public event Action OnAllWavesCleared;                // Victory (Wave 15 selesai)
    public event Action OnGameOver;                       // Wall hancur

    public WaveState CurrentState => currentState;
    public int CurrentWaveNumber => currentWaveIndex >= 0 ? currentWaveIndex + 1 : 0;
    public int TotalWaves => waves != null ? waves.Count : 0;
    public int AliveEnemyCount => trackedEnemies.Count;
    public int CurrentWaveTotalEnemies => currentWaveTotalEnemies;
    public int CurrentWaveKilledEnemies => currentWaveKilledEnemies;
    public bool TookDamageThisWave => tookDamageThisWave;
    public float CommonEnemyCountMultiplier => commonEnemyCountMultiplier;
    public bool AutoStartNextWave => autoStartNextWave;

    private float EffectiveMinMultiplier => minMultiplier > 0f ? minMultiplier : DefaultMinEnemyMultiplier;
    private float EffectiveMaxMultiplier => maxMultiplier >= EffectiveMinMultiplier ? maxMultiplier : DefaultMaxEnemyMultiplier;
    private float EffectiveMultiplierStep => multiplierStep > 0f ? multiplierStep : DefaultMultiplierStep;

    /// <summary>
    /// Rasio musuh yang sudah dikalahkan pada wave saat ini (0..1).
    /// </summary>
    public float CurrentWaveClearProgress
    {
        get
        {
            if (currentState == WaveState.Victory || currentState == WaveState.WaitingForUpgrade)
            {
                return 1f;
            }

            if (currentState == WaveState.Idle || currentWaveTotalEnemies <= 0)
            {
                return 0f;
            }

            return Mathf.Clamp01((float)currentWaveKilledEnemies / currentWaveTotalEnemies);
        }
    }

    /// <summary>
    /// Progres keseluruhan stage (0..1): ((CurrentWaveNumber - 1) + CurrentWaveClearProgress) / TotalWaves.
    /// </summary>
    public float OverallWaveProgress
    {
        get
        {
            if (TotalWaves <= 0 || currentState == WaveState.Idle || CurrentWaveNumber <= 0)
            {
                return 0f;
            }

            if (currentState == WaveState.Victory)
            {
                return 1f;
            }

            return Mathf.Clamp01(((CurrentWaveNumber - 1) + CurrentWaveClearProgress) / TotalWaves);
        }
    }

    /// <summary>
    /// Mengatur apakah WaveManager otomatis lanjut ke wave berikutnya setelah selesai.
    /// UpgradeManager mematikan opsi ini agar wave berikutnya baru mulai setelah pemain memilih kartu.
    /// </summary>
    public void SetAutoStartNextWave(bool enabled)
    {
        autoStartNextWave = enabled;
        if (!autoStartNextWave)
        {
            StopNextWaveCoroutine();
        }
    }

    private void Awake()
    {
        if (waveSpawner == null)
        {
            waveSpawner = GetComponent<WaveSpawner>();
        }

        if (wallHealth == null)
        {
            wallHealth = FindFirstObjectByType<WallHealth>();
        }
    }

    private void OnEnable()
    {
        if (waveSpawner != null)
        {
            waveSpawner.OnEnemySpawned += HandleEnemySpawned;
            waveSpawner.OnSpawningFinished += HandleSpawningFinished;
        }

        if (wallHealth != null)
        {
            wallHealth.OnDamaged += HandleWallDamaged;
            wallHealth.OnWallDestroyed += HandleWallDestroyed;
        }
    }

    private void OnDisable()
    {
        if (waveSpawner != null)
        {
            waveSpawner.OnEnemySpawned -= HandleEnemySpawned;
            waveSpawner.OnSpawningFinished -= HandleSpawningFinished;
        }

        if (wallHealth != null)
        {
            wallHealth.OnDamaged -= HandleWallDamaged;
            wallHealth.OnWallDestroyed -= HandleWallDestroyed;
        }
    }

    private void OnDestroy()
    {
        ClearTrackedEnemies();
    }

    private void Start()
    {
        if (startOnPlay)
        {
            StartFirstWave();
        }
    }

    public void StartFirstWave()
    {
        if (waves == null || waves.Count == 0)
        {
            Debug.LogError("[WaveManager] Daftar Waves kosong! Tambahkan WaveDataSO di Inspector.", this);
            return;
        }

        if (waveSpawner == null)
        {
            Debug.LogError("[WaveManager] WaveSpawner belum di-assign!", this);
            return;
        }

        StopNextWaveCoroutine();
        ClearTrackedEnemies();
        currentWaveIndex = -1;
        currentWaveTotalEnemies = 0;
        currentWaveKilledEnemies = 0;
        tookDamageThisWave = false;
        commonEnemyCountMultiplier = 1f;
        SetState(WaveState.Idle);
        NotifyWaveProgressChanged();
        StartNextWave();
    }

    /// <summary>
    /// Memulai wave berikutnya (dipanggil otomatis saat greybox, atau oleh UpgradeManager setelah pemain memilih kartu).
    /// </summary>
    public void StartNextWave()
    {
        if (currentState == WaveState.GameOver || currentState == WaveState.Victory) return;
        if (waves == null || waves.Count == 0) return;

        StopNextWaveCoroutine();

        int nextIndex = currentWaveIndex + 1;
        if (nextIndex >= waves.Count)
        {
            TriggerVictory();
            return;
        }

        currentWaveIndex = nextIndex;
        WaveDataSO currentWaveData = waves[currentWaveIndex];
        int waveNumber = currentWaveIndex + 1;
        tookDamageThisWave = false;
        currentWaveTotalEnemies = WaveSpawner.CalculateTotalEnemyCount(currentWaveData, commonEnemyCountMultiplier);
        currentWaveKilledEnemies = 0;

        SetState(WaveState.InProgress);
        OnWaveStarted?.Invoke(waveNumber, waves.Count);
        NotifyWaveProgressChanged();

        Debug.Log(
            $"[WaveManager] Wave {waveNumber}/{waves.Count} dimulai! " +
            $"(Common Multiplier: {commonEnemyCountMultiplier:F2}x | Total Musuh: {currentWaveTotalEnemies})",
            this
        );
        waveSpawner.StartSpawning(currentWaveData, waveNumber, commonEnemyCountMultiplier);
    }

    /// <summary>
    /// Daftarkan musuh tambahan (misal hasil summon Shadow Commander / Boss) agar ikut dihitung untuk syarat selesai wave.
    /// </summary>
    public void RegisterExternalEnemy(Enemy enemy)
    {
        if (enemy == null || enemy.IsDead) return;

        if (trackedEnemies.Add(enemy))
        {
            currentWaveTotalEnemies++;
            enemy.OnDied += HandleEnemyDied;
            OnAliveEnemyCountChanged?.Invoke(trackedEnemies.Count);
            NotifyWaveProgressChanged();
        }
    }

    private void HandleEnemySpawned(Enemy enemy)
    {
        if (enemy == null) return;

        if (trackedEnemies.Add(enemy))
        {
            int observedTotal = currentWaveKilledEnemies + trackedEnemies.Count;
            if (observedTotal > currentWaveTotalEnemies)
            {
                currentWaveTotalEnemies = observedTotal;
            }

            enemy.OnDied += HandleEnemyDied;
            OnAliveEnemyCountChanged?.Invoke(trackedEnemies.Count);
            NotifyWaveProgressChanged();
        }
    }

    private void HandleEnemyDied(Enemy enemy)
    {
        bool removed = false;
        if (enemy != null)
        {
            enemy.OnDied -= HandleEnemyDied;
            removed = trackedEnemies.Remove(enemy);
        }

        if (removed)
        {
            currentWaveKilledEnemies++;
        }

        OnAliveEnemyCountChanged?.Invoke(trackedEnemies.Count);
        NotifyWaveProgressChanged();
        CheckWaveCompletion();
    }

    private void HandleSpawningFinished()
    {
        CheckWaveCompletion();
    }

    private void CheckWaveCompletion()
    {
        if (currentState != WaveState.InProgress) return;
        if (waveSpawner != null && waveSpawner.IsSpawning) return;
        if (trackedEnemies.Count > 0) return;

        int completedWaveNumber = CurrentWaveNumber;
        UpdateDynamicEnemyMultiplier(completedWaveNumber);
        OnWaveCompleted?.Invoke(completedWaveNumber, waves.Count);

        if (currentWaveIndex >= waves.Count - 1)
        {
            TriggerVictory();
            return;
        }

        SetState(WaveState.WaitingForUpgrade);
        NotifyWaveProgressChanged();

        if (autoStartNextWave)
        {
            nextWaveCoroutine = StartCoroutine(AutoStartNextWaveRoutine());
        }
    }

    private void UpdateDynamicEnemyMultiplier(int completedWaveNumber)
    {
        float previousMultiplier = commonEnemyCountMultiplier;
        float delta = tookDamageThisWave ? -EffectiveMultiplierStep : EffectiveMultiplierStep;
        commonEnemyCountMultiplier = Mathf.Clamp(
            commonEnemyCountMultiplier + delta,
            EffectiveMinMultiplier,
            EffectiveMaxMultiplier
        );

        string performanceStatus = tookDamageThisWave ? "TOOK DAMAGE" : "NO-HIT";
        Debug.Log(
            $"[WaveManager] Wave {completedWaveNumber}/{waves.Count} selesai — Status: {performanceStatus} | " +
            $"CommonEnemyCountMultiplier: {previousMultiplier:F2}x -> {commonEnemyCountMultiplier:F2}x " +
            $"(Range: {EffectiveMinMultiplier:F2}x..{EffectiveMaxMultiplier:F2}x)",
            this
        );
    }

    private void HandleWallDamaged(float damageAmount)
    {
        if (currentState == WaveState.InProgress && damageAmount > 0f)
        {
            tookDamageThisWave = true;
        }
    }

    private IEnumerator AutoStartNextWaveRoutine()
    {
        if (interWaveDelay > 0f)
        {
            yield return new WaitForSeconds(interWaveDelay);
        }

        nextWaveCoroutine = null;
        StartNextWave();
    }

    private void TriggerVictory()
    {
        StopNextWaveCoroutine();
        SetState(WaveState.Victory);
        NotifyWaveProgressChanged();
        OnAllWavesCleared?.Invoke();
        Debug.Log("[WaveManager] VICTORY! Semua wave berhasil diselesaikan.", this);
    }

    private void NotifyWaveProgressChanged()
    {
        OnWaveProgressChanged?.Invoke(CurrentWaveClearProgress, OverallWaveProgress);
    }

    private void HandleWallDestroyed()
    {
        if (currentState == WaveState.GameOver) return;

        StopNextWaveCoroutine();
        if (waveSpawner != null)
        {
            waveSpawner.StopSpawning();
        }

        SetState(WaveState.GameOver);
        OnGameOver?.Invoke();
        Debug.Log("[WaveManager] GAME OVER! Tembok kota hancur.", this);
    }

    private void SetState(WaveState newState)
    {
        if (currentState == newState) return;
        currentState = newState;
        OnWaveStateChanged?.Invoke(currentState);
    }

    private void StopNextWaveCoroutine()
    {
        if (nextWaveCoroutine != null)
        {
            StopCoroutine(nextWaveCoroutine);
            nextWaveCoroutine = null;
        }
    }

    private void ClearTrackedEnemies()
    {
        foreach (Enemy enemy in trackedEnemies)
        {
            if (enemy != null)
            {
                enemy.OnDied -= HandleEnemyDied;
            }
        }

        trackedEnemies.Clear();
        OnAliveEnemyCountChanged?.Invoke(0);
    }

    #region Greybox Debug Tools

    [ContextMenu("Debug/Log Wave Status")]
    private void DebugLogWaveStatus()
    {
        Debug.Log(
            $"[WaveManager] State: {currentState} | Wave: {CurrentWaveNumber}/{TotalWaves} | " +
            $"Alive: {AliveEnemyCount} | Spawning: {(waveSpawner != null && waveSpawner.IsSpawning)} | " +
            $"TookDamageThisWave: {tookDamageThisWave} | CommonMultiplier: {commonEnemyCountMultiplier:F2}x",
            this
        );
    }

    [ContextMenu("Debug/Start Next Wave Now")]
    private void DebugStartNextWave()
    {
        StartNextWave();
    }

    [ContextMenu("Debug/Kill All Active Enemies")]
    private void DebugKillAllEnemies()
    {
        List<Enemy> snapshot = new List<Enemy>(trackedEnemies);
        for (int i = 0; i < snapshot.Count; i++)
        {
            if (snapshot[i] != null && !snapshot[i].IsDead)
            {
                snapshot[i].TakeDamage(999999f, false, 1f);
            }
        }
    }

    #endregion
}
