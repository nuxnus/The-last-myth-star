using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// HUD Greybox ringan berbasis IMGUI (tanpa ketergantungan Canvas/Font) agar seluruh loop gameplay
/// (Pilih Active Skill -> Wave 1-15 -> Cast Skill & Ultimate -> Pilih Kartu Upgrade -> Victory/Game Over)
/// langsung bisa dimainkan di Scene Gameplay.unity.
/// </summary>
public class GameplayDebugHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private PlayerStats playerStats;
    [SerializeField] private WallHealth wallHealth;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private UpgradeManager upgradeManager;

    private GUIStyle headerStyle;
    private GUIStyle boxStyle;
    private GUIStyle buttonStyle;
    private GUIStyle cardButtonStyle;
    private bool stylesInitialized;

    private void Awake()
    {
        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        if (playerStats == null) playerStats = FindFirstObjectByType<PlayerStats>();
        if (wallHealth == null) wallHealth = FindFirstObjectByType<WallHealth>();
        if (skillManager == null) skillManager = FindFirstObjectByType<SkillManager>();
        if (upgradeManager == null) upgradeManager = FindFirstObjectByType<UpgradeManager>();
    }

    private void EnsureStyles()
    {
        if (stylesInitialized) return;

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        headerStyle.normal.textColor = Color.white;

        boxStyle = new GUIStyle(GUI.skin.box)
        {
            padding = new RectOffset(10, 10, 8, 8)
        };

        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            wordWrap = true
        };

        cardButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 12, 8, 8)
        };

        stylesInitialized = true;
    }

    private void OnGUI()
    {
        EnsureStyles();

        DrawTopStatusBar();

        if (skillManager != null && skillManager.ActiveSkill == null &&
            waveManager != null && waveManager.CurrentState == WaveState.Idle)
        {
            DrawActiveSkillSelectionOverlay();
            return;
        }

        if (upgradeManager != null && upgradeManager.IsSelectionOpen)
        {
            DrawUpgradeSelectionOverlay();
            return;
        }

        if (waveManager != null &&
            (waveManager.CurrentState == WaveState.Victory || waveManager.CurrentState == WaveState.GameOver))
        {
            DrawEndScreenOverlay();
            return;
        }

        DrawBottomSkillBar();
    }

    private void DrawTopStatusBar()
    {
        float width = Mathf.Min(Screen.width - 20f, 520f);
        float x = (Screen.width - width) * 0.5f;

        GUILayout.BeginArea(new Rect(x, 10f, width, 96f), boxStyle);

        string waveText = waveManager != null
            ? $"Wave {waveManager.CurrentWaveNumber} / {waveManager.TotalWaves}  |  Musuh Hidup: {waveManager.AliveEnemyCount}  |  State: {waveManager.CurrentState}"
            : "WaveManager tidak ditemukan";
        GUILayout.Label(waveText, headerStyle);

        if (wallHealth != null)
        {
            GUILayout.Label($"Wall HP: {wallHealth.CurrentHP:F0} / {wallHealth.MaxHP:F0} ({wallHealth.HealthNormalized * 100f:F0}%)");
        }

        if (playerStats != null)
        {
            GUILayout.Label(
                $"ATK: {playerStats.AttackDamage:F0}  |  ASPD: {playerStats.AttackSpeed:F2}/s  |  " +
                $"Arrows: {playerStats.ArrowsPerShot}  |  Crit: {playerStats.CritChance * 100f:F0}% (x{playerStats.CritMultiplier:F2})"
            );
        }

        GUILayout.EndArea();
    }

    private void DrawActiveSkillSelectionOverlay()
    {
        IReadOnlyList<SkillDataSO> skills = skillManager.AvailableActiveSkills;
        float width = Mathf.Min(Screen.width - 30f, 460f);
        float height = 110f + (skills != null ? skills.Count * 82f : 60f);
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;

        GUILayout.BeginArea(new Rect(x, y, width, height), boxStyle);
        GUILayout.Label("PILIH 1 ACTIVE SKILL UNTUK MEMULAI STAGE", headerStyle);
        GUILayout.Space(8f);

        if (skills == null || skills.Count == 0)
        {
            GUILayout.Label("AvailableActiveSkills kosong di SkillManager!");
        }
        else
        {
            for (int i = 0; i < skills.Count; i++)
            {
                SkillDataSO skill = skills[i];
                if (skill == null) continue;

                string label = $"{skill.skillName}  (CD {skill.baseCooldown:F0}s)\n{skill.description}";
                if (GUILayout.Button(label, cardButtonStyle, GUILayout.Height(72f)))
                {
                    skillManager.SelectActiveSkill(skill);
                    waveManager.StartFirstWave();
                }

                GUILayout.Space(6f);
            }
        }

        GUILayout.EndArea();
    }

    private void DrawUpgradeSelectionOverlay()
    {
        IReadOnlyList<UpgradeCardDataSO> choices = upgradeManager.CurrentChoices;
        float width = Mathf.Min(Screen.width - 30f, 480f);
        float height = 110f + choices.Count * 86f;
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;

        GUILayout.BeginArea(new Rect(x, y, width, height), boxStyle);
        GUILayout.Label("WAVE SELESAI! PILIH 1 KARTU UPGRADE (Tombol 1/2/3)", headerStyle);
        GUILayout.Space(8f);

        for (int i = 0; i < choices.Count; i++)
        {
            UpgradeCardDataSO card = choices[i];
            if (card == null) continue;

            string label = $"[{i + 1}] [{card.rarity}] {card.cardName} ({card.category})\n{card.description}";
            if (GUILayout.Button(label, cardButtonStyle, GUILayout.Height(74f)))
            {
                upgradeManager.SelectUpgrade(i);
            }

            GUILayout.Space(6f);
        }

        GUILayout.EndArea();
    }

    private void DrawBottomSkillBar()
    {
        if (skillManager == null) return;

        float width = Mathf.Min(Screen.width - 20f, 460f);
        float height = 74f;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height - height - 12f;

        GUILayout.BeginArea(new Rect(x, y, width, height), boxStyle);
        GUILayout.BeginHorizontal();

        BaseSkill active = skillManager.ActiveSkill;
        string activeLabel = FormatSkillButtonLabel("[Q] Active", active);
        GUI.enabled = active != null && active.CanActivate();
        if (GUILayout.Button(activeLabel, buttonStyle, GUILayout.Height(54f)))
        {
            skillManager.TryCastActiveSkill();
        }

        GUILayout.Space(8f);

        BaseSkill ult = skillManager.UltimateSkill;
        string ultLabel = FormatSkillButtonLabel("[E] Ultimate", ult);
        GUI.enabled = ult != null && ult.CanActivate();
        if (GUILayout.Button(ultLabel, buttonStyle, GUILayout.Height(54f)))
        {
            skillManager.TryCastUltimate();
        }

        GUI.enabled = true;
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    private void DrawEndScreenOverlay()
    {
        bool isVictory = waveManager.CurrentState == WaveState.Victory;
        float width = Mathf.Min(Screen.width - 40f, 380f);
        float height = 160f;
        float x = (Screen.width - width) * 0.5f;
        float y = (Screen.height - height) * 0.5f;

        GUILayout.BeginArea(new Rect(x, y, width, height), boxStyle);
        GUILayout.Label(isVictory ? "STAGE CLEAR — VICTORY!" : "GAME OVER — TEMBOK HANCUR", headerStyle);
        GUILayout.Space(10f);
        GUILayout.Label($"Wave Tercapai: {waveManager.CurrentWaveNumber} / {waveManager.TotalWaves}");
        GUILayout.Space(14f);

        if (GUILayout.Button("Main Lagi (Reload Scene)", buttonStyle, GUILayout.Height(42f)))
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        GUILayout.EndArea();
    }

    private static string FormatSkillButtonLabel(string prefix, BaseSkill skill)
    {
        if (skill == null || skill.Data == null) return $"{prefix}: (Kosong)";

        if (skill.IsActive)
        {
            return skill.ActiveTimeRemaining > 0f
                ? $"{prefix}: {skill.Data.skillName}\nAKTIF ({skill.ActiveTimeRemaining:F1}s)"
                : $"{prefix}: {skill.Data.skillName}\nSIAP TEMBAK";
        }

        if (skill.IsOnCooldown)
        {
            return $"{prefix}: {skill.Data.skillName}\nCD {skill.CooldownRemaining:F1}s";
        }

        return $"{prefix}: {skill.Data.skillName}\nREADY";
    }
}
