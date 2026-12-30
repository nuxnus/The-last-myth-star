using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WaveSpawner : MonoBehaviour
{
    private struct SpawnBatch
    {
        public EnemyDataSO enemyData;
        public GameObject prefabOverride;
        public int count;
    }

    [Header("References")]
    [SerializeField] private GameObject defaultEnemyPrefab;
    [SerializeField] private WallHealth targetWall;
    [SerializeField] private Transform spawnOrigin;

    [Header("Spawn Area")]
    [Min(0f)]
    [Tooltip("Lebar horizontal area spawn musuh di bagian atas arena.")]
    [SerializeField] private float spawnWidth = 4.5f;

    [Min(0f)]
    [Tooltip("Sedikit acakan posisi saat spawn bergerombol (batchSize > 1, misal Swarm).")]
    [SerializeField] private float batchSpreadRadius = 0.45f;

    private Coroutine spawnCoroutine;
    private bool isSpawning;

    public event Action<Enemy> OnEnemySpawned;
    public event Action OnSpawningFinished;

    public bool IsSpawning => isSpawning;

    private void Awake()
    {
        if (spawnOrigin == null)
        {
            spawnOrigin = transform;
        }

        if (targetWall == null)
        {
            targetWall = FindFirstObjectByType<WallHealth>();
        }
    }

    public void StartSpawning(WaveDataSO waveData, int waveNumber = -1, float commonCountMultiplier = 1f)
    {
        StopSpawning();

        if (waveData == null)
        {
            Debug.LogError("[WaveSpawner] WaveDataSO null!", this);
            OnSpawningFinished?.Invoke();
            return;
        }

        int effectiveWaveNumber = waveNumber > 0 ? waveNumber : waveData.waveNumber;
        float safeMultiplier = Mathf.Max(0.01f, commonCountMultiplier);
        spawnCoroutine = StartCoroutine(SpawnWaveRoutine(waveData, effectiveWaveNumber, safeMultiplier));
    }

    /// <summary>
    /// Mengembalikan true jika musuh termasuk kategori biasa/common (bukan Elite maupun Boss).
    /// </summary>
    public static bool IsCommonEnemy(EnemyDataSO enemyData)
    {
        return enemyData != null &&
               enemyData.enemyType != EnemyType.Elite &&
               enemyData.enemyType != EnemyType.Boss;
    }

    /// <summary>
    /// Menghitung jumlah spawn entry dengan multiplier dinamis (hanya berlaku untuk musuh common).
    /// </summary>
    public static int CalculateScaledEntryCount(WaveEntry entry, float commonCountMultiplier = 1f)
    {
        if (entry == null || entry.enemyData == null || entry.count <= 0) return 0;

        if (!IsCommonEnemy(entry.enemyData))
        {
            return entry.count;
        }

        float safeMultiplier = Mathf.Max(0.01f, commonCountMultiplier);
        return Mathf.Max(1, Mathf.RoundToInt(entry.count * safeMultiplier));
    }

    /// <summary>
    /// Menghitung total musuh pada sebuah WaveDataSO setelah menerapkan multiplier musuh common.
    /// </summary>
    public static int CalculateTotalEnemyCount(WaveDataSO waveData, float commonCountMultiplier = 1f)
    {
        if (waveData == null || waveData.entries == null) return 0;

        int total = 0;
        for (int i = 0; i < waveData.entries.Count; i++)
        {
            total += CalculateScaledEntryCount(waveData.entries[i], commonCountMultiplier);
        }

        return total;
    }

    public void StopSpawning()
    {
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }

        isSpawning = false;
    }

    private IEnumerator SpawnWaveRoutine(WaveDataSO waveData, int waveNumber, float commonCountMultiplier)
    {
        isSpawning = true;

        List<SpawnBatch> spawnQueue = BuildSpawnQueue(waveData, commonCountMultiplier);
        if (spawnQueue.Count == 0)
        {
            isSpawning = false;
            spawnCoroutine = null;
            OnSpawningFinished?.Invoke();
            yield break;
        }

        WaitForSeconds waitInterval = new WaitForSeconds(Mathf.Max(0.1f, waveData.spawnInterval));

        for (int i = 0; i < spawnQueue.Count; i++)
        {
            SpawnBatch batch = spawnQueue[i];
            SpawnBatchEnemies(batch, waveNumber);

            if (i < spawnQueue.Count - 1)
            {
                yield return waitInterval;
            }
        }

        isSpawning = false;
        spawnCoroutine = null;
        OnSpawningFinished?.Invoke();
    }

    private List<SpawnBatch> BuildSpawnQueue(WaveDataSO waveData, float commonCountMultiplier)
    {
        List<SpawnBatch> priorityBatches = new List<SpawnBatch>();
        List<SpawnBatch> regularBatches = new List<SpawnBatch>();

        if (waveData.entries == null) return priorityBatches;

        for (int i = 0; i < waveData.entries.Count; i++)
        {
            WaveEntry entry = waveData.entries[i];
            if (entry == null || entry.enemyData == null || entry.count <= 0) continue;

            int remaining = CalculateScaledEntryCount(entry, commonCountMultiplier);
            int batchSize = Mathf.Max(1, entry.batchSize);
            List<SpawnBatch> targetList = entry.spawnFirst ? priorityBatches : regularBatches;

            while (remaining > 0)
            {
                int currentBatchCount = Mathf.Min(batchSize, remaining);
                targetList.Add(new SpawnBatch
                {
                    enemyData = entry.enemyData,
                    prefabOverride = entry.enemyPrefabOverride,
                    count = currentBatchCount
                });
                remaining -= currentBatchCount;
            }
        }

        if (waveData.shuffleRegularSpawns && regularBatches.Count > 1)
        {
            Shuffle(regularBatches);
        }

        priorityBatches.AddRange(regularBatches);
        return priorityBatches;
    }

    private void SpawnBatchEnemies(SpawnBatch batch, int waveNumber)
    {
        GameObject prefab = batch.prefabOverride != null ? batch.prefabOverride : defaultEnemyPrefab;
        if (prefab == null)
        {
            Debug.LogError("[WaveSpawner] Tidak ada Enemy Prefab (default maupun override)!", this);
            return;
        }

        Vector3 baseSpawnPos = GetRandomSpawnPosition();

        for (int i = 0; i < batch.count; i++)
        {
            Vector3 spawnPos = baseSpawnPos;
            if (batch.count > 1 && batchSpreadRadius > 0f)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * batchSpreadRadius;
                spawnPos += new Vector3(offset.x, Mathf.Abs(offset.y) * 0.5f, 0f);
                spawnPos.x = ClampSpawnX(spawnPos.x);
            }

            GameObject enemyObj = Instantiate(prefab, spawnPos, Quaternion.identity);
            if (!enemyObj.TryGetComponent<Enemy>(out Enemy enemy))
            {
                Debug.LogWarning("[WaveSpawner] Prefab musuh tidak memiliki komponen Enemy!", enemyObj);
                Destroy(enemyObj);
                continue;
            }

            enemy.Initialize(batch.enemyData, targetWall, waveNumber);
            OnEnemySpawned?.Invoke(enemy);
        }
    }

    private Vector3 GetRandomSpawnPosition()
    {
        Vector3 origin = spawnOrigin != null ? spawnOrigin.position : transform.position;
        float halfWidth = spawnWidth * 0.5f;
        float randomX = UnityEngine.Random.Range(origin.x - halfWidth, origin.x + halfWidth);
        return new Vector3(randomX, origin.y, origin.z);
    }

    private float ClampSpawnX(float x)
    {
        Vector3 origin = spawnOrigin != null ? spawnOrigin.position : transform.position;
        float halfWidth = spawnWidth * 0.5f;
        return Mathf.Clamp(x, origin.x - halfWidth, origin.x + halfWidth);
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void OnDrawGizmos()
    {
        Transform originTransform = spawnOrigin != null ? spawnOrigin : transform;
        Vector3 center = originTransform.position;
        float halfWidth = spawnWidth * 0.5f;

        Gizmos.color = Color.yellow;
        Vector3 left = center + Vector3.left * halfWidth;
        Vector3 right = center + Vector3.right * halfWidth;
        Gizmos.DrawLine(left, right);
        Gizmos.DrawWireSphere(left, 0.15f);
        Gizmos.DrawWireSphere(right, 0.15f);
    }
}
