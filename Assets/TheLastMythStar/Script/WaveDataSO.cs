using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class WaveEntry
{
    public EnemyDataSO enemyData;

    [Tooltip("Opsional: override prefab khusus (misal untuk Elite/Boss). Jika kosong, gunakan Default Enemy Prefab di WaveSpawner.")]
    public GameObject enemyPrefabOverride;

    [Min(1)]
    public int count = 1;

    [Min(1)]
    [Tooltip("Jumlah musuh yang muncul bersamaan dalam satu kali spawn (misal Swarm: 3, lainnya: 1).")]
    public int batchSize = 1;

    [Tooltip("Jika aktif, entry ini akan di-spawn paling awal sebelum musuh lain di wave ini (cocok untuk Elite / Boss).")]
    public bool spawnFirst = false;
}

[CreateAssetMenu(fileName = "Wave_01", menuName = "The Last Myth Star/Wave Data")]
public class WaveDataSO : ScriptableObject
{
    [Header("Wave Info")]
    [Min(1)]
    public int waveNumber = 1;

    [Min(0.1f)]
    [Tooltip("Jeda waktu (detik) antar spawn di wave ini.")]
    public float spawnInterval = 2.0f;

    [Tooltip("Acak urutan spawn musuh reguler agar komposisi terasa bervariasi.")]
    public bool shuffleRegularSpawns = true;

    [Header("Enemy Composition")]
    public List<WaveEntry> entries = new List<WaveEntry>();

    public int TotalEnemyCount
    {
        get
        {
            int total = 0;
            if (entries == null) return 0;

            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].enemyData != null)
                {
                    total += Mathf.Max(0, entries[i].count);
                }
            }

            return total;
        }
    }
}
