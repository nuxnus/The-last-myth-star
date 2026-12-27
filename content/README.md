# The Last Myth Star — Project Context

## Overview
- **Genre:** Mobile 2D Roguelite Auto-Shooter Tower Defense (Portrait `9:16`, `1080x1920`).
- **Engine:** Unity 2D (URP), C#, SOLID architecture (`ScriptableObjects`, event-driven).
- **Art Style:** 2D Stylized Dark Fantasy Cel-Shaded, vertical top-down camera (tanpa langit, fokus ke field musuh & tembok kota).
- **Git Workflow:**
  - Branch `website`: Dokumentasi GDD (Quartz 5, GitHub Pages).
  - Branch `development`: Proyek Unity.

## Core Mechanics (MVP)
- 1 Stage statis, 15 Wave, 1 Hero Pemanah di atas Tembok Kota.
- **Skill System:** Pilih 1 dari 3 *Active Skill* di awal stage (*Rain of Blades*, *Binding Chains*, atau *Broken Phantasm*) + 1 *Ultimate* tetap (*Reality Marble*). Cooldown murni (detik).
- **Upgrade System:** Tiap selesai wave (kecuali Wave 15), pilih 1 dari 3 kartu upgrade acak (`PlayerStat`, `ActiveSkill` terfilter sesuai skill pilihan, `WallDefense`).

## Planned Architecture (Class Diagram Summary)
- **Player (`Assets/_Project/Scripts/Player/`):** `PlayerController`, `PlayerDataSO`, `PlayerStats`, `PlayerAutoAttack`, `ArrowProjectile`, `WallHealth`.
- **Enemy (`Assets/_Project/Scripts/Enemy/`):** `EnemyDataSO`, `Enemy`, `EnemyStats`, `EnemyMovement`, `EnemyCombat`, `EnemyStatusEffects`, `SummonerEnemy`, `BossEnemy`.
- **Wave (`Assets/_Project/Scripts/Wave/`):** `WaveManager`, `WaveSpawner`, `WaveDataSO`, `WaveEntry`, `WaveState`.
- **Skills (`Assets/_Project/Scripts/Skills/`):** `SkillManager`, `BaseSkill`, `SkillDataSO`, `SkillUpgradeDataSO`, `SkillSlot`.
- **Upgrades (`Assets/_Project/Scripts/Upgrades/`):** `UpgradeManager`, `UpgradeCardDataSO`, `StatUpgradeDataSO`, `UpgradeCategory`, `UpgradeRarity`, `UpgradePanelUI`, `UpgradeCardUI`.

## Current Step
- Setup Unity project & Git branch `development` sudah selesai.
- **Next:** Mulai tahap *greybox* (prototipe inti tanpa art final) — buat `PlayerDataSO`, `PlayerStats`, `WallHealth`, `PlayerAutoAttack`, dan `Enemy` dasar.