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

    private readonly HashSet<Enemy> trackedEnemies = new HashSet<Enemy>();
    private Coroutine nextWaveCoroutine;
    private int currentWaveIndex = -1;
    private WaveState currentState = WaveState.Idle;

    public event Action<int, int> OnWaveStarted;          // (currentWaveNumber, totalWaves)
    public event Action<int, int> OnWaveCompleted;        // (completedWaveNumber, totalWaves)
    public event Action<int> OnAliveEnemyCountChanged;    // (aliveCount)
    public event Action<WaveState> OnWaveStateChanged;
    public event Action OnAllWavesCleared;                // Victory (Wave 15 selesai)
    public event Action OnGameOver;                       // Wall hancur

    public WaveState CurrentState => currentState;
    public int CurrentWaveNumber => currentWaveIndex >= 0 ? currentWaveIndex + 1 : 0;
    public int TotalWaves => waves != null ? waves.Count : 0;
    public int AliveEnemyCount => trackedEnemies.Count;
    public bool AutoStartNextWave => autoStartNextWave;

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
        SetState(WaveState.Idle);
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

        SetState(WaveState.InProgress);
        OnWaveStarted?.Invoke(waveNumber, waves.Count);

        Debug.Log($"[WaveManager] Wave {waveNumber}/{waves.Count} dimulai!", this);
        waveSpawner.StartSpawning(currentWaveData, waveNumber);
    }

    /// <summary>
    /// Daftarkan musuh tambahan (misal hasil summon Shadow Commander / Boss) agar ikut dihitung untuk syarat selesai wave.
    /// </summary>
    public void RegisterExternalEnemy(Enemy enemy)
    {
        if (enemy == null || enemy.IsDead) return;
        HandleEnemySpawned(enemy);
    }

    private void HandleEnemySpawned(Enemy enemy)
    {
        if (enemy == null) return;

        if (trackedEnemies.Add(enemy))
        {
            enemy.OnDied += HandleEnemyDied;
            OnAliveEnemyCountChanged?.Invoke(trackedEnemies.Count);
        }
    }

    private void HandleEnemyDied(Enemy enemy)
    {
        if (enemy != null)
        {
            enemy.OnDied -= HandleEnemyDied;
            trackedEnemies.Remove(enemy);
        }

        OnAliveEnemyCountChanged?.Invoke(trackedEnemies.Count);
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
        OnWaveCompleted?.Invoke(completedWaveNumber, waves.Count);

        if (currentWaveIndex >= waves.Count - 1)
        {
            TriggerVictory();
            return;
        }

        SetState(WaveState.WaitingForUpgrade);
        Debug.Log($"[WaveManager] Wave {completedWaveNumber}/{waves.Count} selesai!", this);

        if (autoStartNextWave)
        {
            nextWaveCoroutine = StartCoroutine(AutoStartNextWaveRoutine());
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
        OnAllWavesCleared?.Invoke();
        Debug.Log("[WaveManager] VICTORY! Semua wave berhasil diselesaikan.", this);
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
            $"Alive: {AliveEnemyCount} | Spawning: {(waveSpawner != null && waveSpawner.IsSpawning)}",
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
