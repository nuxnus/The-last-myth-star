using UnityEngine;

/// <summary>
/// Perilaku khusus musuh pemanggil minion (Elite 2: Shadow Commander).
/// GDD: Setiap 7 detik memanggil 3 Swarm (Hound) di sekitarnya.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class SummonerEnemyBehavior : MonoBehaviour
{
    [Header("Summon Configuration")]
    [SerializeField] private EnemyDataSO summonEnemyData;
    [SerializeField] private GameObject summonPrefab;
    [SerializeField, Min(1)] private int summonCount = 3;
    [SerializeField, Min(0.5f)] private float summonInterval = 7f;
    [SerializeField, Min(0.1f)] private float spawnRadius = 1.1f;

    private Enemy ownerEnemy;
    private WaveManager waveManager;
    private float summonTimer;

    private void Awake()
    {
        ownerEnemy = GetComponent<Enemy>();
        waveManager = FindFirstObjectByType<WaveManager>();
        summonTimer = summonInterval;
    }

    private void Update()
    {
        if (ownerEnemy == null || ownerEnemy.IsDead || ownerEnemy.IsRooted) return;
        if (ownerEnemy.TargetWall == null || ownerEnemy.TargetWall.IsDestroyed) return;
        if (summonEnemyData == null || summonPrefab == null) return;

        summonTimer -= Time.deltaTime;
        if (summonTimer <= 0f)
        {
            SummonMinions();
            summonTimer = summonInterval;
        }
    }

    private void SummonMinions()
    {
        if (waveManager == null)
        {
            waveManager = FindFirstObjectByType<WaveManager>();
        }

        for (int i = 0; i < summonCount; i++)
        {
            Vector2 offset = Random.insideUnitCircle * spawnRadius;
            Vector3 spawnPos = transform.position + new Vector3(offset.x, Mathf.Abs(offset.y) * 0.5f, 0f);

            GameObject minionObj = Instantiate(summonPrefab, spawnPos, Quaternion.identity);
            if (!minionObj.TryGetComponent<Enemy>(out Enemy minion))
            {
                Destroy(minionObj);
                continue;
            }

            minion.Initialize(summonEnemyData, ownerEnemy.TargetWall, ownerEnemy.WaveNumber);
            if (waveManager != null)
            {
                waveManager.RegisterExternalEnemy(minion);
            }
        }

        Debug.Log(
            $"[Summoner] {ownerEnemy.Data?.enemyName ?? name} memanggil {summonCount}x {summonEnemyData.enemyName}!",
            this
        );
    }
}
