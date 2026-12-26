title: Enemies, Elite & Boss
tags:
  - entity
  - enemy
---

Kembali ke [[index|Halaman Utama]] | Terkait: [[Wave-Scaling|Wave Scaling]].

## Statistik Dasar Enemy Reguler, Elite, & Boss
Angka di bawah adalah **Stat Dasar (Base)** sebelum dikalikan skala kesulitan *wave*. Asumsi panjang arena dari atas spawner ke tembok adalah `10 unit` (*Speed `1.0`* = butuh **10 detik** untuk sampai tembok).

| Nama / Tipe | HP Dasar | Armor | Speed (unit/dtk) | ATK (ke Tembok) | Interval Serang | Perilaku Khusus |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **Infantry (Grunt)** | `45` | `0%` | `1.1` | `12` | `1.5 dtk` | Jalan lurus ke tembok. Butuh ~3 *auto-attack* awal untuk mati. |
| **Swarm (Hound)** | `25` | `0%` | `2.1` | `8` | `1.0 dtk` | Cepat dan bergerombol (3–5 ekor sekali *spawn*). Sangat mematikan jika tidak di-AoE. |
| **Shielded (Brute)** | `160` | `35%` | `0.65` | `28` | `2.0 dtk` | Lambat tapi tebal. *Auto-attack* biasa hanya masuk `~9–10 DMG`. Counter: [[Skills-and-Ultimate|Broken Phantasm]]. |
| **Ranged (Archer)** | `60` | `10%` | `1.0` | `15` | `2.2 dtk` | Berhenti di jarak `5 unit` (tengah arena) dan menembak tembok dari jauh. |
| **Elite 1: Iron Vanguard** *(Wave 5)* | `1100` | `40%` | `0.55` | `55` | `2.2 dtk` | Berjalan pelan, HP masif. Jika sampai tembok tanpa terbunuh, bisa menghancurkan `500 HP` dalam ~20 detik. |
| **Elite 2: Shadow Commander** *(Wave 10)* | `1800` | `25%` | `0.7` | `45` | `2.0 dtk` | Setiap **`7 detik`**, memanggil (`summon`) **3 Swarm (Hound)** di sekitarnya. |
| **Boss: Fallen Colossus** *(Wave 15)* | `6500` | `35%` | `0.45` *(F1)* / `0.75` *(F2)* | `80` *(F1)* / `110` *(F2)* | `2.5 dtk` | **Fase 1 (100%–50% HP):** *Summon* 2 *Shielded* tiap 12 dtk. **Fase 2 (<50% HP):** *Enrage* (gerak lebih cepat + tembak energi dari jarak `4 unit`). |

## Hubungan Ancaman & Skill Counter
```mermaid
flowchart LR
    SW[Swarm / Hound] -->|Counter| RB[Rain of Blades / Binding Chains]
    SH[Shielded & Iron Vanguard] -->|Counter| BP[Broken Phantasm]
    BS[Fallen Colossus / Wave 15] -->|Counter| RM[Reality Marble + Semua Skill]